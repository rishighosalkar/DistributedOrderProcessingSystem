using System.ComponentModel.DataAnnotations;

namespace InventoryService.Domain.Entities;

public class Product
{
    public string ProductId { get; private set; } = default!;
    public int StockQuantity { get; private set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = default!; // Optimistic locking

    private Product() { }

    public Product(string productId, int stockQuantity)
    {
        ProductId = productId;
        StockQuantity = stockQuantity;
    }

    public bool TryReserve(int quantity)
    {
        if (StockQuantity < quantity) return false;
        StockQuantity -= quantity;
        return true;
    }

    public void Release(int quantity) => StockQuantity += quantity;
}
