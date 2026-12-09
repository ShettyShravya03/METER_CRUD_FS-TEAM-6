using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using MDMS.Application.Services;
using MDMS.Infrastructure.Reporting;
using System.Globalization;
using MDMS.API.Extensions;
using MDMS.Application.Interfaces;
namespace MDMS.API.Controllers;

[ApiController]
[Route("api/bills")]
public class BillsController(
    MdmsDbContext db,
    CurrentUserService current,
    IBillingService billing)
    : ControllerBase
{
    // List bills within the caller's scope (Phase 3): Consumer = own bills,
    // Zone Admin = bills of customers in the assigned zone, Enterprise = all.
    [HttpGet]
    public async Task<IActionResult> GetBills(
        int? meterId,
        string? status,
        int page = 1,
        int pageSize = 10,
        CancellationToken ct = default)
    {
        return Ok(await billing.ListAsync(
            meterId, status, page, pageSize, ct));
    }

    // Return a bill (and any stored daily breakdown) when it is in scope.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetBill(
        int id, CancellationToken ct)
    {
        var result = await billing.GetAsync(id, ct);

        if (!result.IsSuccess)
            return this.ToActionResult(result);

        var days = await db.BillDays.AsNoTracking()
            .Where(x => x.BillId == id)
            .OrderBy(x => x.Date)
            .ToListAsync(ct);

        return Ok(new { bill = result.Value, days });
    }

    // Render an existing bill and its stored daily breakdown as a PDF.
    // No tariff calculation happens here: amounts come from stored records.
    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> GetBillPdf(
        int id, CancellationToken cancellationToken)
    {
        var bill = await db.Bills.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (bill == null)
            return NotFound();

        var owner = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == bill.UserId, cancellationToken);

        if (owner == null)
            return NotFound();

        // Customer: own bills. Zone Admin: customers in the assigned zone.
        // Enterprise Admin: any bill.
        var allowed =
            current.IsEnterprise ||
            (current.IsConsumer && bill.UserId == current.UserId) ||
            (current.IsZoneAdmin &&
                owner.ZoneId.HasValue &&
                current.ZoneId == owner.ZoneId);

        if (!allowed)
            return Forbid();

        var zoneName = owner.ZoneId.HasValue
            ? await db.Zones.AsNoTracking()
                .Where(z => z.Id == owner.ZoneId.Value)
                .Select(z => z.Name)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var meters = await db.Meters.AsNoTracking()
            .Where(m => m.UserId == bill.UserId)
            .OrderBy(m => m.MeterNumber)
            .Select(m => m.MeterNumber)
            .ToListAsync(cancellationToken);

        var currency = await db.EnterpriseSettings.AsNoTracking()
            .Select(s => s.Currency)
            .FirstOrDefaultAsync(cancellationToken) ?? "INR";

        var days = await db.BillDays.AsNoTracking()
            .Where(x => x.BillId == id)
            .OrderBy(x => x.Date)
            .ToListAsync(cancellationToken);

        var inv = CultureInfo.InvariantCulture;
        var report = new ReportDocument
        {
            Title = $"Electricity Bill - {bill.Month:MMMM yyyy}"
        };

        report.Context.Add(("Customer", owner.Name));
        report.Context.Add(("Email", owner.Email));
        report.Context.Add(("Zone", zoneName ?? "-"));
        report.Context.Add(("Meters", meters.Count == 0 ? "-" : string.Join(", ", meters)));
        report.Context.Add(("Billing month", bill.Month.ToString("MMMM yyyy", inv)));

        report.Summary.Add(("Bill amount", $"{currency} {bill.Amount.ToString("N2", inv)}"));
        report.Summary.Add(("Due date", bill.DueDate.ToString("yyyy-MM-dd", inv)));
        report.Summary.Add(("Status", bill.Status));
        if (bill.PaidOn.HasValue)
            report.Summary.Add(("Paid on", bill.PaidOn.Value.ToString("yyyy-MM-dd", inv)));
        report.Summary.Add(("Total consumption (kWh)",
            days.Sum(d => d.Consumption).ToString("N2", inv)));

        var table = new ReportTable
        {
            Heading = "Daily breakdown",
            Headers = ["Date", "Reading", "Consumption (kWh)", $"Cost ({currency})"],
            Widths = [3, 3, 3, 3],
            RightAligned = [1, 2, 3]
        };
        foreach (var d in days)
            table.Rows.Add([
                d.Date.ToString("yyyy-MM-dd", inv),
                d.Reading.ToString("N2", inv),
                d.Consumption.ToString("N2", inv),
                d.Cost.ToString("N2", inv)]);
        report.Tables.Add(table);

        return File(
            report.ToPdf(),
            "application/pdf",
            $"mdms-bill-{bill.Month:yyyy-MM}-{bill.Id}.pdf");
    }
}