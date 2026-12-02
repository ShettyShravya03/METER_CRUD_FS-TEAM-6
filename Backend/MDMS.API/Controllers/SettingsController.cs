using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;

// using Microsoft.AspNetCore.Authorization;
// using MDMS.Application.DTOs;
// using MDMS.Application.Services;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/settings")]
public class SettingsController(
    MdmsDbContext db
    // , CurrentUserService current
    // , AuditService audit
    )
    : ControllerBase
{
    // GET ZONE SETTINGS

    [HttpGet("zone")]
    public async Task<IActionResult> GetZoneSettings(
        int zoneId = 1)
    {
        /*
        if (current.ZoneId == null)
            return Forbid();
        */

        var settings = await db.Settings
            .FirstOrDefaultAsync(
                s => s.ZoneId == zoneId);

        if (settings == null)
            return NotFound(new
            {
                message = "Zone settings not found."
            });

        return Ok(settings);
    }

    // UPDATE ZONE SETTINGS

    /*
    [HttpPut("zone")]
    public async Task<IActionResult> UpdateZoneSettings(
        ZoneSettingsRequest request)
    {
        if (current.ZoneId == null)
            return Forbid();

        if (request.HighConsumption <=
            request.LowConsumption)
        {
            return BadRequest(new
            {
                message =
                    "High consumption threshold must exceed low consumption threshold."
            });
        }

        var settings = await db.Settings
            .FirstOrDefaultAsync(
                s => s.ZoneId == current.ZoneId);

        if (settings == null)
            return NotFound();

        settings.HighConsumption =
            (double)request.HighConsumption;

        settings.LowConsumption =
            (double)request.LowConsumption;

        settings.AbnormalFrequency =
            request.AbnormalFrequency;

        settings.InactiveDuration =
            request.InactiveDuration;

        settings.EmailEnabled =
            request.EmailEnabled;

        settings.SmsEnabled =
            request.SmsEnabled;

        settings.RetentionDays =
            request.RetentionDays;

        audit.Add(
            "Update",
            $"Zone Settings: {current.ZoneId}");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message = "Zone settings saved successfully.",
            settings
        });
    }
    */

    // GET ENTERPRISE SETTINGS

    [HttpGet("enterprise")]
    public async Task<IActionResult> GetEnterpriseSettings()
    {
        var settings = await db.Settings
            .FirstOrDefaultAsync(
                s => s.ZoneId == null);

        if (settings == null)
            return NotFound(new
            {
                message = "Enterprise settings not found."
            });

        return Ok(settings);
    }

    // UPDATE ENTERPRISE SETTINGS

    /*
    [HttpPut("enterprise")]
    public async Task<IActionResult> UpdateEnterpriseSettings(
        EnterpriseSettingsRequest request)
    {
        var settings = await db.Settings
            .FirstOrDefaultAsync(
                s => s.ZoneId == null);

        if (settings == null)
            return NotFound();

        settings.RetentionDays =
            request.RetentionDays;

        settings.AutoLogoutMinutes =
            request.AutoLogoutMinutes;

        settings.AuditRetentionDays =
            request.AuditRetentionDays;

        settings.TimeZone =
            request.TimeZone.Trim();

        settings.Language =
            request.Language.Trim();

        settings.Currency =
            request.Currency.Trim();

        audit.Add(
            "Update",
            "Enterprise Settings");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message =
                "Enterprise settings saved successfully.",
            settings
        });
    }
    */
}