
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

public class AuthService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    MdmsDbContext db,
    IConfiguration config,
    IEmailService email,
    ILogger<AuthService> logger)
    : IAuthService
{
    // LOGIN
    public async Task<LoginResponse?> LoginAsync(
        LoginRequest request)
    {
        var account = await users.FindByEmailAsync(
            request.Email.Trim());

        if (account == null)
            return null;

        var profile = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == account.ProfileId);

        if (profile == null ||
            profile.Status != "Active")
        {
            return null;
        }

        if (profile.ZoneId.HasValue)
        {
            var zoneActive = await db.Zones.AnyAsync(
                x => x.Id == profile.ZoneId.Value &&
                     x.Status == "Active");

            if (!zoneActive)
                return null;
        }

        var result = await signIn.CheckPasswordSignInAsync(
            account,
            request.Password,
            lockoutOnFailure: true);

        if (!result.Succeeded)
            return null;

        var roles = await users.GetRolesAsync(account);

        if (!roles.Contains(profile.Role))
            return null;

        var expiry = DateTime.UtcNow.AddMinutes(
            int.Parse(config["Jwt:ExpiryMinutes"] ?? "30"));

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, account.Id),

            new(JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString()),

            new(ClaimTypes.Role, profile.Role),

            new("profile_id", profile.Id.ToString()),

            new("security_stamp",
                account.SecurityStamp ?? "")
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(
                config["Jwt:Key"]!));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: expiry,
            signingCredentials: credentials);

        return new LoginResponse(
            new JwtSecurityTokenHandler()
                .WriteToken(token),

            profile.Id,
            profile.Name,
            profile.Role,
            profile.ZoneId,
            expiry);
    }

    // FORGOT PASSWORD
    public async Task ForgotPasswordAsync(
        ForgotPasswordRequest request)
    {
        var account = await users.FindByEmailAsync(
            request.Email.Trim());

        if (account == null)
        {
            logger.LogWarning(
                "Forgot password: account not found.");
            return;
        }

        var active = await db.Users.AnyAsync(
            x => x.Id == account.ProfileId &&
                 x.Status == "Active");

        if (!active)
        {
            logger.LogWarning(
                "Forgot password: account profile is inactive.");
            return;
        }

        logger.LogInformation(
            "Forgot password: active account found. Generating reset token.");

        var token = await users.GeneratePasswordResetTokenAsync(
            account);

        var encodedToken = WebEncoders.Base64UrlEncode(
            Encoding.UTF8.GetBytes(token));

        var baseUrl = config["Frontend:BaseUrl"]!
            .TrimEnd('/');

        var link = QueryHelpers.AddQueryString(
            $"{baseUrl}/reset-password/{encodedToken}",
            "email",
            account.Email!);

        try
        {
            await email.SendAsync(
                account.Email!,
                "MDMS Password Reset",
                $"""
                A password reset was requested.

                Open the following link to reset your password:

                {link}

                This link expires in 30 minutes.

                If you did not request this, ignore this email.
                """);

            logger.LogInformation(
                "MDMS password reset email sent successfully.");
        }
        catch (Exception ex)
        {
            // Never log the email body or reset token.
            logger.LogError(
                ex,
                "MDMS password reset email delivery failed.");
        }
    }

    // RESET PASSWORD
    public async Task<string[]> ResetPasswordAsync(
        ResetPasswordRequest request)
    {
        var account = await users.FindByEmailAsync(
            request.Email.Trim());

        if (account == null)
            return ["Invalid reset link."];

        var active = await db.Users.AnyAsync(
            x => x.Id == account.ProfileId &&
                 x.Status == "Active");

        if (!active)
            return ["Invalid reset link."];

        string decodedToken;

        try
        {
            decodedToken = Encoding.UTF8.GetString(
                WebEncoders.Base64UrlDecode(request.Token));
        }
        catch (FormatException)
        {
            return ["Invalid reset link."];
        }

        var result = await users.ResetPasswordAsync(
            account,
            decodedToken,
            request.Password);

        return result.Succeeded
            ? []
            : result.Errors
                .Select(x => x.Description)
                .ToArray();
    }

    // CHANGE PASSWORD
    public async Task<string[]> ChangePasswordAsync(
        int profileId,
        ChangePasswordRequest request)
    {
        var account = await users.Users
            .FirstOrDefaultAsync(
                x => x.ProfileId == profileId);

        if (account == null)
            return ["Account not found."];

        var result = await users.ChangePasswordAsync(
            account,
            request.CurrentPassword,
            request.NewPassword);

        return result.Succeeded
            ? []
            : result.Errors
                .Select(x => x.Description)
                .ToArray();
    }
}
