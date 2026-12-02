namespace MDMS.Domain.Entities;

public enum UserRole { EnterpriseAdmin, ZoneAdmin, Customer }
public enum RecordStatus { Active, Inactive, Suspended }
public enum BillStatus { Paid, Pending, Overdue }
public enum AlertSeverity { Info, Warning, Critical }
public enum AlertStatus { Open, Acknowledged, Resolved }

