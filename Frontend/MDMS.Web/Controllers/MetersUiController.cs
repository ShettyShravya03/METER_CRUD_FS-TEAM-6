using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

// Same-origin endpoints behind the meter dialogs. They validate the form and
// call the Backend through the typed client (JWT attached server-side).
// The Backend decides role, zone scope and ownership.
[Authorize]
[Route("ajax/meters")]
public class MetersUiController(MdmsClient api) : Controller
{
    // Active customers of the signed-in Zone Admin's zone, for the owner list.
    [HttpGet("customers")]
    public async Task<IActionResult> Customers()
    {
        try
        {
            var users = await api.GetJsonAsync<List<CustomerOption>>("api/users")
                ?? new List<CustomerOption>();

            return Json(users
                .Where(x => x.Status == "Active")
                .OrderBy(x => x.Name));
        }
        catch (HttpRequestException ex)
        {
            return StatusCode((int?)ex.StatusCode ?? 502);
        }
    }

    // Current values for the edit dialog.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        try
        {
            var meter = await api.GetJsonAsync<MeterDetail>($"api/meters/{id}");

            return meter == null ? NotFound() : Json(meter);
        }
        catch (HttpRequestException ex)
        {
            return StatusCode((int?)ex.StatusCode ?? 502);
        }
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromBody] MeterInput form)
    {
        if (!ModelState.IsValid)
            return Invalid();

        var (success, message) = await api.SendAsync(
            HttpMethod.Post, "api/meters", Payload(form));

        return Result(success, message);
    }

    [HttpPut("{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(
        int id, [FromBody] MeterInput form)
    {
        if (!ModelState.IsValid)
            return Invalid();

        var (success, message) = await api.SendAsync(
            HttpMethod.Put, $"api/meters/{id}", Payload(form));

        return Result(success, message);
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
            $"api/meters/{id}/status",
            new { form.Status });

        return Result(success, message);
    }

    [HttpPost("bulk-deactivate")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkDeactivate(
        [FromBody] BulkIdsForm form)
    {
        if (!ModelState.IsValid)
            return Invalid();

        var (success, message) = await api.SendAsync(
            HttpMethod.Post,
            "api/meters/bulk-deactivate",
            new { Ids = form.Ids.Distinct().ToArray() });

        return Result(success, message);
    }

    private static object Payload(MeterInput form) => new
    {
        form.MeterNumber,
        form.UserId,
        form.Address,
        form.TariffCategory
    };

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
