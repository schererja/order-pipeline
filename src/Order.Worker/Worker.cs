using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Order.Contracts.Events;

// Allow test project to access internal members
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Order.Worker.Tests")]

namespace Order.Worker;

/// <summary>
/// Background worker service that consumes order messages from RabbitMQ and processes them asynchronously.
/// This worker implements the consumer side of our event-driven architecture.
/// </summary>
/// <remarks>
/// Key concepts:
/// - Subscribes to a durable queue (messages persist if worker is down)
/// - Uses manual acknowledgment (must confirm processing before message is removed)
/// - Implements retry logic via BasicNackAsync (requeues failed messages)
/// - Runs as a BackgroundService (lifecycle managed by .NET host)
/// </remarks>
public class OrderWorker : BackgroundService
{
    private readonly ILogger<OrderWorker> _logger;
    private readonly IConfiguration _configuration;


    public OrderWorker(ILogger<OrderWorker> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        const string queue = "order-created-queue";
        var factory = new ConnectionFactory
        {
            HostName = _configuration["RabbitMQ:HostName"] ?? "localhost",
            UserName = _configuration["RabbitMQ:UserName"] ?? "guest",
            Password = _configuration["RabbitMQ:Password"] ?? "guest"
        };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(queue, true, false, false, cancellationToken: stoppingToken);
        await channel.BasicQosAsync(0, 1, false, stoppingToken);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) =>
            HandleDeliveryAsync(channel, delivery.DeliveryTag, delivery.Body, stoppingToken);
        var tag = await channel.BasicConsumeAsync(queue, false, consumer, stoppingToken);
        _logger.LogInformation("Listening on {Queue}", queue);
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        finally
        {
            if (channel.IsOpen) await channel.BasicCancelAsync(tag);
        }
    }

    internal async Task HandleDeliveryAsync(IChannel channel, ulong tag, ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        try
        {
            var order = JsonSerializer.Deserialize<OrderCreatedEvent>(body.Span)
                ?? throw new JsonException("Expected an order");
            await ProcessOrderAsync(order, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Requeueing delivery {Tag}", tag);
            await channel.BasicNackAsync(tag, false, true);
            return;
        }

        await channel.BasicAckAsync(tag, false);
    }

    internal Task ProcessOrderAsync(OrderCreatedEvent orderEvent, CancellationToken cancellationToken = default)
    {
        // Log order details
        _logger.LogInformation(
            "Processing order {OrderId} for customer {CustomerName}. Total amount: {TotalAmount:C}",
            orderEvent.OrderId,
            orderEvent.CustomerName,
            orderEvent.TotalAmount);

        // Log each item in the order
        foreach (var item in orderEvent.Items)
        {
            _logger.LogInformation(
                "Processing item: {ProductName} x {Quantity}",
                item.ProductName,
                item.Quantity);
        }

        // Simulate processing time.
        return Task.Delay(1000, cancellationToken);
    }
}
