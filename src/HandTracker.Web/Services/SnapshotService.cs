using HandTracker.Web.Data;
using HandTracker.Web.Models;
using HandTracker.Web.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace HandTracker.Web.Services;

public interface ISnapshotService
{
    /// <summary>Список без самих зображень (вони завантажуються окремо).</summary>
    Task<List<Snapshot>> GetAllAsync(int? filterId = null);
    Task<Snapshot?> GetByIdAsync(int id);
    Task<(byte[] Data, string ContentType)?> GetImageAsync(int id);
    Task<ServiceResult> CreateAsync(string title, byte[]? image, int? filterId, string? notes);
    Task<ServiceResult> UpdateAsync(int id, string title, int? filterId, string? notes);
    Task<ServiceResult> DeleteAsync(int id);
    Task<DashboardViewModel> GetDashboardAsync();
}

public class SnapshotService : ISnapshotService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _time;

    public SnapshotService(AppDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public Task<List<Snapshot>> GetAllAsync(int? filterId = null)
    {
        var query = _db.Snapshots.AsNoTracking();
        if (filterId is not null) query = query.Where(s => s.FilterPresetId == filterId);
        return query
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new Snapshot
            {
                Id = s.Id, Title = s.Title, CreatedAt = s.CreatedAt, ContentType = s.ContentType,
                FilterPresetId = s.FilterPresetId, Filter = s.Filter, Notes = s.Notes
            })
            .ToListAsync();
    }

    public Task<Snapshot?> GetByIdAsync(int id) =>
        _db.Snapshots.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new Snapshot
            {
                Id = s.Id, Title = s.Title, CreatedAt = s.CreatedAt, ContentType = s.ContentType,
                FilterPresetId = s.FilterPresetId, Filter = s.Filter, Notes = s.Notes
            })
            .FirstOrDefaultAsync();

    public async Task<(byte[] Data, string ContentType)?> GetImageAsync(int id)
    {
        var image = await _db.Snapshots.AsNoTracking().Where(s => s.Id == id)
            .Select(s => new { s.ImageData, s.ContentType }).FirstOrDefaultAsync();
        return image is null ? null : (image.ImageData, image.ContentType);
    }

    public async Task<ServiceResult> CreateAsync(string title, byte[]? image, int? filterId, string? notes)
    {
        title = title?.Trim() ?? string.Empty;
        if (title.Length is < 2 or > 80)
            return ServiceResult.Fail(nameof(Snapshot.Title), "Назва має містити від 2 до 80 символів");

        if (image is null || image.Length == 0)
            return ServiceResult.Fail("Image", "Оберіть зображення");
        if (image.Length > ImageValidator.MaxBytes)
            return ServiceResult.Fail("Image", "Зображення не може перевищувати 5 МБ");
        var contentType = ImageValidator.DetectContentType(image);
        if (contentType is null)
            return ServiceResult.Fail("Image", "Підтримуються лише зображення PNG або JPEG");

        var filterError = await ValidateFilterAsync(filterId);
        if (filterError is not null) return filterError;

        var snapshot = new Snapshot
        {
            Title = title,
            ImageData = image,
            ContentType = contentType,
            FilterPresetId = filterId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedAt = _time.GetLocalNow().DateTime
        };
        _db.Snapshots.Add(snapshot);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(snapshot.Id);
    }

    public async Task<ServiceResult> UpdateAsync(int id, string title, int? filterId, string? notes)
    {
        var existing = await _db.Snapshots.FindAsync(id);
        if (existing is null) return ServiceResult.NotFound("Знімок");

        title = title?.Trim() ?? string.Empty;
        if (title.Length is < 2 or > 80)
            return ServiceResult.Fail(nameof(Snapshot.Title), "Назва має містити від 2 до 80 символів");
        var filterError = await ValidateFilterAsync(filterId);
        if (filterError is not null) return filterError;

        existing.Title = title;
        existing.FilterPresetId = filterId;
        existing.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(id);
    }

    public async Task<ServiceResult> DeleteAsync(int id)
    {
        var snapshot = await _db.Snapshots.FindAsync(id);
        if (snapshot is null) return ServiceResult.NotFound("Знімок");

        _db.Snapshots.Remove(snapshot);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(id);
    }

    public async Task<DashboardViewModel> GetDashboardAsync()
    {
        var filters = await _db.Filters.AsNoTracking().OrderBy(f => f.Name).ToListAsync();
        var counts = (await _db.Snapshots.AsNoTracking().Where(s => s.FilterPresetId != null)
                .GroupBy(s => s.FilterPresetId)
                .Select(g => new { FilterId = g.Key, Count = g.Count() })
                .ToListAsync())
            .ToDictionary(x => x.FilterId!.Value, x => x.Count);

        return new DashboardViewModel
        {
            FiltersCount = filters.Count,
            BindingsCount = await _db.Bindings.CountAsync(),
            SnapshotsCount = await _db.Snapshots.CountAsync(),
            RecentSnapshots = (await GetAllAsync()).Take(6).ToList(),
            FilterUsage = filters
                .Select(f => new FilterUsage { FilterId = f.Id, Name = f.Name, Css = f.ToCss(), SnapshotsCount = counts.GetValueOrDefault(f.Id) })
                .OrderByDescending(u => u.SnapshotsCount).ThenBy(u => u.Name)
                .ToList()
        };
    }

    private async Task<ServiceResult?> ValidateFilterAsync(int? filterId)
    {
        if (filterId is null) return null;
        return await _db.Filters.AnyAsync(f => f.Id == filterId)
            ? null
            : ServiceResult.Fail(nameof(Snapshot.FilterPresetId), "Обраний фільтр не існує");
    }
}
