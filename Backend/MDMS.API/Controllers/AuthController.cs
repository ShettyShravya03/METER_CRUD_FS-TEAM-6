using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    IAuthService auth) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        LoginRequest request)
    {
        var result = await auth.LoginAsync(request);

        if (result == null)
        {
            return Unauthorized(new
            {
                message = "Invalid credentials or inactive account."
            });
        }

        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request)
    {
        await auth.ForgotPasswordAsync(request);

        return Ok(new
        {
            message =
                "If the account exists, a reset email will be sent."
        });
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordRequest request)
    {
        var errors = await auth.ResetPasswordAsync(request);

        if (errors.Length > 0)
        {
            return BadRequest(new
            {
                message = string.Join(" ", errors)
            });
        }

        return Ok(new
        {
            message = "Password updated successfully."
        });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request)
    {
        if (!int.TryParse(
            User.FindFirst("profile_id")?.Value,
            out int profileId))
        {
            return Unauthorized();
        }

        var errors = await auth.ChangePasswordAsync(
            profileId, request);

        if (errors.Length > 0)
        {
            return BadRequest(new
            {
                message = string.Join(" ", errors)
            });
        }

        return Ok(new
        {
            message = "Password changed. Please sign in again."
        });
    }
}