using MDMS.Application.Common;
using MDMS.Application.DTOs;
using MDMS.Application.Options;
using MDMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace MDMS.Tests;

public class PaymentTests
{
    private static async Task<(MDMS.Infrastructure.Data.MdmsDbContext db, int billId)> Arrange()
    {
        var db = TestSupport.NewDb();

        var bill = await TestSupport.BillingSvc(db, TestSupport.Consumer())
            .GenerateAsync(new MeterPeriodRequest { MeterId = 1, Year = 2026, Month = 11 });

        return (db, bill.Value!.Id);
    }

    private static PaymentService Svc(
        MDMS.Infrastructure.Data.MdmsDbContext db,
        MDMS.Application.Services.CurrentUserService user) =>
        new(db, user, new AuditService(db, user),
            new MockPaymentGateway(Options.Create(new PaymentOptions())));

    [Fact]
    public async Task Successful_payment_creates_transaction_and_marks_bill_paid()
    {
        var (db, billId) = await Arrange();
        using var _ = db;

        var result = await Svc(db, TestSupport.Consumer()).PayAsync(
            billId, new MockPaymentRequest { Method = "UPI", SimulateOutcome = "Success" });

        Assert.True(result.IsSuccess);
        Assert.Equal("Succeeded", result.Value!.Transaction.Status);
        Assert.Equal("Paid", result.Value.Bill.Status);
        Assert.Equal(1300m, result.Value.Transaction.Amount);
        Assert.StartsWith("MOCK-", result.Value.Transaction.Reference);
        Assert.Equal("Paid", (await db.Bills.SingleAsync(b => b.Id == billId)).Status);
    }

    [Fact]
    public async Task Failed_payment_is_recorded_but_bill_stays_unpaid()
    {
        var (db, billId) = await Arrange();
        using var _ = db;

        var result = await Svc(db, TestSupport.Consumer()).PayAsync(
            billId, new MockPaymentRequest { Method = "Card", SimulateOutcome = "Failure" });

        Assert.True(result.IsSuccess);
        Assert.Equal("Failed", result.Value!.Transaction.Status);
        Assert.Equal("Unpaid", result.Value.Bill.Status);
        Assert.Null((await db.Bills.SingleAsync(b => b.Id == billId)).PaidOn);
        Assert.Single(db.PaymentTransactions);
    }

    [Fact]
    public async Task Paid_bill_cannot_be_paid_a_second_time()
    {
        var (db, billId) = await Arrange();
        using var _ = db;
        var svc = Svc(db, TestSupport.Consumer());

        await svc.PayAsync(billId,
            new MockPaymentRequest { Method = "UPI", SimulateOutcome = "Success" });
        var second = await svc.PayAsync(billId,
            new MockPaymentRequest { Method = "UPI", SimulateOutcome = "Success" });

        Assert.Equal(ResultStatus.Conflict, second.Status);
        Assert.Equal(1, db.PaymentTransactions.Count(t => t.Status == "Succeeded"));
    }

    [Fact]
    public async Task Only_the_owner_can_pay_or_view_payments()
    {
        var (db, billId) = await Arrange();
        using var _ = db;

        var otherConsumer = await Svc(db, TestSupport.Consumer(4)).PayAsync(
            billId, new MockPaymentRequest { Method = "UPI" });
        var admin = await Svc(db, TestSupport.Enterprise()).PayAsync(
            billId, new MockPaymentRequest { Method = "UPI" });
        var view = await Svc(db, TestSupport.Consumer(4)).ListAsync(billId);

        Assert.Equal(ResultStatus.Forbidden, otherConsumer.Status);
        Assert.Equal(ResultStatus.Forbidden, admin.Status);
        Assert.Equal(ResultStatus.NotFound, view.Status);
    }

    [Fact]
    public async Task Unknown_payment_method_is_rejected()
    {
        var (db, billId) = await Arrange();
        using var _ = db;

        var result = await Svc(db, TestSupport.Consumer()).PayAsync(
            billId, new MockPaymentRequest { Method = "Bitcoin" });

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }
}
