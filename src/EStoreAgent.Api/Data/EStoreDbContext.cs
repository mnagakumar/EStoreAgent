using EStoreAgent.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EStoreAgent.Api.Data;

public sealed class EStoreDbContext(DbContextOptions<EStoreDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<InventoryItem> Inventory => Set<InventoryItem>();
    public DbSet<CustomerOrder> Orders => Set<CustomerOrder>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(p => p.Id);
        modelBuilder.Entity<Product>().Property(p => p.Name).HasMaxLength(200).IsRequired();
        modelBuilder.Entity<Product>().Property(p => p.Price).HasPrecision(18, 2);
        modelBuilder.Entity<Product>().HasOne(p => p.Inventory).WithOne(i => i.Product)
            .HasForeignKey<InventoryItem>(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<CustomerOrder>().HasKey(o => o.Id);
        modelBuilder.Entity<CustomerOrder>().Property(o => o.Total).HasPrecision(18, 2);
        modelBuilder.Entity<CustomerOrder>().Property(o => o.CustomerId).HasMaxLength(200);
        modelBuilder.Entity<CustomerOrder>().HasMany(o => o.Items).WithOne(i => i.Order)
            .HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<OrderLine>().Property(i => i.UnitPrice).HasPrecision(18, 2);
    }
}
