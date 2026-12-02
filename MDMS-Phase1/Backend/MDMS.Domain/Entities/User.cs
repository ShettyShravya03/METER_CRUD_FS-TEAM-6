namespace MDMS.Domain.Entities;

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public Guid? ZoneId { get; set; }
    public Zone? Zone { get; set; }
    public RecordStatus Status { get; set; } = RecordStatus.Active;
}
