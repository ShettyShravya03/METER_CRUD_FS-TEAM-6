using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;
using MDMS.Application.Services;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Services;

namespace MDMS.API.Controllers;

// Every action works on the authenticated caller only. The target user is
// taken from the validated token, never from a route or query value.
[ApiController]
[Route("api/profile")]
public class ProfileController(
    MdmsDbContext db,
    CurrentUserService current,
    IAuthService auth,
    AuditService audit)
    : ControllerBase
{
    // Return the caller's profile and notification preferences.
    [HttpGet]
    public async Task<IActionResult> GetProfile()
    {
        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == current.UserId);

        if (user == null)
            return NotFound();

        return Ok(new
        {
            user.Id,
            user.Name,
            user.Email,
            user.Phone,
            user.Role,
            user.ZoneId,
            user.Status,
            user.CreatedAt,
            user.EmailEnabled,
            user.SmsEnabled
        });
    }

    // Update the caller's own name and phone (email and role are not editable here).
    [HttpPut]
    public async Task<IActionResult> UpdateProfile(
        UpdateProfileRequest request)
    {
        var user = await db.Users.FindAsync(current.UserId);

        if (user == null)
            return NotFound();

        user.Name = request.Name.Trim();
        user.Phone = request.Phone.Trim();

        if (user.Role == "ZoneAdmin" && user.ZoneId.HasValue)
        {
            var zone = await db.Zones.FindAsync(user.ZoneId.Value);

            if (zone != null)
                zone.Admin = user.Name;
        }

        audit.Add("Update", $"Profile: {user.Email}");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message = "Profile updated successfully.",
            user.Name,
            user.Phone
        });
    }

    // Change the caller's password. Identity verifies the current password
    // and enforces the password policy.
    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request)
    {
        if (request.CurrentPassword == request.NewPassword)
        {
            return BadRequest(new
            {
                message = "New password must be different."
            });
        }

        var errors = await auth.ChangePasswordAsync(
            current.UserId, request);

        if (errors.Length > 0)
        {
            return BadRequest(new
            {
                message = string.Join(" ", errors)
            });
        }

        audit.Add("Update", $"Password changed: {current.Email}");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message = "Password changed successfully."
        });
    }

    // Update the caller's notification preferences.
    [HttpPut("notifications")]
    public async Task<IActionResult> UpdateNotificationPreferences(
        NotificationPreferencesRequest request)
    {
        var user = await db.Users.FindAsync(current.UserId);

        if (user == null)
            return NotFound();

        user.EmailEnabled = request.EmailEnabled;
        user.SmsEnabled = request.SmsEnabled;

        audit.Add("Update", $"Notification Preferences: {user.Email}");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message = "Notification preferences saved.",
            user.EmailEnabled,
            user.SmsEnabled
        });
    }
}
