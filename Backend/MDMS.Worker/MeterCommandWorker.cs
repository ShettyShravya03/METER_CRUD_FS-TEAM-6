namespace MDMS.Worker;

// Phase 3 scaffold only. Implement RabbitMQ connection/consumer, bounded retry,
// DB status persistence and ACK-after-save before treating this worker as complete.
public sealed class MeterCommandWorker(
    ILogger<MeterCommandWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("MDMS.Worker started. RabbitMQ consumer is not implemented yet.");
        while (!stoppingToken.IsCancellationRequested)
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
    }
}
