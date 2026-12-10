
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

[Authorize(Roles = "Enterprise,ZoneAdmin")]
public class CommandsUiController(MdmsClient api) : Phase3Controller(api)
{
    [HttpGet("/commands")]
    public async Task<IActionResult> Index(int page = 1)
    {
        Shell("/commands");
        var model = new CommandsIndexModel { Page = Math.Max(1, page) };

        try
        {
            model.Requests = await Api.GetJsonAsync<Paged<CommandSummaryRow>>(
                $"api/meter-commands?page={model.Page}&pageSize=10")
                ?? model.Requests;
        }
        catch (HttpRequestException ex)
        {
            var redirect = await HandleStatusAsync(ex.StatusCode);
            if (redirect != null) return redirect;
            model.Error = ApiDown;
        }
        catch (TaskCanceledException)
        {
            model.Error = "The Backend API request timed out.";
        }

        return View("~/Views/Commands/Index.cshtml", model);
    }

    [HttpGet("/commands/new")]
    public async Task<IActionResult> New()
    {
        Shell("/commands");
        return View(
            "~/Views/Commands/New.cshtml",
            await BuildNewModelAsync(new NewCommandForm()));
    }

    [HttpPost("/commands/new")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> New(NewCommandForm form)
    {
        Shell("/commands");

        if (form.MeterIds.Count == 0)
        {
            var model = await BuildNewModelAsync(form);
            model.Error = "Select at least one meter.";
            return View("~/Views/Commands/New.cshtml", model);
        }

        var result = await Api.SendJsonAsync<CommandCreatedResponse>(
            HttpMethod.Post, "api/meter-commands/bulk",
            new { commandType = form.CommandType, meterIds = form.MeterIds });

        if (result.Status == HttpStatusCode.Unauthorized)
            return await HandleStatusAsync(result.Status) ?? Redirect("/login");

        if (result.Success && result.Data != null)
        {
            Flash(result.Data.Pending == 0
                ? $"{result.Data.Total} command(s) queued."
                : $"{result.Data.Queued} queued, {result.Data.Pending} " +
                  "could not be queued and remain Pending.",
                result.Data.Pending == 0);

            return Redirect($"/commands/{result.Data.RequestId}");
        }

        var failed = await BuildNewModelAsync(form);
        failed.Error = result.Message;
        return View("~/Views/Commands/New.cshtml", failed);
    }

    [HttpGet("/commands/{id:guid}")]
    public async Task<IActionResult> Detail(Guid id)
    {
        Shell("/commands");

        try
        {
            var summary = await Api.GetJsonAsync<CommandSummaryRow>(
                $"api/meter-commands/{id}");
            if (summary == null) return NotFound();

            var commands = await Api.GetJsonAsync<List<CommandRow>>(
                $"api/meter-commands/{id}/commands") ?? new();

            return View("~/Views/Commands/Detail.cshtml",
                new CommandDetailModel
                {
                    Summary = summary,
                    Commands = commands
                });
        }
        catch (HttpRequestException ex)
        {
            var redirect = await HandleStatusAsync(ex.StatusCode);
            if (redirect != null) return redirect;

            Flash(ApiDown, false);
            return Redirect("/commands");
        }
    }

    private async Task<CommandNewModel> BuildNewModelAsync(NewCommandForm form)
    {
        var model = new CommandNewModel
        {
            CommandType = form.CommandType,
            Selected = form.MeterIds.ToHashSet()
        };

        try
        {
            var meters = await Api.GetJsonAsync<Paged<MeterOption>>(
                "api/meters?pageSize=100&sortBy=meterNumber");

            model.Meters = meters?.Items ?? new();
            model.TotalMeters = meters?.Total ?? model.Meters.Count;
        }
        catch (HttpRequestException)
        {
            model.Error = ApiDown;
        }

        return model;
    }
}
