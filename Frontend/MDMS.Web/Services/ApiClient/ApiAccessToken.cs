using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace MDMS.Web.Services.ApiClient;

internal static class ApiAccessToken
{
    public const string Name = "access_token";

    public static async Task<string?> ReadAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var token = await context.GetTokenAsync(CookieAuthenticationDefaults.AuthenticationScheme, Name);
        if (!string.IsNullOrWhiteSpace(token))
            return token;

        // Keep existing logins usable until their original session expires.
        if (context.User.Identity?.IsAuthenticated != true)
            return null;

        await context.Session.LoadAsync(cancellationToken);
        return context.Session.GetString("MDMS.Jwt");
    }
}
