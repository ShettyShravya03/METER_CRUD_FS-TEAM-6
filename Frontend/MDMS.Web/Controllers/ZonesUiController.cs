using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

// Same-origin endpoints behind the zone dialogs. They validate the form and
// call the Backend through the typed client (JWT attached server-side).
// The Backend allows these operations for the Enterprise Admin only.
[Authorize]
[Route("ajax/zones")]
public class ZonesUiController(MdmsClient api) : Controller
{
    [HttpGet("pincode/{pincode}")]
    [Authorize(Roles = "Enterprise")]
    public async Task<IActionResult> LookupPincode(
        string pincode, [FromServices] IHttpClientFactory clients, CancellationToken ct)
    {
        if (pincode.Length != 6 || !pincode.All(char.IsAsciiDigit))
            return BadRequest();

        var where = Uri.EscapeDataString($"pin_code='{pincode}'");
        try
        {
            using var client = clients.CreateClient("IndiaPinCodes");
            var response = await client.GetFromJsonAsync<PinExtentResponse>(
                $"query?where={where}&f=json&returnExtentOnly=true&outSR=4326", ct);

            if (response?.Error != null)
                return StatusCode(502);

            if (response?.Extent is not { Xmin: double west, Xmax: double east,
                                         Ymin: double south, Ymax: double north } ||
                west is < -180 or > 180 || east is < -180 or > 180 || west > east ||
                south is < -90 or > 90 || north is < -90 or > 90 || south > north)
            {
                return NotFound();
            }

            return Ok(new
            {
                Latitude = Math.Round((south + north) / 2, 6),
                Longitude = Math.Round((west + east) / 2, 6)
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException)
        {
            return StatusCode(502);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return StatusCode(504);
        }
    }

    private sealed record PinExtentResponse(PinExtent? Extent, System.Text.Json.JsonElement? Error);
    private sealed record PinExtent(double? Xmin, double? Xmax, double? Ymin, double? Ymax);

    // Current values for the edit dialog.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        try
        {
            var zone = await api.GetJsonAsync<ZoneDetail>($"api/zones/{id}");

            return zone == null ? NotFound() : Json(zone);
        }
        catch (HttpRequestException ex)
        {
            return StatusCode((int?)ex.StatusCode ?? 502);
        }
    }

    // How many meters and users deactivating the zone would affect.
    [HttpGet("{id:int}/impact")]
    public async Task<IActionResult> Impact(int id)
    {
        try
        {
            var impact = await api.GetJsonAsync<ZoneImpact>(
                $"api/zones/{id}/impact");

            return impact == null ? NotFound() : Json(impact);
        }
        catch (HttpRequestException ex)
        {
            return StatusCode((int?)ex.StatusCode ?? 502);
        }
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromBody] CreateZoneInput form)
    {
        if (!ModelState.IsValid)
            return Invalid();

        var (success, message) = await api.SendAsync(
            HttpMethod.Post,
            "api/zones",
            new
            {
                form.Name,
                form.Location,
                form.Pincode,
                form.Description,
                form.Latitude,
                form.Longitude,
                form.AdminName,
                form.AdminEmail,
                form.AdminPhone
            });

        return Result(success, message);
    }

    [HttpPut("{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(
        int id, [FromBody] ZoneInput form)
    {
        if (!ModelState.IsValid)
            return Invalid();

        var (success, message) = await api.SendAsync(
            HttpMethod.Put,
            $"api/zones/{id}",
            new
            {
                form.Name,
                form.Location,
                form.Pincode,
                form.Description,
                form.Latitude,
                form.Longitude
            });

        return Result(success,
            success ? "Zone updated successfully." : message);
    }

    [HttpPatch("{id:int}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(
        int id, [FromBody] StatusForm form)
    {
        if (!ModelState.IsValid)
            return Invalid();

        var (success, message) = await api.SendAsync(
            HttpMethod.Patch,
            $"api/zones/{id}/status",
            new { form.Status });

        return Result(success, message);
    }

    private IActionResult Invalid()
    {
        var errors = ModelState.Values
            .SelectMany(x => x.Errors)
            .Select(x => string.IsNullOrWhiteSpace(x.ErrorMessage)
                ? "Enter valid values."
                : x.ErrorMessage);

        return BadRequest(new { message = string.Join(" ", errors) });
    }

    private IActionResult Result(bool success, string message)
        => success
            ? Ok(new { message })
            : BadRequest(new { message });
}
