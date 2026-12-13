using System.Text.Json;
using RabbitMQ.Client;
using Shared.Contracts.Messages;

namespace Queue.Worker.Messaging;

public sealed class RabbitMqNotificationPublisher(
    IConnectionFactory connectionFactory,
    ILogger<RabbitMqNotificationPublisher> logger)
{
    public const string QueueName = "notification.queue";

    public async Task PublishAsync(
        QueueAssignedMessage message,
        CancellationToken cancellationToken)
    {
        await using var connection =
            await connectionFactory.CreateConnectionAsync(cancellationToken);

        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var body = JsonSerializer.SerializeToUtf8Bytes(message);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);

        logger.LogInformation(
            "Published queue notification for appointment {AppointmentId}, queue number {QueueNumber}",
            message.AppointmentId,
            message.QueueNumber);
    }
}
