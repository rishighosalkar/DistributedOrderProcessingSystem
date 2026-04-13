using InventoryService.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace InventoryService.Domain;

public class InventoryDbContext : DbContext
{
    public DbSet<Product> Products => Set<Product>();

    public InventoryDbContext(DbContextOptions<InventoryDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(e =>
        {
            e.HasKey(p => p.ProductId);
            // InMemory provider ignores Timestamp, but this works with real DB
            e.Property(p => p.RowVersion).IsRowVersion();
        });
    }
}
