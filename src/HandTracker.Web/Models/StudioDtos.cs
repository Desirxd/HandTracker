namespace HandTracker.Web.Models;

/// <summary>Точка руки від MediaPipe (нормалізовані координати 0..1).</summary>
public record Landmark(double X, double Y, double Z = 0);

public class HandInput
{
    public List<Landmark> Landmarks { get; set; } = new();
}

public class AnalyzeRequest
{
    public List<HandInput> Hands { get; set; } = new();
}

/// <summary>Прямокутник у нормалізованих координатах.</summary>
public record FrameRect(double X, double Y, double Width, double Height)
{
    public double Area => Width * Height;
}

public class HandState
{
    public string FingerPattern { get; set; } = "00000";
    public PinchFinger? Pinch { get; set; }
    public bool IsFramePose { get; set; }
}

public class ActiveFilterDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Css { get; set; } = string.Empty;
}

public class AnalyzeResponse
{
    public List<HandState> Hands { get; set; } = new();
    public bool FrameActive => Frame is not null;
    public FrameRect? Frame { get; set; }
    public PinchFinger? Pinch { get; set; }
    /// <summary>Фільтр, прив'язаний до щипка (null — щипка немає або він не прив'язаний).</summary>
    public ActiveFilterDto? PinchFilter { get; set; }
}

public class CreateSnapshotRequest
{
    public string Title { get; set; } = string.Empty;
    /// <summary>data:image/jpeg;base64,... з canvas.</summary>
    public string ImageDataUrl { get; set; } = string.Empty;
    public int? FilterPresetId { get; set; }
}
