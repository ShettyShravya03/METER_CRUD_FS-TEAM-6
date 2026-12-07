using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;

// using Microsoft.AspNetCore.Authorization;
// using MDMS.Application.Services;
// using MDMS.Application.DTOs;
// using MDMS.Domain.Entities;
// using Microsoft.AspNetCore.Identity;
// using System.Text.Json.Serialization;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController(
    MdmsDbContext db
    // , CurrentUserService current
    // , IPasswordHasher<User> passwordHasher
    // , EmailService emailService
    // , AuditService audit
    // , ILogger<UsersController> logger
    )
    : ControllerBase
{
    // List users matching the zone, role, and search filters.
    [HttpGet]
    public async Task<IActionResult> GetUsers(
        int? zoneId, string? role, string? search)
    {
        /*
        if (current.IsZoneAdmin)
        {
            zoneId = current.ZoneId;
            role = "Consumer";

            if (zoneId == null)
                return Forbid();
        }
        */

        var query = db.Users.AsQueryable();

        if (zoneId.HasValue)
            query = query.Where(
                x => x.ZoneId == zoneId);

        if (!string.IsNullOrEmpty(role))
            query = query.Where(x => x.Role == role);

        if (!string.IsNullOrEmpty(search))
            query = query.Where(
                x => x.Name.Contains(search)
                  || x.Email.Contains(search));

        return Ok(await query.Select(u => new
        {
            u.Id,
            u.Name,
            u.Email,
            u.Phone,
            u.Role,
            u.ZoneId,
            u.Status,
            MeterCount = db.Meters.Count(
                m => m.UserId == u.Id)
        }).ToListAsync());
    }

    // Return the selected user and their meter count.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetUser(int id)
    {
        var user = await db.Users.FindAsync(id);

        if (user == null)
            return NotFound();

        /*
        if (current.IsZoneAdmin &&
            (user.ZoneId != current.ZoneId ||
            user.Role != "Consumer"))
        {
            return Forbid();
        }
        */

        return Ok(new
        {
            user.Id,
            user.Name,
            user.Email,
            user.Phone,
            user.Role,
            user.ZoneId,
            user.Status,
            MeterCount = await db.Meters.CountAsync(
                m => m.UserId == user.Id)
        });
    }

    /*
    // Validate the request and provision the customer account.
    [HttpPost]
    public async Task<IActionResult> CreateCustomer(
        CustomerRequest request)
    {
        if (current.ZoneId == null)
            return Forbid();

        var zone = await db.Zones.FindAsync(
            current.ZoneId.Value);

        if (zone?.Status != "Active")
        {
            return BadRequest(new
            {
                message = "The zone must be active."
            });
        }

        var email = request.Email
            .Trim()
            .ToLowerInvariant();

        if (await db.Users.AnyAsync(
            x => x.Email == email))
        {
            return Conflict(new
            {
                message = "Email already exists."
            });
        }

        var password = PasswordGenerator.Generate();

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            Phone = request.Phone.Trim(),
            Role = "Consumer",
            ZoneId = current.ZoneId.Value,
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
            SecurityStamp = Guid.NewGuid().ToString(),
            EmailEnabled = true,
            SmsEnabled = true
        };

        user.PasswordHash =
            passwordHasher.HashPassword(
                user,
                password);

        db.Users.Add(user);

        audit.Add("Create", $"Customer: {user.Email}");

        await db.SaveChangesAsync();

        bool emailSent = true;

        try
        {
            await emailService.SendCredentialsAsync(
                user.Email,
                user.Name,
                password);
        }
        catch (Exception ex)
        {
            emailSent = false;

            logger.LogError(
                ex,
                "Credentials email failed for user {UserId}",
                user.Id);
        }

        return Ok(new
        {
            user.Id,
            user.Name,
            user.Email,
            user.Phone,
            user.Role,
            user.ZoneId,
            user.Status,
            emailSent,

            message = emailSent
                ? "Customer created and credentials sent."
                : "Customer created, but email failed. Use forgot password to set a password."
        });
    }

    // Validate and save changes to the selected customer.
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateUser(
        int id,
        CustomerRequest request)
    {
        var user = await db.Users.FindAsync(id);

        if (user == null)
            return NotFound();

        if (current.IsZoneAdmin &&
            (user.ZoneId != current.ZoneId ||
            user.Role != "Consumer"))
        {
            return Forbid();
        }

        if (user.Role == "Enterprise")
            return Forbid();

        var email = request.Email
            .Trim()
            .ToLowerInvariant();

        if (await db.Users.AnyAsync(x =>
            x.Id != id &&
            x.Email == email))
        {
            return Conflict(new
            {
                message = "Email already exists."
            });
        }

        user.Name = request.Name.Trim();
        user.Phone = request.Phone.Trim();

        if (user.Email != email)
        {
            user.Email = email;

            user.SecurityStamp =
                Guid.NewGuid().ToString();
        }

        audit.Add("Update", $"User: {user.Email}");

        await db.SaveChangesAsync();

        return Ok(user);
    }

    // Apply the requested status change and enforce related meter rules.
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> UpdateUserStatus(
        int id,
        StatusRequest request)
    {
        var user = await db.Users.FindAsync(id);

        if (user == null)
            return NotFound();

        if (user.Role == "Enterprise")
            return Forbid();

        if (current.IsZoneAdmin &&
            (user.ZoneId != current.ZoneId ||
            user.Role != "Consumer"))
        {
            return Forbid();
        }

        if (request.Status != "Active" &&
            request.Status != "Deactivated")
        {
            return BadRequest(new
            {
                message = "Invalid status."
            });
        }

        if (request.Status == "Active")
        {
            var zone = await db.Zones.FindAsync(
                user.ZoneId);

            if (zone?.Status != "Active")
            {
                return BadRequest(new
                {
                    message = "The zone must be active."
                });
            }
        }

        if (user.Status == request.Status)
            return Ok(user);

        user.Status = request.Status;

        user.SecurityStamp =
            Guid.NewGuid().ToString();

        if (request.Status == "Deactivated")
        {
            user.DeactivatedAt = DateTime.UtcNow;

            var meters = await db.Meters
                .Where(x => x.UserId == id)
                .ToListAsync();

            foreach (var meter in meters)
            {
                meter.Status = "Deactivated";
            }
        }
        else
        {
            user.DeactivatedAt = null;
        }

        audit.Add(
            request.Status == "Active"
                ? "Activate"
                : "Deactivate",
            $"User: {user.Email}");

        await db.SaveChangesAsync();

        return Ok(user);
    }
    */
}