using System.ComponentModel.DataAnnotations;

namespace MDMS.Web.ViewModels;

// Fields a Zone Admin enters for a customer. Mirrors the Backend
// CustomerRequest; the Backend re-validates everything.
public class CustomerForm
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100, MinimumLength = 2,
        ErrorMessage = "Full name must be 2 to 100 characters.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [MaxLength(254)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Phone is required.")]
    [RegularExpression(@"^[0-9]{10}$",
        ErrorMessage = "Phone must be exactly 10 digits.")]
    public string Phone { get; set; } = "";
}

public class StatusForm
{
    [Required]
    [RegularExpression("^(Active|Deactivated)$",
        ErrorMessage = "Status must be Active or Deactivated.")]
    public string Status { get; set; } = "";
}
