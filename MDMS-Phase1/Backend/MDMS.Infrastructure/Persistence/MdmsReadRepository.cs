using MDMS.Application.Abstractions;
using MDMS.Application.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Persistence;

public sealed class MdmsReadRepository(MdmsDbContext db) : IMdmsReadRepository
{
    public async Task<IReadOnlyList<ZoneSummary>> GetZonesAsync(CancellationToken cancellationToken) =>
        await db.Zones.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new ZoneSummary(x.Id, x.Name, x.Location, x.Pincode, x.Status.ToString(), x.Admin == null ? null : x.Admin.Name, x.Users.Count(u => u.Role == MDMS.Domain.Entities.UserRole.Customer), x.Meters.Count))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MeterSummary>> GetMetersAsync(CancellationToken cancellationToken) =>
        await db.Meters.AsNoTracking().OrderBy(x => x.SerialNumber)
            .Select(x => new MeterSummary(x.Id, x.SerialNumber, x.Owner.Name, x.Zone.Name, x.Status.ToString(), x.TariffCategory, x.InstalledOn,
                x.Readings.OrderByDescending(r => r.RecordedAt).Select(r => (decimal?)r.Value).FirstOrDefault()))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CustomerSummary>> GetCustomersAsync(CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(x => x.Role == MDMS.Domain.Entities.UserRole.Customer).OrderBy(x => x.Name)
            .Select(x => new CustomerSummary(x.Id, x.Name, x.Email, x.Phone, x.Zone == null ? "Unassigned" : x.Zone.Name, x.Status.ToString(), db.Meters.Count(m => m.OwnerId == x.Id)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<BillSummary>> GetBillsAsync(CancellationToken cancellationToken) =>
        await db.Bills.AsNoTracking().OrderByDescending(x => x.PeriodStart).ThenBy(x => x.Customer.Name)
            .Select(x => new BillSummary(x.Id, x.Customer.Name, x.Meter.SerialNumber, x.PeriodStart, x.PeriodEnd, x.Amount, x.DueDate, x.Status.ToString()))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AlertSummary>> GetAlertsAsync(CancellationToken cancellationToken) =>
        await db.Alerts.AsNoTracking().OrderByDescending(x => x.CreatedAt)
            .Select(x => new AlertSummary(x.Id, x.Title, x.Message, x.Severity.ToString(), x.Status.ToString(), x.Zone == null ? null : x.Zone.Name,
                x.Customer == null ? null : x.Customer.Name, x.CreatedAt))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AuditSummary>> GetAuditEntriesAsync(CancellationToken cancellationToken) =>
        await db.AuditLogs.AsNoTracking().OrderByDescending(x => x.CreatedAt)
            .Select(x => new AuditSummary(x.Id, x.Actor == null ? null : x.Actor.Name, x.Action, x.Resource, x.Details, x.CreatedAt))
            .ToListAsync(cancellationToken);
}
