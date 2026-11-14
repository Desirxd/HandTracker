using HandTracker.Web.Data;
using HandTracker.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HandTracker.Web.Services;

public interface IFilterService
{
    Task<List<FilterPreset>> GetAllAsync();
    Task<FilterPreset?> GetByIdAsync(int id);
    Task<ServiceResult> CreateAsync(FilterPreset filter);
    Task<ServiceResult> UpdateAsync(FilterPreset filter);
    Task<ServiceResult> DeleteAsync(int id);
}

public class FilterService : IFilterService
{
    private readonly AppDbContext _db;

    public FilterService(AppDbContext db) => _db = db;

    public Task<List<FilterPreset>> GetAllAsync() =>
        _db.Filters.AsNoTracking().Include(f => f.Bindings).OrderBy(f => f.Name).ToListAsync();

    public Task<FilterPreset?> GetByIdAsync(int id) =>
        _db.Filters.AsNoTracking().Include(f => f.Bindings).FirstOrDefaultAsync(f => f.Id == id);

    public async Task<ServiceResult> CreateAsync(FilterPreset filter)
    {
        Normalize(filter);
        var error = await ValidateAsync(filter);
        if (error is not null) return error;

        filter.Id = 0;
        filter.Bindings = new();
        _db.Filters.Add(filter);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(filter.Id);
    }

    public async Task<ServiceResult> UpdateAsync(FilterPreset filter)
    {
        var existing = await _db.Filters.FindAsync(filter.Id);
        if (existing is null) return ServiceResult.NotFound("Фільтр");

        Normalize(filter);
        var error = await ValidateAsync(filter);
        if (error is not null) return error;

        existing.Name = filter.Name;
        existing.Type = filter.Type;
        existing.Intensity = filter.Intensity;
        existing.Description = filter.Description;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(existing.Id);
    }

    public async Task<ServiceResult> DeleteAsync(int id)
    {
        var filter = await _db.Filters.FindAsync(id);
        if (filter is null) return ServiceResult.NotFound("Фільтр");

        if (await _db.Bindings.AnyAsync(b => b.FilterPresetId == id))
            return ServiceResult.Fail(string.Empty, "Фільтр прив'язаний до жесту, тому його не можна видалити");

        _db.Filters.Remove(filter); // у знімків FilterPresetId стає null
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(id);
    }

    private static void Normalize(FilterPreset f)
    {
        f.Name = f.Name?.Trim() ?? string.Empty;
        f.Description = string.IsNullOrWhiteSpace(f.Description) ? null : f.Description.Trim();
    }

    private async Task<ServiceResult?> ValidateAsync(FilterPreset f)
    {
        if (f.Intensity is < 1 or > 100)
            return ServiceResult.Fail(nameof(FilterPreset.Intensity), "Інтенсивність має бути від 1 до 100");
        if (!Enum.IsDefined(f.Type))
            return ServiceResult.Fail(nameof(FilterPreset.Type), "Невідомий тип фільтра");

        // Порівняння без урахування регістру в пам'яті: SQLite lower() не працює з кирилицею.
        var names = await _db.Filters.AsNoTracking().Where(x => x.Id != f.Id).Select(x => x.Name).ToListAsync();
        if (names.Any(n => string.Equals(n, f.Name, StringComparison.CurrentCultureIgnoreCase)))
            return ServiceResult.Fail(nameof(FilterPreset.Name), "Фільтр з такою назвою вже існує");

        return null;
    }
}
