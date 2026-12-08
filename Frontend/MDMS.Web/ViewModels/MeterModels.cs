using System.ComponentModel.DataAnnotations;

namespace MDMS.Web.ViewModels;

// Fields a Zone Admin enters for a meter. The Backend re-validates them and
// decides the zone from the signed-in user, never from this form.
public class MeterInput
{
    [Required(ErrorMessage = "Meter number is required.")]
    [StringLength(50, MinimumLength = 3,
        ErrorMessage = "Meter number must be 3 to 50 characters.")]
    public string MeterNumber { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Select a customer.")]
    public int UserId { get; set; }

    [Required(ErrorMessage = "Address is required.")]
    [StringLength(250, MinimumLength = 5,
        ErrorMessage = "Address must be 5 to 250 characters.")]
    public string Address { get; set; } = "";

    [Required(ErrorMessage = "Tariff category is required.")]
    [RegularExpression("^(Residential|Commercial)$",
        ErrorMessage = "Tariff must be Residential or Commercial.")]
    public string TariffCategory { get; set; } = "";
}

public class BulkIdsForm
{
    [Required]
    [MinLength(1, ErrorMessage = "Select at least one meter.")]
    [MaxLength(500, ErrorMessage = "Select at most 500 meters.")]
    public List<int> Ids { get; set; } = new();
}

public record CustomerOption(int Id, string Name, string Email, string Status);

public record MeterDetail(
    int Id,
    string MeterNumber,
    int UserId,
    string Address,
    string TariffCategory,
    string Status);
