using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

// Shared helpers for the Phase 3 pages. The browser never talks to the
// Backend, PostgreSQL or RabbitMQ: every call goes through MdmsClient, which
// attaches the JWT server-side. The Backend decides role, zone and ownership.
public abstract class Phase3Controller(MdmsClient api) : Controller
{
    protected MdmsClient Api { get; } = api;

    protected string ApiRole =>
        User.FindFirstValue(ClaimTypes.Role) ?? "";

    protected bool IsConsumer => ApiRole == "Consumer";
    protected bool IsAdmin => ApiRole is "Enterprise" or "ZoneAdmin";

    // Layout menu key: "user", "zone" or "enterprise".
    protected string RoleKey => ApiRole switch
    {
        "Enterprise" => "enterprise",
        "ZoneAdmin" => "zone",
        "Consumer" => "user",
        _ => ""
    };

    // Highlights the menu entry (feature is the menu key, e.g. "/billing").
    protected void Shell(string feature)
    {
        ViewData["Role"] = RoleKey;
        ViewData["Feature"] = feature;
    }

    protected void Flash(string message, bool success)
    {
        TempData["Flash"] = message;
        TempData["FlashType"] = success ? "success" : "error";
    }

    // 401 -> sign in again, 403 -> access denied, 404 -> not found.
    // Anything else returns null so the caller can show an inline error.
    protected async Task<IActionResult?> HandleStatusAsync(
        HttpStatusCode? status)
    {
        switch (status)
        {
            case HttpStatusCode.Unauthorized:
                HttpContext.Session.Clear();
                await HttpContext.SignOutAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme);
                return Redirect("/login");

            case HttpStatusCode.Forbidden:
                return Redirect("/access-denied");

            case HttpStatusCode.NotFound:
                return NotFound();

            default:
                return null;
        }
    }

    protected async Task<List<MeterOption>> LoadMetersAsync()
    {
        var meters = await Api.GetJsonAsync<Paged<MeterOption>>(
            "api/meters?pageSize=100&sortBy=meterNumber");

        return meters?.Items ?? new List<MeterOption>();
    }

    protected const string ApiDown = "Unable to reach the Backend API.";
}
