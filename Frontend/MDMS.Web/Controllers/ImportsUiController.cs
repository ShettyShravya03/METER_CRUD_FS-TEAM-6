using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Services.ApiClient;

namespace MDMS.Web.Controllers;

[Authorize(Roles = "ZoneAdmin")]
[Route("ajax/imports")]
public class ImportsUiController(MdmsClient api) : Controller
{
    [HttpPost("{kind}/{operation}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(
        string kind,
        string operation,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (kind is not ("customers" or "meters") ||
            operation is not ("preview" or "commit"))
            return NotFound();

        if (file == null || file.Length == 0)
            return BadRequest(new { message = "Choose a CSV file." });

        var result = await api.UploadCsvAsync(
            $"api/imports/{kind}/{operation}", file, cancellationToken);

        return new ContentResult
        {
            StatusCode = (int)result.Status,
            ContentType = "application/json",
            Content = result.Body
        };
    }
}
