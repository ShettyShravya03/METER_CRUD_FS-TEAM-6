using MDMS.Application.Common;
using MDMS.Application.DTOs;
using MDMS.Domain.Entities;

namespace MDMS.Application.Interfaces;

public interface IBillingService
{
    Task<ServiceResult<BillDto>> GenerateAsync(
        MeterPeriodRequest request, CancellationToken ct = default);

    Task<PagedResult<BillDto>> ListAsync(
        int? meterId, string? status, int page, int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<BillDto>> GetAsync(
        int billId, CancellationToken ct = default);
}

public record GatewayCharge(
    int BillId,
    decimal Amount,
    string Method,
    string? ForcedOutcome);

public record GatewayResult(
    bool Success,
    string Reference,
    string? FailureReason);

// Internal mock only. Nothing that moves real money may implement this.
public interface IPaymentGateway
{
    Task<GatewayResult> ChargeAsync(
        GatewayCharge charge, CancellationToken ct = default);
}

public interface IPaymentService
{
    Task<ServiceResult<PaymentAttemptDto>> PayAsync(
        int billId, MockPaymentRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<List<PaymentTransactionDto>>> ListAsync(
        int billId, CancellationToken ct = default);
}

public interface IAlertService
{
    Task<PagedResult<AlertDto>> ListAsync(
        string? type, int? zoneId, int? meterId, int page, int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<string>> AdvanceStatusAsync(
        int id, bool resolve, CancellationToken ct = default);

    // Calculates consumption for the period and saves an alert if it is high.
    Task<ServiceResult<AlertEvaluationDto>> EvaluateAsync(
        MeterPeriodRequest request, CancellationToken ct = default);

    // Stages (does not save) an alert and an owner notification when the
    // consumption is above the threshold and none exists for that period.
    // The caller saves, so the alert commits with the caller's own change.
    Task<bool> StageHighConsumptionAlertAsync(
        Meter meter, decimal consumption, DateTime periodStart,
        CancellationToken ct = default);
}

public interface IBulkCommandService
{
    Task<ServiceResult<BulkCommandCreatedDto>> CreateAsync(
        BulkCommandCreateRequest request, CancellationToken ct = default);

    Task<PagedResult<BulkCommandSummaryDto>> ListRequestsAsync(
        int page, int pageSize, CancellationToken ct = default);

    Task<ServiceResult<BulkCommandSummaryDto>> GetSummaryAsync(
        Guid requestId, CancellationToken ct = default);

    Task<ServiceResult<List<MeterCommandDto>>> ListCommandsAsync(
        Guid requestId, string? status, CancellationToken ct = default);
}

public interface IMeterCommandPublisher
{
    // Publishes each message and returns the ids that the broker accepted.
    // Never throws for broker problems: unpublished ids are simply absent.
    Task<IReadOnlyCollection<Guid>> PublishAsync(
        IReadOnlyCollection<MeterCommandMessage> messages,
        CancellationToken ct = default);
}
