using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MDMS.API.Extensions;
using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;

namespace MDMS.API.Controllers;

// Replaces the Phase 2 GET /api/alerts that lived in MonitoringController.
// Role and zone scope come from the authenticated identity inside the service.
[ApiController]
[Route("api/alerts")]
[Authorize]
public class AlertsController(IAlertService alerts) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAlerts(
        string? type,
        int? zoneId,
        int? meterId,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        return Ok(await alerts.ListAsync(
            type, zoneId, meterId, page, pageSize, ct));
    }

    [HttpPost("{id:int}/acknowledge")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    public Task<IActionResult> Acknowledge(int id, CancellationToken ct) =>
        AdvanceStatus(id, resolve: false, ct);

    [HttpPost("{id:int}/resolve")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    public Task<IActionResult> Resolve(int id, CancellationToken ct) =>
        AdvanceStatus(id, resolve: true, ct);

    private async Task<IActionResult> AdvanceStatus(int id, bool resolve, CancellationToken ct)
    {
        var result = await alerts.AdvanceStatusAsync(id, resolve, ct);
        return result.IsSuccess
            ? Ok(new { message = $"Alert {result.Value?.ToLowerInvariant()}." })
            : this.ToActionResult(result);
    }

    // Admins: check one meter/month against the threshold and save an alert.
    [HttpPost("evaluate")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    public async Task<IActionResult> Evaluate(
        [FromBody] MeterPeriodRequest request,
        CancellationToken ct)
    {
        return this.ToActionResult(
            await alerts.EvaluateAsync(request, ct));
    }
}
