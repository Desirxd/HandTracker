using HandTracker.Web.Models;
using HandTracker.Web.Models.ViewModels;
using HandTracker.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HandTracker.Web.Controllers;

public class SnapshotsController : Controller
{
    private readonly ISnapshotService _snapshots;
    private readonly IFilterService _filters;

    public SnapshotsController(ISnapshotService snapshots, IFilterService filters)
    {
        _snapshots = snapshots;
        _filters = filters;
    }

    public async Task<IActionResult> Index(int? filterId)
    {
        await FillFiltersAsync(filterId);
        return View(await _snapshots.GetAllAsync(filterId));
    }

    public async Task<IActionResult> Details(int id)
    {
        var snapshot = await _snapshots.GetByIdAsync(id);
        return snapshot is null ? NotFound() : View(snapshot);
    }

    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Image(int id)
    {
        var image = await _snapshots.GetImageAsync(id);
        return image is null ? NotFound() : File(image.Value.Data, image.Value.ContentType);
    }

    public async Task<IActionResult> Create()
    {
        await FillFiltersAsync();
        return View(new SnapshotUploadViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(ImageValidator.MaxBytes + 64 * 1024)]
    public async Task<IActionResult> Create(SnapshotUploadViewModel model)
    {
        if (ModelState.IsValid)
        {
            byte[]? data = null;
            if (model.Image is { Length: > 0 and <= ImageValidator.MaxBytes })
            {
                using var ms = new MemoryStream();
                await model.Image.CopyToAsync(ms);
                data = ms.ToArray();
            }
            else if (model.Image is { Length: > ImageValidator.MaxBytes })
            {
                data = new byte[ImageValidator.MaxBytes + 1]; // сервіс поверне помилку розміру
            }

            var result = await _snapshots.CreateAsync(model.Title, data, model.FilterPresetId, model.Notes);
            if (result.Success)
            {
                TempData["Success"] = "Знімок збережено";
                return RedirectToAction(nameof(Details), new { id = result.Id });
            }
            ModelState.AddModelError(result.Field ?? string.Empty, result.Error!);
        }

        await FillFiltersAsync(model.FilterPresetId);
        return View(model);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var snapshot = await _snapshots.GetByIdAsync(id);
        if (snapshot is null) return NotFound();
        await FillFiltersAsync(snapshot.FilterPresetId);
        return View(snapshot);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Title,FilterPresetId,Notes")] Snapshot snapshot)
    {
        if (id != snapshot.Id) return BadRequest();

        if (ModelState.IsValid)
        {
            var result = await _snapshots.UpdateAsync(id, snapshot.Title, snapshot.FilterPresetId, snapshot.Notes);
            if (result.IsNotFound) return NotFound();
            if (result.Success)
            {
                TempData["Success"] = "Знімок оновлено";
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError(result.Field ?? string.Empty, result.Error!);
        }

        await FillFiltersAsync(snapshot.FilterPresetId);
        return View(snapshot);
    }

    public async Task<IActionResult> Delete(int id)
    {
        var snapshot = await _snapshots.GetByIdAsync(id);
        return snapshot is null ? NotFound() : View(snapshot);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var result = await _snapshots.DeleteAsync(id);
        if (!result.Success) return NotFound();

        TempData["Success"] = "Знімок видалено";
        return RedirectToAction(nameof(Index));
    }

    private async Task FillFiltersAsync(int? selected = null)
    {
        var filters = await _filters.GetAllAsync();
        ViewBag.Filters = new SelectList(filters, nameof(FilterPreset.Id), nameof(FilterPreset.Name), selected);
    }
}
