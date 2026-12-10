using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;
using MDMS.Infrastructure.Data;
using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Repositories;

public class ReadRepository(
    MdmsDbContext db) : IReadRepository
{
    // Convert field values into display strings for the preview table.
    private static RowDto Row(
        int id,
        params (string Key, object? Value)[] fields)
    {
        return new RowDto(
            id,
            fields.ToDictionary(
                x => x.Key,
                x => Convert.ToString(
                    x.Value,
                    System.Globalization
                        .CultureInfo.InvariantCulture)
                    ?? ""));
    }

    // Format a date consistently for preview rows.
    private static string Date(DateTime date)
        => date.ToString("yyyy-MM-dd");

    // Build the rows, summary metrics, and charts for a preview page.
    public async Task<PageDto?> ReadAsync(
        string feature,
        ReadFilter filter)
    {
        var users = await db.Users
    .AsNoTracking()
    .OrderBy(x => x.Id)
    .ToListAsync();

var zones = await db.Zones
    .AsNoTracking()
    .OrderBy(x => x.Id)
    .ToListAsync();

        var allMeters = await db.Meters
            .AsNoTracking()
            .ToListAsync();

        // Use the first zone and its active consumer as the preview identities.
       if (!filter.AuthenticatedUserId.HasValue)
    return null;

var signedInUser = users.FirstOrDefault(x =>
    x.Id == filter.AuthenticatedUserId.Value &&
    x.Status == "Active");

if (signedInUser == null)
    return null;

var zone = zones.FirstOrDefault(x =>
    x.Id == filter.AuthenticatedZoneId);

// Enterprise dashboards do not have an assigned zone.
// Keep a fallback only for existing display calculations.

zone ??= zones.FirstOrDefault();

if (zone == null)
    return null;

var customer = filter.Role == "user"
    ? signedInUser
    : users.FirstOrDefault(x =>
        x.Role == "Consumer" &&
        x.ZoneId == zone.Id &&
        x.Status == "Active");

if (filter.Role == "user" &&
    customer?.Role != "Consumer")
{
    return null;
}

if (filter.Role == "zone" &&
    signedInUser.ZoneId != zone.Id)
{
    return null;
}

// Compatibility with existing preview calculations.
customer ??= signedInUser;

        // Scope meters to the preview consumer, zone admin, or enterprise filters.
        var meters = allMeters.Where(m =>
    filter.Role == "user"
        ? m.UserId == signedInUser.Id

        : filter.Role == "zone"
            ? m.ZoneId == signedInUser.ZoneId

            : !filter.ZoneId.HasValue ||
              m.ZoneId == filter.ZoneId)
    .ToList();

        var people = users.Where(u =>
    filter.Role == "zone"
        ? u.ZoneId == signedInUser.ZoneId &&
          u.Role == "Consumer"

        : filter.Role == "user"
            ? u.Id == signedInUser.Id

            : !filter.ZoneId.HasValue ||
              u.ZoneId == filter.ZoneId)
    .ToList();

        var meterIds = meters
            .Select(m => m.Id)
            .ToArray();

        if (filter.MeterId.HasValue &&
    !meterIds.Contains(filter.MeterId.Value))
{
    return null;
}

if (feature is "meter-detail" or "readings")
{
    if (filter.Id.HasValue &&
        !meterIds.Contains(filter.Id.Value))
    {
        return null;
    }
}

if (feature == "customer-detail" &&
    filter.Id.HasValue &&
    !people.Any(x => x.Id == filter.Id.Value))
{
    return null;
}
        var rows = new List<RowDto>();
        var stats = new List<StatDto>();
        var charts = new List<SeriesDto>();

        // HELPER METHODS

        // Resolve a meter owner's name from the loaded users.
        string Owner(int id) =>
            users.FirstOrDefault(x => x.Id == id)?.Name
                ?? "-";

        // Resolve a zone name from the loaded zones.
        string ZoneName(int id) =>
            zones.FirstOrDefault(x => x.Id == id)?.Name
                ?? "-";

        // Project a meter into the fields used by preview tables.
        RowDto MeterRow(Meter m) => Row(
            m.Id,
            ("Meter", m.MeterNumber),
            ("Owner", Owner(m.UserId)),
            ("Status", m.Status),
            ("Last reading", m.LastReading),
            ("Zone", ZoneName(m.ZoneId)));

        // Project a user into the fields used by preview tables.
        RowDto UserRow(User u) => Row(
            u.Id,
            ("Name", u.Name),
            ("Email", u.Email),
            ("Phone", u.Phone),
            ("Role", u.Role),
            ("Zone", u.ZoneId.HasValue
                ? ZoneName(u.ZoneId.Value)
                : "All"),
            ("Meters", allMeters.Count(
                m => m.UserId == u.Id)),
            ("Status", u.Status));

        // ALERTS

        var alerts = new List<Alert>();
var bills = new List<Bill>();

if (feature == "alerts" ||
    (feature == "dashboard" &&
     filter.Role != "user"))
{
    alerts = await db.Alerts
        .AsNoTracking()
        .Where(x => meterIds.Contains(x.MeterId))
        .OrderByDescending(x => x.Timestamp)
        .ToListAsync();
}

if (feature == "bills" ||
    feature == "bill-detail" ||
    (feature == "dashboard" &&
     filter.Role == "user"))
{
    bills = await db.Bills
        .AsNoTracking()
        .Where(x => x.UserId == customer.Id)
        .OrderByDescending(x => x.Month)
        .ToListAsync();
}

        // GET READINGS WITH DATE FILTERS

        // Load chronological readings for the selected meters and dates.
        async Task<List<Reading>> GetReadings(
            int[] ids)
        {
            var query = db.Readings
                .AsNoTracking()
                .Where(x => ids.Contains(x.MeterId));

            if (filter.From.HasValue)
            {
                var from = DateTime.SpecifyKind(
                    filter.From.Value.Date,
                    DateTimeKind.Utc);

                query = query.Where(
                    x => x.Date >= from);
            }

            if (filter.To.HasValue)
            {
                // Use next-day midnight as an exclusive bound to include the entire end date.
                var to = DateTime.SpecifyKind(
                    filter.To.Value.Date.AddDays(1),
                    DateTimeKind.Utc);

                query = query.Where(
                    x => x.Date < to);
            }

            return await query
                .OrderBy(x => x.Date)
                .ToListAsync();
        }

        // CONSUMPTION CHART

        // Sum consumption in time buckets for the chosen range.
        async Task UsageChart(int[] ids)
        {
            var data = await GetReadings(ids);

            if (data.Count == 0)
                return;

            var last = filter.To?.Date
                ?? data.Max(x => x.Date).Date;

            string range = filter.Range ?? "Month";

            var monthStart = new DateTime(
                last.Year,
                last.Month,
                1,
                0, 0, 0,
                DateTimeKind.Utc);

            DateTime start = range switch
            {
                "Day" => last,
                "Week" => last.AddDays(-6),
                "Year" => monthStart.AddMonths(-11),
                _ => monthStart
            };

            var selected = data
                .Where(x =>
                    x.Date >= start &&
                    x.Date < last.AddDays(1))
                .ToList();

            string[] labels;
            double[] values;

            if (range == "Day")
            {
                labels = Enumerable.Range(0, 24)
                    .Select(h => $"{h:D2}:00")
                    .ToArray();

                values = Enumerable.Range(0, 24)
                    .Select(h => selected
                        .Where(r => r.Date.Hour == h)
                        .Sum(r => r.Units))
                    .ToArray();
            }
            else if (range == "Week")
            {
                labels = Enumerable.Range(0, 7)
                    .Select(i => start.AddDays(i)
                        .ToString("ddd"))
                    .ToArray();

                values = Enumerable.Range(0, 7)
                    .Select(i => selected
                        .Where(r => r.Date.Date ==
                            start.AddDays(i))
                        .Sum(r => r.Units))
                    .ToArray();
            }
            else if (range == "Year")
            {
                labels = Enumerable.Range(0, 12)
                    .Select(i => start.AddMonths(i)
                        .ToString("MMM"))
                    .ToArray();

                values = Enumerable.Range(0, 12)
                    .Select(i => selected
                        .Where(r =>
                            r.Date.Month ==
                            start.AddMonths(i).Month &&
                            r.Date.Year ==
                            start.AddMonths(i).Year)
                        .Sum(r => r.Units))
                    .ToArray();
            }
            else
            {
                labels = Enumerable.Range(1, 5)
                    .Select(i => $"Week {i}")
                    .ToArray();

                values = Enumerable.Range(1, 5)
                    .Select(i => selected
                        .Where(r =>
                            (r.Date.Day - 1) / 7 + 1 == i)
                        .Sum(r => r.Units))
                    .ToArray();
            }

            charts.Add(new SeriesDto(
                "Consumption (kWh)",
                labels,
                values));
        }

        // STEP 41:
        // CURRENT PERIOD VS PREVIOUS PERIOD

        // Compare consumption in the selected window with the preceding window.
        async Task ComparisonChart(int[] ids)
        {
            var data = await db.Readings
                .AsNoTracking()
                .Where(r => ids.Contains(r.MeterId))
                .OrderBy(r => r.Date)
                .ToListAsync();

            if (data.Count == 0)
                return;

            var latest = filter.To?.Date
                ?? data.Max(r => r.Date).Date;

            string range = filter.Range ?? "Week";

            int days = range switch
            {
                "Day" => 1,
                "Month" => 30,
                _ => 7
            };

            var start = filter.From?.Date
                ?? latest.AddDays(-(days - 1));

            if (start > latest)
                return;

            days = (latest - start).Days + 1;

            var previousStart = start.AddDays(-days);

            var labels = new List<string>();
            var current = new List<double>();
            var previous = new List<double>();

            // HOURLY COMPARISON

            if (range == "Day" && days == 1)
            {
                for (int hour = 0; hour < 24; hour++)
                {
                    labels.Add($"{hour:D2}:00");

                    current.Add(data
                        .Where(r =>
                            r.Date.Date == start &&
                            r.Date.Hour == hour)
                        .Sum(r => r.Units));

                    previous.Add(data
                        .Where(r =>
                            r.Date.Date == previousStart &&
                            r.Date.Hour == hour)
                        .Sum(r => r.Units));
                }
            }

            // DAILY COMPARISON

            else
            {
                for (int i = 0; i < days; i++)
                {
                    var currentDate =
                        start.AddDays(i);

                    var previousDate =
                        previousStart.AddDays(i);

                    labels.Add(
                        currentDate.ToString("dd MMM"));

                    current.Add(data
                        .Where(r =>
                            r.Date.Date == currentDate)
                        .Sum(r => r.Units));

                    previous.Add(data
                        .Where(r =>
                            r.Date.Date == previousDate)
                        .Sum(r => r.Units));
                }
            }

            charts.Add(new SeriesDto(
                "Current period",
                labels.ToArray(),
                current.ToArray()));

            charts.Add(new SeriesDto(
                "Previous period",
                labels.ToArray(),
                previous.ToArray()));
        }

        // AVERAGE CONSUMPTION BY ZONE

        // Calculate average consumption per meter for each zone.
        async Task ZoneChart()
        {
            var data = await GetReadings(
                allMeters.Select(x => x.Id)
                    .ToArray());

            var values = zones.Select(z =>
            {
                var ids = allMeters
                    .Where(m => m.ZoneId == z.Id)
                    .Select(m => m.Id)
                    .ToHashSet();

                return ids.Count == 0
                    ? 0
                    : data.Where(r =>
                        ids.Contains(r.MeterId))
                        .Sum(r => r.Units) / ids.Count;

            }).ToArray();

            charts.Add(new SeriesDto(
                "Average consumption per meter (kWh)",
                zones.Select(z => z.Name).ToArray(),
                values));
        }

        // STEP 42:
        // ENTERPRISE GROUPED CONSUMPTION CHART

        // Build a consumption series for each zone on the same time axis.
        async Task EnterpriseComparisonChart()
        {
            var data = await GetReadings(
                allMeters.Select(m => m.Id)
                    .ToArray());

            if (data.Count == 0)
                return;

            var latest = filter.To?.Date
                ?? data.Max(r => r.Date).Date;

            string range = filter.Range ?? "Month";

            int periods = range switch
            {
                "Day" => 24,
                "Week" => 7,
                "Year" => 12,
                _ => 4
            };

            var monthStart = new DateTime(
                latest.Year,
                latest.Month,
                1,
                0, 0, 0,
                DateTimeKind.Utc);

            var start = range switch
            {
                "Day" => latest.Date,
                "Week" => latest.Date.AddDays(-6),
                "Year" => monthStart.AddMonths(-11),
                _ => latest.Date.AddDays(-27)
            };

            // Find the start of an hourly, daily, weekly, or monthly bucket.
            DateTime BucketStart(int index)
            {
                return range switch
                {
                    "Day" => start.AddHours(index),
                    "Week" => start.AddDays(index),
                    "Year" => start.AddMonths(index),
                    _ => start.AddDays(index * 7)
                };
            }

            var labels = Enumerable.Range(0, periods)
                .Select(i => range switch
                {
                    "Day" => BucketStart(i)
                        .ToString("HH:mm"),

                    "Week" => BucketStart(i)
                        .ToString("dd MMM"),

                    "Year" => BucketStart(i)
                        .ToString("MMM"),

                    _ => $"Week {i + 1}"
                })
                .ToArray();

            foreach (var z in zones)
            {
                var ids = allMeters
                    .Where(m => m.ZoneId == z.Id)
                    .Select(m => m.Id)
                    .ToHashSet();

                var values = new double[periods];

                for (int i = 0; i < periods; i++)
                {
                    var from = BucketStart(i);

                    var to = BucketStart(i + 1);

                    values[i] = Math.Round(
                        data.Where(r =>
                            ids.Contains(r.MeterId) &&
                            r.Date >= from &&
                            r.Date < to &&
                            r.Date < latest.AddDays(1))
                            .Sum(r => r.Units),
                        2);
                }

                charts.Add(new SeriesDto(
                    z.Name,
                    labels,
                    values));
            }
        }

        // ALERT TABLE ROWS

        // Append alerts with their meter and zone labels to the preview rows.
        void AlertRows(IEnumerable<Alert> items)
        {
            rows.AddRange(items.Select(x => Row(
                x.Id,
                ("Message", x.Message),
                ("Severity", x.Severity),
                ("Status", x.Status),
                ("Zone", ZoneName(x.ZoneId)),
                ("Timestamp", Date(x.Timestamp)))));
        }

        // PAGE DATA

        switch (feature)
        {
            // ZONES

            case "zones":

                stats.Add(new("Total zones", zones.Count.ToString()));
                stats.Add(new("Active zones", zones.Count(z => z.Status == "Active").ToString()));
                stats.Add(new("Total meters", allMeters.Count.ToString()));
                stats.Add(new("Inactive zones", zones.Count(z => z.Status != "Active").ToString()));

                rows.AddRange(zones.Select(z => Row(
                    z.Id,
                    ("Name", z.Name),
                    ("Admin", z.Admin),
                    ("Meters", allMeters.Count(
                        m => m.ZoneId == z.Id)),
                    ("Status", z.Status))));

                break;

            // ZONE DETAILS

            case "zone-detail":

                var selectedZone = zones.FirstOrDefault(
                    z => z.Id == filter.Id);

                if (selectedZone == null)
                    return null;

                stats.Add(new(
                    "Zone", selectedZone.Name));

                stats.Add(new(
                    "Admin", selectedZone.Admin));

                stats.Add(new(
                    "Location", selectedZone.Location));

                rows.AddRange(allMeters
                    .Where(m =>
                        m.ZoneId == selectedZone.Id)
                    .Select(MeterRow));

                break;

            // CUSTOMERS AND USERS

            case "customers":
case "users":

    var selectedUsers = people
        .Where(u =>
            feature == "users" ||
            u.Role == "Consumer")
        .ToList();

    if (filter.UserType == "Admins")
    {
        selectedUsers = selectedUsers
            .Where(u => u.Role != "Consumer")
            .ToList();
    }
    else if (filter.UserType == "Consumers")
    {
        selectedUsers = selectedUsers
            .Where(u => u.Role == "Consumer")
            .ToList();
    }

    rows.AddRange(
        selectedUsers.Select(UserRow));

    if (feature == "users")
    {
        int year = filter.Year ?? DateTime.UtcNow.Year;

        // Use the start of the next year to calculate year-end user counts.
        var yearEnd = new DateTime(
            year + 1, 1, 1,
            0, 0, 0,
            DateTimeKind.Utc);

        var yearUsers = selectedUsers
            .Where(u => u.CreatedAt < yearEnd)
            .ToList();

        int deactivated = yearUsers.Count(u =>
            u.DeactivatedAt.HasValue &&
            u.DeactivatedAt.Value < yearEnd);

        int active = yearUsers.Count - deactivated;

        charts.Add(new SeriesDto(
            "User status",
            new[] { "Active", "Deactivated" },
            new double[] { active, deactivated }));
    }

    break;

            // CUSTOMER DETAILS

            case "customer-detail":

                var person = people.FirstOrDefault(
                    u => u.Id == filter.Id &&
                         u.Role == "Consumer");

                if (person == null)
                    return null;

                stats.Add(new(
                    "Customer", person.Name));

                stats.Add(new(
                    "Email", person.Email));

                stats.Add(new(
                    "Phone", person.Phone));

                rows.AddRange(meters
                    .Where(m => m.UserId == person.Id)
                    .Select(MeterRow));

                break;

            // METERS

            case "meters":

                rows.AddRange(meters.Select(MeterRow));

                if (filter.Role == "enterprise")
                    await ZoneChart();

                break;

            // METER DETAILS AND METER DATA

            case "meter-detail":
            case "readings":

                var selected = meters.Where(m =>
                    (!filter.Id.HasValue ||
                        m.Id == filter.Id) &&
                    (!filter.MeterId.HasValue ||
                        m.Id == filter.MeterId))
                    .ToList();

                if (selected.Count == 0 &&
                    (filter.Id.HasValue ||
                     feature == "meter-detail"))
                    return null;

                if (feature == "meter-detail")
                {
                    var m = selected.First();

                    stats.AddRange(MeterRow(m).Fields
                        .Select(x =>
                            new StatDto(
                                x.Key, x.Value)));

                    stats.Add(new(
                        "Address", m.Address));

                    stats.Add(new(
                        "Installed",
                        Date(m.InstalledDate)));

                    stats.Add(new(
                        "Tariff", m.TariffCategory));
                }

                var ids = selected
                    .Select(m => m.Id)
                    .ToArray();

                // STEP 41 CHANGE

                if (feature == "readings")
                    await ComparisonChart(ids);
                else
                    await UsageChart(ids);

                var readings = await GetReadings(ids);

if (!filter.From.HasValue &&
    !filter.To.HasValue &&
    readings.Count > 0)
{
    var latest = readings.Max(r => r.Date).Date;

    var start = filter.Range switch
    {
        "Day" => latest,
        "Week" => latest.AddDays(-6),
        "Year" => latest.AddYears(-1).AddDays(1),
        _ => latest.AddDays(-29)
    };

    readings = readings
        .Where(r => r.Date >= start &&
                    r.Date < latest.AddDays(1))
        .ToList();
}

                rows.AddRange(readings
                    .OrderByDescending(x => x.Date)
                    .Select(x => Row(
                        x.Id,
                        ("Date",
                            x.Date.ToString(
                                "yyyy-MM-dd HH:mm")),
                        ("Reading", x.Value),
                        ("Difference", x.Units),
                        ("Notes", x.Notes))));

                break;

            // BILLS

            case "bills":

                rows.AddRange(bills.Select(b => Row(
                    b.Id,
                    ("Month",
                        b.Month.ToString("MMM yyyy")),
                    ("Amount", b.Amount),
                    ("Due date", Date(b.DueDate)),
                    ("Status", b.Status))));

                break;

            // BILL DETAILS

            case "bill-detail":

                var bill = await db.Bills
    .AsNoTracking()
    .FirstOrDefaultAsync(x =>
        x.Id == filter.Id &&
        x.UserId == signedInUser.Id);

if (bill == null)
    return null;

                stats.Add(new(
                    "Month",
                    bill.Month.ToString("MMM yyyy")));

                stats.Add(new(
                    "Amount",
                    $"₹{bill.Amount:F2}"));

                stats.Add(new(
                    "Due date",
                    Date(bill.DueDate)));

                stats.Add(new(
                    "Status", bill.Status));

                var days = await db.BillDays
                    .AsNoTracking()
                    .Where(x => x.BillId == bill.Id)
                    .OrderBy(x => x.Date)
                    .ToListAsync();

                rows.AddRange(days.Select(x => Row(
                    x.Id,
                    ("Date", Date(x.Date)),
                    ("Reading", x.Reading),
                    ("Consumption", x.Consumption),
                    ("Cost", x.Cost))));

                break;

            // ALERTS

            case "alerts":

    var filteredAlerts = alerts.AsEnumerable();

    if (!string.IsNullOrWhiteSpace(filter.Severity))
    {
        filteredAlerts = filteredAlerts.Where(a =>
            a.Severity == filter.Severity);
    }

    AlertRows(filteredAlerts);

    break;

            // NOTIFICATIONS

            case "notifications":

                var notifications =
                    await db.Notifications
                        
                        .AsNoTracking()
                        .Where(x => x.UserId == signedInUser.Id)
                        .OrderByDescending(
                            x => x.Timestamp)
                        .ToListAsync();

                rows.AddRange(
                    notifications.Select(n => Row(
                        n.Id,
                        ("Type", n.Type),
                        ("Message", n.Message),
                        ("Status",
                            n.IsRead ? "Read" : "Unread"),
                        ("Date", Date(n.Timestamp)))));

                break;

            // AUDIT LOGS

            case "audit-logs":

    var logQuery = db.AuditLogs.AsNoTracking();

    if (!string.IsNullOrWhiteSpace(filter.AuditUser))
    {
        logQuery = logQuery.Where(x =>
            x.User == filter.AuditUser);
    }

    if (filter.From.HasValue)
    {
        var fromDate = DateTime.SpecifyKind(
            filter.From.Value.Date,
            DateTimeKind.Utc);

        logQuery = logQuery.Where(x =>
            x.Timestamp >= fromDate);
    }

    if (filter.To.HasValue)
    {
        var toDate = DateTime.SpecifyKind(
            filter.To.Value.Date.AddDays(1),
            DateTimeKind.Utc);

        logQuery = logQuery.Where(x =>
            x.Timestamp < toDate);
    }

    var logs = await logQuery
        .OrderByDescending(x => x.Timestamp)
        .ToListAsync();

    rows.AddRange(logs.Select(x => Row(
        x.Id,
        ("Timestamp",
            x.Timestamp.ToString("yyyy-MM-dd HH:mm")),
        ("User", x.User),
        ("Action", x.Action),
        ("Resource", x.Resource),
        ("Status", x.Status))));

    break;

            // PROFILE

            case "profile":

                var profile = signedInUser;

                if (profile == null)
                    return null;

                rows.Add(UserRow(profile));

                var preferences =
                    await db.UserNotificationPreferences
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x =>
                            x.UserId == profile.Id);

                if (preferences != null)
                {
                    stats.Add(new(
                        "Email notifications",
                        preferences.EmailEnabled
                            .ToString()));

                    stats.Add(new(
                        "SMS notifications",
                        preferences.SmsEnabled
                            .ToString()));
                }

                break;

            // SETTINGS

            case "settings":

                if (filter.Role == "zone")
                {
                    var settings = await db.ZoneSettings
                        .AsNoTracking()
                        .FirstOrDefaultAsync(
                            x => x.ZoneId == zone.Id);

                    if (settings == null)
                        return null;

                    rows.Add(Row(
                        settings.Id,
                        ("High consumption",
                            settings.HighConsumption),
                        ("Low consumption",
                            settings.LowConsumption),
                        ("Abnormal frequency",
                            settings.AbnormalFrequency),
                        ("Inactive duration",
                            settings.InactiveDuration),
                        ("Email",
                            settings.EmailEnabled),
                        ("SMS",
                            settings.SmsEnabled)));
                }
                else
                {
                    var settings =
                        await db.EnterpriseSettings
                            .AsNoTracking()
                            .FirstOrDefaultAsync();

                    if (settings == null)
                        return null;

                    rows.Add(Row(
                        settings.Id,
                        ("Retention days",
                            settings.RetentionDays),
                        ("Auto logout",
                            settings.AutoLogoutMinutes),
                        ("Audit retention",
                            settings.AuditRetentionDays),
                        ("Time zone",
                            settings.TimeZone),
                        ("Language",
                            settings.Language),
                        ("Currency",
                            settings.Currency),
                        ("Email",
                            settings.EmailEnabled),
                        ("SMS",
                            settings.SmsEnabled)));
                }

                break;

            // STEP 42:
            // UPDATED REPORTS

            case "reports":

                var reportMeters = meters
                    .Where(m =>
                        !filter.MeterId.HasValue ||
                        m.Id == filter.MeterId)
                    .ToList();

                var reportIds = reportMeters
                    .Select(m => m.Id)
                    .ToArray();

                if (filter.Role == "enterprise")
                    await EnterpriseComparisonChart();
                else
                    await UsageChart(reportIds);

                var reportReadings =
                    await GetReadings(reportIds);

                rows.AddRange(
                    reportMeters.Select(m => Row(
                        m.Id,
                        ("Meter", m.MeterNumber),
                        ("Owner", Owner(m.UserId)),
                        ("Zone", ZoneName(m.ZoneId)),
                        ("Consumption (kWh)",
                            Math.Round(reportReadings
                                .Where(r =>
                                    r.MeterId == m.Id)
                                .Sum(r => r.Units), 2)),
                        ("Readings",
                            reportReadings.Count(r =>
                                r.MeterId == m.Id))
                    )));

                break;

            // DASHBOARDS

            case "dashboard":

                // END-USER DASHBOARD

                if (filter.Role == "user")
                {
                    var latest = bills.FirstOrDefault();

                    var paid = bills
                        .Where(b => b.Status == "Paid")
                        .OrderByDescending(b => b.PaidOn)
                        .FirstOrDefault();

                    stats.Add(new(
                        "Welcome", customer.Name));

                    stats.Add(new(
                        "Zone",
                        customer.ZoneId.HasValue
                            ? ZoneName(
                                customer.ZoneId.Value)
                            : "-"));

                    stats.Add(new(
                        "Latest bill",
                        $"₹{latest?.Amount ?? 0:F2}"));

                    stats.Add(new(
                        "Due date",
                        latest == null
                            ? "-"
                            : Date(latest.DueDate)));

                    stats.Add(new(
                        "Outstanding",
                        $"₹{bills.Where(b =>
                            b.Status != "Paid")
                            .Sum(b => b.Amount):F2}"));

                    stats.Add(new(
                        "Last payment",
                        $"₹{paid?.Amount ?? 0:F2}"));

                    stats.Add(new(
                        "Paid on",
                        paid?.PaidOn?
                            .ToString("dd MMM yyyy")
                            ?? "-"));

                    var data =
                        await GetReadings(meterIds);

                    if (data.Count > 0)
                    {
                        var lastReading = data
                            .OrderByDescending(x => x.Date)
                            .First();

                        var last = lastReading.Date;

                        stats.Add(new(
                            "Last synced",
                            last.ToString("g")));

                        stats.Add(new(
                            "Consumption (kWh)",
                            data.Where(r =>
                                r.Date.Month ==
                                    last.Month &&
                                r.Date.Year ==
                                    last.Year)
                                .Sum(r => r.Units)
                                .ToString("F2")));

                        stats.Add(new(
                            "Source meter",
                            meters.FirstOrDefault(m =>
                                m.Id ==
                                lastReading.MeterId)
                                ?.MeterNumber ?? "-"));
                    }
                    else
                    {
                        stats.Add(new(
                            "Last synced", "-"));

                        stats.Add(new(
                            "Consumption (kWh)", "0"));

                        stats.Add(new(
                            "Source meter",
                            meters.FirstOrDefault()
                                ?.MeterNumber ?? "-"));
                    }

                    await UsageChart(meterIds);
                }

                // ZONE ADMIN DASHBOARD

                else if (filter.Role == "zone")
                {
                    stats.Add(new(
                        "Active meters",
                        meters.Count(m =>
                            m.Status == "Active")
                            .ToString()));

                    var data =
                        await GetReadings(meterIds);

                    // Anchor the monthly comparison to the most recent available reading.
                    var latestReading = data.Count == 0
                        ? DateTime.UtcNow
                        : data.Max(r => r.Date);

                    var currentMonth = new DateTime(
                        latestReading.Year,
                        latestReading.Month,
                        1,
                        0, 0, 0,
                        DateTimeKind.Utc);

                    var previousMonth =
                        currentMonth.AddMonths(-1);

                    double currentAverage = meters.Count == 0
                        ? 0
                        : data.Where(r =>
                            r.Date >= currentMonth &&
                            r.Date < currentMonth.AddMonths(1))
                            .Sum(r => r.Units) / meters.Count;

                    double previousAverage = meters.Count == 0
                        ? 0
                        : data.Where(r =>
                            r.Date >= previousMonth &&
                            r.Date < currentMonth)
                            .Sum(r => r.Units) / meters.Count;

                    double change = previousAverage == 0
                        ? 0
                        : (currentAverage - previousAverage)
                            / previousAverage * 100;

                    stats.Add(new(
                        "Average monthly usage",
                        $"{currentAverage:F2} kWh"));

                    stats.Add(new(
                        "Compared with previous month",
                        $"{change:+0.0;-0.0;0.0}%"));

                    stats.Add(new(
                        "Pending alerts",
                        alerts.Count(a =>
                            a.Status == "Pending")
                            .ToString()));

                    await UsageChart(meterIds);
                }

                // ENTERPRISE DASHBOARD

                else
                {
                    stats.Add(new(
                        "Total zones",
                        zones.Count.ToString()));

                    stats.Add(new(
                        "Total meters",
                        allMeters.Count.ToString()));


var criticalAlerts = alerts
    .Where(a => a.Severity == "Critical")
    .ToList();

var resolvedCriticalAlerts = criticalAlerts.Count(a =>
    string.Equals(
        a.Status,
        "Resolved",
        StringComparison.OrdinalIgnoreCase));

var unresolvedCriticalAlerts = criticalAlerts
    .Where(a =>
        !string.Equals(
            a.Status,
            "Resolved",
            StringComparison.OrdinalIgnoreCase))
    .ToList();

stats.Add(new(
    "Critical alerts",
    unresolvedCriticalAlerts.Count.ToString(),
    new Dictionary<string, int>
    {
        ["Pending"] = unresolvedCriticalAlerts.Count,
        ["Resolved"] = resolvedCriticalAlerts
    }));

await ZoneChart();

// Show only unresolved critical alerts in Recent Critical Alerts.
AlertRows(unresolvedCriticalAlerts.Take(5));

                }

                break;

            default:

                return null;
        }

        // REMOVE ZONE COLUMN FOR ZONE ADMIN

        if (filter.Role == "zone")
        {
            foreach (var row in rows)
                row.Fields.Remove("Zone");
        }

        // SEARCH FILTER

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            rows.RemoveAll(row =>
                !row.Fields.Values.Any(value =>
                    value.Contains(
                        filter.Search,
                        StringComparison.OrdinalIgnoreCase)));
        }

        // STATUS FILTER

        var isAdminAlertList = feature == "alerts" && filter.Role is "enterprise" or "zone";

        if (isAdminAlertList && string.Equals(filter.Status, "Open", StringComparison.OrdinalIgnoreCase))
        {
            rows.RemoveAll(row => row.Fields.GetValueOrDefault("Status") == "Resolved");
        }
        else if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            rows.RemoveAll(row =>
                !row.Fields.TryGetValue(
                    "Status", out var status) ||
                !string.Equals(
                    status,
                    filter.Status,
                    StringComparison.OrdinalIgnoreCase));
        }

        if (isAdminAlertList && string.Equals(filter.Severity, "Critical", StringComparison.OrdinalIgnoreCase))
        {
            rows = rows.OrderBy(row => row.Fields.GetValueOrDefault("Status") == "Resolved").ToList();
        }

        // FINAL RESPONSE

        return new PageDto(
            feature,
            rows,
            stats,
            charts);
    }
}