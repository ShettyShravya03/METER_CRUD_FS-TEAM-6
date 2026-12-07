using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MDMS.Application.DTOs;
using MDMS.Application.Services;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Services;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/zones")]
public class ZonesController(
    MdmsDbContext db,
    CurrentUserService current,
    AccountSetupService accounts,
    AuditService audit)
    : ControllerBase
{
    // List zones with their assigned admins and meter counts.
    // Enterprise sees every zone; a Zone Admin sees only their own.
    [HttpGet]
    public async Task<IActionResult> GetZones()
    {
        var query = db.Zones.AsNoTracking().AsQueryable();

        if (current.IsZoneAdmin)
        {
            if (current.ZoneId == null)
                return Forbid();

            query = query.Where(z => z.Id == current.ZoneId);
        }
        else if (!current.IsEnterprise)
        {
            return Forbid();
        }

        var zones = await query.Select(z => new
        {
            z.Id,
            z.Name,
            z.Location,
            z.Pincode,
            z.Description,
            z.Admin,
            z.Status,
            z.Latitude,
            z.Longitude,

            TotalMeters = db.Meters.Count(
                m => m.ZoneId == z.Id),

            ActiveMeters = db.Meters.Count(
                m => m.ZoneId == z.Id &&
                     m.Status == "Active"),

            TotalUsers = db.Users.Count(
                u => u.ZoneId == z.Id &&
                     u.Role == "Consumer")
        }).ToListAsync();

        return Ok(zones);
    }

    // Return one zone by ID, if the caller may access it.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetZone(int id)
    {
        if (!current.CanAccessZone(id))
            return Forbid();

        var zone = await db.Zones
            .AsNoTracking()
            .FirstOrDefaultAsync(z => z.Id == id);

        return zone == null ? NotFound() : Ok(zone);
    }

    // Create the zone, its settings and its admin in one transaction.
    // The admin receives a setup link; no password is generated or emailed.
    [HttpPost]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> CreateZone(
        CreateZoneRequest request)
    {
        var name = request.Name.Trim();

        var email = request.AdminEmail
            .Trim()
            .ToLowerInvariant();

        if (await db.Zones.AnyAsync(
            z => z.Name.ToLower() == name.ToLower()))
        {
            return Conflict(new
            {
                message = "Zone name already exists."
            });
        }

        if (await db.Users.AnyAsync(u => u.Email == email))
        {
            return Conflict(new
            {
                message = "Admin email already exists."
            });
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var zone = new Zone
        {
            Name = name,
            Location = request.Location.Trim(),
            Pincode = request.Pincode.Trim(),
            Description = request.Description?.Trim() ?? "",
            Admin = request.AdminName.Trim(),
            Status = "Active",
            Latitude = request.Latitude,
            Longitude = request.Longitude
        };

        db.Zones.Add(zone);

        // Save first so the zone has an ID for the admin and settings.
        await db.SaveChangesAsync();

        var admin = new User
        {
            Name = request.AdminName.Trim(),
            Email = email,
            Phone = request.AdminPhone.Trim(),
            Role = "ZoneAdmin",
            ZoneId = zone.Id,
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
            EmailEnabled = true,
            SmsEnabled = true
        };

        db.Users.Add(admin);

        db.ZoneSettings.Add(new ZoneSetting
        {
            ZoneId = zone.Id,
            HighConsumption = 100,
            LowConsumption = 5,
            AbnormalFrequency = 10,
            InactiveDuration = 24,
            EmailEnabled = true,
            SmsEnabled = true
        });

        await db.SaveChangesAsync();

        try
        {
            await accounts.CreateAccountAsync(admin);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync();

            return BadRequest(new { message = ex.Message });
        }

        audit.Add("Create", $"Zone: {zone.Name}");
        audit.Add("Create", $"Zone Admin: {admin.Email}");

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        // Email is sent after commit so a mail failure never undoes the data.
        bool emailSent = await accounts.SendSetupEmailAsync(admin);

        return Ok(new
        {
            zone,
            adminId = admin.Id,
            adminEmail = admin.Email,
            emailSent,

            message = emailSent
                ? "Zone created and setup link sent to the admin."
                : "Zone created, but the email failed. The admin can use Forgot Password."
        });
    }

    // Validate and save changes to the zone details.
    [HttpPut("{id:int}")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> UpdateZone(
        int id,
        UpdateZoneRequest request)
    {
        var zone = await db.Zones.FindAsync(id);

        if (zone == null)
            return NotFound();

        var name = request.Name.Trim();

        if (await db.Zones.AnyAsync(z =>
            z.Id != id &&
            z.Name.ToLower() == name.ToLower()))
        {
            return Conflict(new
            {
                message = "Zone name already exists."
            });
        }

        zone.Name = name;
        zone.Location = request.Location.Trim();
        zone.Pincode = request.Pincode.Trim();
        zone.Description = request.Description?.Trim() ?? "";
        zone.Latitude = request.Latitude;
        zone.Longitude = request.Longitude;

        audit.Add("Update", $"Zone: {zone.Name}");

        await db.SaveChangesAsync();

        return Ok(zone);
    }

    // Count the users and meters affected by deactivating a zone.
    [HttpGet("{id:int}/impact")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> GetZoneImpact(int id)
    {
        var zone = await db.Zones
            .AsNoTracking()
            .FirstOrDefaultAsync(z => z.Id == id);

        if (zone == null)
            return NotFound();

        var affectedMeters = await db.Meters.CountAsync(m =>
            m.ZoneId == id && m.Status == "Active");

        var affectedUsers = await db.Users.CountAsync(u =>
            u.ZoneId == id && u.Status == "Active");

        return Ok(new
        {
            zoneId = id,
            zoneName = zone.Name,
            affectedMeters,
            affectedUsers
        });
    }

    // Activate or deactivate a zone. Deactivating also deactivates the
    // zone's active meters and users, all in one transaction.
    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> UpdateZoneStatus(
        int id,
        StatusRequest request)
    {
        var zone = await db.Zones.FindAsync(id);

        if (zone == null)
            return NotFound();

        if (request.Status != "Active" &&
            request.Status != "Deactivated")
        {
            return BadRequest(new { message = "Invalid status." });
        }

        if (zone.Status == request.Status)
        {
            return Ok(new
            {
                message = "Zone status is unchanged.",
                affectedMeters = 0,
                affectedUsers = 0
            });
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        zone.Status = request.Status;

        int affectedMeters = 0;
        int affectedUsers = 0;

        if (request.Status == "Deactivated")
        {
            var meters = await db.Meters
                .Where(m => m.ZoneId == id && m.Status == "Active")
                .ToListAsync();

            foreach (var meter in meters)
                meter.Status = "Deactivated";

            affectedMeters = meters.Count;

            var users = await db.Users
                .Where(u => u.ZoneId == id && u.Status == "Active")
                .ToListAsync();

            foreach (var user in users)
            {
                user.Status = "Deactivated";
                user.DeactivatedAt = DateTime.UtcNow;

                audit.Add("Deactivate", $"User: {user.Email}");
            }

            affectedUsers = users.Count;
        }

        audit.Add(
            request.Status == "Active" ? "Activate" : "Deactivate",
            $"Zone: {zone.Name}");

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            message = "Zone status updated successfully.",
            affectedMeters,
            affectedUsers
        });
    }
}
