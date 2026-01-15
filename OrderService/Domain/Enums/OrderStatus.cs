namespace OrderService.Domain.Enums
{
    public enum OrderStatus
    {
        Created,
        InventoryPending,
        PaymentPending,
        Confirmed,
        Cancelled,
        Failed
    }
}
