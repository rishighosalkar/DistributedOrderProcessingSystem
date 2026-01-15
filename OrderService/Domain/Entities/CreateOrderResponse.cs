namespace OrderService.Domain.Entities

{
    public record CreateOrderResponse(Guid OrderId, string Status);
}
