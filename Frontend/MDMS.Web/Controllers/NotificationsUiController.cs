using System.Net;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

// Same-origin endpoints used by the header bell and the notifications page.
// The browser never talks to the Backend or sees the JWT: these actions call
// the Backend through the typed client, which attaches the token server-side.
[Authorize]
[Route("ajax/notifications")]
public class NotificationsUiController(MdmsClient api) : Controller
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary()
    {
        try
        {
            var summary = await api.GetJsonAsync<NotificationSummary>(
                "api/notifications/summary?latest=5");

            return Json(summary ?? new NotificationSummary(0, new()));
        }
        catch (HttpRequestException ex)
            when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return Unauthorized();
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("{id:int}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id)
    {
        var (success, message) = await api.SendAsync(
            HttpMethod.Patch,
            $"api/notifications/{id}/read");

        return success
            ? Ok(new { message })
            : BadRequest(new { message });
    }

    [HttpPost("read-all")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        var (success, message) = await api.SendAsync(
            HttpMethod.Post,
            "api/notifications/read-all");

        return success
            ? Ok(new { message })
            : BadRequest(new { message });
    }
}
