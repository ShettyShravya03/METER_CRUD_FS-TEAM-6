using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MDMS.Application.DTOs;
using MDMS.Application.Services;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Services;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController(
    MdmsDbContext db,
    CurrentUserService current,
    UserManager<ApplicationUser> userManager,
    AccountSetupService accounts,
    AuditService audit)
    : ControllerBase
{
    // True when the caller may view or manage this user.
    //  - Enterprise: every non-Enterprise user (admins and customers).
    //  - Zone Admin: customers in their own zone only.
    private bool CanManage(User target)
    {
        if (target.Role == "Enterprise")
            return false;

        if (current.IsEnterprise)
            return true;

        return current.IsZoneAdmin &&
               target.Role == "Consumer" &&
               target.ZoneId == current.ZoneId;
    }

    // List users matching the zone, role and search filters.
    [HttpGet]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    public async Task<IActionResult> GetUsers(
        int? zoneId, string? role, string? search)
    {
        if (current.IsZoneAdmin)
        {
            if (current.ZoneId == null)
                return Forbid();

            // Client-supplied scope is ignored for Zone Admins.
            zoneId = current.ZoneId;
            role = "Consumer";
        }

        var query = db.Users.AsNoTracking().AsQueryable();

        if (zoneId.HasValue)
            query = query.Where(x => x.ZoneId == zoneId);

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
            MeterCount = db.Meters.Count(m => m.UserId == u.Id)
        }).ToListAsync());
    }

    // Return the selected user and their meter count.
    [HttpGet("{id:int}")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    public async Task<IActionResult> GetUser(int id)
    {
        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (user == null)
            return NotFound();

        if (!CanManage(user))
            return Forbid();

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

    // A Zone Admin creates a customer in their own zone.
    // Enterprise has no Add Customer action. The customer receives a setup
    // link; no password is generated or emailed.
    [HttpPost]
    [Authorize(Policy = "ZoneOnly")]
    public async Task<IActionResult> CreateCustomer(
        CustomerRequest request)
    {
        if (current.ZoneId == null)
            return Forbid();

        var zone = await db.Zones
            .AsNoTracking()
            .FirstOrDefaultAsync(z => z.Id == current.ZoneId.Value);

        if (zone?.Status != "Active")
        {
            return BadRequest(new
            {
                message = "The zone must be active."
            });
        }

        var email = request.Email.Trim().ToLowerInvariant();

        if (await db.Users.AnyAsync(x => x.Email == email))
        {
            return Conflict(new
            {
                message = "Email already exists."
            });
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            Phone = request.Phone.Trim(),
            Role = "Consumer",
            ZoneId = current.ZoneId.Value,
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
            EmailEnabled = true,
            SmsEnabled = true
        };

        db.Users.Add(user);
        await db.SaveChangesAsync();

        try
        {
            await accounts.CreateAccountAsync(user);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync();
            return BadRequest(new { message = ex.Message });
        }

        audit.Add("Create", $"Customer: {user.Email}");

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        bool emailSent = await accounts.SendSetupEmailAsync(user);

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
                ? "Customer created and setup link sent."
                : "Customer created, but the email failed. Use Forgot Password to set a password."
        });
    }

    // Validate and save changes to the selected user.
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    public async Task<IActionResult> UpdateUser(
        int id,
        CustomerRequest request)
    {
        var user = await db.Users.FindAsync(id);

        if (user == null)
            return NotFound();

        if (!CanManage(user))
            return Forbid();

        var email = request.Email.Trim().ToLowerInvariant();

        if (await db.Users.AnyAsync(x =>
            x.Id != id && x.Email == email))
        {
            return Conflict(new
            {
                message = "Email already exists."
            });
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        user.Name = request.Name.Trim();
        user.Phone = request.Phone.Trim();

        // The email is the login name, so Identity must change with it.
        if (!string.Equals(user.Email, email,
            StringComparison.OrdinalIgnoreCase))
        {
            var account = await userManager.Users
                .FirstOrDefaultAsync(a => a.ProfileId == id);

            if (account == null)
            {
                await transaction.RollbackAsync();

                return Conflict(new
                {
                    message = "No login account is linked to this user."
                });
            }

            var emailResult =
                await userManager.SetEmailAsync(account, email);

            var nameResult = emailResult.Succeeded
                ? await userManager.SetUserNameAsync(account, email)
                : emailResult;

            if (!nameResult.Succeeded)
            {
                await transaction.RollbackAsync();

                return BadRequest(new
                {
                    message = string.Join("; ",
                        nameResult.Errors.Select(e => e.Description))
                });
            }

            user.Email = email;
        }

        // Keep the zone's displayed admin name in step with the admin.
        if (user.Role == "ZoneAdmin" && user.ZoneId.HasValue)
        {
            var zone = await db.Zones.FindAsync(user.ZoneId.Value);

            if (zone != null)
                zone.Admin = user.Name;
        }

        audit.Add("Update", $"User: {user.Email}");

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            user.Id,
            user.Name,
            user.Email,
            user.Phone,
            user.Role,
            user.ZoneId,
            user.Status
        });
    }

    // Activate or deactivate a user. Deactivating a customer also
    // deactivates their meters. Deactivated users are rejected by the JWT
    // validation on their very next request.
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    public async Task<IActionResult> UpdateUserStatus(
        int id,
        StatusRequest request)
    {
        var user = await db.Users.FindAsync(id);

        if (user == null)
            return NotFound();

        if (!CanManage(user))
            return Forbid();

        if (request.Status != "Active" &&
            request.Status != "Deactivated")
        {
            return BadRequest(new { message = "Invalid status." });
        }

        if (user.Id == current.UserId)
        {
            return BadRequest(new
            {
                message = "You cannot change your own status."
            });
        }

        if (request.Status == "Active")
        {
            var zoneActive = await db.Zones.AnyAsync(
                z => z.Id == user.ZoneId && z.Status == "Active");

            if (!zoneActive)
            {
                return BadRequest(new
                {
                    message = "The zone must be active."
                });
            }
        }

        if (user.Status == request.Status)
        {
            return Ok(new
            {
                message = "User status is unchanged.",
                affectedMeters = 0
            });
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        user.Status = request.Status;

        int affectedMeters = 0;

        if (request.Status == "Deactivated")
        {
            user.DeactivatedAt = DateTime.UtcNow;

            var meters = await db.Meters
                .Where(m => m.UserId == id && m.Status == "Active")
                .ToListAsync();

            foreach (var meter in meters)
                meter.Status = "Deactivated";

            affectedMeters = meters.Count;
        }
        else
        {
            user.DeactivatedAt = null;
        }

        audit.Add(
            request.Status == "Active" ? "Activate" : "Deactivate",
            $"User: {user.Email}");

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            message = "User status updated successfully.",
            user.Id,
            user.Status,
            affectedMeters
        });
    }
}
