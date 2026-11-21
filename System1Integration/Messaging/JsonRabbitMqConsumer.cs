
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;
using System1Integration.Dto;

namespace System1Integration.Messaging;

public class JsonRabbitMqConsumer : BackgroundService
{
    private readonly RabbitMqConnection _connection;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IntegrationConfirmationPublisher _confirmationPublisher;

    public JsonRabbitMqConsumer(
        RabbitMqConnection connection,
        IServiceScopeFactory scopeFactory,
        IntegrationConfirmationPublisher confirmationPublisher)
    {
        _connection = connection;
        _scopeFactory = scopeFactory;
        _confirmationPublisher = confirmationPublisher;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var connection = await _connection.GetConnectionAsync();

        await using var channel =
            await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: "system1-json-queue",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var jsonMessage = Encoding.UTF8.GetString(
                eventArgs.Body.ToArray());

            string messageId = "";
            string messageType = "";

            try
            {
                Console.WriteLine("Received JSON message:");
                Console.WriteLine(jsonMessage);

                // 1. Extract MessageId and MessageType.
                using var jsonDocument =
                    JsonDocument.Parse(jsonMessage);

                var root = jsonDocument.RootElement;

                messageId = root.TryGetProperty(
                    "messageId", out var id)
                        ? id.GetString() ?? ""
                        : "";

                messageType = root.TryGetProperty(
                    "messageType", out var type)
                        ? type.GetString() ?? ""
                        : "";

                // 2. Validate the message.
                if (string.IsNullOrWhiteSpace(messageId))
                    throw new InvalidOperationException(
                        "MessageId is missing from the JSON message.");

                if (string.IsNullOrWhiteSpace(messageType))
                    throw new InvalidOperationException(
                        "MessageType is missing from the JSON message.");

                // 3. Process the JSON message.
                using var scope = _scopeFactory.CreateScope();

                var dispatcher = scope.ServiceProvider
                    .GetRequiredService<JsonMessageDispatcher>();

                var result = await dispatcher.DispatchAsync(
                    jsonMessage,
                    stoppingToken);

                Console.WriteLine(
                    $"Processing result: {result.Message}");

                Console.WriteLine(
                    $"Success: {result.Success}");

                // 4. Create confirmation.
                var confirmation = new IntegrationConfirmationDto
                {
                    MessageId = messageId,
                    MessageType = messageType,
                    AckCode = result.Success ? "AA" : "AE",
                    ErrorMessage = result.Success
                        ? null
                        : result.Message,
                    ProcessedAt = DateTime.UtcNow
                };

                // 5. Publish confirmation to Middleware.
                await _confirmationPublisher.PublishAsync(
                    confirmation,
                    stoppingToken);

                Console.WriteLine(
                    $"Confirmation published: {messageId} - {confirmation.AckCode}");

                // 6. Acknowledge original message.
                await channel.BasicAckAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"Error processing JSON message: {ex.Message}");

                if (string.IsNullOrWhiteSpace(messageId))
                {
                    // Invalid message: cannot send a confirmation
                    // because there is no MessageId.
                    // Do not requeue it endlessly.
                    await channel.BasicNackAsync(
                        deliveryTag: eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: false,
                        cancellationToken: stoppingToken);

                    return;
                }

                try
                {
                    // 7. Processing failed after MessageId was extracted.
                    // Send a Failed confirmation to Middleware.
                    var confirmation = new IntegrationConfirmationDto
                    {
                        MessageId = messageId,
                        MessageType = messageType,
                        AckCode = "AE",
                        ErrorMessage = ex.Message,
                        ProcessedAt = DateTime.UtcNow
                    };

                    await _confirmationPublisher.PublishAsync(
                        confirmation,
                        stoppingToken);

                    // Confirmation was published successfully.
                    await channel.BasicAckAsync(
                        deliveryTag: eventArgs.DeliveryTag,
                        multiple: false,
                        cancellationToken: stoppingToken);

                    Console.WriteLine(
                        $"Failed confirmation published: {messageId}");
                }
                catch (Exception confirmationException)
                {
                    Console.WriteLine(
                        "Failed to publish confirmation: " +
                        confirmationException.Message);

                    // Requeue because Middleware has not received
                    // the confirmation.
                    await channel.BasicNackAsync(
                        deliveryTag: eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: true,
                        cancellationToken: stoppingToken);
                }
            }
        };

        await channel.BasicConsumeAsync(
            queue: "system1-json-queue",
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine(
            "System1 is listening to system1-json-queue.");

        await Task.Delay(
            Timeout.Infinite,
            stoppingToken);
    }
}
