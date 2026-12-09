using System.ComponentModel.DataAnnotations;

namespace MDMS.Application.DTOs;

// ---------- Billing ----------

public class MeterPeriodRequest
{
    [Range(1, int.MaxValue)]
    public int MeterId { get; set; }

    [Range(2000, 2100)]
    public int Year { get; set; }

    [Range(1, 12)]
    public int Month { get; set; }
}

public record BillDto(
    int Id,
    int UserId,
    string CustomerName,
    int? MeterId,
    string? MeterNumber,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    decimal? OpeningReading,
    decimal? ClosingReading,
    decimal? Consumption,
    decimal? TariffPerUnit,
    decimal Amount,
    DateTime DueDate,
    string Status,
    DateTime? PaidOn,
    DateTime? GeneratedAt);

// ---------- Payments ----------

public class MockPaymentRequest
{
    // UPI, Card or NetBanking.
    [Required]
    public string Method { get; set; } = "";

    // Optional: "Success" or "Failure" to force the simulated result.
    public string? SimulateOutcome { get; set; }
}

public record PaymentTransactionDto(
    int Id,
    int BillId,
    string Reference,
    decimal Amount,
    string Method,
    string Status,
    string? FailureReason,
    DateTime CreatedAt);

public record PaymentAttemptDto(
    PaymentTransactionDto Transaction,
    BillDto Bill);

// ---------- Alerts ----------

public record AlertDto(
    int Id,
    int ZoneId,
    int MeterId,
    string MeterNumber,
    string Type,
    string Message,
    string Severity,
    string Status,
    double? Consumption,
    double? Threshold,
    DateTime? PeriodStart,
    DateTime Timestamp);

public record AlertEvaluationDto(
    bool AlertCreated,
    decimal Consumption,
    decimal Threshold,
    string Message);

// ---------- Bulk commands ----------

public class BulkCommandCreateRequest
{
    // PingMeter or RequestLatestReading.
    [Required]
    public string CommandType { get; set; } = "";

    [Required]
    public List<int> MeterIds { get; set; } = new();
}

public record BulkCommandCreatedDto(
    Guid RequestId,
    string CommandType,
    int Total,
    int Queued,
    int Pending);

public record BulkCommandSummaryDto(
    Guid Id,
    string CommandType,
    DateTime CreatedAt,
    string RequestedBy,
    int Total,
    int Pending,
    int Queued,
    int Processing,
    int Succeeded,
    int Failed,
    string OverallStatus,
    bool IsComplete);

public record MeterCommandDto(
    Guid Id,
    int MeterId,
    string MeterNumber,
    string CommandType,
    string Status,
    int AttemptCount,
    string? ResultMessage,
    string? ResultPayload,
    DateTime CreatedAt,
    DateTime? CompletedAt);

// The message carried by RabbitMQ. PostgreSQL stays the source of truth,
// so the message only identifies the command; the Worker loads the rest.
public record MeterCommandMessage(
    Guid CommandId,
    Guid RequestId,
    int MeterId,
    string CommandType);
