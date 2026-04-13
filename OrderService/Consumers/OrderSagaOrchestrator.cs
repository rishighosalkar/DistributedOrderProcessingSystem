using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrderService.Domain;
using SharedContracts.Events;
using SharedContracts.Messaging;

namespace OrderService.Consumers;

public class OrderSagaOrchestrator : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventConsumer _consumer;
    private readonly IEventPublisher _publisher;
    private readonly ILogger<OrderSagaOrchestrator> _logger;

    public OrderSagaOrchestrator(
        IServiceScopeFactory scopeFactory,
        IEventConsumer consumer,
        IEventPublisher publisher,
        ILogger<OrderSagaOrchestrator> logger)
    {
        _scopeFactory = scopeFactory;
        _consumer = consumer;
        _publisher = publisher;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await _consumer.StartAsync(Topics.InventoryReserved, msg => HandleInventoryReserved(msg, ct), ct);
        await _consumer.StartAsync(Topics.PaymentCompleted, msg => HandlePaymentCompleted(msg, ct), ct);
    }

    private async Task HandleInventoryReserved(string message, CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<InventoryReservedEvent>(message)!;
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == evt.OrderId, ct);
        if (order is null) return;

        if (!evt.Success)
        {
            order.Cancel();
            await db.SaveChangesAsync(ct);

            await _publisher.PublishAsync(Topics.OrderCancelled, new OrderCancelledEvent(
                Guid.NewGuid(), order.Id, order.UserId, evt.Reason ?? "Inventory unavailable", DateTime.UtcNow), ct);

            _logger.LogWarning("Order {OrderId} cancelled: inventory reservation failed", order.Id);
            return;
        }

        // Inventory reserved → move to payment pending (next saga step)
        order.MarkPaymentPending();
        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Order {OrderId} inventory reserved, awaiting payment", order.Id);
    }

    private async Task HandlePaymentCompleted(string message, CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<PaymentCompletedEvent>(message)!;
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == evt.OrderId, ct);
        if (order is null) return;

        if (evt.Status != "SUCCESS")
        {
            // Compensation: payment failed → release inventory by cancelling order
            order.Fail();
            await db.SaveChangesAsync(ct);

            await _publisher.PublishAsync(Topics.OrderCancelled, new OrderCancelledEvent(
                Guid.NewGuid(), order.Id, order.UserId, evt.Reason ?? "Payment failed", DateTime.UtcNow), ct);

            _logger.LogWarning("Order {OrderId} failed: payment unsuccessful", order.Id);
            return;
        }

        order.Confirm();
        await db.SaveChangesAsync(ct);

        await _publisher.PublishAsync(Topics.OrderConfirmed, new OrderConfirmedEvent(
            Guid.NewGuid(), order.Id, order.UserId, DateTime.UtcNow), ct);

        _logger.LogInformation("Order {OrderId} confirmed", order.Id);
    }
}
