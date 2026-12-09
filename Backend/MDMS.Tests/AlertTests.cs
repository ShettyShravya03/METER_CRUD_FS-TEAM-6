using MDMS.Application.Common;
using MDMS.Application.DTOs;
using MDMS.Domain.Services;
using Xunit;

namespace MDMS.Tests;

public class ConsumptionAlertRuleTests
{
    [Theory]
    [InlineData(260, 200, true)]    // MTR-1001 in the brief
    [InlineData(145, 200, false)]   // MTR-1002 in the brief
    [InlineData(200, 200, false)]   // equal to the threshold: no alert
    [InlineData(200.01, 200, true)]
    public void Only_values_strictly_above_the_threshold_are_high(
        double consumption, double threshold, bool expected)
    {
        Assert.Equal(expected,
            ConsumptionAlertRule.IsHighConsumption(
                (decimal)consumption, (decimal)threshold));
    }
}

public class AlertServiceTests
{
    private static MeterPeriodRequest Req(int meterId) =>
        new() { MeterId = meterId, Year = 2026, Month = 11 };

    [Fact]
    public async Task High_consumption_creates_a_persisted_alert_and_notification()
    {
        using var db = TestSupport.NewDb();
        var svc = TestSupport.Alerts(db, TestSupport.Enterprise());

        var result = await svc.EvaluateAsync(Req(1));   // 260 kWh > 200

        Assert.True(result.Value!.AlertCreated);
        var alert = Assert.Single(db.Alerts);
        Assert.Equal(1, alert.MeterId);
        Assert.Equal(260d, alert.Consumption);
        Assert.Equal(200d, alert.Threshold);
        Assert.Equal("HighConsumption", alert.Type);
        Assert.Single(db.Notifications.Where(n => n.UserId == 3));
    }

    [Fact]
    public async Task Consumption_below_threshold_creates_no_alert()
    {
        using var db = TestSupport.NewDb();
        var svc = TestSupport.Alerts(db, TestSupport.Enterprise());

        var result = await svc.EvaluateAsync(Req(2));   // 145 kWh <= 200

        Assert.False(result.Value!.AlertCreated);
        Assert.Empty(db.Alerts);
    }

    [Fact]
    public async Task Evaluating_the_same_period_twice_does_not_duplicate()
    {
        using var db = TestSupport.NewDb();
        var svc = TestSupport.Alerts(db, TestSupport.Enterprise());

        await svc.EvaluateAsync(Req(1));
        var again = await svc.EvaluateAsync(Req(1));

        Assert.False(again.Value!.AlertCreated);
        Assert.Single(db.Alerts);
    }

    [Fact]
    public async Task Generating_a_bill_also_raises_the_alert()
    {
        using var db = TestSupport.NewDb();

        await TestSupport.BillingSvc(db, TestSupport.Consumer())
            .GenerateAsync(Req(1));

        Assert.Single(db.Alerts);
    }

    [Fact]
    public async Task Users_see_only_alerts_in_their_scope()
    {
        using var db = TestSupport.NewDb();
        var admin = TestSupport.Enterprise();
        await TestSupport.Alerts(db, admin).EvaluateAsync(Req(1));   // zone 1, owner 3
        await TestSupport.Alerts(db, admin, 100m).EvaluateAsync(Req(2)); // zone 2, owner 4

        var own = await TestSupport.Alerts(db, TestSupport.Consumer(3))
            .ListAsync(null, null, null, 1, 50);
        var zone1 = await TestSupport.Alerts(db, TestSupport.ZoneAdmin(1))
            .ListAsync(null, 2, null, 1, 50);   // zoneId param is ignored for zone admins
        var all = await TestSupport.Alerts(db, admin)
            .ListAsync(null, null, null, 1, 50);

        Assert.Single(own.Items);
        Assert.Equal(1, own.Items[0].MeterId);
        Assert.Single(zone1.Items);
        Assert.Equal(1, zone1.Items[0].ZoneId);
        Assert.Equal(2, all.Total);
    }

    [Fact]
    public async Task Consumers_cannot_evaluate_alerts()
    {
        using var db = TestSupport.NewDb();

        var result = await TestSupport.Alerts(db, TestSupport.Consumer())
            .EvaluateAsync(Req(1));

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }
}
