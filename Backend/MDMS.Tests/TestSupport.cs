using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;
using MDMS.Application.Options;
using MDMS.Application.Services;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Services;

namespace MDMS.Tests;

// Fixed data used by every test:
//   Zone 1: zone admin (id 2), consumer A (id 3) with meter 1 (MTR-1001)
//           and inactive-status meter 3 (MTR-1003)
//   Zone 2: consumer B (id 4) with meter 2 (MTR-1002)
//   Enterprise admin id 1.
// Readings for November 2026:
//   MTR-1001  opening 1250 (31 Oct) -> closing 1510 (30 Nov) = 260 kWh
//   MTR-1002  opening 1000 (31 Oct) -> closing 1145 (30 Nov) = 145 kWh
public static class TestSupport
{
    public static readonly DateTime Nov =
        new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);

    public static MdmsDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<MdmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var db = new MdmsDbContext(options);

        db.Zones.AddRange(
            new Zone { Id = 1, Name = "Zone 1" },
            new Zone { Id = 2, Name = "Zone 2" });

        db.Users.AddRange(
            new User { Id = 1, Name = "Enterprise", Email = "e@x", Role = "Enterprise" },
            new User { Id = 2, Name = "Zone Admin 1", Email = "z1@x", Role = "ZoneAdmin", ZoneId = 1 },
            new User { Id = 3, Name = "Consumer A", Email = "a@x", Role = "Consumer", ZoneId = 1 },
            new User { Id = 4, Name = "Consumer B", Email = "b@x", Role = "Consumer", ZoneId = 2 });

        db.Meters.AddRange(
            new Meter { Id = 1, MeterNumber = "MTR-1001", UserId = 3, ZoneId = 1, Status = "Active" },
            new Meter { Id = 2, MeterNumber = "MTR-1002", UserId = 4, ZoneId = 2, Status = "Active" },
            new Meter { Id = 3, MeterNumber = "MTR-1003", UserId = 3, ZoneId = 1, Status = "Inactive" });

        // MTR-1001: 260 kWh in November.
        AddReading(db, 1, new DateTime(2026, 10, 31, 0, 0, 0, DateTimeKind.Utc), 1250, 5);
        AddReading(db, 1, new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc), 1400, 150);
        AddReading(db, 1, new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc), 1510, 110);

        // MTR-1002: 145 kWh in November.
        AddReading(db, 2, new DateTime(2026, 10, 31, 0, 0, 0, DateTimeKind.Utc), 1000, 5);
        AddReading(db, 2, new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc), 1145, 145);

        // MTR-1003 has no readings.
        db.SaveChanges();
        return db;
    }

    private static void AddReading(
        MdmsDbContext db, int meterId, DateTime date, double value, double units) =>
        db.Readings.Add(new Reading
        {
            MeterId = meterId, Date = date, Value = value, Units = units
        });

    public static CurrentUserService Consumer(int id = 3) =>
        new() { IsAuthenticated = true, UserId = id, Role = "Consumer", ZoneId = id == 3 ? 1 : 2, Name = "Consumer" };

    public static CurrentUserService ZoneAdmin(int zoneId = 1) =>
        new() { IsAuthenticated = true, UserId = zoneId == 1 ? 2 : 5, Role = "ZoneAdmin", ZoneId = zoneId, Name = "Zone Admin" };

    public static CurrentUserService Enterprise() =>
        new() { IsAuthenticated = true, UserId = 1, Role = "Enterprise", Name = "Enterprise" };

    public static BillingOptions Billing(decimal threshold = 200m) =>
        new() { TariffPerUnit = 5m, HighConsumptionThresholdKwh = threshold };

    public static AlertService Alerts(
        MdmsDbContext db, CurrentUserService user, decimal threshold = 200m) =>
        new(db, user, new AuditService(db, user),
            new PeriodReadingReader(db), Options.Create(Billing(threshold)));

    public static BillingService BillingSvc(
        MdmsDbContext db, CurrentUserService user, decimal threshold = 200m) =>
        new(db, user, new AuditService(db, user),
            Alerts(db, user, threshold), new PeriodReadingReader(db),
            Options.Create(Billing(threshold)));

    public static MeterCommandProcessor Processor(
        MdmsDbContext db, WorkerOptions? worker = null)
    {
        var o = Options.Create(worker ?? new WorkerOptions
        {
            SimulatedLatencyMs = 0,
            MaxAttempts = 3
        });

        return new MeterCommandProcessor(
            db, new SimulatedMeterCommandHandler(db, o), o,
            NullLogger<MeterCommandProcessor>.Instance);
    }

    public static MeterCommand NewCommand(
        MdmsDbContext db, int meterId, string type, string status = "Queued")
    {
        var request = new BulkCommandRequest
        {
            Id = Guid.NewGuid(), CommandType = type, RequestedByUserId = 1, TotalCount = 1
        };
        var command = new MeterCommand
        {
            Id = Guid.NewGuid(), RequestId = request.Id,
            MeterId = meterId, CommandType = type, Status = status
        };
        db.BulkCommandRequests.Add(request);
        db.MeterCommands.Add(command);
        db.SaveChanges();
        return command;
    }
}

// Test double: records messages and "publishes" all or none of them.
public class FakePublisher(bool succeed = true) : IMeterCommandPublisher
{
    public List<MeterCommandMessage> Published { get; } = new();

    public Task<IReadOnlyCollection<Guid>> PublishAsync(
        IReadOnlyCollection<MeterCommandMessage> messages,
        CancellationToken ct = default)
    {
        if (!succeed)
            return Task.FromResult<IReadOnlyCollection<Guid>>(new List<Guid>());

        Published.AddRange(messages);
        return Task.FromResult<IReadOnlyCollection<Guid>>(
            messages.Select(m => m.CommandId).ToList());
    }
}
