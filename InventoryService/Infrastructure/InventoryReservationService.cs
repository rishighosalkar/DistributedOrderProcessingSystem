using InventoryService.Domain;
using InventoryService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using SharedContracts.Events;

namespace InventoryService.Infrastructure;

public interface IInventoryReservationService
{
    Task<(bool Success, string? Reason)> ReserveAsync(Guid orderId, List<OrderItemEvent> items, CancellationToken ct);
    Task ReleaseAsync(Guid orderId, List<OrderItemEvent> items, CancellationToken ct);
}

public class InventoryReservationService : IInventoryReservationService
{
    private readonly InventoryDbContext _db;
    private readonly ILogger<InventoryReservationService> _logger;

    public InventoryReservationService(InventoryDbContext db, ILogger<InventoryReservationService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<(bool Success, string? Reason)> ReserveAsync(Guid orderId, List<OrderItemEvent> items, CancellationToken ct)
    {
        foreach (var item in items)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.ProductId == item.ProductId, ct);
            if (product is null)
            {
                // Auto-seed product with default stock for demo
                product = new Product(item.ProductId, 100);
                _db.Products.Add(product);
            }

            if (!product.TryReserve(item.Quantity))
            {
                _logger.LogWarning("Insufficient stock for {ProductId}, order {OrderId}", item.ProductId, orderId);
                return (false, $"Insufficient stock for {item.ProductId}");
            }
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Inventory reserved for order {OrderId}", orderId);
        return (true, null);
    }

    public async Task ReleaseAsync(Guid orderId, List<OrderItemEvent> items, CancellationToken ct)
    {
        foreach (var item in items)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.ProductId == item.ProductId, ct);
            product?.Release(item.Quantity);
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Inventory released for cancelled order {OrderId}", orderId);
    }
}
