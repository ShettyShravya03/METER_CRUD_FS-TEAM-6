using Microsoft.EntityFrameworkCore;
using MDMS.Application.Common;
using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;
using MDMS.Application.Services;
using MDMS.Domain.Constants;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

public class PaymentService(
    MdmsDbContext db,
    CurrentUserService current,
    AuditService audit,
    IPaymentGateway gateway) : IPaymentService
{
    public async Task<ServiceResult<PaymentAttemptDto>> PayAsync(
        int billId,
        MockPaymentRequest request,
        CancellationToken ct = default)
    {
        // Only the owner (a Consumer) may pay.
        if (!current.IsConsumer)
            return ServiceResult<PaymentAttemptDto>.Forbidden(
                "Only the bill owner can pay a bill.");

        if (!PaymentMethods.TryNormalize(request.Method, out var method))
            return ServiceResult<PaymentAttemptDto>.Invalid(
                "Choose a payment method: UPI, Card or NetBanking.");

        var bill = await db.Bills
            .FirstOrDefaultAsync(b => b.Id == billId, ct);

        if (bill == null)
            return ServiceResult<PaymentAttemptDto>.NotFound(
                "Bill not found.");

        if (bill.UserId != current.UserId)
            return ServiceResult<PaymentAttemptDto>.Forbidden(
                "You can only pay your own bills.");

        if (bill.Status == BillStatuses.Paid)
            return ServiceResult<PaymentAttemptDto>.Conflict(
                "This bill is already paid.");

        var result = await gateway.ChargeAsync(
            new GatewayCharge(
                bill.Id, bill.Amount, method, request.SimulateOutcome),
            ct);

        var transaction = new PaymentTransaction
        {
            BillId = bill.Id,
            UserId = current.UserId,
            Reference = result.Reference,
            Amount = bill.Amount,
            Method = method,
            Status = result.Success
                ? PaymentStatuses.Succeeded
                : PaymentStatuses.Failed,
            FailureReason = result.FailureReason,
            CreatedAt = DateTime.UtcNow
        };

        db.PaymentTransactions.Add(transaction);

        // A failed attempt is recorded, but the bill stays unpaid.
        if (result.Success)
        {
            bill.Status = BillStatuses.Paid;
            bill.PaidOn = DateTime.UtcNow;
        }

        audit.Add(
            "Mock Payment",
            $"Bill {bill.Id} {transaction.Status} ({transaction.Reference})");

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (result.Success)
        {
            // The one-success-per-bill index rejected a concurrent payment.
            return ServiceResult<PaymentAttemptDto>.Conflict(
                "This bill was just paid by another request.");
        }

        var billDto = (await BillMapper.ToDtosAsync(db, [bill], ct))[0];

        return ServiceResult<PaymentAttemptDto>.Ok(
            new PaymentAttemptDto(ToDto(transaction), billDto));
    }

    public async Task<ServiceResult<List<PaymentTransactionDto>>> ListAsync(
        int billId,
        CancellationToken ct = default)
    {
        if (!current.IsConsumer)
            return ServiceResult<List<PaymentTransactionDto>>.Forbidden(
                "Only the bill owner can view its payments.");

        var bill = await db.Bills.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == billId, ct);

        if (bill == null || bill.UserId != current.UserId)
            return ServiceResult<List<PaymentTransactionDto>>.NotFound(
                "Bill not found.");

        var rows = await db.PaymentTransactions.AsNoTracking()
            .Where(t => t.BillId == billId)
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .ToListAsync(ct);

        return ServiceResult<List<PaymentTransactionDto>>.Ok(
            rows.Select(ToDto).ToList());
    }

    private static PaymentTransactionDto ToDto(PaymentTransaction t) =>
        new(t.Id, t.BillId, t.Reference, t.Amount, t.Method,
            t.Status, t.FailureReason, t.CreatedAt);
}
