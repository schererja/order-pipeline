using Moq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Order.Api.Controllers;
using Order.Api.Messaging;
using Order.Contracts.Models;

namespace Order.Api.Tests;

/// <summary>
/// Unit tests for the OrdersController.
/// </summary>
public class OrdersControllerTests
{
    private readonly Mock<IMessagePublisher> _publisherMock;
    private readonly Mock<ILogger<OrdersController>> _loggerMock;
    private readonly OrdersController _controller;

    public OrdersControllerTests()
    {
        _publisherMock = new Mock<IMessagePublisher>();
        _loggerMock = new Mock<ILogger<OrdersController>>();
        _controller = new OrdersController(_publisherMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task CreateOrder_WhenPublishingFails_ShouldPropagateFailure()
    {
        var token = TestContext.Current.CancellationToken;
        _publisherMock.Setup(p => p.PublishOrderCreatedAsync(
            It.IsAny<Order.Contracts.Events.OrderCreatedEvent>(), token))
            .ThrowsAsync(new IOException());
        var request = new CreateOrderRequest { Items = [new CreateOrderItemRequest()] };

        await Assert.ThrowsAsync<IOException>(() => _controller.CreateOrder(request, token));
    }

    [Fact]
    public async Task CreateOrder_WithValidRequest_ShouldReturnAccepted()
    {
        // Arrange
        var request = new CreateOrderRequest
        {
            CustomerId = Guid.NewGuid(),
            CustomerName = "John Doe",
            Items = new List<CreateOrderItemRequest>
            {
                new CreateOrderItemRequest
                {
                    ProductId = Guid.NewGuid(),
                    ProductName = "Widget A",
                    Quantity = 2,
                    UnitPrice = 9.99m
                }
            }
        };

        // Act
        var result = await _controller.CreateOrder(request, TestContext.Current.CancellationToken);

        // Assert
        var acceptedResult = Assert.IsType<AcceptedResult>(result);
        Assert.NotNull(acceptedResult.Value);
    }

    [Fact]
    public async Task CreateOrder_WithValidRequest_ShouldPublishMessage()
    {
        // Arrange
        var request = new CreateOrderRequest
        {
            CustomerId = Guid.NewGuid(),
            CustomerName = "Jane Smith",
            Items = new List<CreateOrderItemRequest>
            {
                new CreateOrderItemRequest
                {
                    ProductId = Guid.NewGuid(),
                    ProductName = "Gadget",
                    Quantity = 1,
                    UnitPrice = 29.99m
                }
            }
        };

        // Act
        await _controller.CreateOrder(request, TestContext.Current.CancellationToken);

        // Assert - Verify publisher was called once
        _publisherMock.Verify(
            x => x.PublishOrderCreatedAsync(It.IsAny<Order.Contracts.Events.OrderCreatedEvent>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateOrder_WithEmptyItems_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new CreateOrderRequest
        {
            CustomerId = Guid.NewGuid(),
            CustomerName = "Test Customer",
            Items = new List<CreateOrderItemRequest>()
        };

        // Act
        var result = await _controller.CreateOrder(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
        _publisherMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CreateOrder_WithNullItems_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new CreateOrderRequest
        {
            CustomerId = Guid.NewGuid(),
            CustomerName = "Test Customer",
            Items = null!
        };

        // Act
        var result = await _controller.CreateOrder(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
        _publisherMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CreateOrder_WithMultipleItems_ShouldCalculateTotalCorrectly()
    {
        // Arrange
        var request = new CreateOrderRequest
        {
            CustomerId = Guid.NewGuid(),
            CustomerName = "Multi Item Customer",
            Items = new List<CreateOrderItemRequest>
            {
                new CreateOrderItemRequest { ProductId = Guid.NewGuid(), ProductName = "Item 1", Quantity = 2, UnitPrice = 10.00m },
                new CreateOrderItemRequest { ProductId = Guid.NewGuid(), ProductName = "Item 2", Quantity = 3, UnitPrice = 5.00m }
            }
        };

        // Act
        var result = await _controller.CreateOrder(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<AcceptedResult>(result);
        
        // Verify the total was calculated correctly (2 * 10) + (3 * 5) = 35
        _publisherMock.Verify(
            x => x.PublishOrderCreatedAsync(It.Is<Order.Contracts.Events.OrderCreatedEvent>(
                e => e.TotalAmount == 35.00m), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void GetOrder_ShouldReturnOk_WithProcessingStatus()
    {
        // Arrange
        var orderId = Guid.NewGuid();

        // Act
        var result = _controller.GetOrder(orderId);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }
}

/// <summary>
/// Tests for CreateOrderRequest model.
/// </summary>
public class CreateOrderRequestTests
{
    [Fact]
    public void CreateOrderRequest_ShouldCreate_WithAllProperties()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var items = new List<CreateOrderItemRequest>
        {
            new CreateOrderItemRequest
            {
                ProductId = Guid.NewGuid(),
                ProductName = "Test",
                Quantity = 1,
                UnitPrice = 10.00m
            }
        };

        // Act
        var request = new CreateOrderRequest
        {
            CustomerId = customerId,
            CustomerName = "Test Customer",
            Items = items
        };

        // Assert
        Assert.Equal(customerId, request.CustomerId);
        Assert.Equal("Test Customer", request.CustomerName);
        Assert.Single(request.Items);
    }

    [Fact]
    public void CreateOrderItemRequest_ShouldCreate_WithCorrectProperties()
    {
        // Arrange
        var productId = Guid.NewGuid();

        // Act
        var item = new CreateOrderItemRequest
        {
            ProductId = productId,
            ProductName = "Test Product",
            Quantity = 5,
            UnitPrice = 19.99m
        };

        // Assert
        Assert.Equal(productId, item.ProductId);
        Assert.Equal("Test Product", item.ProductName);
        Assert.Equal(5, item.Quantity);
        Assert.Equal(19.99m, item.UnitPrice);
    }
}
