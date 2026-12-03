using EStoreAgent.Api.Agents;
using EStoreAgent.Api.Data;
using EStoreAgent.Api.Integrations;
using EStoreAgent.Api.Models;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("EStoreDb")
    ?? throw new InvalidOperationException("ConnectionStrings:EStoreDb is required.");

builder.Services.AddDbContext<EStoreDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddHttpClient<AzureOpenAIClient>();
builder.Services.AddHttpClient<AzureSearchClient>();
builder.Services.AddScoped<BlobDocumentStore>();
builder.Services.AddScoped<IProductAgent, ProductAgent>();
builder.Services.AddScoped<IInventoryAgent, InventoryAgent>();
builder.Services.AddScoped<IOrderAgent, OrderAgent>();
builder.Services.AddScoped<IRagAgent, RagAgent>();
builder.Services.AddScoped<IAgentOrchestrator, AgentOrchestrator>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (app.Configuration.GetValue<bool>("Database:EnsureCreated"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<EStoreDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

var products = app.MapGroup("/api/products").WithTags("Products");
products.MapGet("", async (string? q, IProductAgent agent, CancellationToken ct) =>
    Results.Ok(await agent.SearchAsync(q, ct)));
products.MapGet("/{id:guid}", async (Guid id, IProductAgent agent, CancellationToken ct) =>
{
    var product = await agent.GetAsync(id, ct);
    return product is null ? Results.NotFound() : Results.Ok(product);
});
products.MapPost("", async (CreateProductRequest request, IProductAgent agent, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Name) || request.Price < 0)
        return Results.BadRequest(new { error = "A product name and non-negative price are required." });
    var product = await agent.CreateAsync(request, ct);
    return Results.Created($"/api/products/{product.Id}", product);
});

var inventory = app.MapGroup("/api/inventory").WithTags("Inventory");
inventory.MapGet("/{productId:guid}", async (Guid productId, IInventoryAgent agent, CancellationToken ct) =>
{
    var item = await agent.GetAsync(productId, ct);
    return item is null ? Results.NotFound() : Results.Ok(item);
});
inventory.MapPut("/{productId:guid}", async (Guid productId, SetInventoryRequest request, IInventoryAgent agent, CancellationToken ct) =>
{
    if (request.Quantity < 0) return Results.BadRequest(new { error = "Quantity cannot be negative." });
    var item = await agent.SetAsync(productId, request.Quantity, ct);
    return item is null ? Results.NotFound(new { error = "Product not found." }) : Results.Ok(item);
});

var orders = app.MapGroup("/api/orders").WithTags("Orders");
orders.MapPost("", async (CreateOrderRequest request, IOrderAgent agent, CancellationToken ct) =>
{
    if (request.Items.Count == 0 || request.Items.Any(i => i.Quantity <= 0))
        return Results.BadRequest(new { error = "At least one order item with a positive quantity is required." });
    try
    {
        var order = await agent.CreateAsync(request, ct);
        return Results.Created($"/api/orders/{order.Id}", order);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
});
orders.MapGet("/{id:guid}", async (Guid id, IOrderAgent agent, CancellationToken ct) =>
{
    var order = await agent.GetAsync(id, ct);
    return order is null ? Results.NotFound() : Results.Ok(order);
});

var agentRoutes = app.MapGroup("/api/agents").WithTags("Agents");
agentRoutes.MapPost("/chat", async (ChatRequest request, IAgentOrchestrator orchestrator, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Message)) return Results.BadRequest(new { error = "Message is required." });
    return Results.Ok(await orchestrator.RunAsync(request.Message, ct));
});

app.MapPost("/api/knowledge/documents", async (IFormFile file, BlobDocumentStore store, CancellationToken ct) =>
{
    if (file.Length == 0) return Results.BadRequest(new { error = "The uploaded file is empty." });
    var stored = await store.UploadAsync(file.FileName, file.OpenReadStream(), file.ContentType, ct);
    return Results.Accepted(value: stored);
}).WithTags("Knowledge").DisableAntiforgery();

app.Run();
