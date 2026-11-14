using HandTracker.Web.Data;
using HandTracker.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HandTracker.Web.Services;

public interface IBindingService
{
    Task<List<GestureBinding>> GetAllAsync();
    Task<GestureBinding?> GetByIdAsync(int id);
    Task<FilterPreset?> GetFilterForPinchAsync(PinchFinger finger);
    Task<ServiceResult> CreateAsync(GestureBinding binding);
    Task<ServiceResult> UpdateAsync(GestureBinding binding);
    Task<ServiceResult> DeleteAsync(int id);
}

public class BindingService : IBindingService
{
    private readonly AppDbContext _db;

    public BindingService(AppDbContext db) => _db = db;

    public async Task<List<GestureBinding>> GetAllAsync() =>
        (await _db.Bindings.AsNoTracking().Include(b => b.Filter).ToListAsync())
        .OrderBy(b => b.Finger).ToList();

    public Task<GestureBinding?> GetByIdAsync(int id) =>
        _db.Bindings.AsNoTracking().Include(b => b.Filter).FirstOrDefaultAsync(b => b.Id == id);

    public async Task<FilterPreset?> GetFilterForPinchAsync(PinchFinger finger) =>
        (await _db.Bindings.AsNoTracking().Include(b => b.Filter).FirstOrDefaultAsync(b => b.Finger == finger))?.Filter;

    public async Task<ServiceResult> CreateAsync(GestureBinding binding)
    {
        var error = await ValidateAsync(binding);
        if (error is not null) return error;

        binding.Id = 0;
        binding.Filter = null;
        binding.Note = string.IsNullOrWhiteSpace(binding.Note) ? null : binding.Note.Trim();
        _db.Bindings.Add(binding);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(binding.Id);
    }

    public async Task<ServiceResult> UpdateAsync(GestureBinding binding)
    {
        var existing = await _db.Bindings.FindAsync(binding.Id);
        if (existing is null) return ServiceResult.NotFound("Прив'язку");

        var error = await ValidateAsync(binding);
        if (error is not null) return error;

        existing.Finger = binding.Finger;
        existing.FilterPresetId = binding.FilterPresetId;
        existing.Note = string.IsNullOrWhiteSpace(binding.Note) ? null : binding.Note.Trim();
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(existing.Id);
    }

    public async Task<ServiceResult> DeleteAsync(int id)
    {
        var binding = await _db.Bindings.FindAsync(id);
        if (binding is null) return ServiceResult.NotFound("Прив'язку");

        _db.Bindings.Remove(binding);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(id);
    }

    private async Task<ServiceResult?> ValidateAsync(GestureBinding b)
    {
        if (!Enum.IsDefined(b.Finger))
            return ServiceResult.Fail(nameof(GestureBinding.Finger), "Оберіть жест");
        if (!await _db.Filters.AnyAsync(f => f.Id == b.FilterPresetId))
            return ServiceResult.Fail(nameof(GestureBinding.FilterPresetId), "Обраний фільтр не існує");
        if (await _db.Bindings.AnyAsync(x => x.Finger == b.Finger && x.Id != b.Id))
            return ServiceResult.Fail(nameof(GestureBinding.Finger), "Цей жест уже прив'язано до іншого фільтра");
        return null;
    }
}
