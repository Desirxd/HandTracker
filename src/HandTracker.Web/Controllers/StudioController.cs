using HandTracker.Web.Models.ViewModels;
using HandTracker.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace HandTracker.Web.Controllers;

/// <summary>Сторінка з камерою: рамка з пальців двох рук і фільтр усередині.</summary>
public class StudioController : Controller
{
    private readonly IFilterService _filters;
    private readonly IBindingService _bindings;

    public StudioController(IFilterService filters, IBindingService bindings)
    {
        _filters = filters;
        _bindings = bindings;
    }

    public async Task<IActionResult> Index() => View(new StudioViewModel
    {
        Filters = await _filters.GetAllAsync(),
        Bindings = await _bindings.GetAllAsync()
    });
}
