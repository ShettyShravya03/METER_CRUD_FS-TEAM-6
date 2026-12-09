using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MDMS.Application.Common;
using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;
using MDMS.Application.Options;
using MDMS.Application.Services;
using MDMS.Domain.Constants;
using MDMS.Domain.Entities;
using MDMS.Domain.Services;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

public class BillingService(
    MdmsDbContext db,
    CurrentUserService current,
    AuditService audit,
    IAlertService alerts,
    PeriodReadingReader readings,
    IOptions<BillingOptions> options) : IBillingService
{
    public async Task<ServiceResult<BillDto>> GenerateAsync(
        MeterPeriodRequest request,
        CancellationToken ct = default)
    {
        if (!current.IsAuthenticated)
            return ServiceResult<BillDto>.Forbidden("Not authenticated.");

        if (request.Year is < 2000 or > 2100 ||
            request.Month is < 1 or > 12)
            return ServiceResult<BillDto>.Invalid(
                "Choose a valid billing year and month.");

        var meter = await db.Meters.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == request.MeterId, ct);

        if (meter == null)
            return ServiceResult<BillDto>.NotFound("Meter not found.");

        // Role and zone come from the authenticated identity, never the body.
        if (!current.CanAccessMeter(meter.ZoneId, meter.UserId))
            return ServiceResult<BillDto>.Forbidden(
                "You cannot generate bills for this meter.");

        var start = new DateTime(
            request.Year, request.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = start.AddMonths(1);

        if (await db.Bills.AnyAsync(
                b => b.MeterId == meter.Id && b.Month == start, ct))
            return ServiceResult<BillDto>.Conflict(
                $"A bill already exists for meter {meter.MeterNumber} " +
                $"for {start:MMMM yyyy}.");

        var period = await readings.GetAsync(meter.Id, start, end, ct);

        if (period == null)
            return ServiceResult<BillDto>.Invalid(
                $"Meter {meter.MeterNumber} has no readings for " +
                $"{start:MMMM yyyy}.");

        BillCalculation calc;
        try
        {
            calc = BillCalculator.Calculate(
                period.Opening,
                period.Closing,
                options.Value.TariffPerUnit);
        }
        catch (ArgumentException ex)
        {
            return ServiceResult<BillDto>.Invalid(ex.Message);
        }

        var bill = new Bill
        {
            UserId = meter.UserId,
            MeterId = meter.Id,
            Month = start,
            OpeningReading = calc.OpeningReading,
            ClosingReading = calc.ClosingReading,
            Consumption = calc.Consumption,
            TariffPerUnit = calc.TariffPerUnit,
            Amount = calc.Amount,
            DueDate = end.AddDays(options.Value.DueDays),
            Status = BillStatuses.Unpaid,
            GeneratedAt = DateTime.UtcNow
        };

        db.Bills.Add(bill);

        // The alert (if any) commits atomically with the bill.
        await alerts.StageHighConsumptionAlertAsync(
            meter, calc.Consumption, start, ct);

        audit.Add(
            "Generate Bill",
            $"Meter {meter.MeterNumber}, period {start:yyyy-MM}");

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Lost a race with a concurrent request for the same period:
            // the unique index (MeterId, Month) rejected the second insert.
            db.ChangeTracker.Clear();

            if (await db.Bills.AnyAsync(
                    b => b.MeterId == meter.Id && b.Month == start, ct))
                return ServiceResult<BillDto>.Conflict(
                    $"A bill already exists for meter " +
                    $"{meter.MeterNumber} for {start:MMMM yyyy}.");

            throw;
        }

        var dto = (await BillMapper.ToDtosAsync(db, [bill], ct))[0];
        return ServiceResult<BillDto>.Created(dto);
    }

    public async Task<PagedResult<BillDto>> ListAsync(
        int? meterId,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = ScopedBills();

        if (meterId.HasValue)
            query = query.Where(b => b.MeterId == meterId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(b => b.Status == status);

        var total = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(b => b.Month)
            .ThenByDescending(b => b.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<BillDto>(
            await BillMapper.ToDtosAsync(db, rows, ct),
            total, page, pageSize);
    }

    public async Task<ServiceResult<BillDto>> GetAsync(
        int billId,
        CancellationToken ct = default)
    {
        // Out-of-scope bills look exactly like missing ones.
        var bill = await ScopedBills()
            .FirstOrDefaultAsync(b => b.Id == billId, ct);

        if (bill == null)
            return ServiceResult<BillDto>.NotFound("Bill not found.");

        var dto = (await BillMapper.ToDtosAsync(db, [bill], ct))[0];
        return ServiceResult<BillDto>.Ok(dto);
    }

    // Consumer: own bills. Zone Admin: bills of customers in the assigned
    // zone. Enterprise: all. Derived from the authenticated identity.
    private IQueryable<Bill> ScopedBills()
    {
        var query = db.Bills.AsNoTracking();

        var userId = current.UserId;
        var zoneId = current.ZoneId;

        if (current.IsEnterprise)
            return query;

        if (current.IsZoneAdmin && zoneId.HasValue)
            return query.Where(b => db.Users.Any(
                u => u.Id == b.UserId && u.ZoneId == zoneId.Value));

        if (current.IsConsumer)
            return query.Where(b => b.UserId == userId);

        return query.Where(b => false);
    }
}
