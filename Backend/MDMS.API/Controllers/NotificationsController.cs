using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MDMS.Application.Services;
using MDMS.Infrastructure.Data;

namespace MDMS.API.Controllers;

// Header bell and "mark as read" actions. Every query is scoped to the
// authenticated caller (current.UserId comes from the validated token and
// the database, never from the route, query string or body).
// The list itself stays on GET /api/notifications (MonitoringController).
[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController(
    MdmsDbContext db,
    CurrentUserService current)
    : ControllerBase
{
    // Unread count plus the latest notifications, for the shared header.
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(int latest = 5)
    {
        latest = Math.Clamp(latest, 1, 20);

        var mine = db.Notifications
            .AsNoTracking()
            .Where(x => x.UserId == current.UserId);

        var unreadCount = await mine.CountAsync(x => !x.IsRead);

        var items = await mine
            .OrderByDescending(x => x.Timestamp)
            .Take(latest)
            .Select(x => new
            {
                x.Id,
                x.Type,
                x.Message,
                x.IsRead,
                x.Timestamp
            })
            .ToListAsync();

        return Ok(new { unreadCount, latest = items });
    }

    // Mark one of the caller's notifications as read.
    // Another user's notification returns 404, so its existence is not leaked.
    [HttpPatch("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id)
    {
        var notification = await db.Notifications
            .FirstOrDefaultAsync(x =>
                x.Id == id && x.UserId == current.UserId);

        if (notification == null)
            return NotFound(new { message = "Notification not found." });

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await db.SaveChangesAsync();
        }

        var unreadCount = await db.Notifications.CountAsync(
            x => x.UserId == current.UserId && !x.IsRead);

        return Ok(new
        {
            message = "Notification marked as read.",
            id = notification.Id,
            unreadCount
        });
    }

    // Mark all of the caller's unread notifications as read.
    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        var updated = await db.Notifications
            .Where(x => x.UserId == current.UserId && !x.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true));

        return Ok(new
        {
            message = updated == 0
                ? "No unread notifications."
                : "All notifications marked as read.",
            updated,
            unreadCount = 0
        });
    }
}