namespace CamaraWidget.Models;

public sealed class CameraConfig
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Cámara";
    public string Url { get; set; } = "";
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public double Left { get; set; } = 80;
    public double Top { get; set; } = 80;
    public double Width { get; set; } = 760;
    public double Height { get; set; } = 430;
    public bool IsVisible { get; set; } = true;
    public bool IsMuted { get; set; } = true;
    public bool PositionLocked { get; set; }
    public bool KeepAspectRatio { get; set; } = true;
    public double AspectRatio { get; set; } = 16d / 9d;
    public bool MotionEnabled { get; set; }
    public int MotionSensitivity { get; set; } = 55;
    public double MotionZoneX { get; set; }
    public double MotionZoneY { get; set; }
    public double MotionZoneWidth { get; set; } = 1;
    public double MotionZoneHeight { get; set; } = 1;
    public string GlowColor { get; set; } = "#FF7A00";
    public int GlowDurationSeconds { get; set; } = 4;
    public int EventCooldownSeconds { get; set; } = 8;
    public string OnvifDeviceService { get; set; } = "";
    public string OnvifMediaService { get; set; } = "";
    public string OnvifPtzService { get; set; } = "";
    public string OnvifProfileToken { get; set; } = "";
}

public sealed class AppSettings
{
    public List<CameraConfig> Cameras { get; set; } = [];
    public int Layout { get; set; } = 1;
    public bool AlwaysOnTop { get; set; }
    public bool DesktopMode { get; set; }
    public bool StartWithWindows { get; set; }
    public double Left { get; set; } = 80;
    public double Top { get; set; } = 80;
    public double Width { get; set; } = 760;
    public double Height { get; set; } = 430;
    public bool HistoryEnabled { get; set; } = true;
    public bool EcoMode { get; set; }
    public bool DetectionEnabled { get; set; } = true;
    public DateTimeOffset? DetectionPausedUntil { get; set; }
}
