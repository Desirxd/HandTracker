using HandTracker.Web.Models;

namespace HandTracker.Web.Services;

public interface IHandAnalyzer
{
    /// <summary>Шаблон "TIMRP" (великий..мізинець), 1 — палець випрямлений.</summary>
    string GetFingerPattern(IReadOnlyList<Landmark> hand);

    /// <summary>З яким пальцем з'єднано великий палець, або null.</summary>
    PinchFinger? DetectPinch(IReadOnlyList<Landmark> hand);

    /// <summary>Поза «L» для рамки: великий і вказівний випрямлені, решта зігнуті.</summary>
    bool IsFramePose(IReadOnlyList<Landmark> hand);

    /// <summary>Рамка між двома руками в позі «L», або null.</summary>
    FrameRect? BuildFrame(IReadOnlyList<Landmark> first, IReadOnlyList<Landmark> second);

    HandState Analyze(IReadOnlyList<Landmark> hand);
}

/// <summary>
/// Інтерпретує 21 точку руки від нейромережі MediaPipe Hand Landmarker.
/// Використовуються лише відношення відстаней, тому результат не залежить
/// від масштабу, положення та повороту руки в кадрі.
/// </summary>
public class HandAnalyzer : IHandAnalyzer
{
    public const int LandmarkCount = 21;

    // Індекси точок MediaPipe
    public const int Wrist = 0, ThumbMcp = 2, ThumbTip = 4, IndexTip = 8, MiddleMcp = 9;
    private static readonly (int Pip, int Tip)[] Fingers = { (6, 8), (10, 12), (14, 16), (18, 20) };

    /// <summary>Палець випрямлений, якщо кінчик далі від зап'ястя, ніж PIP-суглоб, з цим запасом.</summary>
    public const double FingerExtensionRatio = 1.1;
    /// <summary>Великий палець випрямлений, якщо кінчик далеко від основи середнього пальця.</summary>
    public const double ThumbExtensionRatio = 1.2;
    /// <summary>Щипок: відстань між кінчиками менша за цю частку розміру долоні.</summary>
    public const double PinchRatio = 0.35;
    /// <summary>Мінімальна ширина/висота рамки (частка кадру).</summary>
    public const double MinFrameSide = 0.05;

    public string GetFingerPattern(IReadOnlyList<Landmark> hand)
    {
        Validate(hand);
        var chars = new char[5];
        chars[0] = Dist(hand[ThumbTip], hand[MiddleMcp]) > Dist(hand[ThumbMcp], hand[MiddleMcp]) * ThumbExtensionRatio ? '1' : '0';
        for (var i = 0; i < Fingers.Length; i++)
        {
            var (pip, tip) = Fingers[i];
            chars[i + 1] = Dist(hand[Wrist], hand[tip]) > Dist(hand[Wrist], hand[pip]) * FingerExtensionRatio ? '1' : '0';
        }
        return new string(chars);
    }

    public PinchFinger? DetectPinch(IReadOnlyList<Landmark> hand)
    {
        var pattern = GetFingerPattern(hand);
        var palm = Dist(hand[Wrist], hand[MiddleMcp]);
        if (palm <= 0) return null;

        PinchFinger? best = null;
        var bestDistance = double.MaxValue;
        for (var i = 0; i < Fingers.Length; i++)
        {
            var d = Dist(hand[ThumbTip], hand[Fingers[i].Tip]);
            if (d < palm * PinchRatio && d < bestDistance)
            {
                bestDistance = d;
                best = (PinchFinger)(i + 1);
            }
        }
        if (best is null) return null;

        // У кулаці всі кінчики поруч із великим пальцем — це не щипок.
        // Вимагаємо, щоб щонайменше 2 інші пальці були випрямлені.
        var others = Enumerable.Range(1, 4).Where(i => i != (int)best).Count(i => pattern[i] == '1');
        return others >= 2 ? best : null;
    }

    public bool IsFramePose(IReadOnlyList<Landmark> hand) => GetFingerPattern(hand) == "11000";

    public FrameRect? BuildFrame(IReadOnlyList<Landmark> first, IReadOnlyList<Landmark> second)
    {
        if (!IsFramePose(first) || !IsFramePose(second)) return null;

        var corners = new[] { first[ThumbTip], first[IndexTip], second[ThumbTip], second[IndexTip] };
        var minX = Math.Clamp(corners.Min(p => p.X), 0, 1);
        var maxX = Math.Clamp(corners.Max(p => p.X), 0, 1);
        var minY = Math.Clamp(corners.Min(p => p.Y), 0, 1);
        var maxY = Math.Clamp(corners.Max(p => p.Y), 0, 1);

        var rect = new FrameRect(minX, minY, maxX - minX, maxY - minY);
        return rect.Width < MinFrameSide || rect.Height < MinFrameSide ? null : rect;
    }

    public HandState Analyze(IReadOnlyList<Landmark> hand) => new()
    {
        FingerPattern = GetFingerPattern(hand),
        Pinch = DetectPinch(hand),
        IsFramePose = IsFramePose(hand)
    };

    private static void Validate(IReadOnlyList<Landmark> hand)
    {
        ArgumentNullException.ThrowIfNull(hand);
        if (hand.Count != LandmarkCount)
            throw new ArgumentException($"Очікується {LandmarkCount} точок руки, отримано {hand.Count}", nameof(hand));
        if (hand.Any(p => p is null || double.IsNaN(p.X) || double.IsNaN(p.Y) || double.IsInfinity(p.X) || double.IsInfinity(p.Y)))
            throw new ArgumentException("Координати точок містять некоректні значення", nameof(hand));
    }

    private static double Dist(Landmark a, Landmark b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
