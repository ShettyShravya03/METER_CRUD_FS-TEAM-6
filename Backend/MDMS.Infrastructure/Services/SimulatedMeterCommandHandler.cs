using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MDMS.Application.Options;
using MDMS.Domain.Constants;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

public record CommandResult(
    bool Success,
    string Message,
    string? PayloadJson = null);

// Thrown for failures worth retrying (a simulated gateway timeout).
public class TransientCommandException(string message)
    : Exception(message);

// No physical meters exist: this simulates the meter gateway using the
// seeded Meters and MeterReadings tables.
public class SimulatedMeterCommandHandler(
    MdmsDbContext db,
    IOptions<WorkerOptions> options)
{
    public async Task<CommandResult> ExecuteAsync(
        MeterCommand command,
        CancellationToken ct = default)
    {
        var o = options.Value;

        if (o.SimulatedTransientFailurePercent > 0 &&
            Random.Shared.Next(100) < o.SimulatedTransientFailurePercent)
            throw new TransientCommandException(
                "Simulated meter gateway timeout.");

        var latency = o.SimulatedLatencyMs > 0
            ? Random.Shared.Next(
                Math.Min(50, o.SimulatedLatencyMs), o.SimulatedLatencyMs + 1)
            : 0;

        if (latency > 0)
            await Task.Delay(latency, ct);

        var meter = await db.Meters.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == command.MeterId, ct);

        if (meter == null)
            return new CommandResult(false, "Meter no longer exists.");

        switch (command.CommandType)
        {
            case CommandTypes.PingMeter:
                if (meter.Status != "Active")
                    return new CommandResult(false,
                        $"Meter {meter.MeterNumber} is {meter.Status} " +
                        "and did not respond to the ping.");

                return new CommandResult(true,
                    $"Meter {meter.MeterNumber} is reachable " +
                    $"({latency} ms).",
                    JsonSerializer.Serialize(new
                    {
                        reachable = true,
                        latencyMs = latency
                    }));

            case CommandTypes.RequestLatestReading:
                var reading = await db.Readings.AsNoTracking()
                    .Where(r => r.MeterId == meter.Id)
                    .OrderByDescending(r => r.Date)
                    .ThenByDescending(r => r.Id)
                    .FirstOrDefaultAsync(ct);

                if (reading == null)
                    return new CommandResult(false,
                        $"Meter {meter.MeterNumber} has no stored readings.");

                return new CommandResult(true,
                    $"Latest reading of meter {meter.MeterNumber}: " +
                    $"{reading.Value.ToString("0.00", CultureInfo.InvariantCulture)} kWh.",
                    JsonSerializer.Serialize(new
                    {
                        value = reading.Value,
                        units = reading.Units,
                        timestamp = reading.Date
                    }));

            default:
                return new CommandResult(false,
                    $"Unsupported command type '{command.CommandType}'.");
        }
    }
}
