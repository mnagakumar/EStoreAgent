using EStoreAgent.Api.Data;
using EStoreAgent.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EStoreAgent.Api.Agents;

public sealed class ProductAgent(EStoreDbContext db) : IProductAgent
{
    public string Name => "Product Agent";

    public async Task<IReadOnlyList<Product>> SearchAsync(string? query, CancellationToken ct)
    {
        var products = db.Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query))
            products = products.Where(p => p.Name.Contains(query) || p.Description.Contains(query) || (p.Category != null && p.Category.Contains(query)));
        return await products.OrderBy(p => p.Name).Take(100).ToListAsync(ct);
    }

    public Task<Product?> GetAsync(Guid id, CancellationToken ct) => db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<Product> CreateAsync(CreateProductRequest request, CancellationToken ct)
    {
        var product = new Product { Name = request.Name.Trim(), Description = request.Description ?? "", Price = request.Price, Category = request.Category };
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return product;
    }

    public async Task<string> ExecuteAsync(string input, CancellationToken cancellationToken)
    {
        var found = await SearchAsync(input, cancellationToken);
        return found.Count == 0 ? "No matching products were found." : string.Join("\n", found.Select(p => $"{p.Name} ({p.Category ?? "uncategorized"}) — {p.Price:C}: {p.Description}"));
    }
}

public sealed class InventoryAgent(EStoreDbContext db) : IInventoryAgent
{
    public string Name => "Inventory Agent";
    public Task<InventoryItem?> GetAsync(Guid productId, CancellationToken ct) => db.Inventory.AsNoTracking().FirstOrDefaultAsync(i => i.ProductId == productId, ct);

    public async Task<InventoryItem?> SetAsync(Guid productId, int quantity, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId, ct)) return null;
        var item = await db.Inventory.FindAsync([productId], ct);
        if (item is null) { item = new InventoryItem { ProductId = productId, Quantity = quantity }; db.Inventory.Add(item); }
        else { item.Quantity = quantity; item.UpdatedAt = DateTimeOffset.UtcNow; }
        await db.SaveChangesAsync(ct);
        return item;
    }

    public async Task<string> ExecuteAsync(string input, CancellationToken cancellationToken)
    {
        var items = await db.Inventory.AsNoTracking().Include(i => i.Product).Where(i => i.Product!.Name.Contains(input)).Take(20).ToListAsync(cancellationToken);
        return items.Count == 0 ? "No inventory records matched." : string.Join("\n", items.Select(i => $"{i.Product!.Name}: {i.Quantity} in stock"));
    }
}

public sealed class OrderAgent(EStoreDbContext db) : IOrderAgent
{
    public string Name => "Order Agent";
    public Task<CustomerOrder?> GetAsync(Guid id, CancellationToken ct) => db.Orders.AsNoTracking().Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<CustomerOrder> CreateAsync(CreateOrderRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerId)) throw new InvalidOperationException("CustomerId is required.");
        var ids = request.Items.Select(i => i.ProductId).Distinct().ToArray();
        var products = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        if (products.Count != ids.Length) throw new InvalidOperationException("One or more products do not exist.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = new CustomerOrder { CustomerId = request.CustomerId.Trim() };
        foreach (var item in request.Items)
        {
            var stock = await db.Inventory.FirstOrDefaultAsync(i => i.ProductId == item.ProductId, ct);
            if (stock is null || stock.Quantity < item.Quantity)
                throw new InvalidOperationException($"Insufficient inventory for {products[item.ProductId].Name}.");
            stock.Quantity -= item.Quantity;
            order.Items.Add(new OrderLine { ProductId = item.ProductId, ProductName = products[item.ProductId].Name, Quantity = item.Quantity, UnitPrice = products[item.ProductId].Price });
        }
        order.Total = order.Items.Sum(i => i.UnitPrice * i.Quantity);
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return order;
    }

    public async Task<string> ExecuteAsync(string input, CancellationToken cancellationToken)
    {
        var orders = await db.Orders.AsNoTracking().Include(o => o.Items).OrderByDescending(o => o.CreatedAt).Take(10).ToListAsync(cancellationToken);
        return orders.Count == 0 ? "There are no recent orders." : string.Join("\n", orders.Select(o => $"Order {o.Id}: {o.Status}, {o.Total:C}, {o.Items.Count} line(s)"));
    }
}
