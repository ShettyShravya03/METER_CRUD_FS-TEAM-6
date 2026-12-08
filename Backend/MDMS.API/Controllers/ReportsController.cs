using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Application.Services;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Reporting;
using MDMS.Infrastructure.Services;

namespace MDMS.API.Controllers;

/// <summary>
/// PDF / CSV reports built from stored readings and audit records.
/// Scope is always derived from the validated token, never from request values.
/// </summary>
[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Enterprise,ZoneAdmin")]
public class ReportsController(
    MdmsDbContext db,
    CurrentUserService current,
    AuditService audit) : ControllerBase
{
    private const int MaxRangeDays = 366;
    private const int MaxMeterRows = 5000;

    // GET /api/reports/consumption?format=pdf|csv&from=&to=&meterId=&zoneId=
    //  - meterId set          -> meter-specific report (readings + consumption)
    //  - Zone Admin           -> own zone consumption report
    //  - Enterprise + zoneId  -> that zone's report
    //  - Enterprise, no zone  -> zone comparison report
    [HttpGet("consumption")]
    public async Task<IActionResult> Consumption(
        string? format,
        DateTime? from,
        DateTime? to,
        int? meterId,
        int? zoneId,
        CancellationToken ct)
    {
        if (!TryParseFormat(format, out var asPdf))
            return Problem400("format must be 'pdf' or 'csv'.");

        var end = DateTime.SpecifyKind(
            (to ?? DateTime.UtcNow).Date,
            DateTimeKind.Utc);

        var start = DateTime.SpecifyKind(
            (from ?? end.AddDays(-29)).Date,
            DateTimeKind.Utc);

        if (start > end)
            return Problem400("'from' must be on or before 'to'.");
        if ((end - start).TotalDays > MaxRangeDays)
            return Problem400($"Date range cannot exceed {MaxRangeDays} days.");

        var endExclusive = end.AddDays(1);

        // ---- Scope (trusted values only) ----
        if (current.IsZoneAdmin)
        {
            if (!current.ZoneId.HasValue) return Forbid();
            zoneId = current.ZoneId;      // client value is ignored
        }

        string? meterNumber = null;
        int? meterZone = null;

        if (meterId.HasValue)
        {
            var meter = await db.Meters.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == meterId.Value, ct);

            if (meter == null) return NotFound();
            if (!current.CanAccessZone(meter.ZoneId)) return Forbid();

            meterNumber = meter.MeterNumber;
            meterZone = meter.ZoneId;
            zoneId = meter.ZoneId;
        }
        else if (zoneId.HasValue && !current.CanAccessZone(zoneId.Value))
        {
            return Forbid();
        }

        string? zoneName = null;
        if (zoneId.HasValue)
        {
            zoneName = await db.Zones.AsNoTracking()
                .Where(z => z.Id == zoneId.Value)
                .Select(z => z.Name)
                .FirstOrDefaultAsync(ct);

            if (zoneName == null) return NotFound();
        }

        // ---- Base query ----
        var readings =
            from r in db.Readings.AsNoTracking()
            join m in db.Meters.AsNoTracking() on r.MeterId equals m.Id
            where r.Date >= start && r.Date < endExclusive
            select new { r.MeterId, m.MeterNumber, m.ZoneId, r.Date, r.Units, r.Value, r.Notes };

        if (meterId.HasValue)
            readings = readings.Where(x => x.MeterId == meterId.Value);
        else if (zoneId.HasValue)
            readings = readings.Where(x => x.ZoneId == zoneId.Value);

        var inv = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("N2", inv);

        ReportDocument report;

        if (meterId.HasValue)
        {
            report = new ReportDocument { Title = "Meter Consumption Report" };
            AddPeriod(report, start, end);
            report.Context.Add(("Meter", meterNumber!));
            report.Context.Add(("Zone", zoneName!));

            var totalUnits = await readings.SumAsync(x => (double?)x.Units, ct) ?? 0;
            var count = await readings.CountAsync(ct);
            var days = (end - start).Days + 1;

            report.Summary.Add(("Total consumption (kWh)", F(totalUnits)));
            report.Summary.Add(("Readings in period", count.ToString(inv)));
            report.Summary.Add(("Average per day (kWh)", F(totalUnits / days)));

            var rows = await readings
                .OrderBy(x => x.Date).ThenBy(x => x.MeterId)
                .Take(MaxMeterRows)
                .ToListAsync(ct);

            var table = new ReportTable
            {
                Heading = "Readings",
                Headers = ["Date / time", "Reading", "Consumption (kWh)", "Notes"],
                Widths = [3, 2, 2, 4],
                RightAligned = [1, 2],
                Note = count > MaxMeterRows
                    ? $"Showing the first {MaxMeterRows} of {count} readings. Narrow the date range for the rest."
                    : null
            };
            foreach (var r in rows)
                table.Rows.Add([
                    r.Date.ToString("yyyy-MM-dd HH:mm", inv),
                    F(r.Value), F(r.Units), r.Notes ?? ""]);
            report.Tables.Add(table);
        }
        else if (zoneId.HasValue)
        {
            report = new ReportDocument { Title = "Zone Consumption Report" };
            AddPeriod(report, start, end);
            report.Context.Add(("Zone", zoneName!));

            // Daily totals for the trend (grouped in the database).
            var daily = await readings
                .GroupBy(x => x.Date.Date)
                .Select(g => new { Day = g.Key, Units = g.Sum(x => x.Units) })
                .OrderBy(x => x.Day)
                .ToListAsync(ct);

            var perMeter = await readings
                .GroupBy(x => new { x.MeterId, x.MeterNumber })
                .Select(g => new
                {
                    g.Key.MeterNumber,
                    Units = g.Sum(x => x.Units),
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Units)
                .ToListAsync(ct);

            var total = daily.Sum(d => d.Units);
            report.Summary.Add(("Total consumption (kWh)", F(total)));
            report.Summary.Add(("Meters with readings", perMeter.Count.ToString(inv)));
            report.Summary.Add(("Average per day (kWh)", F(total / ((end - start).Days + 1))));
            report.Summary.Add(("Trend", TrendText(daily.Select(d => d.Units).ToList())));

            var meterTable = new ReportTable
            {
                Heading = "Consumption by meter",
                Headers = ["Meter", "Readings", "Consumption (kWh)", "Share"],
                Widths = [3, 2, 3, 2],
                RightAligned = [1, 2, 3]
            };
            foreach (var m in perMeter)
                meterTable.Rows.Add([
                    m.MeterNumber, m.Count.ToString(inv), F(m.Units),
                    total > 0 ? (m.Units / total * 100).ToString("N1", inv) + "%" : "0.0%"]);
            report.Tables.Add(meterTable);

            var dayTable = new ReportTable
            {
                Heading = "Daily totals",
                Headers = ["Date", "Consumption (kWh)"],
                Widths = [3, 3],
                RightAligned = [1]
            };
            foreach (var d in daily)
                dayTable.Rows.Add([d.Day.ToString("yyyy-MM-dd", inv), F(d.Units)]);
            report.Tables.Add(dayTable);
        }
        else
        {
            // Enterprise comparison across zones.
            report = new ReportDocument { Title = "Zone Consumption Comparison" };
            AddPeriod(report, start, end);
            report.Context.Add(("Scope", "All zones"));

            var perZone = await readings
                .GroupBy(x => x.ZoneId)
                .Select(g => new
                {
                    ZoneId = g.Key,
                    Units = g.Sum(x => x.Units),
                    Meters = g.Select(x => x.MeterId).Distinct().Count()
                })
                .ToListAsync(ct);

            var names = await db.Zones.AsNoTracking()
                .ToDictionaryAsync(z => z.Id, z => z.Name, ct);

            var total = perZone.Sum(z => z.Units);
            report.Summary.Add(("Total consumption (kWh)", F(total)));
            report.Summary.Add(("Zones with readings", perZone.Count.ToString(inv)));

            var table = new ReportTable
            {
                Heading = "Consumption by zone",
                Headers = ["Zone", "Meters", "Consumption (kWh)", "Avg per meter (kWh)", "Share"],
                Widths = [3, 1.5, 3, 3, 1.5],
                RightAligned = [1, 2, 3, 4]
            };
            foreach (var z in perZone.OrderByDescending(x => x.Units))
                table.Rows.Add([
                    names.GetValueOrDefault(z.ZoneId, $"Zone {z.ZoneId}"),
                    z.Meters.ToString(inv), F(z.Units),
                    z.Meters > 0 ? F(z.Units / z.Meters) : "0.00",
                    total > 0 ? (z.Units / total * 100).ToString("N1", inv) + "%" : "0.0%"]);
            report.Tables.Add(table);
        }

        // Build the file first; only record the export if it succeeded.
        var file = BuildFile(report, asPdf, "mdms-consumption", start, end);

        audit.Add("Export",
            $"{report.Title} {start:yyyy-MM-dd}..{end:yyyy-MM-dd} ({(asPdf ? "PDF" : "CSV")})");
        await db.SaveChangesAsync(ct);

        return file;
    }

    // GET /api/reports/audit-logs?format=pdf|csv&user=&action=&resource=&status=&from=&to=
    // Audit records are organisation-wide, so only Enterprise Admin may export them.
    [HttpGet("audit-logs")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> AuditLogs(
        string? format,
        string? user,
        string? action,
        string? resource,
        string? status,
        DateTime? from,
        DateTime? to,
        CancellationToken ct)
    {
        if (!TryParseFormat(format, out var asPdf))
            return Problem400("format must be 'pdf' or 'csv'.");

        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
            return Problem400("'from' must be on or before 'to'.");

        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(user))
            query = query.Where(x => x.User.Contains(user));
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(x => x.Action == action);
        if (!string.IsNullOrWhiteSpace(resource))
            query = query.Where(x => x.Resource.Contains(resource));
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);
        if (from.HasValue)
            query = query.Where(x => x.Timestamp >= from.Value.Date);
        if (to.HasValue)
            query = query.Where(x => x.Timestamp < to.Value.Date.AddDays(1));

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(x => x.Timestamp).ThenByDescending(x => x.Id)
            .Take(MaxMeterRows)
            .ToListAsync(ct);

        var report = new ReportDocument { Title = "Audit Log Export" };
        report.Context.Add(("Period",
            $"{(from.HasValue ? from.Value.ToString("yyyy-MM-dd") : "start")} to " +
            $"{(to.HasValue ? to.Value.ToString("yyyy-MM-dd") : "now")}"));
        report.Context.Add(("Filters", FilterText(
            ("user", user), ("action", action), ("resource", resource), ("status", status))));
        report.Context.Add(("Exported by", current.Name));
        report.Summary.Add(("Matching records", total.ToString(CultureInfo.InvariantCulture)));

        var table = new ReportTable
        {
            Heading = "Audit records",
            Headers = ["Log ID", "Timestamp (UTC)", "User", "Action", "Resource", "Status"],
            Widths = [1.2, 3, 2.5, 1.8, 5, 1.5],
            Note = total > rows.Count
                ? $"Showing the latest {rows.Count} of {total} matching records. Narrow the filters for the rest."
                : null
        };
        foreach (var r in rows)
            table.Rows.Add([
                $"LOG-{r.Id:D4}",
                r.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                r.User, r.Action, r.Resource, r.Status]);
        report.Tables.Add(table);

        // The export is itself a privileged, auditable action.
        var file = BuildFile(report, asPdf, "mdms-audit-logs", from, to);

        audit.Add("Export", $"Audit logs ({(asPdf ? "PDF" : "CSV")}, {total} records)");
        await db.SaveChangesAsync(ct);

        return file;
    }

    // ---------- helpers ----------

    private static bool TryParseFormat(string? format, out bool asPdf)
    {
        asPdf = false;
        if (string.IsNullOrWhiteSpace(format)) { asPdf = true; return true; }
        if (format.Equals("pdf", StringComparison.OrdinalIgnoreCase)) { asPdf = true; return true; }
        return format.Equals("csv", StringComparison.OrdinalIgnoreCase);
    }

    private IActionResult Problem400(string detail) =>
        Problem(detail: detail, statusCode: StatusCodes.Status400BadRequest, title: "Invalid report request");

    private static void AddPeriod(ReportDocument report, DateTime start, DateTime end) =>
        report.Context.Add(("Period", $"{start:yyyy-MM-dd} to {end:yyyy-MM-dd}"));

    private static string FilterText(params (string Name, string? Value)[] filters)
    {
        var used = filters.Where(f => !string.IsNullOrWhiteSpace(f.Value))
            .Select(f => $"{f.Name}={f.Value}").ToList();
        return used.Count == 0 ? "None" : string.Join(", ", used);
    }

    /// <summary>Compares average daily use in the first and second half of the period.</summary>
    private static string TrendText(IReadOnlyList<double> daily)
    {
        if (daily.Count < 4) return "Not enough data";
        var mid = daily.Count / 2;
        var first = daily.Take(mid).Average();
        var second = daily.Skip(mid).Average();
        if (first <= 0) return "Not enough data";

        var change = (second - first) / first * 100;
        var dir = Math.Abs(change) < 2 ? "Stable" : change > 0 ? "Rising" : "Falling";
        return $"{dir} ({change:+0.0;-0.0;0.0}% vs first half of period)";
    }

    private FileContentResult BuildFile(
        ReportDocument report, bool asPdf, string baseName, DateTime? from, DateTime? to)
    {
        var stamp = $"{from:yyyyMMdd}-{to:yyyyMMdd}".Trim('-');
        var name = string.IsNullOrEmpty(stamp) ? baseName : $"{baseName}-{stamp}";

        return asPdf
            ? File(report.ToPdf(), "application/pdf", name + ".pdf")
            : File(report.ToCsv(), "text/csv; charset=utf-8", name + ".csv");
    }
}
