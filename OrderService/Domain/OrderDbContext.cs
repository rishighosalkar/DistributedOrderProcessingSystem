using Microsoft.EntityFrameworkCore;
using OrderService.Domain.Entities;

namespace OrderService.Domain
{
    public class OrderDbContext : DbContext
    {
        public DbSet<Order> Orders => Set<Order>();

        public OrderDbContext(DbContextOptions<OrderDbContext> options) : base(options) { }
    }
}
