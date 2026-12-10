using System.Security.Claims;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

public class AuthController(
    MdmsClient api) : Controller
{
    private IActionResult AuthView(string title)
    {
        return View(
            "~/Views/Preview/Auth.cshtml",
            title);
    }

    [AllowAnonymous]
    [HttpGet("/login")]
    public async Task<IActionResult> Login(CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true &&
            await ApiAccessToken.ReadAsync(HttpContext, cancellationToken) != null)
        {
            return Redirect(
                DashboardPath(
                    User.FindFirstValue(ClaimTypes.Role)));
        }

        return AuthView("Login");
    }

    [AllowAnonymous]
    [HttpPost("/login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        LoginFormModel model)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Error"] =
                "Enter a valid email and password.";

            return AuthView("Login");
        }

        LoginApiResponse? result;

        try
        {
            result = await api.LoginAsync(model);
        }
        catch (HttpRequestException)
        {
            ViewData["Error"] =
                "Unable to connect to the backend.";

            return AuthView("Login");
        }
        catch (TaskCanceledException)
        {
            ViewData["Error"] =
                "The backend request timed out.";

            return AuthView("Login");
        }

        if (result == null)
        {
            ViewData["Error"] =
                "Invalid credentials or inactive account.";

            return AuthView("Login");
        }

        HttpContext.Session.Clear();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier,
                result.UserId.ToString()),

            new(ClaimTypes.Name, result.Name),

            new(ClaimTypes.Role, result.Role)
        };

        if (result.ZoneId.HasValue)
        {
            claims.Add(new Claim(
                "zone_id",
                result.ZoneId.Value.ToString()));
        }

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        var properties = new AuthenticationProperties
        {
            IsPersistent = model.RememberMe,
            ExpiresUtc = new DateTimeOffset(result.ExpiresAt.ToUniversalTime())
        };
        properties.StoreTokens(new[]
        {
            new AuthenticationToken { Name = ApiAccessToken.Name, Value = result.Token }
        });

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            properties);

        return Redirect(DashboardPath(result.Role));
    }

    [AllowAnonymous]
    [HttpGet("/forgot-password")]
    public IActionResult ForgotPassword()
        => AuthView("Forgot Password");

    [AllowAnonymous]
    [HttpPost("/forgot-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordFormModel model)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Error"] = "Enter a valid email.";

            return AuthView("Forgot Password");
        }

        var result = await api.SendAsync(
            HttpMethod.Post,
            "api/auth/forgot-password",
            model);

        if (!result.Success)
        {
            ViewData["Error"] = result.Message;

            return AuthView("Forgot Password");
        }

        return Redirect("/check-email");
    }

    [AllowAnonymous]
    [HttpGet("/check-email")]
    public IActionResult CheckEmail()
        => AuthView("Check Your Email");

    [AllowAnonymous]
    [HttpGet("/reset-password/{token}")]
    public IActionResult ResetPassword(
        string token,
        string email)
    {
        ViewData["Token"] = token;
        ViewData["Email"] = email;

        return AuthView("Reset Password");
    }

    [AllowAnonymous]
    [HttpPost("/reset-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordFormModel model)
    {
        ViewData["Token"] = model.Token;
        ViewData["Email"] = model.Email;

        if (!ModelState.IsValid)
        {
            ViewData["Error"] =
                "Check the password requirements.";

            return AuthView("Reset Password");
        }

        var result = await api.SendAsync(
            HttpMethod.Post,
            "api/auth/reset-password",
            model);

        if (!result.Success)
        {
            ViewData["Error"] = result.Message;

            return AuthView("Reset Password");
        }

        HttpContext.Session.Clear();

        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);

        return Redirect("/password-updated");
    }

    [AllowAnonymous]
    [HttpGet("/password-updated")]
    public IActionResult PasswordUpdated()
        => AuthView("Password Updated");

    [Authorize]
    [HttpPost("/logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        HttpContext.Session.Clear();

        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);

        return Redirect("/login");
    }

    private static string DashboardPath(string? role)
        => role switch
        {
            "Enterprise" => "/enterprise/dashboard",

            "ZoneAdmin" => "/zone/dashboard",

            "Consumer" => "/user/dashboard",

            _ => "/access-denied"
        };
}