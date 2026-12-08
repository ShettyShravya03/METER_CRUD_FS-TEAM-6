using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Application.Services;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Services;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/imports")]
[Authorize(Policy = "ZoneOnly")]
public class ImportsController(
    MdmsDbContext db,
    CurrentUserService current,
    AccountSetupService accounts,
    AuditService audit) : ControllerBase
{
    private const int MaxRows = 500;
    private const long MaxBytes = 2 * 1024 * 1024;
    private const long MaxRequestBytes = MaxBytes + 64 * 1024;

    [HttpPost("customers/preview")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> PreviewCustomers(IFormFile file)
        => await Preview(file, "customers");

    [HttpPost("meters/preview")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> PreviewMeters(IFormFile file)
        => await Preview(file, "meters");

    [HttpPost("customers/commit")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> CommitCustomers(IFormFile file)
    {
        if (!await HasActiveZone()) return Forbid();
        var parsed = await Parse(file, "customers");
        if (parsed.Error != null) return BadRequest(new { message = parsed.Error });

        var validation = await ValidateCustomers(parsed.Rows);
        if (validation.Any(x => x.Errors.Count > 0))
            return BadRequest(new { message = "Import was not committed. Fix every invalid row and preview the file again.", rows = validation });

        var zoneId = current.ZoneId!.Value;
        var created = new List<User>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            foreach (var row in parsed.Rows)
            {
                var user = new User
                {
                    Name = row.Values[0].Trim(),
                    Email = row.Values[1].Trim().ToLowerInvariant(),
                    Phone = row.Values[2].Trim(),
                    Role = "Consumer",
                    ZoneId = zoneId,
                    Status = "Active",
                    CreatedAt = DateTime.UtcNow,
                    EmailEnabled = true,
                    SmsEnabled = true
                };
                db.Users.Add(user);
                await db.SaveChangesAsync();
                await accounts.CreateAccountAsync(user);
                created.Add(user);
                audit.Add("Import", $"Customer: {user.Email}");
            }

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync();
            return Conflict(new { message = $"Import was not committed: {ex.Message}" });
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            return Conflict(new { message = "Import was not committed because a record conflicts with data saved by another request. Preview again." });
        }

        var emailResults = new List<bool>();
        foreach (var user in created)
            emailResults.Add(await accounts.SendSetupEmailAsync(user));

        return Ok(new
        {
            imported = created.Count,
            setupEmailsSent = emailResults.Count(x => x),
            message = $"Imported {created.Count} customers. Setup emails sent to {emailResults.Count(x => x)}."
        });
    }

    [HttpPost("meters/commit")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> CommitMeters(IFormFile file)
    {
        if (!await HasActiveZone()) return Forbid();
        var parsed = await Parse(file, "meters");
        if (parsed.Error != null) return BadRequest(new { message = parsed.Error });

        var validation = await ValidateMeters(parsed.Rows);
        if (validation.Any(x => x.Errors.Count > 0))
            return BadRequest(new { message = "Import was not committed. Fix every invalid row and preview the file again.", rows = validation });

        var zoneId = current.ZoneId!.Value;
        var owners = await db.Users.Where(u => u.ZoneId == zoneId && u.Role == "Consumer")
            .ToDictionaryAsync(u => u.Email.ToLower());
        await using var transaction = await db.Database.BeginTransactionAsync();
        foreach (var row in parsed.Rows)
        {
            var meter = new Meter
            {
                MeterNumber = row.Values[0].Trim(),
                UserId = owners[row.Values[1].Trim().ToLowerInvariant()].Id,
                ZoneId = zoneId,
                Address = row.Values[2].Trim(),
                TariffCategory = row.Values[3].Trim(),
                Status = "Active",
                InstalledDate = DateTime.UtcNow,
                LastReading = 0
            };
            db.Meters.Add(meter);
            audit.Add("Import", $"Meter: {meter.MeterNumber}");
        }
        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            return Conflict(new { message = "Import was not committed because a record conflicts with data saved by another request. Preview again." });
        }

        return Ok(new { imported = parsed.Rows.Count, message = $"Imported {parsed.Rows.Count} meters." });
    }

    private async Task<IActionResult> Preview(IFormFile file, string kind)
    {
        if (!await HasActiveZone()) return Forbid();
        var parsed = await Parse(file, kind);
        if (parsed.Error != null) return BadRequest(new { message = parsed.Error });
        var rows = kind == "customers"
            ? await ValidateCustomers(parsed.Rows)
            : await ValidateMeters(parsed.Rows);
        return Ok(new
        {
            total = rows.Count,
            valid = rows.Count(x => x.Errors.Count == 0),
            invalid = rows.Count(x => x.Errors.Count > 0),
            commitPolicy = "AllOrNothing",
            rows
        });
    }

    private async Task<bool> HasActiveZone()
    {
        if (!current.ZoneId.HasValue) return false;
        return await db.Zones.AnyAsync(z =>
            z.Id == current.ZoneId.Value && z.Status == "Active");
    }

    private async Task<List<ImportRowResult>> ValidateCustomers(List<CsvRow> rows)
    {
        var existing = await db.Users.Select(u => u.Email.ToLower()).ToListAsync();
        var seen = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        var output = new List<ImportRowResult>();
        foreach (var row in rows)
        {
            var errors = new List<string>();
            var name = row.Values.ElementAtOrDefault(0)?.Trim() ?? "";
            var email = row.Values.ElementAtOrDefault(1)?.Trim() ?? "";
            var phone = row.Values.ElementAtOrDefault(2)?.Trim() ?? "";
            if (name.Length is < 2 or > 100) errors.Add("Name must be 2 to 100 characters.");
            if (!System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email) errors.Add("Email is invalid.");
            else if (!seen.Add(email)) errors.Add("Email is duplicated in the file or already exists.");
            if (phone.Length != 10 || phone.Any(c => !char.IsAsciiDigit(c))) errors.Add("Phone must contain exactly 10 digits.");
            output.Add(new(row.Line, new[] { name, email, phone }, errors));
        }
        return output;
    }

    private async Task<List<ImportRowResult>> ValidateMeters(List<CsvRow> rows)
    {
        var zoneId = current.ZoneId!.Value;
        var customers = await db.Users.Where(u => u.ZoneId == zoneId && u.Role == "Consumer" && u.Status == "Active")
            .Select(u => u.Email.ToLower()).ToListAsync();
        var meterNumbers = await db.Meters.Select(m => m.MeterNumber.ToLower()).ToListAsync();
        var seenMeters = new HashSet<string>(meterNumbers, StringComparer.OrdinalIgnoreCase);
        var output = new List<ImportRowResult>();
        foreach (var row in rows)
        {
            var errors = new List<string>();
            var meter = row.Values.ElementAtOrDefault(0)?.Trim() ?? "";
            var email = row.Values.ElementAtOrDefault(1)?.Trim() ?? "";
            var address = row.Values.ElementAtOrDefault(2)?.Trim() ?? "";
            var tariff = row.Values.ElementAtOrDefault(3)?.Trim() ?? "";
            if (meter.Length is < 1 or > 100) errors.Add("Meter ID is required and must be at most 100 characters.");
            else if (!seenMeters.Add(meter)) errors.Add("Meter ID is duplicated in the file or already exists.");
            if (!customers.Contains(email, StringComparer.OrdinalIgnoreCase)) errors.Add("Customer email is not an active customer in your zone.");
            if (address.Length is < 1 or > 300) errors.Add("Address is required and must be at most 300 characters.");
            if (tariff.Length is < 1 or > 100) errors.Add("Tariff is required and must be at most 100 characters.");
            output.Add(new(row.Line, new[] { meter, email, address, tariff }, errors));
        }
        return output;
    }

    private static async Task<ParsedCsv> Parse(IFormFile file, string kind)
    {
        if (file == null || file.Length == 0) return ParsedCsv.Fail("Upload a non-empty CSV file.");
        if (file.Length > MaxBytes) return ParsedCsv.Fail("CSV file must be 2 MB or smaller.");
        var expectedHeaders = kind == "customers"
            ? new[] { "name", "email", "phone" }
            : new[] { "meterid", "customeremail", "address", "tariff" };
        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, true);
        var headerLine = await reader.ReadLineAsync();
        if (headerLine == null || !TryParseLine(headerLine, out var headers) ||
            !headers.Select(NormalizeHeader).SequenceEqual(expectedHeaders))
            return ParsedCsv.Fail($"CSV headers must be: {string.Join(",", expectedHeaders)}.");
        var rows = new List<CsvRow>();
        var line = 1;
        while (await reader.ReadLineAsync() is { } text)
        {
            line++;
            if (string.IsNullOrWhiteSpace(text)) continue;
            if (!TryParseLine(text, out var values) || values.Count != expectedHeaders.Length)
                return ParsedCsv.Fail($"CSV row {line} is malformed or has the wrong number of columns.");
            rows.Add(new(line, values));
            if (rows.Count > MaxRows) return ParsedCsv.Fail($"A maximum of {MaxRows} data rows is allowed.");
        }
        if (rows.Count == 0) return ParsedCsv.Fail("CSV contains no data rows.");
        return new(rows, null);
    }

    private static string NormalizeHeader(string header)
        => new(header.Where(char.IsAsciiLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static bool TryParseLine(string input, out List<string> fields)
    {
        fields = new();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < input.Length; i++)
        {
            var ch = input[i];
            if (ch == '"')
            {
                if (quoted && i + 1 < input.Length && input[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = !quoted;
            }
            else if (ch == ',' && !quoted) { fields.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(ch);
        }
        if (quoted) return false;
        fields.Add(cell.ToString());
        return true;
    }

    private record CsvRow(int Line, List<string> Values);
    private record ImportRowResult(int Line, string[] Values, List<string> Errors);
    private record ParsedCsv(List<CsvRow> Rows, string? Error)
    {
        public static ParsedCsv Fail(string error) => new(new(), error);
    }
}
