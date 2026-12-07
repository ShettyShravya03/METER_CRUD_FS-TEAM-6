using System.Text;
using MDMS.Application.Interfaces;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Services;

/// <summary>
/// Provisions Identity accounts for admin-created users. No password is ever
/// generated, stored or emailed: the person receives a single-use,
/// time-limited setup link and chooses their own password.
/// </summary>
public class AccountSetupService(
    UserManager<ApplicationUser> users,
    IEmailService email,
    IConfiguration config,
    ILogger<AccountSetupService> logger)
{
    // Creates the passwordless Identity account for an already-saved profile.
    // Uses the same scoped DbContext, so it joins the caller's transaction.
    public async Task CreateAccountAsync(User profile)
    {
        var account = new ApplicationUser
        {
            UserName = profile.Email,
            Email = profile.Email,
            EmailConfirmed = true,
            ProfileId = profile.Id,
            LockoutEnabled = true
        };

        var created = await users.CreateAsync(account);

        if (!created.Succeeded)
            throw new InvalidOperationException(Describe(created));

        var role = await users.AddToRoleAsync(account, profile.Role);

        if (!role.Succeeded)
            throw new InvalidOperationException(Describe(role));
    }

    // Emails the setup link. Returns false (never throws) if delivery fails,
    // so the caller can tell the admin to use "Forgot password" instead.
    public async Task<bool> SendSetupEmailAsync(User profile)
    {
        try
        {
            var account = await users.Users.FirstOrDefaultAsync(
                x => x.ProfileId == profile.Id);

            if (account == null)
                return false;

            var token = await users
                .GeneratePasswordResetTokenAsync(account);

            var encoded = WebEncoders.Base64UrlEncode(
                Encoding.UTF8.GetBytes(token));

            var baseUrl = (config["Frontend:BaseUrl"]
                ?? throw new InvalidOperationException(
                    "Frontend:BaseUrl is not configured."))
                .TrimEnd('/');

            var link = QueryHelpers.AddQueryString(
                $"{baseUrl}/reset-password/{encoded}",
                "email",
                account.Email!);

            await email.SendAsync(
                account.Email!,
                "Set up your MDMS account",
                $"""
                Hello {profile.Name},

                An MDMS account has been created for you.
                Open the link below to choose your password:

                {link}

                This link is single-use and expires shortly.
                If it has expired, use "Forgot password" on the login page.
                """);

            return true;
        }
        catch (Exception)
        {
            // Never log the link, token or email body.
            logger.LogWarning(
                "MDMS account setup email failed for profile {ProfileId}.",
                profile.Id);

            return false;
        }
    }

    private static string Describe(IdentityResult result) =>
        string.Join("; ", result.Errors.Select(e => e.Description));
}
