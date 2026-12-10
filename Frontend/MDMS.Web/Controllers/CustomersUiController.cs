using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

// Same-origin endpoints used by the customer dialogs. They validate the form,
// then call the Backend through the typed client (JWT attached server-side).
// The Backend remains the authority on role, zone scope and business rules.
[Authorize]
[Route("ajax/customers")]
public class CustomersUiController(MdmsClient api) : Controller
{
    [HttpPost("")]
    [Authorize(Roles = "ZoneAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromBody] CustomerForm form)
    {
        if (!ModelState.IsValid)
            return Invalid();

        var result = await api.SendJsonAsync<CreatedCustomer>(
            HttpMethod.Post,
            "api/users",
            new { form.Name, form.Email, form.Phone });

        return result.Success && result.Data != null
            ? Ok(result.Data)
            : StatusCode(result.Success ? 502 : (int)result.Status,
                new { message = result.Success
                    ? "The customer was saved, but the response was incomplete. Refresh the page."
                    : result.Message });
    }

    [HttpPut("{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(
        int id, [FromBody] CustomerForm form)
    {
        if (!ModelState.IsValid)
            return Invalid();

        var (success, message) = await api.SendAsync(
            HttpMethod.Put,
            $"api/users/{id}",
            new { form.Name, form.Email, form.Phone });

        return Result(success,
            success ? "Customer updated successfully." : message);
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
            $"api/users/{id}/status",
            new { form.Status });

        return Result(success, message);
    }

    private sealed record CreatedCustomer(int Id, string Name, string Email, string Message);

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
