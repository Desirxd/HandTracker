using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace HandTracker.Web.Models;

public enum FilterType
{
    [Display(Name = "Чорно-білий")] Grayscale,
    [Display(Name = "Сепія")] Sepia,
    [Display(Name = "Інверсія")] Invert,
    [Display(Name = "Розмиття")] Blur,
    [Display(Name = "Яскравість")] Brightness,
    [Display(Name = "Контраст")] Contrast,
    [Display(Name = "Насиченість")] Saturate,
    [Display(Name = "Зсув відтінку")] HueRotate
}

/// <summary>Пресет фільтра, який накладається на область у рамці з пальців.</summary>
public class FilterPreset
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Вкажіть назву фільтра")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Назва має містити від 2 до 50 символів")]
    [Display(Name = "Назва")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Тип")]
    public FilterType Type { get; set; } = FilterType.Grayscale;

    [Range(1, 100, ErrorMessage = "Інтенсивність має бути від 1 до 100")]
    [Display(Name = "Інтенсивність, %")]
    public int Intensity { get; set; } = 100;

    [StringLength(300, ErrorMessage = "Опис не може перевищувати 300 символів")]
    [Display(Name = "Опис")]
    public string? Description { get; set; }

    public List<GestureBinding> Bindings { get; set; } = new();

    /// <summary>Значення для CSS/canvas властивості filter.</summary>
    public string ToCss() => BuildCss(Type, Intensity);

    public static string BuildCss(FilterType type, int intensity)
    {
        if (intensity is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(intensity));
        var k = intensity / 100.0;
        string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        return type switch
        {
            FilterType.Grayscale => $"grayscale({F(k)})",
            FilterType.Sepia => $"sepia({F(k)})",
            FilterType.Invert => $"invert({F(k)})",
            FilterType.Blur => $"blur({F(k * 20)}px)",          // до 20px
            FilterType.Brightness => $"brightness({F(1 + k)})",  // до 2x
            FilterType.Contrast => $"contrast({F(1 + k * 2)})",  // до 3x
            FilterType.Saturate => $"saturate({F(1 + k * 4)})",  // до 5x
            FilterType.HueRotate => $"hue-rotate({F(k * 360)}deg)",
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }
}
