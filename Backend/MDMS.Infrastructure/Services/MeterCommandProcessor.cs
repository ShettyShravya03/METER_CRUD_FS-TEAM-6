using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MDMS.Application.Options;
using MDMS.Domain.Constants;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

public enum ProcessOutcome
{
    // Result saved (Succeeded or Failed). Safe to acknowledge.
    Completed,

    // Already Succeeded/Failed: a duplicate delivery. Safe to acknowledge.
    AlreadyProcessed,

    // Another consumer is working on it right now. Safe to acknowledge:
    // if that consumer dies, its own unacked message is redelivered.
    InProgressElsewhere,

    // The command row no longer exists. Acknowledge and drop.
    NotFound,

    // A transient failure was recorded; call again after a delay.
    RetryScheduled
}

// All command state transitions live here, away from RabbitMQ, so they can be
// unit-tested without a broker. The Worker acknowledges a message only after
// ProcessAsync has returned (i.e. after PostgreSQL holds the new state).
public class MeterCommandProcessor(
    MdmsDbContext db,
    SimulatedMeterCommandHandler handler,
    IOptions<WorkerOptions> options,
    ILogger<MeterCommandProcessor> logger)
{
    public async Task<ProcessOutcome> ProcessAsync(
        Guid commandId,
        CancellationToken ct = default)
    {
        var o = options.Value;

        var command = await db.MeterCommands
            .FirstOrDefaultAsync(c => c.Id == commandId, ct);

        if (command == null)
        {
            logger.LogWarning(
                "Command {CommandId} not found; message dropped.", commandId);
            return ProcessOutcome.NotFound;
        }

        // Idempotency: a finished command is never executed or rewritten.
        if (CommandStatuses.IsTerminal(command.Status))
        {
            logger.LogInformation(
                "Command {CommandId} already {Status}; duplicate ignored.",
                commandId, command.Status);
            return ProcessOutcome.AlreadyProcessed;
        }

        var now = DateTime.UtcNow;

        if (command.Status == CommandStatuses.Processing &&
            command.StartedAt is { } started &&
            now - started < TimeSpan.FromSeconds(o.StaleProcessingSeconds))
        {
            return ProcessOutcome.InProgressElsewhere;
        }

        // Claim it. The Version concurrency token means that if two consumers
        // race, exactly one UPDATE succeeds and the other gets an exception.
        command.Status = CommandStatuses.Processing;
        command.StartedAt = now;
        command.AttemptCount++;
        command.Version++;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.Entry(command).State = EntityState.Detached;
            return ProcessOutcome.InProgressElsewhere;
        }

        CommandResult? result = null;
        string? error = null;

        try
        {
            result = await handler.ExecuteAsync(command, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutting down mid-command: release it so it can be redelivered.
            command.Status = CommandStatuses.Queued;
            command.Version++;
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            logger.LogWarning(ex,
                "Command {CommandId} attempt {Attempt} failed.",
                commandId, command.AttemptCount);
        }

        if (result != null)
        {
            Finish(command, result.Success, result.Message, result.PayloadJson);
            await db.SaveChangesAsync(CancellationToken.None);
            return ProcessOutcome.Completed;
        }

        if (command.AttemptCount >= Math.Max(1, o.MaxAttempts))
        {
            Finish(command, false,
                $"Failed after {command.AttemptCount} attempt(s): {error}",
                null);
            await db.SaveChangesAsync(CancellationToken.None);
            return ProcessOutcome.Completed;
        }

        command.Status = CommandStatuses.Queued;
        command.ResultMessage =
            $"Attempt {command.AttemptCount} failed ({error}). Retrying.";
        command.Version++;
        await db.SaveChangesAsync(CancellationToken.None);

        return ProcessOutcome.RetryScheduled;
    }

    private static void Finish(
        MeterCommand command,
        bool success,
        string message,
        string? payload)
    {
        command.Status = success
            ? CommandStatuses.Succeeded
            : CommandStatuses.Failed;
        command.ResultMessage = message;
        command.ResultPayload = payload;
        command.CompletedAt = DateTime.UtcNow;
        command.Version++;
    }
}
