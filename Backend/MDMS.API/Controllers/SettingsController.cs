using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MDMS.Application.DTOs;
using MDMS.Application.Services;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Services;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/settings")]
public class SettingsController(
    MdmsDbContext db,
    CurrentUserService current,
    AuditService audit)
    : ControllerBase
{
    // Return a zone's settings. A Zone Admin always gets their own zone;
    // Enterprise may request any zone with ?zoneId=. Customers are refused.
    [HttpGet("zone")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    public async Task<IActionResult> GetZoneSettings(int? zoneId)
    {
        if (current.IsZoneAdmin)
        {
            if (current.ZoneId == null)
                return Forbid();

            zoneId = current.ZoneId;
        }
        else if (zoneId == null)
        {
            return BadRequest(new
            {
                message = "zoneId is required."
            });
        }

        var settings = await db.ZoneSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.ZoneId == zoneId);

        if (settings == null)
        {
            return NotFound(new
            {
                message = "Zone settings not found."
            });
        }

        return Ok(settings);
    }

    // Validate and save settings for the Zone Admin's own zone.
    [HttpPut("zone")]
    [Authorize(Policy = "ZoneOnly")]
    public async Task<IActionResult> UpdateZoneSettings(
        ZoneSettingsRequest request)
    {
        if (current.ZoneId == null)
            return Forbid();

        if (request.HighConsumption <= request.LowConsumption)
        {
            return BadRequest(new
            {
                message = "High consumption threshold must exceed low consumption threshold."
            });
        }

        var settings = await db.ZoneSettings
            .FirstOrDefaultAsync(s => s.ZoneId == current.ZoneId);

        if (settings == null)
            return NotFound();

        settings.HighConsumption = (double)request.HighConsumption;
        settings.LowConsumption = (double)request.LowConsumption;
        settings.AbnormalFrequency = request.AbnormalFrequency;
        settings.InactiveDuration = request.InactiveDuration;
        settings.EmailEnabled = request.EmailEnabled;
        settings.SmsEnabled = request.SmsEnabled;

        audit.Add("Update", $"Zone Settings: {current.ZoneId}");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message = "Zone settings saved successfully.",
            settings
        });
    }

    // Return the organisation-wide settings.
    [HttpGet("enterprise")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> GetEnterpriseSettings()
    {
        var settings = await db.EnterpriseSettings
            .AsNoTracking()
            .FirstOrDefaultAsync();

        if (settings == null)
        {
            return NotFound(new
            {
                message = "Enterprise settings not found."
            });
        }

        return Ok(settings);
    }

    // Validate and save enterprise-wide settings.
    [HttpPut("enterprise")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> UpdateEnterpriseSettings(
        EnterpriseSettingsRequest request)
    {
        var settings = await db.EnterpriseSettings
            .FirstOrDefaultAsync();

        if (settings == null)
            return NotFound();

        settings.RetentionDays = request.RetentionDays;
        settings.AutoLogoutMinutes = request.AutoLogoutMinutes;
        settings.AuditRetentionDays = request.AuditRetentionDays;
        settings.TimeZone = request.TimeZone.Trim();
        settings.Language = request.Language.Trim();
        settings.Currency = request.Currency.Trim();

        audit.Add("Update", "Enterprise Settings");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message = "Enterprise settings saved successfully.",
            settings
        });
    }
}
