using Microsoft.AspNetCore.Mvc;
using Order.Api.Messaging;
using Order.Contracts.Events;
using Order.Contracts.Models;

namespace Order.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IMessagePublisher _messagePublisher;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(IMessagePublisher messagePublisher, ILogger<OrdersController> logger)
    {
        _messagePublisher = messagePublisher;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest request, CancellationToken cancellationToken)
    {
        if (request.Items == null || !request.Items.Any())
        {
            return BadRequest("Order must contain at least one item.");
        }

        var orderEvent = new OrderCreatedEvent
        {
            OrderId = Guid.NewGuid(),
            CustomerId = request.CustomerId,
            CustomerName = request.CustomerName,
            Items = request.Items.Select(item => new OrderItem
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice
            }).ToList(),
            TotalAmount = request.Items.Sum(i => i.Quantity * i.UnitPrice),
            CreatedAt = DateTime.UtcNow
        };

        await _messagePublisher.PublishOrderCreatedAsync(orderEvent, cancellationToken);

        _logger.LogInformation("Order {OrderId} created and published to queue", orderEvent.OrderId);

        return Accepted(new { orderId = orderEvent.OrderId, message = "Order received and is being processed" });
    }

    [HttpGet("{id}")]
    public IActionResult GetOrder(Guid id)
    {
        return Ok(new { orderId = id, status = "Processing" });
    }
}
