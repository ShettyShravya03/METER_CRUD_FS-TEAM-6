using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using MDMS.Application.Services;

namespace MDMS.API.Controllers;


[ApiController]
[Route("api/analytics")]
public class AnalyticsController(
    MdmsDbContext db,
    CurrentUserService currentUser)
    : ControllerBase
{
    private static readonly DateTime DemoDate =
        new(2026, 11, 24);

    // ==========================================
    // CONSUMPTION - ALL AUTHENTICATED ROLES
    // ==========================================

    // Group meter consumption into intervals for the requested period.
    [HttpGet("consumption")]
    public async Task<IActionResult> GetConsumption(
        string range = "Week",
        int? userId = null,
        int? zoneId = null,
        int? meterId = null,
        DateTime? endDate = null)
    {
        // Role-based ownership restrictions

        if (currentUser.IsZoneAdmin)
        {
            zoneId = currentUser.ZoneId;

            if (zoneId == null)
                return Forbid();
        }
        else if (currentUser.IsConsumer)
        {
            userId = currentUser.UserId;
        }
        else if (!currentUser.IsEnterprise)
        {
            return Forbid();
        }

        var end = (endDate ?? DemoDate.AddDays(-1)).Date
            .AddDays(1);

        var query =
            from reading in db.Readings
            join meter in db.Meters
                on reading.MeterId equals meter.Id
            select new
            {
                reading.Date,
                reading.Units,
                meter.UserId,
                meter.ZoneId,
                MeterId = meter.Id
            };

        if (userId.HasValue)
            query = query.Where(x => x.UserId == userId);

        if (zoneId.HasValue)
            query = query.Where(x => x.ZoneId == zoneId);

        if (meterId.HasValue)
            query = query.Where(x => x.MeterId == meterId);

        // Keep matching current and previous intervals together for comparison.
        var buckets = new List<
            (string Label, DateTime Start, DateTime End,
             DateTime PreviousStart, DateTime PreviousEnd)>();

        switch (range)
        {
            case "Day":
                for (int i = 0; i < 24; i++)
                {
                    var start = end.AddDays(-1).AddHours(i);

                    buckets.Add((
                        $"{i:D2}:00",
                        start,
                        start.AddHours(1),
                        start.AddDays(-1),
                        start.AddDays(-1).AddHours(1)
                    ));
                }
                break;

            case "Week":
                for (int i = 0; i < 7; i++)
                {
                    var start = end.AddDays(-7 + i);

                    buckets.Add((
                        start.ToString("ddd"),
                        start,
                        start.AddDays(1),
                        start.AddDays(-7),
                        start.AddDays(-6)
                    ));
                }
                break;

            case "Month":
                var monthStart = new DateTime(
                    end.AddDays(-1).Year,
                    end.AddDays(-1).Month, 1);

                var previousMonth = monthStart.AddMonths(-1);

                for (int i = 0; i < 5; i++)
                {
                    var start = monthStart.AddDays(i * 7);
                    var stop = start.AddDays(7);

                    if (start >= monthStart.AddMonths(1))
                        break;

                    if (stop > monthStart.AddMonths(1))
                        stop = monthStart.AddMonths(1);

                    var prevStart = previousMonth.AddDays(i * 7);
                    var prevEnd = prevStart.AddDays(7);

                    if (prevEnd > monthStart)
                        prevEnd = monthStart;

                    buckets.Add((
                        $"Week {i + 1}",
                        start, stop,
                        prevStart, prevEnd
                    ));
                }
                break;

            case "Year":
                var yearStart = new DateTime(
                    end.AddDays(-1).Year, 1, 1);

                for (int i = 0; i < 12; i++)
                {
                    var start = yearStart.AddMonths(i);

                    buckets.Add((
                        start.ToString("MMM"),
                        start,
                        start.AddMonths(1),
                        start.AddYears(-1),
                        start.AddYears(-1).AddMonths(1)
                    ));
                }
                break;

            default:
                return BadRequest("Invalid time range.");
        }

        var result = new List<object>();

        foreach (var bucket in buckets)
        {
            var current = await query
                .Where(x => x.Date >= bucket.Start
                         && x.Date < bucket.End
                         && x.Date < end)
                .SumAsync(x => x.Units);

            var previous = await query
                .Where(x => x.Date >= bucket.PreviousStart
                         && x.Date < bucket.PreviousEnd)
                .SumAsync(x => x.Units);

            result.Add(new
            {
                label = bucket.Label,
                current = Math.Round(current, 2),
                previous = Math.Round(previous, 2)
            });
        }

        return Ok(result);
    }

    // ==========================================
    // USER DASHBOARD - CONSUMER ONLY
    // ==========================================

    // Summarize billing and consumption for the current consumer.
    [HttpGet("user-dashboard")]
    [Authorize(Policy = "ConsumerOnly")]
    public async Task<IActionResult> UserDashboard(int userId)
    {
        // Use authenticated user's ID

        userId = currentUser.UserId;

        var user = await db.Users.FindAsync(userId);

        if (user == null)
            return NotFound();

        var zone = await db.Zones.FindAsync(user.ZoneId);

        var bills = await db.Bills
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.Month)
            .ToListAsync();

        var latestBill = bills.FirstOrDefault();

        var lastPayment = bills
            .Where(x => x.Status == "Paid")
            .OrderByDescending(x => x.PaidOn)
            .FirstOrDefault();

        var meters = await db.Meters
            .Where(x => x.UserId == userId)
            .ToListAsync();

        var meterIds = meters
            .Select(x => x.Id)
            .ToList();

        var start = new DateTime(
            DemoDate.Year, DemoDate.Month, 1);

        var usage = await db.Readings
            .Where(x => meterIds.Contains(x.MeterId)
                     && x.Date >= start
                     && x.Date < DemoDate)
            .SumAsync(x => x.Units);

        var lastSynced = await db.Readings
            .Where(x => meterIds.Contains(x.MeterId))
            .MaxAsync(x => (DateTime?)x.Date);

        return Ok(new
        {
            name = user.Name,
            zone = zone?.Name,
            meterNumber = meters.FirstOrDefault()?.MeterNumber,
            lastSynced,
            currentConsumption = Math.Round(usage, 2),
            monthlyBill = latestBill?.Amount ?? 0,
            dueDate = latestBill?.DueDate,
            outstandingBalance = bills
                .Where(x => x.Status != "Paid")
                .Sum(x => x.Amount),
            lastPayment = lastPayment?.Amount ?? 0,
            paidOn = lastPayment?.PaidOn
        });
    }

    // ==========================================
    // ZONE DASHBOARD - ZONE ADMIN ONLY
    // ==========================================

   
    // Summarize meter activity and usage for the assigned zone.
    [HttpGet("zone-dashboard")]
    [Authorize(Policy = "ZoneOnly")]
    public async Task<IActionResult> GetZoneDashboard(
        int zoneId)
    {
        // Use authenticated admin's assigned zone

        if (currentUser.ZoneId == null)
            return Forbid();

        zoneId = currentUser.ZoneId.Value;

        var zone = await db.Zones.FindAsync(zoneId);

        if (zone == null)
            return NotFound();

        var meters = db.Meters
            .Where(x => x.ZoneId == zoneId);

        var activeMeters = await meters
            .CountAsync(x => x.Status == "Active");

        var pendingAlerts = await db.Alerts.CountAsync(
            x => x.ZoneId == zoneId &&
                 x.Status == "Pending");

        var meterIds = await meters
            .Select(x => x.Id)
            .ToListAsync();

        var readings = db.Readings.Where(
            x => meterIds.Contains(x.MeterId));

        var monthStart = new DateTime(
            DemoDate.Year, DemoDate.Month, 1);

        var current = await readings
            .Where(x => x.Date >= monthStart
                     && x.Date < DemoDate)
            .SumAsync(x => x.Units);

        var previous = await readings
            .Where(x => x.Date >= monthStart.AddMonths(-1)
                     && x.Date < monthStart.AddDays(
                         DemoDate.Day - 1).AddMonths(-1))
            .SumAsync(x => x.Units);

        return Ok(new
        {
            zone = zone.Name,
            activeMeters,
            averageUsage = Math.Round(
                current / Math.Max(1, meterIds.Count), 2),
            usageChange = previous == 0 ? 0 :
                Math.Round(
                    (current - previous) / previous * 100, 2),
            pendingAlerts
        });
    }

    // ==========================================
    // ENTERPRISE DASHBOARD - ENTERPRISE ONLY
    // ==========================================

    // Return system-wide counts for the enterprise dashboard.
    [HttpGet("enterprise-dashboard")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> EnterpriseDashboard()
    {
        return Ok(new
        {
            totalZones = await db.Zones.CountAsync(),

            totalMeters = await db.Meters.CountAsync(),

            criticalAlerts = await db.Alerts.CountAsync(
                x => x.Severity == "Critical"
                  && x.Status == "Pending"),

            recentAlerts = await db.Alerts
                .Where(x => x.Severity == "Critical")
                .OrderByDescending(x => x.Timestamp)
                .Take(5)
                .ToListAsync()
        });
    }

    // ==========================================
    // ZONE COMPARISON - ENTERPRISE ONLY
    // ==========================================

    // Compare the consumption totals for each zone over the selected period.
    [HttpGet("zone-comparison")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> ZoneComparison(
        string period = "Month")
    {
        var start = period switch
        {
            "Week" => DemoDate.AddDays(-7),
            "Year" => DemoDate.AddYears(-1),
            _ => DemoDate.AddMonths(-1)
        };

        var zones = await db.Zones.ToListAsync();

        var result = new List<object>();

        foreach (var zone in zones)
        {
            var meterIds = await db.Meters
                .Where(x => x.ZoneId == zone.Id)
                .Select(x => x.Id)
                .ToListAsync();

            var total = await db.Readings
                .Where(x => meterIds.Contains(x.MeterId)
                         && x.Date >= start
                         && x.Date < DemoDate)
                .SumAsync(x => x.Units);

            result.Add(new
            {
                label = zone.Name,
                current = Math.Round(total, 2),
                previous = Math.Round(
                    total / Math.Max(1, meterIds.Count), 2)
            });
        }

        return Ok(result);
    }
}