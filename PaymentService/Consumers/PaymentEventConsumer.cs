using System.Text.Json;
using PaymentService.Domain;
using PaymentService.Domain.Entities;
using PaymentService.Infrastructure;
using SharedContracts.Events;
using SharedContracts.Messaging;

namespace PaymentService.Consumers;

public class PaymentEventConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventConsumer _consumer;
    private readonly IEventPublisher _publisher;
    private readonly IPaymentGateway _gateway;
    private readonly ILogger<PaymentEventConsumer> _logger;

    public PaymentEventConsumer(
        IServiceScopeFactory scopeFactory,
        IEventConsumer consumer,
        IEventPublisher publisher,
        IPaymentGateway gateway,
        ILogger<PaymentEventConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _consumer = consumer;
        _publisher = publisher;
        _gateway = gateway;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await _consumer.StartAsync(Topics.InventoryReserved, msg => HandleInventoryReserved(msg, ct), ct);
    }

    private async Task HandleInventoryReserved(string message, CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<InventoryReservedEvent>(message)!;

        if (!evt.Success) return; // Inventory failed, nothing to pay

        _logger.LogInformation("Processing payment for order {OrderId}", evt.OrderId);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

        var payment = new Payment(evt.OrderId, 0); // Amount would come from order lookup in production
        db.Payments.Add(payment);

        var success = await _gateway.ChargeAsync(evt.OrderId, payment.Amount, ct);

        if (success)
            payment.MarkSuccess();
        else
            payment.MarkFailed();

        await db.SaveChangesAsync(ct);

        await _publisher.PublishAsync(Topics.PaymentCompleted, new PaymentCompletedEvent(
            Guid.NewGuid(), evt.OrderId,
            success ? "SUCCESS" : "FAILED",
            success ? null : "Payment gateway declined",
            DateTime.UtcNow), ct);

        _logger.LogInformation("Payment for order {OrderId}: {Status}", evt.OrderId, success ? "SUCCESS" : "FAILED");
    }
}
