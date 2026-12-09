using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MDMS.API.Extensions;
using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;

namespace MDMS.API.Controllers;

// Mock payments only. Only the bill's owner can attempt or view payments.
[ApiController]
[Route("api/bills/{billId:int}/payments")]
[Authorize]
public class PaymentsController(IPaymentService payments) : ControllerBase
{
    [HttpPost("mock")]
    public async Task<IActionResult> PayMock(
        int billId,
        [FromBody] MockPaymentRequest request,
        CancellationToken ct)
    {
        return this.ToActionResult(
            await payments.PayAsync(billId, request, ct));
    }

    [HttpGet]
    public async Task<IActionResult> List(
        int billId, CancellationToken ct)
    {
        return this.ToActionResult(
            await payments.ListAsync(billId, ct));
    }
}
