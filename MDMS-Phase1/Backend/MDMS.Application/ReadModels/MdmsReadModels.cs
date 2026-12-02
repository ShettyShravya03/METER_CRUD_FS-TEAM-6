namespace MDMS.Application.ReadModels;

public sealed record ZoneSummary(Guid Id, string Name, string Location, string Pincode, string Status, string? AdminName, int CustomerCount, int MeterCount);
public sealed record MeterSummary(Guid Id, string SerialNumber, string OwnerName, string ZoneName, string Status, string TariffCategory, DateOnly InstalledOn, decimal? LastReading);
public sealed record CustomerSummary(Guid Id, string Name, string Email, string Phone, string ZoneName, string Status, int MeterCount);
public sealed record BillSummary(Guid Id, string CustomerName, string MeterSerialNumber, DateOnly PeriodStart, DateOnly PeriodEnd, decimal Amount, DateOnly DueDate, string Status);
public sealed record AlertSummary(Guid Id, string Title, string Message, string Severity, string Status, string? ZoneName, string? CustomerName, DateTimeOffset CreatedAt);
public sealed record AuditSummary(Guid Id, string? ActorName, string Action, string Resource, string Details, DateTimeOffset CreatedAt);
