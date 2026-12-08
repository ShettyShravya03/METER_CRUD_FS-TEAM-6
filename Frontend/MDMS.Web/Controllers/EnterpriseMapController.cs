using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

// Enterprise zone map page plus the same-origin endpoints its script calls.
// The browser never sees the Backend JWT; the Backend enforces
// Enterprise-only access on the data itself.
[Authorize]
public class EnterpriseMapController(MdmsClient api) : Controller
{
    [HttpGet("/enterprise/map")]
    public IActionResult Index()
    {
        if (!User.IsInRole("Enterprise"))
            return Redirect("/access-denied");

        ViewData["Role"] = "enterprise";
        ViewData["Feature"] = "map";

        return View();
    }

    [HttpGet("/ajax/map/zones")]
    public async Task<IActionResult> Zones()
    {
        try
        {
            var zones = await api.GetJsonAsync<List<MapZone>>("api/map/zones");

            return Json(zones ?? new List<MapZone>());
        }
        catch (HttpRequestException ex)
        {
            return StatusCode((int?)ex.StatusCode ?? 502);
        }
    }

    [HttpGet("/ajax/map/zones/{id:int}")]
    public async Task<IActionResult> ZoneSummary(int id)
    {
        try
        {
            var summary = await api.GetJsonAsync<MapZoneSummary>(
                $"api/map/zones/{id}");

            return summary == null ? NotFound() : Json(summary);
        }
        catch (HttpRequestException ex)
        {
            return StatusCode((int?)ex.StatusCode ?? 502);
        }
    }
}
