namespace HandTracker.Web.Models.ViewModels;

public class FilterUsage
{
    public int FilterId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Css { get; set; } = string.Empty;
    public int SnapshotsCount { get; set; }
}

public class DashboardViewModel
{
    public int FiltersCount { get; set; }
    public int BindingsCount { get; set; }
    public int SnapshotsCount { get; set; }
    public List<FilterUsage> FilterUsage { get; set; } = new();
    public List<Snapshot> RecentSnapshots { get; set; } = new();
}

public class StudioViewModel
{
    public List<FilterPreset> Filters { get; set; } = new();
    public List<GestureBinding> Bindings { get; set; } = new();
}

/// <summary>Форма створення знімка з завантаженням файлу.</summary>
public class SnapshotUploadViewModel
{
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Вкажіть назву знімка")]
    [System.ComponentModel.DataAnnotations.StringLength(80, MinimumLength = 2, ErrorMessage = "Назва має містити від 2 до 80 символів")]
    [System.ComponentModel.DataAnnotations.Display(Name = "Назва")]
    public string Title { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Display(Name = "Зображення (PNG або JPEG)")]
    public IFormFile? Image { get; set; }

    [System.ComponentModel.DataAnnotations.Display(Name = "Фільтр")]
    public int? FilterPresetId { get; set; }

    [System.ComponentModel.DataAnnotations.StringLength(500, ErrorMessage = "Нотатки не можуть перевищувати 500 символів")]
    [System.ComponentModel.DataAnnotations.Display(Name = "Нотатки")]
    public string? Notes { get; set; }
}
