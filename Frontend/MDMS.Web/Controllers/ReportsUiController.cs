using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MDMS.Web.Services.ApiClient;

namespace MDMS.Web.Controllers;

/// <summary>
/// Streams PDF/CSV downloads from the Backend. The JWT is attached by the typed
/// client, so the browser never sees the token and no token appears in a URL.
/// </summary>
[Authorize]
public class ReportsUiController(MdmsClient api) : Controller
{
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    [HttpGet("/reports/consumption")]
    public Task<IActionResult> Consumption(
        string? format, string? from, string? to,
        int? meterId, int? zoneId, CancellationToken ct)
        => Download(
            "api/reports/consumption",
            new Dictionary<string, string?>
            {
                ["format"] = format,
                ["from"] = from,
                ["to"] = to,
                ["meterId"] = meterId?.ToString(),
                ["zoneId"] = zoneId?.ToString()
            },
            ct);

    [Authorize(Roles = "Enterprise")]
    [HttpGet("/reports/audit-logs")]
    public Task<IActionResult> AuditLogs(
        string? format, string? user, string? action, string? resource,
        string? status, string? from, string? to, CancellationToken ct)
        => Download(
            "api/reports/audit-logs",
            new Dictionary<string, string?>
            {
                ["format"] = format,
                ["user"] = user,
                ["action"] = action,
                ["resource"] = resource,
                ["status"] = status,
                ["from"] = from,
                ["to"] = to
            },
            ct);

    [HttpGet("/bills/{id:int}/pdf")]
    public Task<IActionResult> BillPdf(int id, CancellationToken ct)
        => Download($"api/bills/{id}/pdf", new Dictionary<string, string?>(), ct);

    private async Task<IActionResult> Download(
        string endpoint,
        Dictionary<string, string?> query,
        CancellationToken ct)
    {
        try
        {
            var url = QueryHelpers.AddQueryString(endpoint, query);
            var result = await api.DownloadFileAsync(url, ct);
            return File(result.Content, result.ContentType, result.FileName);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Forbidden)
        {
            return Redirect("/access-denied");
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized)
        {
            return Redirect("/login");
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound)
        {
            return NotFound();
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.BadRequest)
        {
            return BadRequest("The report request was not valid. Check the dates and filters.");
        }
    }
}
