using OrderService.Domain.Enums;

namespace OrderService.Domain.Entities
{
    public class Order
    {
        public Guid Id { get; set; }
        public string UserId { get; set; }
        public OrderStatus Status { get; set; }
        public decimal TotalAmount { get; set; }
        public DateTime CreateAt { get; set; }
        private Order()
        {
            
        }

        public Order(string userId, decimal totalAmount)
        {
            Id = Guid.NewGuid();
            UserId = userId;
            TotalAmount = totalAmount;
            Status = OrderStatus.Created;
            CreateAt = DateTime.UtcNow;
        }
    }
}
