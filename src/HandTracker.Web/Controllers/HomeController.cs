using System.Diagnostics;
using HandTracker.Web.Models;
using HandTracker.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace HandTracker.Web.Controllers;

public class HomeController : Controller
{
    private readonly ISnapshotService _snapshots;

    public HomeController(ISnapshotService snapshots) => _snapshots = snapshots;

    public async Task<IActionResult> Index() => View(await _snapshots.GetDashboardAsync());

    [Route("Home/StatusCode/{code:int}")]
    public IActionResult StatusCodePage(int code)
    {
        Response.StatusCode = code;
        return View("StatusCode", code);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
