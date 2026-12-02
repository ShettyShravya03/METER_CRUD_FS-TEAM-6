using MDMS.Application.Abstractions;
using MDMS.Application.ReadModels;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class ReadOnlyDataController(IMdmsReadRepository repository) : ControllerBase
{
    [HttpGet("meters")]
    public Task<IReadOnlyList<MeterSummary>> GetMeters(CancellationToken cancellationToken) => repository.GetMetersAsync(cancellationToken);

    [HttpGet("customers")]
    public Task<IReadOnlyList<CustomerSummary>> GetCustomers(CancellationToken cancellationToken) => repository.GetCustomersAsync(cancellationToken);

    [HttpGet("bills")]
    public Task<IReadOnlyList<BillSummary>> GetBills(CancellationToken cancellationToken) => repository.GetBillsAsync(cancellationToken);

    [HttpGet("alerts")]
    public Task<IReadOnlyList<AlertSummary>> GetAlerts(CancellationToken cancellationToken) => repository.GetAlertsAsync(cancellationToken);

    [HttpGet("audit-logs")]
    public Task<IReadOnlyList<AuditSummary>> GetAuditEntries(CancellationToken cancellationToken) => repository.GetAuditEntriesAsync(cancellationToken);
}
