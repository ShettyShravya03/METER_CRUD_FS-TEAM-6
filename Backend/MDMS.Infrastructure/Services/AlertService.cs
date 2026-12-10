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

public class AlertService(
    MdmsDbContext db,
    CurrentUserService current,
    AuditService audit,
    PeriodReadingReader readings,
    IOptions<BillingOptions> options) : IAlertService
{
    public async Task<PagedResult<AlertDto>> ListAsync(
        string? type,
        int? zoneId,
        int? meterId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Alerts.AsNoTracking();

        var userId = current.UserId;

        // Scope comes from the authenticated identity, not from the query.
        if (current.IsEnterprise)
        {
            if (zoneId.HasValue)
                query = query.Where(a => a.ZoneId == zoneId.Value);
        }
        else if (current.IsZoneAdmin && current.ZoneId.HasValue)
        {
            var ownZone = current.ZoneId.Value;
            query = query.Where(a => a.ZoneId == ownZone);
        }
        else if (current.IsConsumer)
        {
            query = query.Where(a => db.Meters.Any(
                m => m.Id == a.MeterId && m.UserId == userId));
        }
        else
        {
            query = query.Where(a => false);
        }

        if (!string.IsNullOrWhiteSpace(type))
            query = query.Where(a => a.Type == type);

        if (meterId.HasValue)
            query = query.Where(a => a.MeterId == meterId.Value);

        var total = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(a => a.Timestamp)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var meterIds = rows.Select(a => a.MeterId).Distinct().ToList();

        var numbers = await db.Meters.AsNoTracking()
            .Where(m => meterIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.MeterNumber, ct);

        var items = rows.Select(a => new AlertDto(
            a.Id, a.ZoneId, a.MeterId,
            numbers.GetValueOrDefault(a.MeterId, ""),
            a.Type, a.Message, a.Severity, a.Status,
            a.Consumption, a.Threshold, a.PeriodStart,
            a.Timestamp)).ToList();

        return new PagedResult<AlertDto>(items, total, page, pageSize);
    }

    public async Task<ServiceResult<string>> AdvanceStatusAsync(
        int id, bool resolve, CancellationToken ct = default)
    {
        if (!current.IsEnterprise && !current.IsZoneAdmin)
            return ServiceResult<string>.Forbidden("Only administrators can update alerts.");

        var target = db.Alerts.Where(a => a.Id == id);
        if (!current.IsEnterprise)
            target = target.Where(a => a.ZoneId == current.ZoneId);

        var expected = resolve ? "Acknowledged" : "Pending";
        var next = resolve ? "Resolved" : "Acknowledged";

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var changed = await target
            .Where(a => a.Status == expected)
            .ExecuteUpdateAsync(update => update.SetProperty(a => a.Status, next), ct);

        if (changed == 0)
        {
            if (!await target.AnyAsync(ct))
                return ServiceResult<string>.NotFound("Alert not found.");

            return ServiceResult<string>.Conflict(resolve
                ? "Only acknowledged alerts can be resolved. Refresh the page for the latest status."
                : "Only pending alerts can be acknowledged. Refresh the page for the latest status.");
        }

        audit.Add(next + " Alert", $"Alert #{id}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return ServiceResult<string>.Ok(next);
    }

    public async Task<ServiceResult<AlertEvaluationDto>> EvaluateAsync(
        MeterPeriodRequest request,
        CancellationToken ct = default)
    {
        if (!(current.IsEnterprise || current.IsZoneAdmin))
            return ServiceResult<AlertEvaluationDto>.Forbidden(
                "Only administrators can evaluate alerts.");

        if (request.Year is < 2000 or > 2100 ||
            request.Month is < 1 or > 12)
            return ServiceResult<AlertEvaluationDto>.Invalid(
                "Choose a valid year and month.");

        var meter = await db.Meters.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == request.MeterId, ct);

        if (meter == null)
            return ServiceResult<AlertEvaluationDto>.NotFound(
                "Meter not found.");

        if (!current.CanAccessMeter(meter.ZoneId, meter.UserId))
            return ServiceResult<AlertEvaluationDto>.Forbidden(
                "You cannot evaluate this meter.");

        var start = new DateTime(
            request.Year, request.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var period = await readings.GetAsync(
            meter.Id, start, start.AddMonths(1), ct);

        if (period == null)
            return ServiceResult<AlertEvaluationDto>.Invalid(
                $"Meter {meter.MeterNumber} has no readings for " +
                $"{start:MMMM yyyy}.");

        decimal consumption;
        try
        {
            consumption = BillCalculator.Calculate(
                period.Opening, period.Closing, 0m).Consumption;
        }
        catch (ArgumentException ex)
        {
            return ServiceResult<AlertEvaluationDto>.Invalid(ex.Message);
        }

        var threshold = options.Value.HighConsumptionThresholdKwh;

        var created = await StageHighConsumptionAlertAsync(
            meter, consumption, start, ct);

        if (created)
        {
            audit.Add("High Consumption Alert",
                $"Meter {meter.MeterNumber}, period {start:yyyy-MM}");
            await db.SaveChangesAsync(ct);
        }

        var message = created
            ? $"Alert created: {consumption:0.##} kWh exceeds " +
              $"{threshold:0.##} kWh."
            : ConsumptionAlertRule.IsHighConsumption(consumption, threshold)
                ? "An alert already exists for this meter and period."
                : $"No alert: {consumption:0.##} kWh is within the " +
                  $"{threshold:0.##} kWh threshold.";

        return ServiceResult<AlertEvaluationDto>.Ok(
            new AlertEvaluationDto(created, consumption, threshold, message));
    }

    public async Task<bool> StageHighConsumptionAlertAsync(
        Meter meter,
        decimal consumption,
        DateTime periodStart,
        CancellationToken ct = default)
    {
        var threshold = options.Value.HighConsumptionThresholdKwh;

        if (!ConsumptionAlertRule.IsHighConsumption(consumption, threshold))
            return false;

        var exists = await db.Alerts.AnyAsync(
            a => a.MeterId == meter.Id &&
                 a.PeriodStart == periodStart &&
                 a.Type == AlertTypes.HighConsumption, ct);

        if (exists)
            return false;

        var message =
            $"High consumption on meter {meter.MeterNumber}: " +
            $"{consumption:0.##} kWh in {periodStart:MMMM yyyy} " +
            $"(threshold {threshold:0.##} kWh).";

        var now = DateTime.UtcNow;

        db.Alerts.Add(new Alert
        {
            ZoneId = meter.ZoneId,
            MeterId = meter.Id,
            Type = AlertTypes.HighConsumption,
            Message = message,
            Severity = "High",
            Status = "Pending",
            Consumption = (double)consumption,
            Threshold = (double)threshold,
            PeriodStart = periodStart,
            Timestamp = now,
            IsRead = false
        });

        // Reuse the Phase 2 notification structure: the meter owner's
        // header bell shows the alert too.
        db.Notifications.Add(new Notification
        {
            UserId = meter.UserId,
            Type = "High Consumption",
            Message = message,
            IsRead = false,
            Timestamp = now
        });

        return true;
    }
}
