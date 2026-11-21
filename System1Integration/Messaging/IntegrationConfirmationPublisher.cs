
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using System1Integration.Dto;

namespace System1Integration.Messaging;

public class IntegrationConfirmationPublisher
{
    private readonly RabbitMqConnection _connection;

    public IntegrationConfirmationPublisher(
        RabbitMqConnection connection)
    {
        _connection = connection;
    }

    public async Task PublishAsync(
        IntegrationConfirmationDto confirmation,
        CancellationToken cancellationToken = default)
    {
        var connection = await _connection.GetConnectionAsync();

        await using var channel =
            await connection.CreateChannelAsync();

        const string queueName = "integration-audit-queue";

        await channel.QueueDeclareAsync(
            queue: queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var json = JsonSerializer.Serialize(confirmation);
        var body = Encoding.UTF8.GetBytes(json);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: queueName,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }
}
