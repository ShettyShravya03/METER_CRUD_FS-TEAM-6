using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Persistence;

public static class DevelopmentDataSeeder
{
    public static async Task SeedAsync(MdmsDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(cancellationToken)) return;

        var zoneNames = new[] { "Whitefield", "Koramangala", "Indiranagar", "Jayanagar" };
        var locations = new[] { "East Bengaluru", "South Bengaluru", "Central Bengaluru", "South Bengaluru" };
        var zones = zoneNames.Select((name, index) => new Zone
        {
            Name = name, Location = locations[index], Pincode = new[] { "560066", "560034", "560038", "560041" }[index],
            Description = $"{name} metering zone", Status = RecordStatus.Active
        }).ToArray();

        var admins = zones.Select((zone, index) => new User
        {
            Name = new[] { "Priya Sharma", "Rahul Nair", "Ananya Rao", "Vikram Das" }[index],
            Email = $"zone.admin{index + 1}@mdms.local", Phone = $"+91-90000000{index + 1:00}", Role = UserRole.ZoneAdmin,
            ZoneId = zone.Id, Status = RecordStatus.Active
        }).ToArray();
        var customers = new List<User>();
        var meters = new List<Meter>();
        var bills = new List<Bill>();
        var readings = new List<MeterReading>();
        var billDays = new List<BillDay>();
        var preferences = new List<UserNotificationPreference>();
        var periodStart = new DateOnly(2026, 11, 1);

        for (var zoneIndex = 0; zoneIndex < zones.Length; zoneIndex++)
        for (var customerIndex = 0; customerIndex < 12; customerIndex++)
        {
            var globalIndex = zoneIndex * 12 + customerIndex;
            var customer = new User
            {
                Name = $"Customer {globalIndex + 1:000}", Email = $"customer{globalIndex + 1:000}@mdms.local",
                Phone = $"+91-91{globalIndex + 1:08}", Role = UserRole.Customer, Zone = zones[zoneIndex], Status = RecordStatus.Active
            };
            customers.Add(customer);
            preferences.Add(new UserNotificationPreference { User = customer, EmailEnabled = true, SmsEnabled = globalIndex % 2 == 0 });
            var meter = new Meter
            {
                SerialNumber = $"MD-2026-{globalIndex + 1:0000}", Owner = customer, Zone = zones[zoneIndex],
                Status = RecordStatus.Active, InstalledOn = new DateOnly(2025, (globalIndex % 12) + 1, 5),
                TariffCategory = globalIndex % 6 == 0 ? "Commercial" : "Residential"
            };
            meters.Add(meter);
            var bill = new Bill
            {
                Customer = customer, Meter = meter, PeriodStart = periodStart, PeriodEnd = periodStart.AddMonths(1).AddDays(-1),
                Amount = decimal.Round(Enumerable.Range(0, 30).Sum(day => (8m + ((globalIndex * 7 + day * 3) % 19)) * 7.5m), 2),
                DueDate = new DateOnly(2026, 12, 15), Status = globalIndex % 4 == 0 ? BillStatus.Paid : globalIndex % 7 == 0 ? BillStatus.Overdue : BillStatus.Pending
            };
            bills.Add(bill);
            for (var day = 0; day < 30; day++)
            {
                var usage = 8m + ((globalIndex * 7 + day * 3) % 19);
                billDays.Add(new BillDay { Bill = bill, Day = periodStart.AddDays(day), ConsumptionKwh = usage, Cost = decimal.Round(usage * 7.5m, 2) });
                readings.Add(new MeterReading { Meter = meter, Value = usage, RecordedAt = new DateTimeOffset(2026, 11, day + 1, 23, 55, 0, TimeSpan.Zero), Source = "Seeded daily reading" });
            }
        }

        for (var hour = 0; hour < 24; hour++)
            readings.Add(new MeterReading { Meter = meters[0], Value = 0.35m + (hour % 5) * 0.08m, RecordedAt = new DateTimeOffset(2026, 11, 30, hour, 0, 0, TimeSpan.Zero), Source = "Seeded hourly reading" });

        // Insert zones and their administrators first, then connect the optional
        // Zone.Admin relationship in a second save to avoid a circular FK insert.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Zones.AddRange(zones);
        await db.SaveChangesAsync(cancellationToken);

        db.Users.AddRange(admins);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var (zone, index) in zones.Select((value, i) => (value, i))) zone.AdminId = admins[index].Id;
        await db.SaveChangesAsync(cancellationToken);

        // Add records that reference users only after the base users have been
        // saved; otherwise EF's graph traversal can track them before AddRange.
        for (var index = 0; index < 20; index++)
        {
            var customer = customers[index % customers.Count];
            db.Alerts.Add(new Alert
            {
                Zone = zones[index % zones.Length], Customer = customer, Meter = meters[index % meters.Count],
                Title = index % 3 == 0 ? "High consumption" : index % 3 == 1 ? "Voltage fluctuation" : "Meter communication check",
                Message = $"Development sample alert {index + 1:00} for review.", Severity = index % 5 == 0 ? AlertSeverity.Critical : index % 2 == 0 ? AlertSeverity.Warning : AlertSeverity.Info,
                Status = index % 4 == 0 ? AlertStatus.Acknowledged : AlertStatus.Open,
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-index * 3)
            });
        }

        for (var index = 0; index < 15; index++)
            db.Notifications.Add(new Notification { User = customers[index], Title = "Account update", Message = $"Development sample notification {index + 1:00}.", CreatedAt = DateTimeOffset.UtcNow.AddHours(-index) });

        for (var index = 0; index < 30; index++)
            db.AuditLogs.Add(new AuditLog { Actor = admins[index % admins.Length], Action = index % 2 == 0 ? "Read" : "Updated", Resource = index % 3 == 0 ? "Zone" : "Meter", Details = "Development seed activity entry.", CreatedAt = DateTimeOffset.UtcNow.AddDays(-index) });

        db.Users.AddRange(customers);
        db.Meters.AddRange(meters);
        db.Bills.AddRange(bills);
        db.BillDays.AddRange(billDays);
        db.MeterReadings.AddRange(readings);
        db.UserNotificationPreferences.AddRange(preferences);
        db.ZoneSettings.AddRange(zones.Select(zone => new ZoneSettings { Zone = zone, HighUsageThresholdKwh = 35m, LowVoltageThreshold = 205m }));
        db.EnterpriseSettings.Add(new EnterpriseSettings());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
