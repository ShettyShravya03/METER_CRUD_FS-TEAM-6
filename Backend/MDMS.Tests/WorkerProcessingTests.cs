using MDMS.Application.Options;
using MDMS.Domain.Constants;
using MDMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MDMS.Tests;

// The Worker consumes RabbitMQ messages and calls MeterCommandProcessor.
// These tests cover everything after the message arrives; the broker itself
// is covered by the Docker Compose smoke test (test-phase3.ps1).
public class WorkerProcessingTests
{
    [Fact]
    public async Task Ping_of_an_active_meter_succeeds_and_is_persisted()
    {
        using var db = TestSupport.NewDb();
        var cmd = TestSupport.NewCommand(db, 1, CommandTypes.PingMeter);

        var outcome = await TestSupport.Processor(db).ProcessAsync(cmd.Id);

        Assert.Equal(ProcessOutcome.Completed, outcome);
        var saved = await db.MeterCommands.AsNoTracking().SingleAsync();
        Assert.Equal(CommandStatuses.Succeeded, saved.Status);
        Assert.Contains("reachable", saved.ResultMessage);
        Assert.NotNull(saved.CompletedAt);
        Assert.Equal(1, saved.AttemptCount);
    }

    [Fact]
    public async Task Ping_of_an_inactive_meter_fails_without_retrying()
    {
        using var db = TestSupport.NewDb();
        var cmd = TestSupport.NewCommand(db, 3, CommandTypes.PingMeter);

        var outcome = await TestSupport.Processor(db).ProcessAsync(cmd.Id);

        Assert.Equal(ProcessOutcome.Completed, outcome);
        var saved = await db.MeterCommands.AsNoTracking().SingleAsync();
        Assert.Equal(CommandStatuses.Failed, saved.Status);
        Assert.Equal(1, saved.AttemptCount);
    }

    [Fact]
    public async Task Request_latest_reading_returns_the_newest_stored_reading()
    {
        using var db = TestSupport.NewDb();
        var cmd = TestSupport.NewCommand(db, 1, CommandTypes.RequestLatestReading);

        await TestSupport.Processor(db).ProcessAsync(cmd.Id);

        var saved = await db.MeterCommands.AsNoTracking().SingleAsync();
        Assert.Equal(CommandStatuses.Succeeded, saved.Status);
        Assert.Contains("1510.00", saved.ResultMessage);
        Assert.Contains("1510", saved.ResultPayload);
    }

    [Fact]
    public async Task Duplicate_delivery_does_not_reprocess_or_change_the_result()
    {
        using var db = TestSupport.NewDb();
        var cmd = TestSupport.NewCommand(db, 1, CommandTypes.PingMeter);
        var processor = TestSupport.Processor(db);

        await processor.ProcessAsync(cmd.Id);
        var first = await db.MeterCommands.AsNoTracking().SingleAsync();

        var again = await processor.ProcessAsync(cmd.Id);   // same message, delivered twice
        var second = await db.MeterCommands.AsNoTracking().SingleAsync();

        Assert.Equal(ProcessOutcome.AlreadyProcessed, again);
        Assert.Single(db.MeterCommands);
        Assert.Equal(first.AttemptCount, second.AttemptCount);
        Assert.Equal(first.CompletedAt, second.CompletedAt);
        Assert.Equal(first.ResultMessage, second.ResultMessage);
    }

    [Fact]
    public async Task Transient_failures_retry_then_fail_after_the_attempt_limit()
    {
        using var db = TestSupport.NewDb();
        var cmd = TestSupport.NewCommand(db, 1, CommandTypes.PingMeter);
        var processor = TestSupport.Processor(db, new WorkerOptions
        {
            SimulatedLatencyMs = 0,
            MaxAttempts = 3,
            SimulatedTransientFailurePercent = 100   // always throws
        });

        Assert.Equal(ProcessOutcome.RetryScheduled, await processor.ProcessAsync(cmd.Id));
        Assert.Equal(ProcessOutcome.RetryScheduled, await processor.ProcessAsync(cmd.Id));
        Assert.Equal(ProcessOutcome.Completed, await processor.ProcessAsync(cmd.Id));

        var saved = await db.MeterCommands.AsNoTracking().SingleAsync();
        Assert.Equal(CommandStatuses.Failed, saved.Status);
        Assert.Equal(3, saved.AttemptCount);
        Assert.Contains("3 attempt", saved.ResultMessage);
    }

    [Fact]
    public async Task A_command_being_processed_elsewhere_is_left_alone()
    {
        using var db = TestSupport.NewDb();
        var cmd = TestSupport.NewCommand(db, 1, CommandTypes.PingMeter,
            CommandStatuses.Processing);
        cmd.StartedAt = DateTime.UtcNow;
        db.SaveChanges();

        var outcome = await TestSupport.Processor(db).ProcessAsync(cmd.Id);

        Assert.Equal(ProcessOutcome.InProgressElsewhere, outcome);
        Assert.Equal(CommandStatuses.Processing,
            (await db.MeterCommands.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task An_abandoned_processing_command_is_reclaimed()
    {
        using var db = TestSupport.NewDb();
        var cmd = TestSupport.NewCommand(db, 1, CommandTypes.PingMeter,
            CommandStatuses.Processing);
        cmd.StartedAt = DateTime.UtcNow.AddMinutes(-10);   // worker died
        db.SaveChanges();

        var outcome = await TestSupport.Processor(db).ProcessAsync(cmd.Id);

        Assert.Equal(ProcessOutcome.Completed, outcome);
    }

    [Fact]
    public async Task Missing_command_is_reported_not_thrown()
    {
        using var db = TestSupport.NewDb();

        var outcome = await TestSupport.Processor(db).ProcessAsync(Guid.NewGuid());

        Assert.Equal(ProcessOutcome.NotFound, outcome);
    }
}
