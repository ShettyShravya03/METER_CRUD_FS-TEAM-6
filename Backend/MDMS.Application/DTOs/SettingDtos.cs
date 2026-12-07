using System.ComponentModel.DataAnnotations;

namespace MDMS.Application.DTOs;

// Define the thresholds and notification options configurable per zone.
public record ZoneSettingsRequest(
    [Range(0, 1000000)]
    decimal HighConsumption,

    [Range(0, 1000000)]
    decimal LowConsumption,

    [Range(1, 10000)]
    int AbnormalFrequency,

    [Range(1, 8760)]
    int InactiveDuration,

    bool EmailEnabled,

    bool SmsEnabled,

    [Range(1, 3650)]
    int RetentionDays
);

// Define settings shared across zones.
public record EnterpriseSettingsRequest(
    [Range(1, 3650)]
    int RetentionDays,

    [Range(5, 1440)]
    int AutoLogoutMinutes,

    [Range(1, 3650)]
    int AuditRetentionDays,

    [Required, MaxLength(100)]
    string TimeZone,

    [Required, MaxLength(50)]
    string Language,

    [Required, MaxLength(10)]
    string Currency
);