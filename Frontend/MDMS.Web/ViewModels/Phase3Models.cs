using System.Net;

namespace MDMS.Web.ViewModels;

// ---- Shapes returned by the Backend API (System.Text.Json, case-insensitive) ----

public record Paged<T>(List<T> Items, int Total, int Page, int PageSize);

public record BillRow(
    int Id, int UserId, string CustomerName,
    int? MeterId, string? MeterNumber,
    DateTime PeriodStart, DateTime PeriodEnd,
    decimal? OpeningReading, decimal? ClosingReading,
    decimal? Consumption, decimal? TariffPerUnit,
    decimal Amount, DateTime DueDate, string Status,
    DateTime? PaidOn, DateTime? GeneratedAt);

public record BillDetailResponse(BillRow Bill);

public record PaymentRow(
    int Id, int BillId, string Reference, decimal Amount,
    string Method, string Status, string? FailureReason,
    DateTime CreatedAt);

public record PaymentAttemptResponse(PaymentRow Transaction, BillRow Bill);

public record MeterOption(
    int Id, string MeterNumber, string Owner, string Zone, string Status);

public record AlertRow(
    int Id, int ZoneId, int MeterId, string MeterNumber, string Type,
    string Message, string Severity, string Status,
    double? Consumption, double? Threshold,
    DateTime? PeriodStart, DateTime Timestamp);

public record AlertEvaluationResponse(
    bool AlertCreated, decimal Consumption, decimal Threshold, string Message);

public record CommandCreatedResponse(
    Guid RequestId, string CommandType, int Total, int Queued, int Pending);

public record CommandSummaryRow(
    Guid Id, string CommandType, DateTime CreatedAt, string RequestedBy,
    int Total, int Pending, int Queued, int Processing,
    int Succeeded, int Failed, string OverallStatus, bool IsComplete);

public record CommandRow(
    Guid Id, int MeterId, string MeterNumber, string CommandType,
    string Status, int AttemptCount, string? ResultMessage,
    string? ResultPayload, DateTime CreatedAt, DateTime? CompletedAt);

// Result of a Backend call that needs the response body and the status code.
public record ApiResult<T>(
    bool Success, HttpStatusCode Status, T? Data, string Message);

// ---- Form inputs posted by the MVC pages ----

public class GenerateBillForm
{
    public int MeterId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
}

public class PayForm
{
    public string Method { get; set; } = "UPI";
    public string? SimulateOutcome { get; set; }
}

public class NewCommandForm
{
    public string CommandType { get; set; } = "PingMeter";
    public List<int> MeterIds { get; set; } = new();
}

// ---- Page models ----

public class BillingIndexModel
{
    public Paged<BillRow> Bills { get; set; } = new(new(), 0, 1, 10);
    public List<MeterOption> Meters { get; set; } = new();
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int DefaultYear { get; set; }
    public int DefaultMonth { get; set; }
    public bool IsConsumer { get; set; }
    public string? Error { get; set; }
}

public class BillDetailModel
{
    public BillRow Bill { get; set; } = default!;
    public List<PaymentRow> Payments { get; set; } = new();
    public bool CanPay { get; set; }
    public bool IsConsumer { get; set; }
}

public class AlertsPageModel
{
    public Paged<AlertRow> Alerts { get; set; } = new(new(), 0, 1, 20);
    public List<MeterOption> Meters { get; set; } = new();
    public int Page { get; set; } = 1;
    public int DefaultYear { get; set; }
    public int DefaultMonth { get; set; }
    public bool IsAdmin { get; set; }
    public string? Error { get; set; }
}

public class CommandsIndexModel
{
    public Paged<CommandSummaryRow> Requests { get; set; } = new(new(), 0, 1, 10);
    public int Page { get; set; } = 1;
    public string? Error { get; set; }
}

public class CommandNewModel
{
    public List<MeterOption> Meters { get; set; } = new();
    public int TotalMeters { get; set; }
    public string CommandType { get; set; } = "PingMeter";
    public HashSet<int> Selected { get; set; } = new();
    public string? Error { get; set; }
}

public class CommandDetailModel
{
    public CommandSummaryRow Summary { get; set; } = default!;
    public List<CommandRow> Commands { get; set; } = new();
    public string? Error { get; set; }
}
