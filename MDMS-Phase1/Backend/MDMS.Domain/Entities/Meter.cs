namespace MDMS.Domain.Entities;

public sealed class Meter
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string SerialNumber { get; set; } = string.Empty;
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public Guid ZoneId { get; set; }
    public Zone Zone { get; set; } = null!;
    public RecordStatus Status { get; set; } = RecordStatus.Active;
    public DateOnly InstalledOn { get; set; }
    public string TariffCategory { get; set; } = "Residential";
    public ICollection<MeterReading> Readings { get; set; } = new List<MeterReading>();
}
