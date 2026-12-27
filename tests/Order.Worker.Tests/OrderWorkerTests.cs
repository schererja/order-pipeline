using RabbitMQ.Client;
using System.Text.Json;
using Moq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Order.Contracts.Events;
using Order.Worker;

namespace Order.Worker.Tests;

/// <summary>
/// Unit tests for the OrderWorker class.
/// </summary>
public class OrderWorkerTests
{
    private readonly Mock<ILogger<OrderWorker>> _loggerMock;
    private readonly IConfiguration _configuration;

    public OrderWorkerTests()
    {
        _loggerMock = new Mock<ILogger<OrderWorker>>();
        
        // Create a real configuration (not mock) to avoid extension method issues
        var configBuilder = new ConfigurationBuilder();
        configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            { "RabbitMQ:HostName", "localhost" },
            { "RabbitMQ:UserName", "guest" },
            { "RabbitMQ:Password", "guest" }
        });
        _configuration = configBuilder.Build();
    }

    [Fact]
    public void Constructor_ShouldInitialize_WithValidParameters()
    {
        // Act
        var worker = new OrderWorker(_loggerMock.Object, _configuration);

        // Assert
        Assert.NotNull(worker);
    }

    [Fact]
    public async Task ProcessOrderAsync_ShouldLogOrderDetails_WhenProcessingValidOrder()
    {
        // Arrange
        var worker = new OrderWorker(_loggerMock.Object, _configuration);
        var orderEvent = new OrderCreatedEvent
        {
            OrderId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            CustomerName = "John Doe",
            Items = new List<OrderItem>
            {
                new OrderItem
                {
                    ProductId = Guid.NewGuid(),
                    ProductName = "Widget A",
                    Quantity = 2,
                    UnitPrice = 9.99m
                }
            },
            TotalAmount = 19.98m,
            CreatedAt = DateTime.UtcNow
        };

        // Act
        var channel = new Mock<IChannel>();
        await worker.HandleDeliveryAsync(channel.Object, 42, JsonSerializer.SerializeToUtf8Bytes(orderEvent),
            TestContext.Current.CancellationToken);

        _loggerMock.Verify(log => log.Log(LogLevel.Information, It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state!.ToString()!.Contains(orderEvent.OrderId.ToString())),
            null, It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        channel.Verify(c => c.BasicAckAsync(42, false, It.IsAny<CancellationToken>()), Times.Once);
        channel.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleDeliveryAsync_InvalidJson_ShouldRequeueWithoutAcknowledging()
    {
        var worker = new OrderWorker(_loggerMock.Object, _configuration);
        var channel = new Mock<IChannel>();
        await worker.HandleDeliveryAsync(channel.Object, 7, "invalid"u8.ToArray(),
            TestContext.Current.CancellationToken);

        channel.Verify(c => c.BasicNackAsync(7, false, true, It.IsAny<CancellationToken>()), Times.Once);
        channel.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ProcessOrderAsync_ShouldHandleMultipleItems_WithoutThrowing()
    {
        // Arrange
        var worker = new OrderWorker(_loggerMock.Object, _configuration);
        var orderEvent = new OrderCreatedEvent
        {
            OrderId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            CustomerName = "Jane Smith",
            Items = new List<OrderItem>
            {
                new OrderItem { ProductId = Guid.NewGuid(), ProductName = "Item 1", Quantity = 1, UnitPrice = 10.00m },
                new OrderItem { ProductId = Guid.NewGuid(), ProductName = "Item 2", Quantity = 3, UnitPrice = 5.00m },
                new OrderItem { ProductId = Guid.NewGuid(), ProductName = "Item 3", Quantity = 2, UnitPrice = 15.00m }
            },
            TotalAmount = 40.00m,
            CreatedAt = DateTime.UtcNow
        };

        // Act & Assert
        await worker.ProcessOrderAsync(orderEvent, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ProcessOrderAsync_ShouldHandleEmptyItemsList_WithoutThrowing()
    {
        // Arrange
        var worker = new OrderWorker(_loggerMock.Object, _configuration);
        var orderEvent = new OrderCreatedEvent
        {
            OrderId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            CustomerName = "Empty Customer",
            Items = new List<OrderItem>(),
            TotalAmount = 0,
            CreatedAt = DateTime.UtcNow
        };

        // Act & Assert
        await worker.ProcessOrderAsync(orderEvent, TestContext.Current.CancellationToken);
    }
}

/// <summary>
/// Tests for OrderCreatedEvent model in Contracts.
/// </summary>
public class OrderCreatedEventTests
{
    [Fact]
    public void OrderCreatedEvent_ShouldCreate_WithAllProperties()
    {
        // Arrange
        var orderId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var items = new List<OrderItem>
        {
            new OrderItem { ProductId = Guid.NewGuid(), ProductName = "Test", Quantity = 1, UnitPrice = 10.00m }
        };

        // Act
        var orderEvent = new OrderCreatedEvent
        {
            OrderId = orderId,
            CustomerId = customerId,
            CustomerName = "Test Customer",
            Items = items,
            TotalAmount = 10.00m,
            CreatedAt = DateTime.UtcNow
        };

        // Assert
        Assert.Equal(orderId, orderEvent.OrderId);
        Assert.Equal(customerId, orderEvent.CustomerId);
        Assert.Equal("Test Customer", orderEvent.CustomerName);
        Assert.Single(orderEvent.Items);
        Assert.Equal(10.00m, orderEvent.TotalAmount);
    }

    [Fact]
    public void OrderItem_ShouldCreate_WithCorrectProperties()
    {
        // Arrange
        var productId = Guid.NewGuid();

        // Act
        var item = new OrderItem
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

    [Fact]
    public void OrderCreatedEvent_ShouldCalculateTotalAmount_Correctly()
    {
        // Arrange
        var items = new List<OrderItem>
        {
            new OrderItem { ProductId = Guid.NewGuid(), ProductName = "Item 1", Quantity = 2, UnitPrice = 10.00m },
            new OrderItem { ProductId = Guid.NewGuid(), ProductName = "Item 2", Quantity = 3, UnitPrice = 5.00m }
        };

        // Act - calculate total as the API would
        var totalAmount = items.Sum(i => i.Quantity * i.UnitPrice);

        // Assert
        Assert.Equal(35.00m, totalAmount); // (2 * 10) + (3 * 5) = 20 + 15 = 35
    }

    [Fact]
    public void OrderCreatedEvent_ShouldSupportImmutability_ViaRecord()
    {
        // Arrange & Act - Records are immutable by default with init properties
        var orderEvent1 = new OrderCreatedEvent
        {
            OrderId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            CustomerName = "Customer",
            Items = new List<OrderItem>(),
            TotalAmount = 100,
            CreatedAt = DateTime.UtcNow
        };

        var orderEvent2 = orderEvent1 with { OrderId = Guid.NewGuid() };

        // Assert - records support with expressions for creating copies
        Assert.NotEqual(orderEvent1.OrderId, orderEvent2.OrderId);
        Assert.Equal(orderEvent1.CustomerName, orderEvent2.CustomerName);
    }
}
