using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Notification.Service.Hubs;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Contracts.Messages;

namespace Notification.Service.Messaging;

public sealed class RabbitMqNotificationConsumer(
    IConnectionFactory connectionFactory,
    IHubContext<NotificationHub> hubContext,
    ILogger<RabbitMqNotificationConsumer> logger) : BackgroundService
{
    public const string QueueName = "notification.queue";

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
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

                var message =
                    JsonSerializer.Deserialize<QueueAssignedMessage>(body);

                if (message is null)
                {
                    throw new JsonException(
                        "Notification message is empty.");
                }

                var groupName =
                    NotificationHub.GetDoctorGroupName(message.DoctorId);

                await hubContext.Clients
                    .Group(groupName)
                    .SendAsync(
                        "QueueNumberAssigned",
                        message,
                        stoppingToken);

                await channel.BasicAckAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);

                logger.LogInformation(
                    "Sent queue number {QueueNumber} notification for appointment {AppointmentId}",
                    message.QueueNumber,
                    message.AppointmentId);
            }
            catch (JsonException ex)
            {
                logger.LogError(
                    ex,
                    "Invalid notification message. Message will be rejected.");

                await channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                // The message will be requeued when the channel closes.
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Failed to send notification. Message will be requeued.");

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
            "Notification Service is listening to RabbitMQ queue {QueueName}",
            QueueName);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
