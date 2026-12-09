
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

[Authorize]
public class AlertsUiController(MdmsClient api) : Phase3Controller(api)
{
    [HttpGet("/consumption-alerts")]
    public async Task<IActionResult> Index(int page = 1)
    {
        Shell("/consumption-alerts");

        var previous = DateTime.UtcNow.AddMonths(-1);

        var model = new AlertsPageModel
        {
            Page = Math.Max(1, page),
            IsAdmin = IsAdmin,
            DefaultYear = previous.Year,
            DefaultMonth = previous.Month
        };

        try
        {
            model.Alerts = await Api.GetJsonAsync<Paged<AlertRow>>(
                $"api/alerts?type=HighConsumption&page={model.Page}&pageSize=20")
                ?? model.Alerts;

            if (IsAdmin)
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

        // Consumption alerts use Alerts/Index.cshtml.
        return View("~/Views/Alerts/Index.cshtml", model);
    }

    [HttpPost("/consumption-alerts/evaluate")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Evaluate(GenerateBillForm form)
    {
        var result = await Api.SendJsonAsync<AlertEvaluationResponse>(
            HttpMethod.Post,
            "api/alerts/evaluate",
            new
            {
                meterId = form.MeterId,
                year = form.Year,
                month = form.Month
            });

        if (result.Status == HttpStatusCode.Unauthorized)
            return await HandleStatusAsync(result.Status) ?? Redirect("/login");

        Flash(
            result.Success && result.Data != null
                ? result.Data.Message
                : result.Message,
            result.Success);

        return Redirect("/consumption-alerts");
    }
}
