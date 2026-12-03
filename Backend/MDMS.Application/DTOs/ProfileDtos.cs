using System.ComponentModel.DataAnnotations;

namespace MDMS.Application.DTOs;

// Define requests for changes to contact details, passwords, and notification preferences.
public record UpdateProfileRequest(
    [Required, MaxLength(100)]
    string Name,

    [Required, Phone, MaxLength(20)]
    string Phone
);

public record ChangePasswordRequest(
    [Required]
    string CurrentPassword,

    [Required, MinLength(12), MaxLength(128)]
    string NewPassword
);

public record NotificationPreferencesRequest(
    bool EmailEnabled,
    bool SmsEnabled
);