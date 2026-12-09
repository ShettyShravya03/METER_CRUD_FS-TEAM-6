using MDMS.Application.Common;
using MDMS.Application.DTOs;
using MDMS.Infrastructure.Services;
using Xunit;

namespace MDMS.Tests;

public class BulkCommandServiceTests
{
    private static BulkCommandService Svc(
        MDMS.Infrastructure.Data.MdmsDbContext db,
        MDMS.Application.Services.CurrentUserService user,
        FakePublisher publisher) =>
        new(db, user, new AuditService(db, user), publisher);

    [Fact]
    public async Task Creates_request_and_one_command_per_meter_and_publishes_each()
    {
        using var db = TestSupport.NewDb();
        var publisher = new FakePublisher();

        var result = await Svc(db, TestSupport.Enterprise(), publisher).CreateAsync(
            new BulkCommandCreateRequest
            {
                CommandType = "PingMeter",
                MeterIds = [1, 2, 3]
            });

        Assert.Equal(ResultStatus.Accepted, result.Status);
        Assert.Equal(3, result.Value!.Queued);
        Assert.Single(db.BulkCommandRequests);
        Assert.Equal(3, db.MeterCommands.Count());
        Assert.All(db.MeterCommands, c => Assert.Equal("Queued", c.Status));
        Assert.Equal(3, publisher.Published.Count);
    }

    [Fact]
    public async Task Duplicate_meter_ids_collapse_to_one_command()
    {
        using var db = TestSupport.NewDb();

        await Svc(db, TestSupport.Enterprise(), new FakePublisher()).CreateAsync(
            new BulkCommandCreateRequest
            {
                CommandType = "PingMeter",
                MeterIds = [1, 1, 1]
            });

        Assert.Single(db.MeterCommands);
    }

    [Fact]
    public async Task Rejects_empty_selection_bad_type_and_unknown_meter()
    {
        using var db = TestSupport.NewDb();
        var svc = Svc(db, TestSupport.Enterprise(), new FakePublisher());

        var empty = await svc.CreateAsync(
            new BulkCommandCreateRequest { CommandType = "PingMeter", MeterIds = [] });
        var badType = await svc.CreateAsync(
            new BulkCommandCreateRequest { CommandType = "Disconnect", MeterIds = [1] });
        var unknown = await svc.CreateAsync(
            new BulkCommandCreateRequest { CommandType = "PingMeter", MeterIds = [1, 999] });

        Assert.Equal(ResultStatus.Invalid, empty.Status);
        Assert.Equal(ResultStatus.Invalid, badType.Status);
        Assert.Equal(ResultStatus.Invalid, unknown.Status);
        Assert.Empty(db.MeterCommands);
    }

    [Fact]
    public async Task Zone_admin_cannot_target_meters_outside_their_zone()
    {
        using var db = TestSupport.NewDb();

        var result = await Svc(db, TestSupport.ZoneAdmin(1), new FakePublisher()).CreateAsync(
            new BulkCommandCreateRequest
            {
                CommandType = "PingMeter",
                MeterIds = [1, 2]    // meter 2 is in zone 2
            });

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        Assert.Empty(db.MeterCommands);
    }

    [Fact]
    public async Task Consumers_cannot_create_commands()
    {
        using var db = TestSupport.NewDb();

        var result = await Svc(db, TestSupport.Consumer(), new FakePublisher()).CreateAsync(
            new BulkCommandCreateRequest { CommandType = "PingMeter", MeterIds = [1] });

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    [Fact]
    public async Task Commands_stay_pending_when_the_broker_is_unavailable()
    {
        using var db = TestSupport.NewDb();

        var result = await Svc(db, TestSupport.Enterprise(), new FakePublisher(succeed: false)).CreateAsync(
            new BulkCommandCreateRequest { CommandType = "PingMeter", MeterIds = [1, 2] });

        Assert.Equal(2, result.Value!.Pending);
        Assert.All(db.MeterCommands, c => Assert.Equal("Pending", c.Status));
    }

    [Fact]
    public async Task Summary_reports_aggregate_status_and_scope()
    {
        using var db = TestSupport.NewDb();
        var created = await Svc(db, TestSupport.ZoneAdmin(1), new FakePublisher()).CreateAsync(
            new BulkCommandCreateRequest { CommandType = "PingMeter", MeterIds = [1, 3] });

        var summary = await Svc(db, TestSupport.ZoneAdmin(1), new FakePublisher())
            .GetSummaryAsync(created.Value!.RequestId);
        var otherZone = await Svc(db, TestSupport.ZoneAdmin(2), new FakePublisher())
            .GetSummaryAsync(created.Value.RequestId);

        Assert.Equal("InProgress", summary.Value!.OverallStatus);
        Assert.Equal(2, summary.Value.Queued);
        Assert.Equal(ResultStatus.NotFound, otherZone.Status);
    }
}
