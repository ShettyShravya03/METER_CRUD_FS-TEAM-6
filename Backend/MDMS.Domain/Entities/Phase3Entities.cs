namespace MDMS.Domain.Entities;

public class PaymentTransaction
{
    public int Id { get; set; }
    public int BillId { get; set; }
    public int UserId { get; set; }

    // Mock reference, e.g. MOCK-20261209101530-A1B2C3.
    public string Reference { get; set; } = "";

    public decimal Amount { get; set; }

    // UPI, Card or NetBanking (label only; no credentials are collected).
    public string Method { get; set; } = "";

    // Succeeded or Failed.
    public string Status { get; set; } = "";

    public string? FailureReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class BulkCommandRequest
{
    public Guid Id { get; set; }

    public string CommandType { get; set; } = "";

    public int RequestedByUserId { get; set; }
    public int? RequestedByZoneId { get; set; }

    public int TotalCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class MeterCommand
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public int MeterId { get; set; }

    public string CommandType { get; set; } = "";

    // Pending, Queued, Processing, Succeeded or Failed.
    public string Status { get; set; } = "Pending";

    public int AttemptCount { get; set; }

    public string? ResultMessage { get; set; }
    public string? ResultPayload { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? QueuedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    // Optimistic concurrency token. Incremented on every write so two
    // consumers can never both claim or overwrite the same command.
    public int Version { get; set; }
}
