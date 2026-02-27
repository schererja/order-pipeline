using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using Order.Contracts.Events;

namespace Order.Api.Messaging;

public interface IMessagePublisher : IDisposable
{
    void PublishOrderCreated(OrderCreatedEvent orderEvent);
}

public class RabbitMqMessagePublisher : IMessagePublisher
{
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private const string ExchangeName = "order-exchange";
    private const string QueueName = "order-created-queue";
    private const string RoutingKey = "order.created";

    public RabbitMqMessagePublisher(IConfiguration configuration)
    {
        var hostName = configuration.GetValue<string>("RabbitMQ:HostName") ?? "localhost";
        var userName = configuration.GetValue<string>("RabbitMQ:UserName") ?? "guest";
        var password = configuration.GetValue<string>("RabbitMQ:Password") ?? "guest";

        var factory = new ConnectionFactory
        {
            HostName = hostName,
            UserName = userName,
            Password = password
        };

        _connection = factory.CreateConnection();
        _channel = _connection.CreateModel();

        _channel.ExchangeDeclare(ExchangeName, ExchangeType.Direct, durable: true);
        _channel.QueueDeclare(QueueName, durable: true, exclusive: false, autoDelete: false);
        _channel.QueueBind(QueueName, ExchangeName, RoutingKey);
    }

    public void PublishOrderCreated(OrderCreatedEvent orderEvent)
    {
        var message = JsonSerializer.Serialize(orderEvent);
        var body = Encoding.UTF8.GetBytes(message);

        var properties = _channel.CreateBasicProperties();
        properties.Persistent = true;

        _channel.BasicPublish(ExchangeName, RoutingKey, properties, body);
    }

    public void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
    }
}
