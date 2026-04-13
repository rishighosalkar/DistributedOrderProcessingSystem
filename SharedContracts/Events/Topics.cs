namespace SharedContracts.Events;

public static class Topics
{
    public const string OrderCreated = "order.created";
    public const string InventoryReserved = "inventory.reserved";
    public const string PaymentCompleted = "payment.completed";
    public const string OrderConfirmed = "order.confirmed";
    public const string OrderCancelled = "order.cancelled";
}
