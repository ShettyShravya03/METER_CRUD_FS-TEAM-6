namespace MDMS.Domain.Entities;

public sealed class Zone
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Pincode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid? AdminId { get; set; }
    public User? Admin { get; set; }
    public RecordStatus Status { get; set; } = RecordStatus.Active;
    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<Meter> Meters { get; set; } = new List<Meter>();
}
