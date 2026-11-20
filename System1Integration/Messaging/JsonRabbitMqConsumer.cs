
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System1Integration.Messaging;

namespace System1Integration.Messaging;

public class JsonRabbitMqConsumer : BackgroundService
{
    private readonly RabbitMqConnection _connection;
    private readonly IServiceScopeFactory _scopeFactory;

    public JsonRabbitMqConsumer(
        RabbitMqConnection connection,
        IServiceScopeFactory scopeFactory)
    {
        _connection = connection;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var connection = await _connection.GetConnectionAsync();
        var channel = await connection.CreateChannelAsync();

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

        consumer.ReceivedAsync += async (sender, eventArgs) =>
        {
            try
            {
                var jsonMessage = Encoding.UTF8.GetString(
                    eventArgs.Body.ToArray());

                Console.WriteLine("Received JSON message:");
                Console.WriteLine(jsonMessage);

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

                // Acknowledge the message after processing.
                await channel.BasicAckAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false);
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"Error processing JSON message: {ex.Message}");

                await channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: true);
            }
        };

        await channel.BasicConsumeAsync(
            queue: "system1-json-queue",
            autoAck: false,
            consumer: consumer);

        Console.WriteLine("System1 is listening to system1-json-queue.");

        await Task.Delay(
            Timeout.Infinite,
            stoppingToken);
    }
}
