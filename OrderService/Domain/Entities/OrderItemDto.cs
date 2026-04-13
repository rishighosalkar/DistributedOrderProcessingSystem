namespace OrderService.Domain.Entities;

public record OrderItemDto(string ProductId, int Quantity, decimal UnitPrice = 100m);
