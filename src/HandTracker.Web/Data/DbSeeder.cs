using HandTracker.Web.Models;

namespace HandTracker.Web.Data;

public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        if (db.Filters.Any()) return;

        var gray = new FilterPreset { Name = "Чорно-білий", Type = FilterType.Grayscale, Intensity = 100, Description = "Класичний ч/б" };
        var blur = new FilterPreset { Name = "Розмиття", Type = FilterType.Blur, Intensity = 40, Description = "Приховати обличчя чи текст" };
        var invert = new FilterPreset { Name = "Негатив", Type = FilterType.Invert, Intensity = 100 };
        var sepia = new FilterPreset { Name = "Ретро", Type = FilterType.Sepia, Intensity = 90, Description = "Старе фото" };
        var hue = new FilterPreset { Name = "Психоделік", Type = FilterType.HueRotate, Intensity = 50 };
        var contrast = new FilterPreset { Name = "Контраст", Type = FilterType.Contrast, Intensity = 60 };

        db.Filters.AddRange(gray, blur, invert, sepia, hue, contrast);

        db.Bindings.AddRange(
            new GestureBinding { Finger = PinchFinger.Index, Filter = gray },
            new GestureBinding { Finger = PinchFinger.Middle, Filter = blur },
            new GestureBinding { Finger = PinchFinger.Ring, Filter = invert },
            new GestureBinding { Finger = PinchFinger.Pinky, Filter = sepia });

        db.SaveChanges();
    }
}
