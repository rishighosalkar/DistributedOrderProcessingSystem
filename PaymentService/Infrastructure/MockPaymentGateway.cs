namespace PaymentService.Infrastructure;

public interface IPaymentGateway
{
    Task<bool> ChargeAsync(Guid orderId, decimal amount, CancellationToken ct);
}

/// <summary>
/// Mock gateway that simulates ~90% success rate for demo purposes.
/// Swap with real Stripe/PayPal implementation via DI (OCP).
/// </summary>
public class MockPaymentGateway : IPaymentGateway
{
    public async Task<bool> ChargeAsync(Guid orderId, decimal amount, CancellationToken ct)
    {
        // Simulate async payment processing latency
        await Task.Delay(200, ct);
        // 90% success rate for demo
        return Random.Shared.Next(10) > 0;
    }
}
