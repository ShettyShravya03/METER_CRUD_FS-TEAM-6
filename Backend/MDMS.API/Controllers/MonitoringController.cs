using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using MDMS.Application.Services;
namespace MDMS.API.Controllers;

[ApiController]
[Route("api")]
public class MonitoringController(
    MdmsDbContext db,
    CurrentUserService current)
    : ControllerBase
{

    // GET /api/alerts moved to AlertsController (Phase 3: role/zone/owner
    // scoped, includes consumption and threshold).

    // Return notifications for the current user.
    [HttpGet("notifications")]
    public async Task<IActionResult> GetNotifications(
        int userId, bool unreadOnly = false)
    {
        userId = current.UserId;

        var query = db.Notifications
            .Where(x => x.UserId == userId);

        if (unreadOnly)
            query = query.Where(x => !x.IsRead);

        return Ok(await query
            .OrderByDescending(x => x.Timestamp)
            .ToListAsync());
    }

    // List audit events and apply the requested filters.
    [HttpGet("audit-logs")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> GetAuditLogs(
        string? user, string? status, DateTime? date)
    {
        var query = db.AuditLogs.AsQueryable();

        if (!string.IsNullOrEmpty(user))
            query = query.Where(x => x.User.Contains(user));

        if (!string.IsNullOrEmpty(status))
            query = query.Where(x => x.Status == status);

        if (date.HasValue)
            query = query.Where(
                x => x.Timestamp.Date == date.Value.Date);

        return Ok(await query
            .OrderByDescending(x => x.Timestamp)
            .ToListAsync());
    }

    // Return zone settings when a zone is selected, or enterprise settings otherwise.
    [HttpGet("settings")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
public async Task<IActionResult> GetSettings(int? zoneId)
{
    if (current.IsZoneAdmin)
    {
        zoneId = current.ZoneId;

        if (zoneId == null)
            return Forbid();
    }

    // Zone-specific settings
    if (zoneId.HasValue)
    {
        var zoneSettings = await db.ZoneSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.ZoneId == zoneId.Value);

        if (zoneSettings == null)
            return NotFound();

        return Ok(zoneSettings);
    }

    // Enterprise-level settings
    var enterpriseSettings = await db.EnterpriseSettings
        .AsNoTracking()
        .FirstOrDefaultAsync();

    if (enterpriseSettings == null)
        return NotFound();

    return Ok(enterpriseSettings);
}
}