using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MDMS.API.Extensions;
using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/meter-commands")]
[Authorize(Roles = "Enterprise,ZoneAdmin")]
public class MeterCommandsController(
    IBulkCommandService commands) : ControllerBase
{
    // Persist a request + one command per meter, then publish to RabbitMQ.
    // 202 Accepted: processing continues asynchronously in the Worker.
    [HttpPost("bulk")]
    public async Task<IActionResult> CreateBulk(
        [FromBody] BulkCommandCreateRequest request,
        CancellationToken ct)
    {
        return this.ToActionResult(
            await commands.CreateAsync(request, ct));
    }

    [HttpGet]
    public async Task<IActionResult> ListRequests(
        int page = 1, int pageSize = 10, CancellationToken ct = default)
    {
        return Ok(await commands.ListRequestsAsync(page, pageSize, ct));
    }

    [HttpGet("{requestId:guid}")]
    public async Task<IActionResult> GetSummary(
        Guid requestId, CancellationToken ct)
    {
        return this.ToActionResult(
            await commands.GetSummaryAsync(requestId, ct));
    }

    [HttpGet("{requestId:guid}/commands")]
    public async Task<IActionResult> ListCommands(
        Guid requestId, string? status, CancellationToken ct)
    {
        return this.ToActionResult(
            await commands.ListCommandsAsync(requestId, status, ct));
    }
}
