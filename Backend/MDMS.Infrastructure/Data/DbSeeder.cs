using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Data;

public static class DbSeeder
{
    // Populate sample records for a database that has not been seeded.
    public static async Task SeedAsync(MdmsDbContext db)
    {
        if (await db.Zones.AnyAsync())
            return;

        // Keep the related sample records in one transaction.
        await using var transaction =
            await db.Database.BeginTransactionAsync();

        // Use a fixed seed to generate repeatable sample data.
        var random = new Random(42);

        var today = new DateTime(
            2026, 12, 2, 0, 0, 0,
            DateTimeKind.Utc);

        var firstMonth = new DateTime(
            2025, 12, 1, 0, 0, 0,
            DateTimeKind.Utc);

        string[] zoneNames =
        {
            "Mangalore",
            "Udupi",
            "Surathkal",
            "Mulki"
        };

        string[] pincodes =
        {
            "575001",
            "576101",
            "575014",
            "574154"
        };

        // Zone centres for the Enterprise map.
        double[] latitudes = { 12.9141, 13.3409, 12.9810, 13.0910 };
        double[] longitudes = { 74.8560, 74.7421, 74.7940, 74.7940 };

        var zones = new List<Zone>();

        // ZONES

        for (int i = 0; i < zoneNames.Length; i++)
        {
            zones.Add(new Zone
            {
                Name = zoneNames[i],
                Location = zoneNames[i],
                Pincode = pincodes[i],
                Description =
                    $"Electricity distribution - {zoneNames[i]}",
                Admin = $"{zoneNames[i]} Admin",
                Status = "Active",
                Latitude = latitudes[i],
                Longitude = longitudes[i]
            });
        }

        db.Zones.AddRange(zones);
        await db.SaveChangesAsync();

        // ENTERPRISE ADMIN

        db.Users.Add(new User
        {
            Name = "Enterprise Admin",
            Email = "enterprise@mdms.example",
            Phone = "9000000000",
            Role = "Enterprise",
            CreatedAt = firstMonth
        });

        // ZONE ADMINS AND CUSTOMERS

        foreach (var zone in zones)
        {
            db.Users.Add(new User
            {
                Name = zone.Admin,
                Email = $"admin{zone.Id}@mdms.example",
                Phone = $"900000000{zone.Id}",
                Role = "ZoneAdmin",
                ZoneId = zone.Id,
                CreatedAt = firstMonth
            });

            for (int u = 1; u <= 12; u++)
            {
                db.Users.Add(new User
                {
                    Name = $"{zone.Name} Customer {u}",
                    Email =
                        $"customer{zone.Id}_{u}@mdms.example",
                    Phone =
                        $"91{zone.Id:D2}{u:D6}",
                    Role = "Consumer",
                    ZoneId = zone.Id,
                    CreatedAt = firstMonth,
                    Status = u == 12
                        ? "Deactivated"
                        : "Active",
                    DeactivatedAt = u == 12
                    ? today.AddDays(-10)
                    : null,
                });
            }

            db.ZoneSettings.Add(new ZoneSetting
            {
                ZoneId = zone.Id,
                HighConsumption = 350,
                LowConsumption = 10,
                AbnormalFrequency = 5,
                InactiveDuration = 7
            });
        }

        await db.SaveChangesAsync();

        var users = await db.Users
            .OrderBy(x => x.Id)
            .ToListAsync();

        var customers = users
            .Where(x => x.Role == "Consumer")
            .ToList();

        // NOTIFICATION PREFERENCES

        foreach (var user in users)
        {
            db.UserNotificationPreferences.Add(
                new UserNotificationPreference
                {
                    UserId = user.Id,
                    EmailEnabled = true,
                    SmsEnabled = true
                });
        }

        // ENTERPRISE SETTINGS

        db.EnterpriseSettings.Add(
            new EnterpriseSetting
            {
                RetentionDays = 365,
                AutoLogoutMinutes = 30,
                AuditRetentionDays = 180,
                TimeZone = "Asia/Kolkata",
                Language = "English",
                Currency = "INR"
            });

        // METERS

        foreach (var zone in zones)
        {
            var zoneCustomers = customers
                .Where(x => x.ZoneId == zone.Id)
                .ToList();

            for (int i = 0;
                i < zoneCustomers.Count; i++)
            {
                var customer = zoneCustomers[i];

                int meterCount = i < 2 ? 2 : 1;

                for (int m = 1; m <= meterCount; m++)
                {
                    db.Meters.Add(new Meter
                    {
                        MeterNumber =
                            $"MDMS-{zone.Id:D2}-{i + 1:D3}-{m}",

                        UserId = customer.Id,
                        ZoneId = zone.Id,

                        Address =
                            $"{i + 1}, Main Road, {zone.Name}",

                        Status = customer.Status,

                        InstalledDate = firstMonth,

                        TariffCategory = "Residential",

                        LastReading = 0
                    });
                }
            }
        }

        await db.SaveChangesAsync();

        var meters = await db.Meters
            .OrderBy(x => x.Id)
            .ToListAsync();

        // DAILY AND HOURLY READINGS

        foreach (var meter in meters)
        {
            double cumulative = 1000;

            for (var date = firstMonth;
                date < today;
                date = date.AddDays(1))
            {
                double units = Math.Round(
                    3 + random.NextDouble() * 12, 2);

                if (date == today.AddDays(-1))
                {
                    double hourlyUnits =
                        Math.Round(units / 24, 4);

                    for (int hour = 0; hour < 24; hour++)
                    {
                        cumulative += hourlyUnits;

                        db.Readings.Add(new Reading
                        {
                            MeterId = meter.Id,
                            Date = date.AddHours(hour),
                            Units = hourlyUnits,
                            Value = Math.Round(cumulative, 4),
                            Notes = "Hourly reading"
                        });
                    }
                }
                else
                {
                    cumulative += units;

                    db.Readings.Add(new Reading
                    {
                        MeterId = meter.Id,
                        Date = date,
                        Units = units,
                        Value = Math.Round(cumulative, 2),
                        Notes = "Daily reading"
                    });
                }
            }

            meter.LastReading =
                Math.Round(cumulative, 2);
        }

        await db.SaveChangesAsync();

        // BILLS

        foreach (var customer in customers)
        {
            for (int month = 0; month < 12; month++)
            {
                var billingMonth =
                    firstMonth.AddMonths(month);

                string status = month switch
                {
                    11 => "Pending",
                    10 => "Overdue",
                    _ => "Paid"
                };

                var dueDate = billingMonth
                    .AddMonths(1)
                    .AddDays(9);

                db.Bills.Add(new Bill
                {
                    UserId = customer.Id,
                    Month = billingMonth,
                    Amount = random.Next(800, 2400),
                    DueDate = dueDate,
                    Status = status,
                    PaidOn = status == "Paid"
                        ? dueDate.AddDays(-3)
                        : null
                });
            }
        }

        await db.SaveChangesAsync();

        // DAILY BILL BREAKDOWN

        var bills = await db.Bills.ToListAsync();

        var readings = await db.Readings
            .AsNoTracking()
            .ToListAsync();

        var readingsByMeter = readings
            .ToLookup(x => x.MeterId);

        foreach (var bill in bills)
        {
            int days = DateTime.DaysInMonth(
                bill.Month.Year,
                bill.Month.Month);

            var customerMeters = meters
                .Where(x => x.UserId == bill.UserId)
                .ToList();

            decimal dailyCost =
                Math.Round(bill.Amount / days, 2);

            for (int day = 0; day < days; day++)
            {
                var date = bill.Month.AddDays(day);

                var dailyReadings = customerMeters
                    .SelectMany(m =>
                        readingsByMeter[m.Id])
                    .Where(r => r.Date.Date == date)
                    .ToList();

                db.BillDays.Add(new BillDay
                {
                    BillId = bill.Id,
                    Date = date,

                    Reading = dailyReadings
                        .GroupBy(r => r.MeterId)
                        .Sum(g => g.Max(r => r.Value)),

                    Consumption = dailyReadings
                        .Sum(r => r.Units),

                    Cost = day == days - 1
                        ? bill.Amount -
                          dailyCost * (days - 1)
                        : dailyCost
                });
            }
        }

        // ALERTS

        string[] severities =
        {
            "Critical", "Warning", "Info"
        };

        string[] alertMessages =
        {
            "High consumption detected",
            "Meter requires maintenance",
            "Abnormal reading frequency",
            "Meter communication delayed",
            "Low consumption detected"
        };

        for (int i = 0; i < 24; i++)
        {
            var zone = zones[i % zones.Count];

            var zoneMeters = meters
                .Where(x => x.ZoneId == zone.Id)
                .ToList();

            var meter =
                zoneMeters[(i / zones.Count)
                % zoneMeters.Count];

            db.Alerts.Add(new Alert
            {
                ZoneId = meter.ZoneId,
                MeterId = meter.Id,

                Message =
                    alertMessages[i % alertMessages.Length],

                Severity =
                    severities[i % severities.Length],

                Status = i % 3 == 0
                    ? "Resolved"
                    : "Pending",

                Timestamp = today.AddHours(-i),

                IsRead = i % 2 == 0
            });
        }

        // CUSTOMER NOTIFICATIONS

        string[] notificationTypes =
        {
            "Bill Generated",
            "Payment Due",
            "Payment Received",
            "High Consumption",
            "Maintenance"
        };

        foreach (var customer in customers)
        {
            for (int i = 0; i < 15; i++)
            {
                string type = notificationTypes[
                    i % notificationTypes.Length];

                db.Notifications.Add(
                    new Notification
                    {
                        UserId = customer.Id,
                        Type = type,
                        Message = $"{type} - MDMS notification",
                        IsRead = i % 3 == 0,
                        Timestamp = today.AddDays(-i)
                    });
            }
        }

        // AUDIT LOGS

        string[] actions =
        {
            "Login",
            "View Meter",
            "View Customer",
            "View Report",
            "View Settings"
        };

        for (int i = 0; i < 40; i++)
        {
            db.AuditLogs.Add(new AuditLog
            {
                User = users[i % users.Count].Name,

                Action = actions[i % actions.Length],

                Resource = "MDMS",

                Status = i % 8 == 0
                    ? "Failed"
                    : "Success",

                Timestamp = today.AddHours(-i)
            });
        }

        await db.SaveChangesAsync();

        await transaction.CommitAsync();
    }
}