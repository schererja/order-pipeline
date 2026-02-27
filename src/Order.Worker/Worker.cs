using System.Text;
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
/// - Implements retry logic via BasicNack (requeues failed messages)
/// - Runs as a BackgroundService (lifecycle managed by .NET host)
/// </remarks>
public class OrderWorker : BackgroundService
{
    private readonly ILogger<OrderWorker> _logger;
    private readonly IConfiguration _configuration;

    // RabbitMQ connection and channel
    // IConnection: TCP connection to RabbitMQ broker
    // IModel: Channel for publishing/consuming (thread-safe, one per thread)
    private IConnection? _connection;
    private IModel? _channel;

    // Queue name - must match what the producer (API) uses
    private const string QueueName = "order-created-queue";

    /// <summary>
    /// Constructor receives dependencies via DI.
    /// ILogger: For logging order processing status
    /// IConfiguration: For reading RabbitMQ connection settings from appsettings.json or environment
    /// </summary>
    public OrderWorker(ILogger<OrderWorker> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    /// <summary>
    /// Main execution method called when the worker service starts.
    /// This runs once at startup and keeps the worker alive until shutdown.
    /// </summary>
    /// <param name="stoppingToken">Cancellation token triggered when service stops</param>
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // =================================================================
        // STEP 1: Read RabbitMQ configuration
        // =================================================================
        // Configuration can come from appsettings.json or environment variables
        // Docker Compose sets these via environment variables (e.g., RabbitMQ__HostName)
        var hostName = _configuration.GetValue<string>("RabbitMQ:HostName") ?? "localhost";
        var userName = _configuration.GetValue<string>("RabbitMQ:UserName") ?? "guest";
        var password = _configuration.GetValue<string>("RabbitMQ:Password") ?? "guest";

        // =================================================================
        // STEP 2: Create RabbitMQ connection
        // =================================================================
        // ConnectionFactory: Factory for creating connections to RabbitMQ
        // This establishes a TCP connection to the RabbitMQ broker
        var factory = new ConnectionFactory
        {
            HostName = hostName,
            UserName = userName,
            Password = password
        };

        // Create connection and channel
        // Connection: Physical TCP connection to RabbitMQ
        // Channel: Logical connection for publishing/consuming (AMQP channel)
        _connection = factory.CreateConnection();
        _channel = _connection.CreateModel();

        // =================================================================
        // STEP 3: Declare the queue
        // =================================================================
        // QueueDeclare: Creates or connects to an existing queue
        // Parameters:
        //   - queue: "order-created-queue" (matches API's queue name) - This is the queue we consume from on the RabbitMQ broker
        //   - durable: true (queue survives RabbitMQ restart - messages stored on disk)
        //   - exclusive: false (queue can be used by multiple connections)
        //   - autoDelete: false (queue not deleted when last consumer disconnects)
        //
        // Note: This is idempotent - calling multiple times is safe if queue exists
        _channel.QueueDeclare(QueueName, durable: true, exclusive: false, autoDelete: false);

        // =================================================================
        // STEP 4: Set up message consumer
        // =================================================================
        // EventingBasicConsumer: Event-driven consumer that raises Received event
        // When a message arrives, the Received event is fired and we process it
        var consumer = new EventingBasicConsumer(_channel);

        // =================================================================
        // STEP 5: Handle incoming messages
        // =================================================================
        // This event handler runs whenever a message is delivered from the queue
        consumer.Received += async (model, ea) =>
        {
            // ea.Body: Raw message bytes (byte array)
            // ea.DeliveryTag: Unique identifier for this delivery (used for ack/nack)

            // Deserialize message from JSON bytes to our OrderCreatedEvent
            var body = ea.Body.ToArray();
            var message = Encoding.UTF8.GetString(body);

            try
            {
                // =================================================================
                // STEP 5a: Deserialize the message
                // =================================================================
                // JSON string -> OrderCreatedEvent object
                var orderEvent = JsonSerializer.Deserialize<OrderCreatedEvent>(message);

                // =================================================================
                // STEP 5b: Process the order
                // =================================================================
                if (orderEvent != null)
                {
                    await ProcessOrderAsync(orderEvent);
                }

                // =================================================================
                // STEP 5c: Acknowledge successful processing
                // =================================================================
                // BasicAck: Tell RabbitMQ "I successfully processed this message"
                // Parameters:
                //   - deliveryTag: The message identifier (ea.DeliveryTag)
                //   - multiple: false (only ack this specific message)
                //
                // IMPORTANT: This removes the message from the queue
                // If we don't ack, message stays in queue until consumer disconnects
                _channel.BasicAck(ea.DeliveryTag, false);
                _logger.LogInformation("Order {OrderId} processed successfully", orderEvent?.OrderId);
            }
            catch (Exception ex)
            {
                // =================================================================
                // STEP 5d: Handle processing failures
                // =================================================================
                // Log the error for debugging
                _logger.LogError(ex, "Error processing order: {Message}", message);

                // BasicNack: Tell RabbitMQ "I failed to process this message"
                // Parameters:
                //   - deliveryTag: The message identifier
                //   - multiple: false (only nack this specific message)
                //   - requeue: true (put message back in queue for retry)
                //
                // NOTE: This creates a retry loop!
                // In production, you'd implement:
                // - Max retry count (dead-letter after N attempts)
                // - Exponential backoff (wait longer between retries)
                // - Dead-letter queue (move to separate queue after max retries)
                _channel.BasicNack(ea.DeliveryTag, false, true);
            }
        };

        // =================================================================
        // STEP 6: Start consuming
        // =================================================================
        // BasicConsume: Begin receiving messages from the queue
        // Parameters:
        //   - queue: "order-created-queue"
        //   - autoAck: false (we'll manually acknowledge after processing)
        //   - consumer: Our event-based consumer
        //
        // autoAck: false is CRITICAL for reliability!
        // If true, message is auto-acknowledged on delivery (before processing)
        // If false, we must explicitly call BasicAck or BasicNack
        _channel.BasicConsume(queue: QueueName, autoAck: false, consumer: consumer);

        _logger.LogInformation("Order Worker started, listening for messages on {QueueName}", QueueName);

        // Return Task.CompletedTask because this method runs until cancellation
        // The actual "work" happens via the Received event callback, not here
        return Task.CompletedTask;
    }

    /// <summary>
    /// Processes an order event.
    /// This is where you'd implement actual business logic: inventory, payment, notification, etc.
    /// </summary>
    /// <param name="orderEvent">The order to process</param>
    /// <returns>Task representing the async processing</returns>
    internal Task ProcessOrderAsync(OrderCreatedEvent orderEvent)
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

        // =================================================================
        // TODO: Add actual business logic here
        // =================================================================
        // Examples of what you might do:
        // - Validate inventory availability
        // - Process payment
        // - Update database
        // - Send confirmation email
        // - Trigger notification system

        // Simulating processing time (1 second)
        // In production, replace with actual business logic
        return Task.Delay(1000);
    }

    /// <summary>
    /// Cleanup when worker service stops.
    /// Important: Always close RabbitMQ connections properly!
    /// </summary>
    public override void Dispose()
    {
        // Dispose channel (closes AMQP channel)
        _channel?.Dispose();

        // Dispose connection (closes TCP connection)
        _connection?.Dispose();

        // Call base dispose for proper cleanup
        base.Dispose();
    }
}
