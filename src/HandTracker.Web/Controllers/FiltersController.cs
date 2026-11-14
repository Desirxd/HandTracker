using HandTracker.Web.Models;
using HandTracker.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace HandTracker.Web.Controllers;

public class FiltersController : Controller
{
    private readonly IFilterService _filters;

    public FiltersController(IFilterService filters) => _filters = filters;

    public async Task<IActionResult> Index() => View(await _filters.GetAllAsync());

    public async Task<IActionResult> Details(int id)
    {
        var filter = await _filters.GetByIdAsync(id);
        return filter is null ? NotFound() : View(filter);
    }

    public IActionResult Create() => View(new FilterPreset());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FilterPreset filter)
    {
        if (!ModelState.IsValid) return View(filter);

        var result = await _filters.CreateAsync(filter);
        if (!result.Success)
        {
            ModelState.AddModelError(result.Field ?? string.Empty, result.Error!);
            return View(filter);
        }

        TempData["Success"] = $"Фільтр «{filter.Name}» створено";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var filter = await _filters.GetByIdAsync(id);
        return filter is null ? NotFound() : View(filter);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, FilterPreset filter)
    {
        if (id != filter.Id) return BadRequest();
        if (!ModelState.IsValid) return View(filter);

        var result = await _filters.UpdateAsync(filter);
        if (result.IsNotFound) return NotFound();
        if (!result.Success)
        {
            ModelState.AddModelError(result.Field ?? string.Empty, result.Error!);
            return View(filter);
        }

        TempData["Success"] = $"Фільтр «{filter.Name}» оновлено";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var filter = await _filters.GetByIdAsync(id);
        return filter is null ? NotFound() : View(filter);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var result = await _filters.DeleteAsync(id);
        if (result.IsNotFound) return NotFound();
        if (!result.Success)
        {
            var filter = await _filters.GetByIdAsync(id);
            if (filter is null) return NotFound();
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("Delete", filter);
        }

        TempData["Success"] = "Фільтр видалено";
        return RedirectToAction(nameof(Index));
    }
}
