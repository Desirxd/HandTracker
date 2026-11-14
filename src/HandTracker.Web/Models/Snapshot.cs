using System.ComponentModel.DataAnnotations;

namespace HandTracker.Web.Models;

/// <summary>Збережений кадр (з камери з накладеним фільтром або завантажене зображення).</summary>
public class Snapshot
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Вкажіть назву знімка")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "Назва має містити від 2 до 80 символів")]
    [Display(Name = "Назва")]
    public string Title { get; set; } = string.Empty;

    public byte[] ImageData { get; set; } = Array.Empty<byte>();

    [StringLength(20)]
    public string ContentType { get; set; } = "image/jpeg";

    [Display(Name = "Створено")]
    public DateTime CreatedAt { get; set; }

    [Display(Name = "Фільтр")]
    public int? FilterPresetId { get; set; }

    public FilterPreset? Filter { get; set; }

    [StringLength(500, ErrorMessage = "Нотатки не можуть перевищувати 500 символів")]
    [Display(Name = "Нотатки")]
    public string? Notes { get; set; }
}
