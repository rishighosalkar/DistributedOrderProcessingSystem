using OrderService.Domain.Enums;

namespace OrderService.Domain.Entities;

public class Order
{
    public Guid Id { get; private set; }
    public string UserId { get; private set; } = default!;
    public OrderStatus Status { get; private set; }
    public decimal TotalAmount { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public List<OrderItem> Items { get; private set; } = new();

    private Order() { }

    public Order(string userId, List<OrderItem> items)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Items = items;
        TotalAmount = items.Sum(i => i.Quantity * i.UnitPrice);
        Status = OrderStatus.Created;
        CreatedAt = DateTime.UtcNow;
    }

    public void MarkInventoryReserved() => TransitionTo(OrderStatus.PaymentPending);
    public void MarkPaymentPending() => TransitionTo(OrderStatus.PaymentPending);
    public void Confirm() => TransitionTo(OrderStatus.Confirmed);
    public void Cancel() => Status = OrderStatus.Cancelled;
    public void Fail() => Status = OrderStatus.Failed;

    private void TransitionTo(OrderStatus next)
    {
        Status = next;
    }
}
