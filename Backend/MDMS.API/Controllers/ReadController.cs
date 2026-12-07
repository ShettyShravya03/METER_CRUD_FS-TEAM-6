using Microsoft.AspNetCore.Mvc;
using MDMS.Application.DTOs;
using MDMS.Application.Services;
using Microsoft.AspNetCore.Authorization;
using MDMS.Application.Interfaces;
namespace MDMS.API.Controllers;

[ApiController]
[Route("api")]
[Route("api/preview")]
[Authorize]
public class ReadController(
    ReadService service,
    ICurrentAccount current) : ControllerBase
{
    // Load a preview page using the requested feature and filters.
    [HttpGet("{feature}")]
    public async Task<IActionResult> List(
        string feature,
        [FromQuery] ReadFilter filter)
    {
        return await Result(feature, filter);
    }

    // Map list feature names to their detail views and pass the record ID.
    [HttpGet("{feature}/{id:int}")]
    public async Task<IActionResult> Detail(
        string feature,
        int id,
        [FromQuery] ReadFilter filter)
    {
        string page = feature switch
        {
            "zones" => "zone-detail",
            "customers" => "customer-detail",
            "meters" => "meter-detail",
            "bills" => "bill-detail",
            _ => feature
        };

        return await Result(
            page,
            filter with { Id = id });
    }

    // Load preview readings for the selected meter.
    [HttpGet("meters/{id:int}/readings")]
    public async Task<IActionResult> Readings(
        int id,
        [FromQuery] ReadFilter filter)
    {
        return await Result(
            "readings",
            filter with { Id = id });
    }

    // Translate the end-user route alias and load the dashboard.
    [HttpGet("dashboard/{role}")]
    public async Task<IActionResult> Dashboard(
        string role,
        [FromQuery] ReadFilter filter)
    {
        return await Result(
            "dashboard",
            filter with
            {
                Role = role == "end-user"
                    ? "user"
                    : role
            });
    }

    // Load preview settings for the role in the route.
    [HttpGet("settings/{role}")]
    public async Task<IActionResult> Settings(
        string role,
        [FromQuery] ReadFilter filter)
    {
        return await Result(
            "settings",
            filter with { Role = role });
    }

    // Validate the filters, then return the read model or a 404.
   private async Task<IActionResult> Result(
    string feature,
    ReadFilter filter)
{
    if (!int.TryParse(
        User.FindFirst("profile_id")?.Value,
        out int userId))
    {
        return Unauthorized();
    }

    var account = await current.GetAsync(userId);

    if (account == null)
        return Unauthorized();

    string actualRole = account.Role switch
    {
        "Enterprise" => "enterprise",

        "ZoneAdmin" => "zone",

        "Consumer" => "user",

        _ => ""
    };

    if (actualRole == "")
        return Forbid();

    if (filter.Role != actualRole)
        return Forbid();

    string[] permittedFeatures = actualRole switch
    {
        "enterprise" =>
        [
            "dashboard",
            "zones",
            "zone-detail",
            "meters",
            "meter-detail",
            "users",
            "reports",
            "alerts",
            "audit-logs",
            "settings",
            "profile",
            "notifications"
        ],

        "zone" =>
        [
            "dashboard",
            "meters",
            "meter-detail",
            "customers",
            "customer-detail",
            "reports",
            "alerts",
            "settings",
            "profile",
            "notifications"
        ],

        "user" =>
        [
            "dashboard",
            "bills",
            "bill-detail",
            "readings",
            "meters",
            "meter-detail",
            "notifications",
            "profile"
        ],

        _ => []
    };

    if (!permittedFeatures.Contains(feature))
        return Forbid();

    if (actualRole == "zone")
    {
        if (!account.ZoneId.HasValue)
            return Forbid();

        if (filter.ZoneId.HasValue &&
            filter.ZoneId != account.ZoneId)
        {
            return Forbid();
        }
    }

    if (actualRole == "user" &&
        filter.ZoneId.HasValue &&
        filter.ZoneId != account.ZoneId)
    {
        return Forbid();
    }

    if (filter.From.HasValue &&
        filter.To.HasValue &&
        filter.From > filter.To)
    {
        return BadRequest(new
        {
            message = "Invalid date range."
        });
    }

    if (filter.Year.HasValue &&
        (filter.Year < 2000 ||
         filter.Year > 2100))
    {
        return BadRequest(new
        {
            message = "Invalid year."
        });
    }

    // Replace client-supplied identity information
    // with trusted database values.

    filter = filter with
    {
        Role = actualRole,

        AuthenticatedUserId = account.UserId,

        AuthenticatedZoneId = account.ZoneId,

        ZoneId = actualRole == "enterprise"
            ? filter.ZoneId
            : account.ZoneId
    };

    var result = await service.ReadAsync(
        feature, filter);

    if (result == null)
        return NotFound();

    return Ok(result);
}
}