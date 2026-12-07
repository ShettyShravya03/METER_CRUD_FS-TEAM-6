using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using MDMS.Application.Services;
namespace MDMS.API.Controllers;

[ApiController]
[Route("api/readings")]
public class ReadingsController(
    MdmsDbContext db,
    CurrentUserService current)
    : ControllerBase
{
    // List meter readings within the caller's scope and requested date range.
    [HttpGet]
    public async Task<IActionResult> GetReadings(
        int? userId,
        int? zoneId,
        int? meterId,
        DateTime? from,
        DateTime? to,
        int page = 1,
        int pageSize = 10)
    {
        // Use the caller's assigned zone or user ID to limit the requested scope.
        if (current.IsZoneAdmin)
        {
            zoneId = current.ZoneId;

            if (zoneId == null)
                return Forbid();
        }
        else if (current.IsConsumer)
        {
            userId = current.UserId;
        }
        else if (!current.IsEnterprise)
        {
            return Forbid();
        }
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query =
            from reading in db.Readings
            join meter in db.Meters
                on reading.MeterId equals meter.Id
            select new
            {
                reading.Id,
                reading.Date,
                reading.Value,
                reading.Units,
                reading.Notes,
                meter.UserId,
                meter.ZoneId,
                meter.MeterNumber,
                MeterId = meter.Id
            };

        if (userId.HasValue)
            query = query.Where(x => x.UserId == userId);

        if (zoneId.HasValue)
            query = query.Where(x => x.ZoneId == zoneId);

        if (meterId.HasValue)
            query = query.Where(x => x.MeterId == meterId);

        if (from.HasValue)
            query = query.Where(x => x.Date >= from.Value.Date);

        // Include the full end date using the following midnight as the upper bound.
        if (to.HasValue)
            query = query.Where(
                x => x.Date < to.Value.Date.AddDays(1));

        var total = await query.CountAsync();

        // Sort by reading date and ID to keep pagination stable when timestamps match.
        var items = await query
            .OrderByDescending(x => x.Date)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new { items, total, page, pageSize });
    }
}