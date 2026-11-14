using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace HandTracker.Web.Models;

public static class EnumExtensions
{
    /// <summary>Назва з атрибута [Display(Name = ...)] або ім'я значення.</summary>
    public static string GetDisplayName(this Enum value) =>
        value.GetType().GetField(value.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name ?? value.ToString();
}
