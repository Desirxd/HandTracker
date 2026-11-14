using HandTracker.Web.Data;
using HandTracker.Web.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HandTracker.UnitTests.Helpers;

/// <summary>
/// Синтетичні 21 точка руки — та сама геометрія, що й у демо-режимі студії (studio.js).
/// </summary>
public static class HandBuilder
{
    public static List<Landmark> FromPattern(string pattern, double x = 0, double y = 0, double scale = 1, double rotationDeg = 0) =>
        Build(pattern, 0, x, y, scale, rotationDeg);

    /// <summary>Щипок: великий палець торкається вказаного пальця, решта випрямлені.</summary>
    public static List<Landmark> Pinch(PinchFinger finger, double x = 0, double y = 0, double scale = 1, double rotationDeg = 0) =>
        Build("11111", (int)finger, x, y, scale, rotationDeg);

    /// <summary>Поза «L»: великий і вказівний випрямлені.</summary>
    public static List<Landmark> LPose(double x = 0, double y = 0, double scale = 1, double rotationDeg = 0) =>
        Build("11000", 0, x, y, scale, rotationDeg);

    private static List<Landmark> Build(string pattern, int pinch, double ox, double oy, double scale, double rotationDeg)
    {
        var ext = pattern.Select(c => c == '1').ToArray();
        var raw = new List<(double X, double Y)>
        {
            (0, 0), (-0.3, -0.2), (-0.55, -0.45), (-0.75, -0.65),
            ext[0] ? (-1.1, -1.0) : (-0.1, -0.9)
        };
        double[] xs = { -0.3, 0, 0.25, 0.5 };
        for (var i = 0; i < 4; i++)
        {
            var fx = xs[i];
            if (pinch == i + 1) raw.AddRange(new[] { (fx, -1.0), (fx, -1.4), (fx - 0.15, -1.45), (fx - 0.3, -1.35) });
            else if (pinch != 0 || ext[i + 1]) raw.AddRange(new[] { (fx, -1.0), (fx, -1.4), (fx, -1.65), (fx, -1.9) });
            else raw.AddRange(new[] { (fx, -1.0), (fx, -1.4), (fx, -1.25), (fx, -1.05) });
        }
        if (pinch != 0)
        {
            var tip = raw[5 + (pinch - 1) * 4 + 3];
            raw[4] = (tip.X + 0.03, tip.Y + 0.02);
        }

        var a = rotationDeg * Math.PI / 180;
        return raw.Select(p => new Landmark(
            ox + (p.X * Math.Cos(a) - p.Y * Math.Sin(a)) * scale,
            oy + (p.X * Math.Sin(a) + p.Y * Math.Cos(a)) * scale)).ToList();
    }
}

/// <summary>Реальна SQLite у пам'яті: перевіряє і логіку сервісів, і обмеження БД.</summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    public AppDbContext Context { get; }

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        Context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        Context.Database.EnsureCreated();
    }

    public FilterPreset AddFilter(string name, FilterType type = FilterType.Grayscale, int intensity = 100)
    {
        var f = new FilterPreset { Name = name, Type = type, Intensity = intensity };
        Context.Filters.Add(f);
        Context.SaveChanges();
        return f;
    }

    public GestureBinding AddBinding(PinchFinger finger, int filterId)
    {
        var b = new GestureBinding { Finger = finger, FilterPresetId = filterId };
        Context.Bindings.Add(b);
        Context.SaveChanges();
        return b;
    }

    public Snapshot AddSnapshot(string title, int? filterId = null, DateTime? createdAt = null)
    {
        var s = new Snapshot { Title = title, ImageData = TestImages.Png, ContentType = "image/png", FilterPresetId = filterId, CreatedAt = createdAt ?? DateTime.Now };
        Context.Snapshots.Add(s);
        Context.SaveChanges();
        return s;
    }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}

public static class TestImages
{
    public static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13 };
    public static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 16 };
    public static readonly byte[] Gif = "GIF89a"u8.ToArray();
}

public sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _now;
    public FixedTimeProvider(DateTime now) => _now = new DateTimeOffset(now, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => _now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
