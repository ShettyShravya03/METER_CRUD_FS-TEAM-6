using Microsoft.AspNetCore.Mvc;
using MDMS.Application.DTOs;
using MDMS.Application.Services;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api")]
[Route("api/preview")]
public class ReadController(
    ReadService service) : ControllerBase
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
        // Reject invalid inputs before querying the preview repository.
        if (filter.From.HasValue &&
            filter.To.HasValue &&
            filter.From.Value > filter.To.Value)
        {
            return BadRequest(new
            {
                message = "Invalid date range."
            });
        }

        if (filter.Year.HasValue &&
            (filter.Year.Value < 2000 ||
             filter.Year.Value > 2100))
        {
            return BadRequest(new
            {
                message = "Invalid year."
            });
        }

        if (filter.Role is not
            ("user" or "zone" or "enterprise"))
        {
            return BadRequest(new
            {
                message = "Invalid development role."
            });
        }

        var result = await service.ReadAsync(
            feature, filter);

        if (result == null)
            return NotFound();

        return Ok(result);
    }
}