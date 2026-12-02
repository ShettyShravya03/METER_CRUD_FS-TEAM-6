using MDMS.Application.ReadModels;

namespace MDMS.Application.Abstractions;

public interface IMdmsReadRepository
{
    Task<IReadOnlyList<ZoneSummary>> GetZonesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<MeterSummary>> GetMetersAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerSummary>> GetCustomersAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<BillSummary>> GetBillsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AlertSummary>> GetAlertsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditSummary>> GetAuditEntriesAsync(CancellationToken cancellationToken);
}
