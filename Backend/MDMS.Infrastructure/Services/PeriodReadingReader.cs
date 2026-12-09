using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

public record PeriodReadings(
    decimal Opening,
    decimal Closing,
    int ReadingCount);

// Reads persisted MeterReadings for a billing period. Shared by billing and
// alerts so both always see the same consumption for the same period.
public class PeriodReadingReader(MdmsDbContext db)
{
    private static decimal D(double value) =>
        Math.Round((decimal)value, 4);

    // Returns null when the meter has no reading inside [start, end).
    public async Task<PeriodReadings?> GetAsync(
        int meterId,
        DateTime start,
        DateTime end,
        CancellationToken ct = default)
    {
        var inPeriod = db.Readings.AsNoTracking()
            .Where(r => r.MeterId == meterId &&
                        r.Date >= start && r.Date < end);

        var last = await inPeriod
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.Id)
            .FirstOrDefaultAsync(ct);

        if (last == null)
            return null;

        var first = await inPeriod
            .OrderBy(r => r.Date)
            .ThenBy(r => r.Id)
            .FirstAsync(ct);

        var count = await inPeriod.CountAsync(ct);

        // Opening = last reading before the period. For a meter whose very
        // first reading falls inside the period, derive it from that reading.
        var before = await db.Readings.AsNoTracking()
            .Where(r => r.MeterId == meterId && r.Date < start)
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.Id)
            .FirstOrDefaultAsync(ct);

        var opening = before != null
            ? D(before.Value)
            : D(first.Value) - D(first.Units);

        return new PeriodReadings(opening, D(last.Value), count);
    }
}
