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
