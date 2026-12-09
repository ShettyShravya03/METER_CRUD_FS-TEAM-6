using MDMS.Application.Common;
using MDMS.Application.DTOs;
using MDMS.Domain.Services;
using Xunit;

namespace MDMS.Tests;

public class BillCalculatorTests
{
    [Fact]
    public void Calculates_fixed_rate_bill_from_brief_example()
    {
        var bill = BillCalculator.Calculate(1250m, 1400m, 5m);

        Assert.Equal(150m, bill.Consumption);
        Assert.Equal(750m, bill.Amount);
    }

    [Fact]
    public void Same_readings_and_tariff_always_give_same_amount()
    {
        var a = BillCalculator.Calculate(1250m, 1400m, 5m);
        var b = BillCalculator.Calculate(1250m, 1400m, 5m);

        Assert.Equal(a, b);
    }

    [Fact]
    public void Rounds_amount_to_two_decimals()
    {
        var bill = BillCalculator.Calculate(100m, 100.33m, 5m);

        Assert.Equal(0.33m, bill.Consumption);
        Assert.Equal(1.65m, bill.Amount);
    }

    [Fact]
    public void Closing_below_opening_is_rejected()
    {
        Assert.Throws<ArgumentException>(
            () => BillCalculator.Calculate(500m, 400m, 5m));
    }
}

public class BillingServiceTests
{
    private static readonly MeterPeriodRequest NovMtr1001 =
        new() { MeterId = 1, Year = 2026, Month = 11 };

    [Fact]
    public async Task Generates_and_saves_bill_from_persisted_readings()
    {
        using var db = TestSupport.NewDb();
        var svc = TestSupport.BillingSvc(db, TestSupport.Consumer());

        var result = await svc.GenerateAsync(NovMtr1001);

        Assert.Equal(ResultStatus.Created, result.Status);
        Assert.Equal(260m, result.Value!.Consumption);
        Assert.Equal(1300m, result.Value.Amount);   // 260 x INR 5
        Assert.Equal("Unpaid", result.Value.Status);
        Assert.Single(db.Bills.Where(b => b.MeterId == 1));
    }

    [Fact]
    public async Task Second_bill_for_same_meter_and_period_is_rejected()
    {
        using var db = TestSupport.NewDb();
        var svc = TestSupport.BillingSvc(db, TestSupport.Consumer());

        await svc.GenerateAsync(NovMtr1001);
        var duplicate = await svc.GenerateAsync(NovMtr1001);

        Assert.Equal(ResultStatus.Conflict, duplicate.Status);
        Assert.Equal(1, db.Bills.Count(b => b.MeterId == 1));
    }

    [Fact]
    public async Task Period_without_readings_is_invalid()
    {
        using var db = TestSupport.NewDb();
        var svc = TestSupport.BillingSvc(db, TestSupport.Enterprise());

        var result = await svc.GenerateAsync(
            new MeterPeriodRequest { MeterId = 3, Year = 2026, Month = 11 });

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task Consumer_cannot_bill_someone_elses_meter()
    {
        using var db = TestSupport.NewDb();
        var svc = TestSupport.BillingSvc(db, TestSupport.Consumer(3));

        var result = await svc.GenerateAsync(
            new MeterPeriodRequest { MeterId = 2, Year = 2026, Month = 11 });

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    [Fact]
    public async Task Consumer_lists_only_own_bills()
    {
        using var db = TestSupport.NewDb();

        await TestSupport.BillingSvc(db, TestSupport.Enterprise())
            .GenerateAsync(NovMtr1001);
        await TestSupport.BillingSvc(db, TestSupport.Enterprise())
            .GenerateAsync(new MeterPeriodRequest { MeterId = 2, Year = 2026, Month = 11 });

        var mine = await TestSupport.BillingSvc(db, TestSupport.Consumer(3))
            .ListAsync(null, null, 1, 50);

        Assert.Single(mine.Items);
        Assert.Equal("MTR-1001", mine.Items[0].MeterNumber);
    }

    [Fact]
    public async Task Zone_admin_cannot_read_a_bill_from_another_zone()
    {
        using var db = TestSupport.NewDb();

        var created = await TestSupport.BillingSvc(db, TestSupport.Enterprise())
            .GenerateAsync(new MeterPeriodRequest { MeterId = 2, Year = 2026, Month = 11 });

        var result = await TestSupport.BillingSvc(db, TestSupport.ZoneAdmin(1))
            .GetAsync(created.Value!.Id);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }
}
