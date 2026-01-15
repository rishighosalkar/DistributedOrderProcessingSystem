namespace OrderService.Domain.Entities
{
    public record CreateOrderRequest(string UserId, List<OrderItemDto> Items);
}
