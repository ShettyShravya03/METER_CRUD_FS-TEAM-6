using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Models;

namespace MDMS.Web.Controllers;

public class HomeController : Controller
{
    // Render the default MVC landing view.
    public IActionResult Index()
    {
        return View();
    }

    // Render the privacy view.
    public IActionResult Privacy()
    {
        return View();
    }

    // Show the error view with the current request ID.
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
