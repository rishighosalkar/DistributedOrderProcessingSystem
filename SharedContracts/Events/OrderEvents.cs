namespace SharedContracts.Events;

public record OrderItemEvent(string ProductId, int Quantity);

public record OrderCreatedEvent(
    Guid EventId,
    Guid OrderId,
    string UserId,
    List<OrderItemEvent> Items,
    DateTime Timestamp
);

public record InventoryReservedEvent(
    Guid EventId,
    Guid OrderId,
    bool Success,
    string? Reason,
    DateTime Timestamp
);

public record PaymentCompletedEvent(
    Guid EventId,
    Guid OrderId,
    string Status, // SUCCESS or FAILED
    string? Reason,
    DateTime Timestamp
);

public record OrderConfirmedEvent(
    Guid EventId,
    Guid OrderId,
    string UserId,
    DateTime Timestamp
);

public record OrderCancelledEvent(
    Guid EventId,
    Guid OrderId,
    string UserId,
    string Reason,
    DateTime Timestamp
);
