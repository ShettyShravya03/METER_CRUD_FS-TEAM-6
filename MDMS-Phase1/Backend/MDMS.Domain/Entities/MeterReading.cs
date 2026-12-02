namespace MDMS.Domain.Entities;

public sealed class MeterReading
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MeterId { get; set; }
    public Meter Meter { get; set; } = null!;
    public decimal Value { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public string Source { get; set; } = "Smart meter";
}
