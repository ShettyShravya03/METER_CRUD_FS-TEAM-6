using System.ComponentModel.DataAnnotations;

namespace MDMS.Application.DTOs;

// Collect zone details and the initial zone admin account.
public record CreateZoneRequest(
    [Required, MaxLength(100)]
    string Name,

    [Required, MaxLength(200)]
    string Location,

    [Required, RegularExpression(@"^\d{6}$")]
    string Pincode,

    [MaxLength(500)]
    string Description,

    [Range(-90.0, 90.0)]
    double Latitude,

    [Range(-180.0, 180.0)]
    double Longitude,

    [Required, MaxLength(100)]
    string AdminName,

    [Required, EmailAddress, MaxLength(254)]
    string AdminEmail,

    [Required, Phone, MaxLength(20)]
    string AdminPhone
);

public record UpdateZoneRequest(
    [Required, MaxLength(100)]
    string Name,

    [Required, MaxLength(200)]
    string Location,

    [Required, RegularExpression(@"^\d{6}$")]
    string Pincode,

    [MaxLength(500)]
    string Description,

    [Range(-90.0, 90.0)]
    double Latitude,

    [Range(-180.0, 180.0)]
    double Longitude
);