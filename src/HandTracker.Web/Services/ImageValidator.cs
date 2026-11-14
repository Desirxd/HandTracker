namespace HandTracker.Web.Services;

/// <summary>Перевіряє зображення за сигнатурою файлу (а не за розширенням чи заголовком від клієнта).</summary>
public static class ImageValidator
{
    public const int MaxBytes = 5 * 1024 * 1024;

    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF };

    /// <summary>Повертає MIME-тип ("image/png" / "image/jpeg") або null, якщо це не PNG/JPEG.</summary>
    public static string? DetectContentType(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith(Png)) return "image/png";
        if (data.StartsWith(Jpeg)) return "image/jpeg";
        return null;
    }

    /// <summary>Розбирає data URL від canvas.toDataURL(). Повертає null, якщо формат некоректний.</summary>
    public static byte[]? ParseDataUrl(string? dataUrl)
    {
        if (string.IsNullOrWhiteSpace(dataUrl) || !dataUrl.StartsWith("data:image/", StringComparison.Ordinal))
            return null;
        var comma = dataUrl.IndexOf(";base64,", StringComparison.Ordinal);
        if (comma < 0) return null;
        try
        {
            return Convert.FromBase64String(dataUrl[(comma + 8)..]);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
