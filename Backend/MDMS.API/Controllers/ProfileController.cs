using Microsoft.AspNetCore.Mvc;
using MDMS.Infrastructure.Data;

// using Microsoft.AspNetCore.Authorization;
// using Microsoft.AspNetCore.Identity;
// using Microsoft.EntityFrameworkCore;
// using MDMS.Domain.Entities;
// using MDMS.Application.DTOs;
// using MDMS.Application.Services;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/profile")]
public class ProfileController(
    MdmsDbContext db
    // , CurrentUserService current
    // , IPasswordHasher<User> passwordHasher
    // , AuditService audit
    )
    : ControllerBase
{
    // GET PROFILE

    // Return the profile and notification preferences for the selected user.
    [HttpGet]
    public async Task<IActionResult> GetProfile(
        int userId = 3)
    {
        // var user = await db.Users
        //     .FindAsync(current.UserId);

        var user = await db.Users
            .FindAsync(userId);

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

    // UPDATE PERSONAL DETAILS

    /*
    // Validate and update the current profile details.
    [HttpPut]
    public async Task<IActionResult> UpdateProfile(
        UpdateProfileRequest request)
    {
        var user = await db.Users
            .FindAsync(current.UserId);

        if (user == null)
            return NotFound();

        user.Name = request.Name.Trim();

        user.Phone = request.Phone.Trim();

        if (user.Role == "ZoneAdmin" &&
            user.ZoneId.HasValue)
        {
            var zone = await db.Zones
                .FindAsync(user.ZoneId.Value);

            if (zone != null)
                zone.Admin = user.Name;
        }

        audit.Add(
            "Update",
            $"Profile: {user.Email}");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message = "Profile updated successfully.",
            user.Name,
            user.Phone
        });
    }
    */

    // CHANGE PASSWORD

    /*
    // Verify the current password before replacing it.
    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request)
    {
        var user = await db.Users
            .FindAsync(current.UserId);

        if (user == null)
            return NotFound();

        var result =
            passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                request.CurrentPassword);

        if (result ==
            PasswordVerificationResult.Failed)
        {
            return BadRequest(new
            {
                message =
                    "Current password is incorrect."
            });
        }

        if (request.CurrentPassword ==
            request.NewPassword)
        {
            return BadRequest(new
            {
                message =
                    "New password must be different."
            });
        }

        user.PasswordHash =
            passwordHasher.HashPassword(
                user,
                request.NewPassword);

        user.SecurityStamp =
            Guid.NewGuid().ToString();

        var resetTokens =
            await db.PasswordResetTokens
                .Where(t =>
                    t.UserId == user.Id &&
                    !t.Used)
                .ToListAsync();

        foreach (var token in resetTokens)
        {
            token.Used = true;
        }

        audit.Add(
            "Update",
            $"Password changed: {user.Email}");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message =
                "Password changed successfully. Please log in again."
        });
    }
    */

    // UPDATE NOTIFICATION PREFERENCES

    /*
    // Update the current user's notification preferences.
    [HttpPut("notifications")]
    public async Task<IActionResult>
        UpdateNotificationPreferences(
            NotificationPreferencesRequest request)
    {
        var user = await db.Users
            .FindAsync(current.UserId);

        if (user == null)
            return NotFound();

        user.EmailEnabled =
            request.EmailEnabled;

        user.SmsEnabled =
            request.SmsEnabled;

        audit.Add(
            "Update",
            $"Notification Preferences: {user.Email}");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message =
                "Notification preferences saved.",
            user.EmailEnabled,
            user.SmsEnabled
        });
    }
    */
}