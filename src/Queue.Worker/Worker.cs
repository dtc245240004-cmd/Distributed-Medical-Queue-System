using Queue.Worker.Messaging;

namespace Queue.Worker;

public class Worker(
    RabbitMqConsumer consumer,
    ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        logger.LogInformation("Queue Worker is starting.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await consumer.StartAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Queue Worker encountered an error. Retrying in 5 seconds.");

                await Task.Delay(
                    TimeSpan.FromSeconds(5),
                    stoppingToken);
            }
        }

        logger.LogInformation("Queue Worker is stopping.");
    }
}