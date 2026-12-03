using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// Phase 2
// using Microsoft.AspNetCore.Authorization;
// using Microsoft.AspNetCore.Identity;

using MDMS.Infrastructure.Data;
using MDMS.Domain.Entities;

// Phase 2
// using MDMS.Application.DTOs;
// using MDMS.Application.Services;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/zones")]
public class ZonesController(
    MdmsDbContext db
    // CurrentUserService current,
    // IPasswordHasher<User> passwordHasher,
    // EmailService emailService,
    // AuditService audit,
    // ILogger<ZonesController> logger
    )
    : ControllerBase
{
    // GET ALL ZONES

    // List zones with their assigned admins and meter counts.
    [HttpGet]
    public async Task<IActionResult> GetZones()
    {
        var query = db.Zones.AsQueryable();

        // Phase 2: Role-based access restriction
        /*
        if (current.IsZoneAdmin)
        {
            if (current.ZoneId == null)
                return Forbid();

            query = query.Where(
                z => z.Id == current.ZoneId);
        }
        */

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

    // GET SINGLE ZONE

    // Return one zone by ID.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetZone(int id)
    {
        // Phase 2: Authorization
        /*
        if (!current.CanAccessZone(id))
            return Forbid();
        */

        var zone = await db.Zones.FindAsync(id);

        if (zone == null)
            return NotFound();

        return Ok(zone);
    }

    // PHASE 2: CREATE ZONE AND ZONE ADMIN

    /*
    // Create the zone and its administrator in a single transaction.
    [HttpPost]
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

        if (await db.Users.AnyAsync(
            u => u.Email == email))
        {
            return Conflict(new
            {
                message = "Admin email already exists."
            });
        }

        var password = PasswordGenerator.Generate();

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
            SecurityStamp = Guid.NewGuid().ToString(),
            EmailEnabled = true,
            SmsEnabled = true
        };

        admin.PasswordHash =
            passwordHasher.HashPassword(
                admin,
                password);

        db.Users.Add(admin);

        var settings = new Setting
        {
            ZoneId = zone.Id,
            HighConsumption = 100,
            LowConsumption = 5,
            AbnormalFrequency = 10,
            InactiveDuration = 24,
            EmailEnabled = true,
            SmsEnabled = true,
            RetentionDays = 365
        };

        db.Settings.Add(settings);

        audit.Add(
            "Create",
            $"Zone: {zone.Name}");

        audit.Add(
            "Create",
            $"Zone Admin: {admin.Email}");

        await db.SaveChangesAsync();

        await transaction.CommitAsync();

        bool emailSent = true;

        try
        {
            await emailService.SendCredentialsAsync(
                admin.Email,
                admin.Name,
                password);
        }
        catch (Exception ex)
        {
            emailSent = false;

            logger.LogError(
                ex,
                "Credentials email failed for admin {UserId}",
                admin.Id);
        }

        return Ok(new
        {
            zone,
            adminId = admin.Id,
            adminEmail = admin.Email,
            emailSent,

            message = emailSent
                ? "Zone created and admin credentials sent."
                : "Zone created, but email failed. The admin can use forgot password."
        });
    }
    */

    // PHASE 2: UPDATE ZONE

    /*
    // Validate and save changes to the zone details.
    [HttpPut("{id:int}")]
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
        zone.Description =
            request.Description?.Trim() ?? "";

        zone.Latitude = request.Latitude;
        zone.Longitude = request.Longitude;

        audit.Add(
            "Update",
            $"Zone: {zone.Name}");

        await db.SaveChangesAsync();

        return Ok(zone);
    }
    */

    // GET DEACTIVATION IMPACT
    // Read-only endpoint, so it can remain active.

    // Count the users and meters affected by deactivating a zone.
    [HttpGet("{id:int}/impact")]
    public async Task<IActionResult> GetZoneImpact(int id)
    {
        var zone = await db.Zones.FindAsync(id);

        if (zone == null)
            return NotFound();

        var affectedMeters =
            await db.Meters.CountAsync(m =>
                m.ZoneId == id &&
                m.Status == "Active");

        var affectedUsers =
            await db.Users.CountAsync(u =>
                u.ZoneId == id &&
                u.Status == "Active");

        return Ok(new
        {
            zoneId = id,
            zoneName = zone.Name,
            affectedMeters,
            affectedUsers
        });
    }

    // PHASE 2: ACTIVATE OR DEACTIVATE ZONE

    /*
    // Apply a status change to the zone and affected records.
    [HttpPatch("{id:int}/status")]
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
            return BadRequest(new
            {
                message = "Invalid status."
            });
        }

        if (zone.Status == request.Status)
        {
            return Ok(new
            {
                message = "Zone status is unchanged."
            });
        }

        zone.Status = request.Status;

        int affectedMeters = 0;
        int affectedUsers = 0;

        if (request.Status == "Deactivated")
        {
            var meters = await db.Meters
                .Where(m =>
                    m.ZoneId == id &&
                    m.Status == "Active")
                .ToListAsync();

            foreach (var meter in meters)
            {
                meter.Status = "Deactivated";
            }

            affectedMeters = meters.Count;

            var users = await db.Users
                .Where(u =>
                    u.ZoneId == id &&
                    u.Status == "Active")
                .ToListAsync();

            foreach (var user in users)
            {
                user.Status = "Deactivated";

                user.DeactivatedAt =
                    DateTime.UtcNow;

                user.SecurityStamp =
                    Guid.NewGuid().ToString();

                audit.Add(
                    "Deactivate",
                    $"User: {user.Email}");
            }

            affectedUsers = users.Count;
        }

        audit.Add(
            request.Status == "Active"
                ? "Activate"
                : "Deactivate",
            $"Zone: {zone.Name}");

        await db.SaveChangesAsync();

        return Ok(new
        {
            message = "Zone status updated successfully.",
            affectedMeters,
            affectedUsers
        });
    }
    */
}