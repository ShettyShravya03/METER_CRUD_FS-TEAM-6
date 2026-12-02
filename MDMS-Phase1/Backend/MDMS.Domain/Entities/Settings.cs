namespace MDMS.Domain.Entities;

public sealed class ZoneSettings
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ZoneId { get; set; }
    public Zone Zone { get; set; } = null!;
    public decimal HighUsageThresholdKwh { get; set; }
    public decimal LowVoltageThreshold { get; set; }
}

public sealed class EnterpriseSettings
{
    public int Id { get; set; } = 1;
    public string OrganizationName { get; set; } = "MDMS";
    public string DefaultLocale { get; set; } = "en-IN";
    public string Currency { get; set; } = "INR";
}

public sealed class UserNotificationPreference
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public bool EmailEnabled { get; set; }
    public bool SmsEnabled { get; set; }
}
