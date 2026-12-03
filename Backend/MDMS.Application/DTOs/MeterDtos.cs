using System.ComponentModel.DataAnnotations;

namespace MDMS.Application.DTOs;

// Define the fields and validation rules for meter changes.
public record MeterRequest(
    [Required, MaxLength(100)]
    string MeterNumber,

    [Range(1, int.MaxValue)]
    int UserId,

    [Required, MaxLength(300)]
    string Address,

    [Required, MaxLength(100)]
    string TariffCategory
);

public record StatusRequest(
    [Required]
    string Status
);

// Carry the selected meter IDs for bulk deactivation.
public record BulkDeactivateRequest(
    [Required]
    int[] Ids
);