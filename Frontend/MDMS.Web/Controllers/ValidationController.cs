using Microsoft.AspNetCore.Mvc;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

[Route("preview/validate")]
public class ValidationController : Controller
{
    // Validate meter fields submitted from the preview dialog.
    [HttpPost("meter")]
    [ValidateAntiForgeryToken]
    public IActionResult Meter(
        [FromForm] MeterForm model)
    {
        // Return model validation errors or a success message.
        return ValidationResult();
    }

    // Validate zone fields submitted from the preview dialog.
    [HttpPost("zone")]
    [ValidateAntiForgeryToken]
    public IActionResult Zone(
        [FromForm] ZoneForm model)
    {
        return ValidationResult();
    }

    private IActionResult ValidationResult()
    {
        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values
                .SelectMany(x => x.Errors)
                .Select(x => string.IsNullOrEmpty(x.ErrorMessage)
                    ? "Enter a valid value."
                    : x.ErrorMessage)
                .ToList();

            return BadRequest(new
            {
                success = false,
                errors
            });
        }

        return Ok(new
        {
            success = true,

            message =
                "Validation successful. No data was saved."
        });
    }
}
