using HandTracker.Web.Models;
using HandTracker.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HandTracker.Web.Controllers;

public class BindingsController : Controller
{
    private readonly IBindingService _bindings;
    private readonly IFilterService _filters;

    public BindingsController(IBindingService bindings, IFilterService filters)
    {
        _bindings = bindings;
        _filters = filters;
    }

    public async Task<IActionResult> Index() => View(await _bindings.GetAllAsync());

    public async Task<IActionResult> Create()
    {
        await FillFiltersAsync();
        return View(new GestureBinding());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(GestureBinding binding)
    {
        if (ModelState.IsValid)
        {
            var result = await _bindings.CreateAsync(binding);
            if (result.Success)
            {
                TempData["Success"] = "Прив'язку створено";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(result.Field ?? string.Empty, result.Error!);
        }

        await FillFiltersAsync(binding.FilterPresetId);
        return View(binding);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var binding = await _bindings.GetByIdAsync(id);
        if (binding is null) return NotFound();
        await FillFiltersAsync(binding.FilterPresetId);
        return View(binding);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, GestureBinding binding)
    {
        if (id != binding.Id) return BadRequest();

        if (ModelState.IsValid)
        {
            var result = await _bindings.UpdateAsync(binding);
            if (result.IsNotFound) return NotFound();
            if (result.Success)
            {
                TempData["Success"] = "Прив'язку оновлено";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(result.Field ?? string.Empty, result.Error!);
        }

        await FillFiltersAsync(binding.FilterPresetId);
        return View(binding);
    }

    public async Task<IActionResult> Delete(int id)
    {
        var binding = await _bindings.GetByIdAsync(id);
        return binding is null ? NotFound() : View(binding);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var result = await _bindings.DeleteAsync(id);
        if (!result.Success) return NotFound();

        TempData["Success"] = "Прив'язку видалено";
        return RedirectToAction(nameof(Index));
    }

    private async Task FillFiltersAsync(int? selected = null)
    {
        var filters = await _filters.GetAllAsync();
        ViewBag.Filters = new SelectList(filters, nameof(FilterPreset.Id), nameof(FilterPreset.Name), selected);
    }
}
