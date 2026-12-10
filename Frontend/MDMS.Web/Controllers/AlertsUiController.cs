
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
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

    [HttpPost("/alerts/{id:int}/{actionName}")]
    [Authorize(Roles = "Enterprise,ZoneAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdvanceStatus(
        int id, string actionName, string? returnTo, CancellationToken ct)
    {
        if (actionName is not ("acknowledge" or "resolve"))
            return NotFound();

        var defaultPath = $"/{RoleKey}/alerts";
        var location = returnTo?.Split('?', 2);
        var path = location?[0] == "/consumption-alerts"
            ? "/consumption-alerts"
            : defaultPath;
        var query = location is { Length: 2 } && location[0] == path
            ? QueryHelpers.ParseQuery(location[1])
            : QueryHelpers.ParseQuery(null);

        try
        {
            var result = await Api.SendJsonAsync<AlertStatusResponse>(
                HttpMethod.Post, $"api/alerts/{id}/{actionName}", cancellationToken: ct);

            if (result.Status == HttpStatusCode.Unauthorized)
                return await HandleStatusAsync(result.Status) ?? Redirect("/login");

            if (result.Success && query.GetValueOrDefault("status") != "Open")
                query.Remove("status");

            var message = result.Status == HttpStatusCode.NotFound
                ? "The API could not find this alert or update endpoint. Check that the API is running the latest version, then refresh."
                : result.Success
                    ? result.Data?.Message ?? "Alert updated."
                    : result.Message;
            Flash(message, result.Success);
        }
        catch (HttpRequestException)
        {
            Flash(ApiDown, false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            Flash("The API request timed out. Check the current alert status before trying again.", false);
        }

        return LocalRedirect(path + QueryString.Create(query));
    }

    private sealed record AlertStatusResponse(string Message);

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
