using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MDMS.Web.Services.ApiClient;

namespace MDMS.Web.Controllers;

[Authorize(Roles = "Enterprise,ZoneAdmin")]
public class ExportsUiController(MdmsClient api) : Controller
{
    [HttpGet("/exports/meters")]
    public async Task<IActionResult> Meters(
        int? zoneId,
        string? status,
        string? search,
        CancellationToken cancellationToken)
    {
        var endpoint = QueryHelpers.AddQueryString(
            "api/exports/meters",
            new Dictionary<string, string?>
            {
                ["zoneId"] = zoneId?.ToString(),
                ["status"] = status,
                ["search"] = search
            });

        var content = await api.DownloadAsync(endpoint, cancellationToken);
        return File(content, "text/csv; charset=utf-8", "mdms-meters.csv");
    }
}
