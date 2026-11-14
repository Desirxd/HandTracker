namespace HandTracker.Web.Services;

/// <summary>
/// Результат операції сервісу. Field — назва поля моделі для ModelState
/// ("" — загальна помилка), IsNotFound — запис не існує.
/// </summary>
public record ServiceResult(bool Success, string? Field = null, string? Error = null, int? Id = null, bool IsNotFound = false)
{
    public static ServiceResult Ok(int? id = null) => new(true, Id: id);
    public static ServiceResult Fail(string field, string error) => new(false, field, error);
    public static ServiceResult NotFound(string what) => new(false, string.Empty, $"{what} не знайдено", IsNotFound: true);
}
