using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using System.Net;

namespace MDMS.Web.Controllers;

public class PreviewController(
    MdmsClient api) : Controller
{
    // Send visitors to the preview sign-in screen.
    [HttpGet("/")]
    public IActionResult Home()
        => Redirect("/login");

    // Render the shared authentication screen for the current step.
    private IActionResult Auth(string title)
    {
        return View("Auth", title);
    }

    // Render the utility page and preserve the HTTP error status.
    [HttpGet("/error/{code:int}")]
    public IActionResult ErrorPage(int code)
    {
        Response.StatusCode = code;

        return View("Utility", code == 404
            ? "404 - Page Not Found"
            : $"{code} - Server Error");
    }

    // Render the maintenance screen.
    [HttpGet("/maintenance")]
    public IActionResult Maintenance()
        => View("Utility", "Maintenance");

    // Render the access denied screen.
    [HttpGet("/access-denied")]
    public IActionResult AccessDenied()
        => View("Utility", "Access Denied");

    // Load the requested role and feature page with its data and lookup lists.
    [Authorize]
    [HttpGet("/{role}/{feature}/{id:int?}")]
    public async Task<IActionResult> Page(
        string role,
        string feature,
        int? id,
        string? search,
        string? status,
        string? range,
        int? zoneId,
        int? meterId,
        string? from,
        string? to,
        string? severity,
        string? userType,
        string? auditUser,
        int? year,
        CancellationToken cancellationToken)
    {
        if (await ApiAccessToken.ReadAsync(HttpContext, cancellationToken) == null)
{
    await HttpContext.SignOutAsync(
        CookieAuthenticationDefaults.AuthenticationScheme);

    return Redirect("/login");
}

var authenticatedRole =
    User.FindFirstValue(ClaimTypes.Role);

var permittedRole = authenticatedRole switch
{
    "Enterprise" => "enterprise",

    "ZoneAdmin" => "zone",

    "Consumer" => "user",

    _ => ""
};

if (role != permittedRole)
{
    return Redirect("/access-denied");
}
        if (role is not ("user" or "zone" or "enterprise"))
            return NotFound();

        // Limit each preview role to its supported features.
        string[] allowed = role switch
        {
            "user" => new[]
            {
                "dashboard", "bills", "meter-data",
                "alerts", "profile"
            },

            "zone" => new[]
            {
                "dashboard", "meters", "customers",
                "reports", "alerts", "settings", "profile"
            },

            _ => new[]
            {
                "dashboard", "zones", "meters", "users",
                "reports", "alerts", "audit-logs",
                "settings", "profile"
            }
        };

        if (!allowed.Contains(feature))
            return NotFound();

        string title = feature switch
        {
            "dashboard" => "Dashboard",
            "bills" => id.HasValue
                ? "Bill Details"
                : "Bills & Payments",

            "meter-data" => "Meter Data",

            "meters" => id.HasValue
                ? "Meter Details"
                : "Meter Management",

            "customers" => id.HasValue
                ? "Customer Details"
                : "User Management",

            "zones" => id.HasValue
                ? "Zone Details"
                : "Zone Management",

            "users" => "User & Role Management",
            "reports" => "Reports & Analytics",
            "alerts" => "Alerts & Notifications",
            "audit-logs" => "Audit Logs",
            "settings" => "Settings",
            "profile" => "Profile & Settings",
            _ => feature
        };

        // Use explicit read routes for features whose UI and API names differ.
        string endpoint = feature switch
        {
            "dashboard" => $"api/preview/dashboard/{role}",
            "settings" => $"api/preview/settings/{role}",
            "meter-data" => "api/preview/readings",
            "alerts" when role == "user"
                => "api/preview/notifications",
            _ => $"api/preview/{feature}"
        };

        if (id.HasValue &&
            feature is "meters" or "zones"
                or "customers" or "bills")
        {
            endpoint += $"/{id}";
        }

        if (feature == "users" &&
            string.IsNullOrWhiteSpace(userType))
        {
            userType = "Admins";
        }

        endpoint = QueryHelpers.AddQueryString(
            endpoint,
            new Dictionary<string, string?>
            {
                ["role"] = role,
                ["search"] = search,
                ["status"] = status,
                ["range"] = range,
                ["zoneId"] = zoneId?.ToString(),
                ["meterId"] = meterId?.ToString(),
                ["from"] = from,
                ["to"] = to,
                ["severity"] = severity,
                ["userType"] = userType,
                ["auditUser"] = auditUser,
                ["year"] = year?.ToString(),
            });

        var model = new PageModel
        {
            Role = role,
            Feature = feature,
            Title = title
        };

        try
        {
            model.Data = await api.GetAsync(
                endpoint,
                cancellationToken);
            if (role == "enterprise" && feature == "dashboard" && model.Data is { } dashboardData)
            {
                var index = dashboardData.Stats.FindIndex(stat =>
                    stat.Label == "Critical alerts" && stat.Breakdown is not { Count: > 0 });

                if (index >= 0)
                {
                    // Older API builds return only the total on the dashboard.
                    // The alerts endpoint returns the full filtered list.
                    var alerts = await api.GetAsync(
                        "api/preview/alerts?role=enterprise&severity=Critical", cancellationToken);

                    if (alerts != null)
                    {
                        var resolved = alerts.Rows.Count(row =>
                            row.Fields.GetValueOrDefault("Status") == "Resolved");

                        dashboardData.Stats[index] = dashboardData.Stats[index] with
                        {
                            Breakdown = new Dictionary<string, int>
                            {
                                ["Pending"] = alerts.Rows.Count - resolved,
                                ["Resolved"] = resolved
                            }
                        };
                    }
                }
            }

            model.Id = id;
model.IsDetail = id.HasValue;

// Load lookup rows for filter dropdowns and related records.
if (role == "enterprise")
{
    var zoneData = await api.GetAsync(
        "api/preview/zones",
        cancellationToken);

    model.Zones = zoneData?.Rows ?? new();
}

if (feature == "reports" ||
    feature == "meters" ||
    feature == "meter-data")
{
    var meterData = await api.GetAsync(
        $"api/preview/meters?role={role}",
        cancellationToken);

    model.Meters = meterData?.Rows ?? new();
}

if (feature == "audit-logs")
{
    var userData = await api.GetAsync(
        "api/preview/users",
        cancellationToken);

    model.Users = userData?.Rows ?? new();
}

if (feature == "zones" && id.HasValue)
{
    var userData = await api.GetAsync(
        $"api/preview/users?zoneId={id.Value}",
        cancellationToken);

    model.RelatedUsers =
        userData?.Rows ?? new();
}
        }
        catch (HttpRequestException ex)
    when (ex.StatusCode == HttpStatusCode.Unauthorized)
{
    HttpContext.Session.Clear();

    await HttpContext.SignOutAsync(
        CookieAuthenticationDefaults.AuthenticationScheme);

    return Redirect("/login");
}
catch (HttpRequestException ex)
    when (ex.StatusCode == HttpStatusCode.Forbidden)
{
    return Redirect("/access-denied");
}
        catch (HttpRequestException ex)
            when (ex.StatusCode ==
                System.Net.HttpStatusCode.NotFound)
        {
            return NotFound();
        }
        catch (HttpRequestException)
        {
            model.Error =
                "Unable to connect to the Backend API.";
        }
        catch (TaskCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            model.Error =
                "The Backend API request timed out.";
        }

        ViewData["Role"] = role;
        ViewData["Feature"] = feature;

        return View("Page", model);
    }
}