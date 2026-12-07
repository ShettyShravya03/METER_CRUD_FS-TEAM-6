namespace MDMS.Application.Services;

public class CurrentUserService
{
    // Temporary development preview values
    public int UserId { get; set; } = 3;

    public string Role { get; set; } = "Consumer";

    public int? ZoneId { get; set; } = 1;

    public string Name { get; set; } = "Demo Customer";

    public bool IsEnterprise =>
        Role == "Enterprise";

    public bool IsZoneAdmin =>
        Role == "ZoneAdmin";

    public bool IsConsumer =>
        Role == "Consumer";

    // Check whether the current role can access the zone.
    public bool CanAccessZone(int zoneId)
    {
        return IsEnterprise ||
            (IsZoneAdmin && ZoneId == zoneId);
    }

    // Check whether the current role can access the meter by zone or owner.
    public bool CanAccessMeter(
        int zoneId,
        int ownerId)
    {
        return IsEnterprise ||
            (IsZoneAdmin && ZoneId == zoneId) ||
            (IsConsumer && UserId == ownerId);
    }
}