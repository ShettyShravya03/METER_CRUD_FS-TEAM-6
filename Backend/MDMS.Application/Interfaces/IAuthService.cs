using MDMS.Application.DTOs;

namespace MDMS.Application.Interfaces;

public interface IAuthService
{
    Task<LoginResponse?> LoginAsync(
        LoginRequest request);

    Task ForgotPasswordAsync(
        ForgotPasswordRequest request);

    Task<string[]> ResetPasswordAsync(
        ResetPasswordRequest request);

    Task<string[]> ChangePasswordAsync(
        int profileId,
        ChangePasswordRequest request);
}