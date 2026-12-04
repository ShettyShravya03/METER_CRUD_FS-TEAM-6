using System.ComponentModel.DataAnnotations;

namespace MDMS.Web.ViewModels;

public class LoginFormModel
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";

    public bool RememberMe { get; set; }
}

public class ForgotPasswordFormModel
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = "";
}

public class ResetPasswordFormModel
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Token { get; set; } = "";

    [Required]
    [MinLength(8)]
    public string Password { get; set; } = "";

    [Required]
    [Compare(nameof(Password))]
    public string ConfirmPassword { get; set; } = "";
}

public record LoginApiResponse(
    string Token,
    int UserId,
    string Name,
    string Role,
    int? ZoneId,
    DateTime ExpiresAt);

public record ApiMessage(string Message);