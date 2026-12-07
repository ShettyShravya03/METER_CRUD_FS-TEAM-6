namespace MDMS.Application.Services;

public class CurrentUserService
{
    public bool IsAuthenticated { get; set; }

    public int UserId { get; set; }

    public string Role { get; set; } = "";

    public int? ZoneId { get; set; }

    public string Name { get; set; } = "";

    public string Email { get; set; } = "";

    public bool IsEnterprise =>
        IsAuthenticated && Role == "Enterprise";

    public bool IsZoneAdmin =>
        IsAuthenticated && Role == "ZoneAdmin";

    public bool IsConsumer =>
        IsAuthenticated && Role == "Consumer";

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
