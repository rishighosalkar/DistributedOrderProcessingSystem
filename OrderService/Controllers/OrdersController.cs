using Microsoft.AspNetCore.Mvc;
using OrderService.Domain;
using OrderService.Domain.Entities;
using OrderService.IdempotencyStore;

namespace OrderService.Controllers
{
    [ApiController]
    [Route("orders")]
    public class OrdersController : ControllerBase
    {
        private readonly OrderDbContext _db;
        private readonly IIdempotencyService _idempotency;

        public OrdersController(OrderDbContext db, IIdempotencyService idempotency)
        {
            _db = db;
            _idempotency = idempotency;
        }

        [HttpPost]
        public async Task<IActionResult> CreateOrder(
            [FromHeader(Name ="Idempotency-Key")] string idempotencyKey, 
            [FromBody] CreateOrderRequest request
            )
        {
            if (String.IsNullOrEmpty(idempotencyKey))
                return BadRequest("Idempotency key is required");

            if (await _idempotency.ExistsAsync(idempotencyKey))
            {
                var cached = await _idempotency.GetResponseAsync<CreateOrderResponse>(idempotencyKey);
                return Ok(cached);
            }

            var totalAmount = request.Items.Sum(i => i.Quantity * 100);

            var order = new Order(request.UserId, totalAmount);
            _db.Orders.Add(order);
            await _db.SaveChangesAsync();

            var response = new CreateOrderResponse(order.Id, order.Status.ToString());

            await _idempotency.SaveResponseAsync(idempotencyKey, response);

            return Accepted(response); //Order creation is synchronous, but fulfillment is async — hence 202 Accepted.
        }
    }
}
