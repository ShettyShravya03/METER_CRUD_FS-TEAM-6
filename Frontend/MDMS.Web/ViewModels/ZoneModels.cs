using System.ComponentModel.DataAnnotations;

namespace MDMS.Web.ViewModels;

// Zone details an Enterprise Admin edits. The Backend re-validates everything.
public class ZoneInput
{
    [Required(ErrorMessage = "Zone name is required.")]
    [StringLength(100, MinimumLength = 2,
        ErrorMessage = "Zone name must be 2 to 100 characters.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Location is required.")]
    [StringLength(200, MinimumLength = 2,
        ErrorMessage = "Location must be 2 to 200 characters.")]
    public string Location { get; set; } = "";

    [Required(ErrorMessage = "Pincode is required.")]
    [RegularExpression(@"^\d{6}$",
        ErrorMessage = "Pincode must be exactly 6 digits.")]
    public string Pincode { get; set; } = "";

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(500, ErrorMessage = "Description is at most 500 characters.")]
    public string Description { get; set; } = "";

    [Range(-90.0, 90.0, ErrorMessage = "Latitude must be between -90 and 90.")]
    public double Latitude { get; set; }

    [Range(-180.0, 180.0, ErrorMessage = "Longitude must be between -180 and 180.")]
    public double Longitude { get; set; }
}

// Creating a zone also creates its Zone Admin account.
public class CreateZoneInput : ZoneInput
{
    [Required(ErrorMessage = "Admin name is required.")]
    [StringLength(100, MinimumLength = 2,
        ErrorMessage = "Admin name must be 2 to 100 characters.")]
    public string AdminName { get; set; } = "";

    [Required(ErrorMessage = "Admin email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid admin email address.")]
    [MaxLength(254)]
    public string AdminEmail { get; set; } = "";

    [Required(ErrorMessage = "Admin phone is required.")]
    [RegularExpression(@"^[0-9]{10}$",
        ErrorMessage = "Admin phone must be exactly 10 digits.")]
    public string AdminPhone { get; set; } = "";
}

public record ZoneDetail(
    int Id,
    string Name,
    string Location,
    string Pincode,
    string Description,
    double Latitude,
    double Longitude,
    string Status);

public record ZoneImpact(
    int ZoneId,
    string ZoneName,
    int AffectedMeters,
    int AffectedUsers);
