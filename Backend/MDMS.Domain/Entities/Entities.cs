namespace MDMS.Domain.Entities;

public class Zone
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public string Pincode { get; set; } = "";
    public string Description { get; set; } = "";
    public string Admin { get; set; } = "";
    public string Status { get; set; } = "Active";

    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Role { get; set; } = "";

    public int? ZoneId { get; set; }

    public string Status { get; set; } = "Active";

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime? DeactivatedAt { get; set; }

    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; } = true;
}

public class Meter
{
    public int Id { get; set; }

    public string MeterNumber { get; set; } = "";

    public int UserId { get; set; }
    public int ZoneId { get; set; }

    public string Address { get; set; } = "";
    public string Status { get; set; } = "Active";

    public DateTime InstalledDate { get; set; }

    public string TariffCategory { get; set; } = "";

    public double LastReading { get; set; }
}

public class Reading
{
    public int Id { get; set; }
    public int MeterId { get; set; }

    public DateTime Date { get; set; }

    public double Units { get; set; }
    public double Value { get; set; }

    public string Notes { get; set; } = "";
}

public class Bill
{
    public int Id { get; set; }
    public int UserId { get; set; }

    public DateTime Month { get; set; }

    public decimal Amount { get; set; }

    public DateTime DueDate { get; set; }

    public string Status { get; set; } = "";

    public DateTime? PaidOn { get; set; }

    // Phase 3: bills generated from meter readings. Null on older seeded bills.
    // Month holds the billing period start (first day of the month).
    public int? MeterId { get; set; }

    public decimal? OpeningReading { get; set; }
    public decimal? ClosingReading { get; set; }
    public decimal? Consumption { get; set; }
    public decimal? TariffPerUnit { get; set; }

    public DateTime? GeneratedAt { get; set; }
}

// Store the daily breakdown associated with a monthly bill.
public class BillDay
{
    public int Id { get; set; }
    public int BillId { get; set; }

    public DateTime Date { get; set; }

    public double Reading { get; set; }
    public double Consumption { get; set; }

    public decimal Cost { get; set; }
}

public class Alert
{
    public int Id { get; set; }

    public int ZoneId { get; set; }
    public int MeterId { get; set; }

    public string Message { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Status { get; set; } = "";

    public DateTime Timestamp { get; set; }

    public bool IsRead { get; set; }

    // Phase 3: typed, data-backed alerts (empty on older seeded alerts).
    public string Type { get; set; } = "";
    public double? Consumption { get; set; }
    public double? Threshold { get; set; }
    public DateTime? PeriodStart { get; set; }
}

public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }

    public string Type { get; set; } = "";
    public string Message { get; set; } = "";

    public bool IsRead { get; set; }

    public DateTime Timestamp { get; set; }
}

public class AuditLog
{
    public int Id { get; set; }

    public string User { get; set; } = "";
    public string Action { get; set; } = "";
    public string Resource { get; set; } = "";
    public string Status { get; set; } = "";

    public DateTime Timestamp { get; set; }
}

public class ZoneSetting
{
    public int Id { get; set; }
    public int ZoneId { get; set; }

    public double HighConsumption { get; set; }
    public double LowConsumption { get; set; }

    public int AbnormalFrequency { get; set; }
    public int InactiveDuration { get; set; }

    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; } = true;
}

public class EnterpriseSetting
{
    public int Id { get; set; }

    public int RetentionDays { get; set; }
    public int AutoLogoutMinutes { get; set; }
    public int AuditRetentionDays { get; set; }

    public string TimeZone { get; set; }
        = "Asia/Kolkata";

    public string Language { get; set; } = "English";

    public string Currency { get; set; } = "INR";

    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; } = true;
}

// Store delivery preferences separately from notification records.
public class UserNotificationPreference
{
    public int Id { get; set; }
    public int UserId { get; set; }

    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; } = true;
}