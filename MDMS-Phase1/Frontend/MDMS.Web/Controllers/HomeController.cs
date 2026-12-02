using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Models;
using MDMS.Web.Services;

namespace MDMS.Web.Controllers;

public class HomeController(ZoneApiClient apiClient) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = new DashboardViewModel();
        try
        {
            model.Zones = await apiClient.GetZonesAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            model.ApiUnavailable = true;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            model.ApiUnavailable = true;
        }
        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    public async Task<IActionResult> Module(string module, CancellationToken cancellationToken)
    {
        var key = module?.Trim().ToLowerInvariant() ?? "zones";
        var model = new ReadOnlyModuleViewModel
        {
            Title = key switch { "meters" => "Meter management", "customers" => "Customers", "bills" => "Bills & payments", "alerts" => "Alerts", "activity" => "Audit log", _ => "Zones" },
            Description = key switch { "meters" => "Registered meters and their current assignment.", "customers" => "Customer accounts in the MDMS network.", "bills" => "Monthly bills and payment status.", "alerts" => "Network alerts and their current status.", "activity" => "Recent audit events recorded by the platform.", _ => "Service areas, assigned administrators and coverage." },
            PrimaryHeading = key == "meters" ? "METER" : key == "customers" ? "CUSTOMER" : key == "bills" ? "CUSTOMER" : key == "alerts" ? "ALERT" : key == "activity" ? "ACTOR" : "ZONE",
            SecondaryHeading = key switch { "meters" => "OWNER · ZONE", "customers" => "EMAIL · ZONE", "bills" => "METER · PERIOD", "alerts" => "ZONE · CUSTOMER", "activity" => "RESOURCE · DETAILS", _ => "LOCATION · PINCODE" },
            ValueHeading = key == "meters" ? "LAST READING" : key == "customers" ? "METERS" : key == "bills" ? "AMOUNT" : key == "alerts" ? "SEVERITY" : key == "activity" ? "ACTION" : "CUSTOMERS · METERS"
        };
        if (key == "activity") model.StatusHeading = "DATE";

        try
        {
            model.Rows = key switch
            {
                "meters" => (await apiClient.GetMetersAsync(cancellationToken)).Select(x => new ReadOnlyModuleRow(x.SerialNumber, $"{x.OwnerName} · {x.ZoneName}", x.LastReading?.ToString("N2") ?? "No reading", x.Status)).ToArray(),
                "customers" => (await apiClient.GetCustomersAsync(cancellationToken)).Select(x => new ReadOnlyModuleRow(x.Name, $"{x.Email} · {x.ZoneName}", x.MeterCount.ToString("N0"), x.Status)).ToArray(),
                "bills" => (await apiClient.GetBillsAsync(cancellationToken)).Select(x => new ReadOnlyModuleRow(x.CustomerName, $"{x.MeterSerialNumber} · {x.PeriodStart:MMM yyyy}", x.Amount.ToString("C"), x.Status)).ToArray(),
                "alerts" => (await apiClient.GetAlertsAsync(cancellationToken)).Select(x => new ReadOnlyModuleRow(x.Title, $"{x.ZoneName ?? "Enterprise"} · {x.CustomerName ?? "All customers"}", x.Severity, x.Status)).ToArray(),
                "activity" => (await apiClient.GetAuditEntriesAsync(cancellationToken)).Select(x => new ReadOnlyModuleRow(x.ActorName ?? "System", $"{x.Resource} · {x.Details}", x.Action, x.CreatedAt.ToLocalTime().ToString("g"))).ToArray(),
                _ => (await apiClient.GetZonesAsync(cancellationToken)).Select(x => new ReadOnlyModuleRow(x.Name, $"{x.Location} · {x.Pincode}", $"{x.CustomerCount} · {x.MeterCount}", x.Status)).ToArray()
            };
        }
        catch (HttpRequestException)
        {
            model.ApiUnavailable = true;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            model.ApiUnavailable = true;
        }
        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = HttpContext.TraceIdentifier });
    }
}
