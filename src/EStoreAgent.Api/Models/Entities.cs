namespace EStoreAgent.Api.Models;

public sealed class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public string? Category { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public InventoryItem? Inventory { get; set; }
}

public sealed class InventoryItem
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Product? Product { get; set; }
}

public sealed class CustomerOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string CustomerId { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = "Accepted";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<OrderLine> Items { get; set; } = [];
}

public sealed class OrderLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public required string ProductName { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public CustomerOrder? Order { get; set; }
}

public sealed record CreateProductRequest(string Name, string Description, decimal Price, string? Category);
public sealed record SetInventoryRequest(int Quantity);
public sealed record OrderItemRequest(Guid ProductId, int Quantity);
public sealed record CreateOrderRequest(string CustomerId, List<OrderItemRequest> Items);
public sealed record ChatRequest(string Message);
public sealed record ChatResponse(string Answer, IReadOnlyList<string> AgentsUsed);
public sealed record KnowledgeDocumentResponse(string FileName, string BlobUri);
