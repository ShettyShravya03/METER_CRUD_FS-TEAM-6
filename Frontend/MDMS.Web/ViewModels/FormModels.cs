using System.ComponentModel.DataAnnotations;

namespace MDMS.Web.ViewModels;

public class LoginForm
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";

    public bool RememberMe { get; set; }
}

public class ForgotPasswordForm
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = "";
}

public class ResetPasswordForm
{
    [Required]
    [MinLength(8)]
    public string Password { get; set; } = "";

    [Required]
    [Compare(nameof(Password))]
    public string ConfirmPassword { get; set; } = "";
}

// Validate meter fields posted to the frontend preview endpoint.
public class MeterForm
{
    [Required]
    [MaxLength(50)]
    public string MeterNumber { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int CustomerId { get; set; }

    [Required]
    [MaxLength(250)]
    public string Address { get; set; } = "";

    [Required]
    public string TariffCategory { get; set; } = "";
}

// Validate zone fields posted to the frontend preview endpoint.
public class ZoneForm
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    [Required]
    public string Admin { get; set; } = "";

    [Required]
    public string Location { get; set; } = "";

    [Required]
    [RegularExpression(@"^\d{6}$")]
    public string Pincode { get; set; } = "";

    [Required]
    [MaxLength(500)]
    public string Description { get; set; } = "";
}
