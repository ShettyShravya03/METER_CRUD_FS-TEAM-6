using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using MDMS.Application.DTOs;
using MDMS.Application.Options;
using MDMS.Infrastructure.Messaging;
using MDMS.Infrastructure.Services;

namespace MDMS.Worker;

// Consumes meter-command messages. The message only carries the command id;
// PostgreSQL is the source of truth and MeterCommandProcessor owns the state
// transitions. A message is acknowledged only AFTER the result is saved.
public class MeterCommandConsumer(
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqOptions> rabbitOptions,
    IOptions<WorkerOptions> workerOptions,
    ILogger<MeterCommandConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay =
        TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // RabbitMQ may still be starting (Docker): keep trying, never crash.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunConsumerAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "RabbitMQ consumer stopped. Reconnecting in {Seconds}s.",
                    ReconnectDelay.TotalSeconds);
            }

            try { await Task.Delay(ReconnectDelay, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }

        logger.LogInformation("Meter command consumer stopped.");
    }

    private async Task RunConsumerAsync(CancellationToken ct)
    {
        var o = rabbitOptions.Value;

        await using var connection = await RabbitMqTopology
            .CreateFactory(o)
            .CreateConnectionAsync(ct);

        await using var channel = await connection
            .CreateChannelAsync(cancellationToken: ct);

        await RabbitMqTopology.DeclareAsync(channel, o, ct);

        await channel.BasicQosAsync(
            0, (ushort)Math.Clamp(workerOptions.Value.Prefetch, 1, 100),
            false, ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) =>
            HandleAsync(channel, delivery, ct);

        await channel.BasicConsumeAsync(
            queue: o.Queue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: ct);

        logger.LogInformation(
            "Worker consuming queue '{Queue}' on {Host}:{Port}.",
            o.Queue, o.Host, o.Port);

        var closed = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        connection.ConnectionShutdownAsync += (_, _) =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };

        using (ct.Register(() => closed.TrySetResult()))
        {
            await closed.Task;
        }

        ct.ThrowIfCancellationRequested();
        throw new InvalidOperationException("RabbitMQ connection closed.");
    }

    private async Task HandleAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken ct)
    {
        MeterCommandMessage? message;

        try
        {
            message = JsonSerializer.Deserialize<MeterCommandMessage>(
                delivery.Body.Span);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex,
                "Unreadable message dropped (no dead-letter queue in Phase 3).");
            await SafeAsync(() => channel.BasicRejectAsync(
                delivery.DeliveryTag, false, ct));
            return;
        }

        if (message == null || message.CommandId == Guid.Empty)
        {
            await SafeAsync(() => channel.BasicRejectAsync(
                delivery.DeliveryTag, false, ct));
            return;
        }

        var w = workerOptions.Value;
        var maxLoops = Math.Max(1, w.MaxAttempts) + 1;

        try
        {
            // Bounded retry: the processor counts attempts in PostgreSQL and
            // turns the last failed attempt into a Failed result.
            for (var loop = 0; loop < maxLoops; loop++)
            {
                using var scope = scopeFactory.CreateScope();

                var processor = scope.ServiceProvider
                    .GetRequiredService<MeterCommandProcessor>();

                var outcome = await processor.ProcessAsync(
                    message.CommandId, ct);

                if (outcome != ProcessOutcome.RetryScheduled)
                {
                    logger.LogInformation(
                        "Command {CommandId} -> {Outcome}.",
                        message.CommandId, outcome);
                    break;
                }

                await Task.Delay(
                    TimeSpan.FromSeconds(
                        Math.Max(0, w.RetryDelaySeconds) * (loop + 1)),
                    ct);
            }

            // State is saved: now (and only now) acknowledge.
            await SafeAsync(() => channel.BasicAckAsync(
                delivery.DeliveryTag, false, ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutdown: leave unacked so the broker redelivers it.
        }
        catch (Exception ex)
        {
            // e.g. PostgreSQL unreachable. Keep the Worker alive and give
            // the message back to the queue; the database stays the truth.
            logger.LogError(ex,
                "Command {CommandId} could not be processed; requeued.",
                message.CommandId);

            try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
            catch (OperationCanceledException) { return; }

            await SafeAsync(() => channel.BasicNackAsync(
                delivery.DeliveryTag, false, true, ct));
        }
    }

    // Ack/nack can fail if the channel closed meanwhile; the broker will
    // redeliver and the processor's idempotency makes that harmless.
    private async Task SafeAsync(Func<ValueTask> action)
    {
        try { await action(); }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Broker acknowledgement failed.");
        }
    }
}
