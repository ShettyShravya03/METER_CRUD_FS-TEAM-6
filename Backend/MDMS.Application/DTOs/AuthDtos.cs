using System.ComponentModel.DataAnnotations;

namespace MDMS.Application.DTOs;

// Define the sign-in and password reset request payloads.
public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password
);

public record ForgotPasswordRequest(
    [Required, EmailAddress] string Email
);

public record ResetPasswordRequest(
    [Required] string Token,
    [Required, MinLength(8)] string NewPassword
);