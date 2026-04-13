using System.Text.Json;
using NotificationService.Infrastructure;
using SharedContracts.Events;
using SharedContracts.Messaging;

namespace NotificationService.Consumers;

public class NotificationEventConsumer : BackgroundService
{
    private readonly IEventConsumer _consumer;
    private readonly INotificationSender _sender;
    private readonly ILogger<NotificationEventConsumer> _logger;

    public NotificationEventConsumer(
        IEventConsumer consumer,
        INotificationSender sender,
        ILogger<NotificationEventConsumer> logger)
    {
        _consumer = consumer;
        _sender = sender;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await _consumer.StartAsync(Topics.OrderConfirmed, msg => HandleOrderConfirmed(msg, ct), ct);
        await _consumer.StartAsync(Topics.OrderCancelled, msg => HandleOrderCancelled(msg, ct), ct);
    }

    private async Task HandleOrderConfirmed(string message, CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<OrderConfirmedEvent>(message)!;
        await _sender.SendAsync(evt.UserId, "Order Confirmed",
            $"Your order {evt.OrderId} has been confirmed.", ct);
    }

    private async Task HandleOrderCancelled(string message, CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<OrderCancelledEvent>(message)!;
        await _sender.SendAsync(evt.UserId, "Order Cancelled",
            $"Your order {evt.OrderId} was cancelled. Reason: {evt.Reason}", ct);
    }
}
