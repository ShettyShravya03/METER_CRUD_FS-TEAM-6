namespace MDMS.Domain.Services;

// The single Phase 3 rule: strictly above the threshold raises an alert;
// a value equal to or below the threshold does not.
public static class ConsumptionAlertRule
{
    public static bool IsHighConsumption(
        decimal consumption, decimal threshold) =>
        consumption > threshold;
}
