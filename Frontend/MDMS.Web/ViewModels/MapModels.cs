namespace MDMS.Web.ViewModels;

// Mirrors GET /api/map/zones and GET /api/map/zones/{id} from the Backend.
public record MapZone(
    int Id,
    string Name,
    string Location,
    string Status,
    double Latitude,
    double Longitude);

public record MapZoneSummary(
    int ZoneId,
    string Name,
    string Location,
    string Status,
    string Admin,
    int CustomerCount,
    int MeterCount,
    double MonthlyConsumption,
    int CriticalAlerts,
    DateTime? PeriodEnd);
