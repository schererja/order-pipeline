using System.Text.Json;
using Order.Contracts.Events;
using RabbitMQ.Client;

namespace Order.Api.Messaging;

public interface IMessagePublisher
{
    Task PublishOrderCreatedAsync(OrderCreatedEvent orderEvent, CancellationToken cancellationToken);
}

public sealed class RabbitMqMessagePublisher(IConfiguration configuration) : IMessagePublisher, IAsyncDisposable
{
    private const string ExchangeName = "order-exchange";
    private const string QueueName = "order-created-queue";
    private const string RoutingKey = "order.created";
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishOrderCreatedAsync(OrderCreatedEvent orderEvent, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(orderEvent);
        // A single channel must not publish concurrent frames.
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_channel is not { IsOpen: true })
            {
                await ResetAsync();
                var factory = new ConnectionFactory
                {
                    HostName = configuration["RabbitMQ:HostName"] ?? "localhost",
                    UserName = configuration["RabbitMQ:UserName"] ?? "guest",
                    Password = configuration["RabbitMQ:Password"] ?? "guest"
                };
                _connection = await factory.CreateConnectionAsync(cancellationToken);
                _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
                await _channel.ExchangeDeclareAsync(ExchangeName, ExchangeType.Direct, durable: true,
                    cancellationToken: cancellationToken);
                await _channel.QueueDeclareAsync(QueueName, true, false, false, cancellationToken: cancellationToken);
                await _channel.QueueBindAsync(QueueName, ExchangeName, RoutingKey, cancellationToken: cancellationToken);
            }

            await _channel.BasicPublishAsync(ExchangeName, RoutingKey, false,
                new BasicProperties { Persistent = true }, body, cancellationToken);
        }
        catch
        {
            await ResetAsync();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async ValueTask ResetAsync()
    {
        if (_channel != null) await _channel.DisposeAsync();
        if (_connection != null) await _connection.DisposeAsync();
        _channel = null;
        _connection = null;
    }

    public async ValueTask DisposeAsync()
    {
        await ResetAsync();
        _gate.Dispose();
    }
}
