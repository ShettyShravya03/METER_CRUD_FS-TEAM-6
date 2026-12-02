namespace MDMS.Domain.Entities;

public sealed class Alert
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ZoneId { get; set; }
    public Zone? Zone { get; set; }
    public Guid? CustomerId { get; set; }
    public User? Customer { get; set; }
    public Guid? MeterId { get; set; }
    public Meter? Meter { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public AlertSeverity Severity { get; set; }
    public AlertStatus Status { get; set; } = AlertStatus.Open;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
