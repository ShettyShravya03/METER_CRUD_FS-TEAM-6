using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Application.Services;
using MDMS.Infrastructure.Data;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/exports")]
[Authorize(Roles = "Enterprise,ZoneAdmin")]
public class ExportsController(
    MdmsDbContext db,
    CurrentUserService current) : ControllerBase
{
    [HttpGet("meters")]
    public async Task<IActionResult> ExportMeters(
        int? zoneId,
        string? status,
        string? search,
        CancellationToken cancellationToken)
    {
        if (current.IsZoneAdmin)
        {
            if (!current.ZoneId.HasValue)
                return Forbid();

            zoneId = current.ZoneId;
        }

        var query = from meter in db.Meters.AsNoTracking()
                    join owner in db.Users.AsNoTracking()
                        on meter.UserId equals owner.Id
                    join zone in db.Zones.AsNoTracking()
                        on meter.ZoneId equals zone.Id
                    select new
                    {
                        meter.MeterNumber,
                        meter.ZoneId,
                        Owner = owner.Name,
                        owner.Email,
                        Zone = zone.Name,
                        meter.Status,
                        meter.Address,
                        meter.TariffCategory,
                        meter.InstalledDate,
                        meter.LastReading
                    };

        if (zoneId.HasValue)
            query = query.Where(x => x.ZoneId == zoneId);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x =>
                x.MeterNumber.Contains(search) ||
                x.Owner.Contains(search) ||
                x.Email.Contains(search));

        var rows = await query
            .OrderBy(x => x.MeterNumber)
            .ToListAsync(cancellationToken);

        var csv = new StringBuilder();
        csv.AppendLine("Meter ID,Customer,Email,Zone,Status,Address,Tariff,Installed,Last Reading");

        foreach (var row in rows)
        {
            csv.AppendLine(string.Join(',', new[]
            {
                row.MeterNumber,
                row.Owner,
                row.Email,
                row.Zone,
                row.Status,
                row.Address,
                row.TariffCategory,
                row.InstalledDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                row.LastReading.ToString(CultureInfo.InvariantCulture)
            }.Select(CsvCell)));
        }

        var bytes = Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(csv.ToString()))
            .ToArray();

        return File(bytes, "text/csv; charset=utf-8", "mdms-meters.csv");
    }

    private static string CsvCell(string? value)
    {
        value ??= "";

        // Prevent spreadsheet formula execution after CSV export.
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
