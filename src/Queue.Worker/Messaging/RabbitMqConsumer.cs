using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Contracts.Messages;

namespace Queue.Worker.Messaging;

public sealed class RabbitMqConsumer(
    IConnectionFactory connectionFactory,
    QueueMessageProcessor processor,
    ILogger<RabbitMqConsumer> logger)
{
    public const string QueueName = "appointment.queue";

    public async Task StartAsync(CancellationToken stoppingToken)
    {
        await using var connection =
            await connectionFactory.CreateConnectionAsync(stoppingToken);

        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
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
            try
            {
                var body = eventArgs.Body.ToArray();

                var message = JsonSerializer.Deserialize<QueueRequestMessage>(body);

                if (message is null)
                {
                    throw new InvalidOperationException(
                        "RabbitMQ message could not be deserialized.");
                }

                logger.LogInformation(
                    "Received queue request for appointment {AppointmentId}",
                    message.AppointmentId);

                await processor.ProcessAsync(message, stoppingToken);

                await channel.BasicAckAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to process RabbitMQ message.");

                await channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "Queue Worker is listening to RabbitMQ queue {QueueName}",
            QueueName);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
