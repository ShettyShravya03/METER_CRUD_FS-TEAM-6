using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MDMS.Infrastructure.Data;

namespace MDMS.API.Controllers;

// Data behind the Enterprise zone map. Enterprise Admin only; every figure
// is computed from the database, never taken from the request.
[ApiController]
[Route("api/map")]
[Authorize(Policy = "EnterpriseOnly")]
public class MapController(MdmsDbContext db) : ControllerBase
{
    // Lightweight marker list: where each zone is.
    [HttpGet("zones")]
    public async Task<IActionResult> GetZones()
    {
        var zones = await db.Zones
            .AsNoTracking()
            .OrderBy(z => z.Name)
            .Select(z => new
            {
                z.Id,
                z.Name,
                z.Location,
                z.Status,
                z.Latitude,
                z.Longitude
            })
            .ToListAsync();

        return Ok(zones);
    }

    // Popup details, loaded when a marker is selected.
    [HttpGet("zones/{id:int}")]
    public async Task<IActionResult> GetZoneSummary(int id)
    {
        var zone = await db.Zones
            .AsNoTracking()
            .FirstOrDefaultAsync(z => z.Id == id);

        if (zone == null)
            return NotFound();

        var customerCount = await db.Users.CountAsync(u =>
            u.ZoneId == id &&
            u.Role == "Consumer" &&
            u.Status == "Active");

        var meterCount = await db.Meters.CountAsync(
            m => m.ZoneId == id);

        // Same measure as zone-comparison: summed reading units. The window
        // is the month ending at the newest reading on record.
        var latest = await db.Readings
            .MaxAsync(r => (DateTime?)r.Date);

        double monthlyConsumption = 0;

        if (latest.HasValue)
        {
            var end = latest.Value;
            var start = end.AddMonths(-1);

            monthlyConsumption = await db.Readings
                .Where(r =>
                    r.Date > start &&
                    r.Date <= end &&
                    db.Meters.Any(m =>
                        m.Id == r.MeterId && m.ZoneId == id))
                .SumAsync(r => r.Units);
        }

        var criticalAlerts = await db.Alerts.CountAsync(a =>
            a.ZoneId == id &&
            a.Severity == "Critical" &&
            a.Status == "Pending");

        return Ok(new
        {
            zoneId = zone.Id,
            name = zone.Name,
            location = zone.Location,
            status = zone.Status,
            admin = zone.Admin,
            customerCount,
            meterCount,
            monthlyConsumption = Math.Round(monthlyConsumption, 1),
            criticalAlerts,
            periodEnd = latest
        });
    }
}
