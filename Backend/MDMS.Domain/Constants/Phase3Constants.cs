namespace MDMS.Domain.Constants;

public static class BillStatuses
{
    public const string Unpaid = "Unpaid";
    public const string Paid = "Paid";
}

public static class PaymentStatuses
{
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
}

public static class PaymentMethods
{
    public const string Upi = "UPI";
    public const string Card = "Card";
    public const string NetBanking = "NetBanking";

    public static readonly string[] All = [Upi, Card, NetBanking];

    // Accept "upi", "Net Banking", "net-banking" ... and return the canonical label.
    public static bool TryNormalize(string? value, out string method)
    {
        method = "";
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var key = new string(value.Where(char.IsLetterOrDigit).ToArray())
            .ToLowerInvariant();

        var match = All.FirstOrDefault(
            x => x.ToLowerInvariant() == key);

        if (match == null)
            return false;

        method = match;
        return true;
    }
}

public static class AlertTypes
{
    public const string HighConsumption = "HighConsumption";
}

public static class CommandTypes
{
    public const string PingMeter = "PingMeter";
    public const string RequestLatestReading = "RequestLatestReading";

    public static readonly string[] All = [PingMeter, RequestLatestReading];

    public static bool TryNormalize(string? value, out string type)
    {
        type = "";
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var key = new string(value.Where(char.IsLetterOrDigit).ToArray())
            .ToLowerInvariant();

        var match = All.FirstOrDefault(
            x => x.ToLowerInvariant() == key);

        if (match == null)
            return false;

        type = match;
        return true;
    }
}

public static class CommandStatuses
{
    public const string Pending = "Pending";
    public const string Queued = "Queued";
    public const string Processing = "Processing";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";

    public static bool IsTerminal(string status) =>
        status == Succeeded || status == Failed;

    // Aggregate state of a bulk request, derived from its commands.
    public const string OverallInProgress = "InProgress";
    public const string OverallCompleted = "Completed";
    public const string OverallCompletedWithFailures = "CompletedWithFailures";

    public static string Overall(int active, int failed) =>
        active > 0
            ? OverallInProgress
            : failed > 0
                ? OverallCompletedWithFailures
                : OverallCompleted;
}
