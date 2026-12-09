using Microsoft.EntityFrameworkCore;
using MDMS.Application.DTOs;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

internal static class BillMapper
{
    public static async Task<List<BillDto>> ToDtosAsync(
        MdmsDbContext db,
        IReadOnlyCollection<Bill> bills,
        CancellationToken ct)
    {
        if (bills.Count == 0)
            return new List<BillDto>();

        var meterIds = bills
            .Where(b => b.MeterId.HasValue)
            .Select(b => b.MeterId!.Value)
            .Distinct().ToList();

        var userIds = bills
            .Select(b => b.UserId)
            .Distinct().ToList();

        var meters = await db.Meters.AsNoTracking()
            .Where(m => meterIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.MeterNumber, ct);

        var users = await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, ct);

        return bills.Select(b => new BillDto(
            b.Id,
            b.UserId,
            users.GetValueOrDefault(b.UserId, ""),
            b.MeterId,
            b.MeterId.HasValue
                ? meters.GetValueOrDefault(b.MeterId.Value)
                : null,
            b.Month,
            b.Month.AddMonths(1),
            b.OpeningReading,
            b.ClosingReading,
            b.Consumption,
            b.TariffPerUnit,
            b.Amount,
            b.DueDate,
            b.Status,
            b.PaidOn,
            b.GeneratedAt)).ToList();
    }
}
