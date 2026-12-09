using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MDMS.API.Extensions;
using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/billing")]
[Authorize]
public class BillingController(IBillingService billing) : ControllerBase
{
    // Generate and persist a bill for one meter and calendar month.
    // 201 created, 409 duplicate, 422 no readings, 403 outside scope.
    [HttpPost("generate")]
    public async Task<IActionResult> Generate(
        [FromBody] MeterPeriodRequest request,
        CancellationToken ct)
    {
        return this.ToActionResult(
            await billing.GenerateAsync(request, ct));
    }
}
