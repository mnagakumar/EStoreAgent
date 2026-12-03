using EStoreAgent.Api.Models;

namespace EStoreAgent.Api.Agents;

// Agent contracts are the seam for Microsoft Agent Framework implementations.
public interface IStoreAgent
{
    string Name { get; }
    Task<string> ExecuteAsync(string input, CancellationToken cancellationToken);
}

public interface IProductAgent : IStoreAgent
{
    Task<IReadOnlyList<Product>> SearchAsync(string? query, CancellationToken ct);
    Task<Product?> GetAsync(Guid id, CancellationToken ct);
    Task<Product> CreateAsync(CreateProductRequest request, CancellationToken ct);
}

public interface IInventoryAgent : IStoreAgent
{
    Task<InventoryItem?> GetAsync(Guid productId, CancellationToken ct);
    Task<InventoryItem?> SetAsync(Guid productId, int quantity, CancellationToken ct);
}

public interface IOrderAgent : IStoreAgent
{
    Task<CustomerOrder?> GetAsync(Guid id, CancellationToken ct);
    Task<CustomerOrder> CreateAsync(CreateOrderRequest request, CancellationToken ct);
}

public interface IRagAgent : IStoreAgent { }
public interface IAgentOrchestrator { Task<ChatResponse> RunAsync(string message, CancellationToken ct); }
