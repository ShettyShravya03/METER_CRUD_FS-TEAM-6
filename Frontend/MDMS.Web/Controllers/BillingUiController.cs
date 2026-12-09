
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

[Authorize]
public class BillingUiController(MdmsClient api) : Phase3Controller(api)
{
    [HttpGet("/billing")]
    public async Task<IActionResult> Index(
        string? status, int page = 1, CancellationToken ct = default)
    {
        Shell("/billing");

        var previous = DateTime.UtcNow.AddMonths(-1);

        var model = new BillingIndexModel
        {
            Status = status,
            Page = Math.Max(1, page),
            DefaultYear = previous.Year,
            DefaultMonth = previous.Month,
            IsConsumer = IsConsumer
        };

        try
        {
            var url = $"api/bills?page={model.Page}&pageSize=10";

            if (!string.IsNullOrWhiteSpace(status))
                url += $"&status={Uri.EscapeDataString(status)}";

            model.Bills = await Api.GetJsonAsync<Paged<BillRow>>(url)
                ?? model.Bills;

            model.Meters = await LoadMetersAsync();
        }
        catch (HttpRequestException ex)
        {
            var redirect = await HandleStatusAsync(ex.StatusCode);

            if (redirect != null)
                return redirect;

            model.Error = ApiDown;
        }
        catch (TaskCanceledException)
        {
            model.Error = "The Backend API request timed out.";
        }

        // Billing list uses Billing/Index.cshtml.
        return View("~/Views/Billing/Index.cshtml", model);
    }

    [HttpPost("/billing/generate")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(GenerateBillForm form)
    {
        var result = await Api.SendJsonAsync<BillRow>(
            HttpMethod.Post,
            "api/billing/generate",
            new
            {
                meterId = form.MeterId,
                year = form.Year,
                month = form.Month
            });

        if (result.Status == HttpStatusCode.Unauthorized)
            return await HandleStatusAsync(result.Status) ?? Redirect("/login");

        if (result.Success && result.Data != null)
        {
            Flash(
                $"Bill generated for {result.Data.MeterNumber}, " +
                $"{result.Data.PeriodStart:MMMM yyyy}: " +
                $"{result.Data.Consumption:0.##} kWh = " +
                $"INR {result.Data.Amount:N2}.",
                true);

            return Redirect($"/billing/{result.Data.Id}");
        }

        Flash(result.Message, false);
        return Redirect("/billing");
    }

    [HttpGet("/billing/{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        Shell("/billing");

        try
        {
            var detail = await Api.GetJsonAsync<BillDetailResponse>(
                $"api/bills/{id}");

            if (detail == null)
                return NotFound();

            var model = new BillDetailModel
            {
                Bill = detail.Bill,
                IsConsumer = IsConsumer,
                CanPay = IsConsumer && detail.Bill.Status != "Paid"
            };

            // Only the owner may view payments.
            // The Backend also enforces this restriction.
            if (IsConsumer)
            {
                model.Payments = await Api.GetJsonAsync<List<PaymentRow>>(
                    $"api/bills/{id}/payments") ?? new();
            }

            // Bill details use Billing/Detail.cshtml.
            return View("~/Views/Billing/Detail.cshtml", model);
        }
        catch (HttpRequestException ex)
        {
            var redirect = await HandleStatusAsync(ex.StatusCode);

            if (redirect != null)
                return redirect;

            Flash(ApiDown, false);
            return Redirect("/billing");
        }
    }

    [HttpPost("/billing/{id:int}/pay")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(int id, PayForm form)
    {
        var result = await Api.SendJsonAsync<PaymentAttemptResponse>(
            HttpMethod.Post,
            $"api/bills/{id}/payments/mock",
            new
            {
                method = form.Method,
                simulateOutcome = form.SimulateOutcome
            });

        if (result.Status == HttpStatusCode.Unauthorized)
            return await HandleStatusAsync(result.Status) ?? Redirect("/login");

        if (result.Success && result.Data != null)
        {
            var t = result.Data.Transaction;

            Flash(
                t.Status == "Succeeded"
                    ? $"Payment succeeded (ref {t.Reference}). The bill is now Paid."
                    : $"Payment failed (ref {t.Reference}): " +
                      $"{t.FailureReason ?? "declined"}. The bill is still unpaid.",
                t.Status == "Succeeded");
        }
        else
        {
            Flash(result.Message, false);
        }

        return Redirect($"/billing/{id}");
    }
}
