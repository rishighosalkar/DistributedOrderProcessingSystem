using InventoryService.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryService.Controllers;

[ApiController]
[Route("inventory")]
public class InventoryController : ControllerBase
{
    private readonly InventoryDbContext _db;

    public InventoryController(InventoryDbContext db) => _db = db;

    [HttpGet("{productId}")]
    public async Task<IActionResult> GetStock(string productId)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.ProductId == productId);
        if (product is null) return NotFound();
        return Ok(new { product.ProductId, product.StockQuantity });
    }
}
