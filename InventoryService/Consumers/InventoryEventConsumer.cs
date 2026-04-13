using System.Text.Json;
using InventoryService.Infrastructure;
using SharedContracts.Events;
using SharedContracts.Messaging;

namespace InventoryService.Consumers;

public class InventoryEventConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventConsumer _consumer;
    private readonly IEventPublisher _publisher;
    private readonly ILogger<InventoryEventConsumer> _logger;

    public InventoryEventConsumer(
        IServiceScopeFactory scopeFactory,
        IEventConsumer consumer,
        IEventPublisher publisher,
        ILogger<InventoryEventConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _consumer = consumer;
        _publisher = publisher;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await _consumer.StartAsync(Topics.OrderCreated, msg => HandleOrderCreated(msg, ct), ct);
        await _consumer.StartAsync(Topics.OrderCancelled, msg => HandleOrderCancelled(msg, ct), ct);
    }

    private async Task HandleOrderCreated(string message, CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<OrderCreatedEvent>(message)!;
        _logger.LogInformation("Reserving inventory for order {OrderId}", evt.OrderId);

        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IInventoryReservationService>();

        var (success, reason) = await service.ReserveAsync(evt.OrderId, evt.Items, ct);

        await _publisher.PublishAsync(Topics.InventoryReserved, new InventoryReservedEvent(
            Guid.NewGuid(), evt.OrderId, success, reason, DateTime.UtcNow), ct);
    }

    private Task HandleOrderCancelled(string message, CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<OrderCancelledEvent>(message)!;
        _logger.LogInformation("Releasing inventory for cancelled order {OrderId}", evt.OrderId);
        return Task.CompletedTask;
    }
}
