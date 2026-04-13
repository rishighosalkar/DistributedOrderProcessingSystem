using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Domain;
using OrderService.Domain.Entities;
using OrderService.Domain.Enums;
using OrderService.IdempotencyStore;
using SharedContracts.Events;
using SharedContracts.Messaging;

namespace OrderService.Controllers;

[ApiController]
[Route("orders")]
public class OrdersController : ControllerBase
{
    private readonly OrderDbContext _db;
    private readonly IIdempotencyService _idempotency;
    private readonly IEventPublisher _eventPublisher;

    public OrdersController(OrderDbContext db, IIdempotencyService idempotency, IEventPublisher eventPublisher)
    {
        _db = db;
        _idempotency = idempotency;
        _eventPublisher = eventPublisher;
    }

    [HttpPost]
    public async Task<IActionResult> CreateOrder(
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey,
        [FromBody] CreateOrderRequest request)
    {
        if (string.IsNullOrEmpty(idempotencyKey))
            return BadRequest("Idempotency-Key header is required.");

        if (await _idempotency.ExistsAsync(idempotencyKey))
        {
            var cached = await _idempotency.GetResponseAsync<CreateOrderResponse>(idempotencyKey);
            return Ok(cached);
        }

        var items = request.Items
            .Select(i => new OrderItem(i.ProductId, i.Quantity, i.UnitPrice))
            .ToList();

        var order = new Order(request.UserId, items);
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        // Publish event AFTER DB commit to avoid phantom orders
        await _eventPublisher.PublishAsync(Topics.OrderCreated, new OrderCreatedEvent(
            Guid.NewGuid(), order.Id, request.UserId,
            request.Items.Select(i => new OrderItemEvent(i.ProductId, i.Quantity)).ToList(),
            DateTime.UtcNow));

        var response = new CreateOrderResponse(order.Id, order.Status.ToString());
        await _idempotency.SaveResponseAsync(idempotencyKey, response);

        return Accepted(response);
    }

    [HttpGet("{orderId:guid}")]
    public async Task<IActionResult> GetOrder(Guid orderId)
    {
        var order = await _db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null) return NotFound();

        return Ok(new
        {
            order.Id,
            order.UserId,
            Status = order.Status.ToString(),
            order.TotalAmount,
            order.CreatedAt,
            Items = order.Items.Select(i => new { i.ProductId, i.Quantity, i.UnitPrice })
        });
    }

    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetOrderHistory(string userId)
    {
        var orders = await _db.Orders
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new { o.Id, Status = o.Status.ToString(), o.TotalAmount, o.CreatedAt })
            .ToListAsync();

        return Ok(orders);
    }
}
