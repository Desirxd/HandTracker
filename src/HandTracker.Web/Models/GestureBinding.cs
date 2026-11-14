using System.ComponentModel.DataAnnotations;

namespace HandTracker.Web.Models;

/// <summary>Палець, з яким з'єднується великий палець («щипок»).</summary>
public enum PinchFinger
{
    [Display(Name = "Великий + вказівний")] Index = 1,
    [Display(Name = "Великий + середній")] Middle = 2,
    [Display(Name = "Великий + безіменний")] Ring = 3,
    [Display(Name = "Великий + мізинець")] Pinky = 4
}

/// <summary>Прив'язка: який щипок вмикає який фільтр.</summary>
public class GestureBinding
{
    public int Id { get; set; }

    [Range(1, 4, ErrorMessage = "Оберіть жест")]
    [Display(Name = "Жест (щипок)")]
    public PinchFinger Finger { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Оберіть фільтр")]
    [Display(Name = "Фільтр")]
    public int FilterPresetId { get; set; }

    public FilterPreset? Filter { get; set; }

    [StringLength(200, ErrorMessage = "Нотатка не може перевищувати 200 символів")]
    [Display(Name = "Нотатка")]
    public string? Note { get; set; }
}
