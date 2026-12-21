using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.IO;
using CamaraWidget.Models;

namespace CamaraWidget.Services;

public sealed class SettingsService
{
    private readonly string _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CamaraWidget", "settings.json");
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("CamaraWidget.settings.v1");
    private sealed class StoredCamera { public Guid Id { get; set; } public string Name { get; set; } = ""; public string Url { get; set; } = ""; public string User { get; set; } = ""; public string ProtectedPassword { get; set; } = ""; public double? Left { get; set; } public double? Top { get; set; } public double? Width { get; set; } public double? Height { get; set; } public bool? IsVisible { get; set; } public bool? IsMuted { get; set; } public bool? PositionLocked { get; set; } public bool? KeepAspectRatio { get; set; } public double? AspectRatio { get; set; } public bool? MotionEnabled { get; set; } public int? MotionSensitivity { get; set; } public double? MotionZoneX { get; set; } public double? MotionZoneY { get; set; } public double? MotionZoneWidth { get; set; } public double? MotionZoneHeight { get; set; } public string GlowColor { get; set; } = ""; public int? GlowDurationSeconds { get; set; } public int? EventCooldownSeconds { get; set; } public string OnvifDeviceService { get; set; } = ""; public string OnvifMediaService { get; set; } = ""; public string OnvifPtzService { get; set; } = ""; public string OnvifProfileToken { get; set; } = ""; }
    private sealed class StoredSettings { public List<StoredCamera> Cameras { get; set; } = []; public int Layout { get; set; } = 1; public bool AlwaysOnTop { get; set; } public bool DesktopMode { get; set; } public bool StartWithWindows { get; set; } public double Left { get; set; } = 80; public double Top { get; set; } = 80; public double Width { get; set; } = 760; public double Height { get; set; } = 430; public bool? HistoryEnabled { get; set; } public bool EcoMode { get; set; } public bool? DetectionEnabled { get; set; } public DateTimeOffset? DetectionPausedUntil { get; set; } }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path)) return new();
            var s = JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(_path)) ?? new();
            return new AppSettings { Layout = ValidLayout(s.Layout), AlwaysOnTop = s.AlwaysOnTop, DesktopMode = s.DesktopMode, StartWithWindows = s.StartWithWindows, Left = s.Left, Top = s.Top, Width = s.Width, Height = s.Height, HistoryEnabled = s.HistoryEnabled ?? true, EcoMode = s.EcoMode, DetectionEnabled = s.DetectionEnabled ?? true, DetectionPausedUntil = s.DetectionPausedUntil,
                Cameras = s.Cameras.Select((c, i) => new CameraConfig { Id = c.Id == Guid.Empty ? Guid.NewGuid() : c.Id, Name = c.Name, Url = c.Url, User = c.User, Password = Unprotect(c.ProtectedPassword), Left = c.Left ?? s.Left + (i * 28), Top = c.Top ?? s.Top + (i * 28), Width = Math.Max(240, c.Width ?? s.Width), Height = Math.Max(135, c.Height ?? s.Height), IsVisible = c.IsVisible ?? true, IsMuted = c.IsMuted ?? true, PositionLocked = c.PositionLocked ?? false, KeepAspectRatio = c.KeepAspectRatio ?? true, AspectRatio = ValidAspect(c.AspectRatio), MotionEnabled = c.MotionEnabled ?? false, MotionSensitivity = Math.Clamp(c.MotionSensitivity ?? 55, 1, 100), MotionZoneX = Clamp01(c.MotionZoneX ?? 0), MotionZoneY = Clamp01(c.MotionZoneY ?? 0), MotionZoneWidth = ValidZoneSize(c.MotionZoneWidth), MotionZoneHeight = ValidZoneSize(c.MotionZoneHeight), GlowColor = ValidColor(c.GlowColor), GlowDurationSeconds = Math.Clamp(c.GlowDurationSeconds ?? 4, 1, 30), EventCooldownSeconds = Math.Clamp(c.EventCooldownSeconds ?? 8, 2, 120), OnvifDeviceService = c.OnvifDeviceService, OnvifMediaService = c.OnvifMediaService, OnvifPtzService = c.OnvifPtzService, OnvifProfileToken = c.OnvifProfileToken }).ToList() };
        }
        catch { return new(); }
    }
    public void Save(AppSettings s)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var stored = new StoredSettings { Layout = ValidLayout(s.Layout), AlwaysOnTop = s.AlwaysOnTop, DesktopMode = s.DesktopMode, StartWithWindows = s.StartWithWindows, Left = s.Left, Top = s.Top, Width = s.Width, Height = s.Height, HistoryEnabled = s.HistoryEnabled, EcoMode = s.EcoMode, DetectionEnabled = s.DetectionEnabled, DetectionPausedUntil = s.DetectionPausedUntil,
            Cameras = s.Cameras.Select(c => new StoredCamera { Id = c.Id, Name = c.Name, Url = c.Url, User = c.User, ProtectedPassword = Protect(c.Password), Left = c.Left, Top = c.Top, Width = c.Width, Height = c.Height, IsVisible = c.IsVisible, IsMuted = c.IsMuted, PositionLocked = c.PositionLocked, KeepAspectRatio = c.KeepAspectRatio, AspectRatio = c.AspectRatio, MotionEnabled = c.MotionEnabled, MotionSensitivity = c.MotionSensitivity, MotionZoneX = c.MotionZoneX, MotionZoneY = c.MotionZoneY, MotionZoneWidth = c.MotionZoneWidth, MotionZoneHeight = c.MotionZoneHeight, GlowColor = c.GlowColor, GlowDurationSeconds = c.GlowDurationSeconds, EventCooldownSeconds = c.EventCooldownSeconds, OnvifDeviceService = c.OnvifDeviceService, OnvifMediaService = c.OnvifMediaService, OnvifPtzService = c.OnvifPtzService, OnvifProfileToken = c.OnvifProfileToken }).ToList() };
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(stored, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, _path, true);
    }
    public static bool IsSupportedUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var u) && (u.Scheme.Equals("rtsp", StringComparison.OrdinalIgnoreCase) || u.Scheme.Equals("rtsps", StringComparison.OrdinalIgnoreCase) || u.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) || u.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase));
    private static int ValidLayout(int value) => value is 1 or 2 or 4 ? value : 1;
    private static double ValidAspect(double? value) => value is > .3 and < 4 ? value.Value : 16d / 9d;
    private static double Clamp01(double value) => Math.Clamp(value, 0, 1);
    private static double ValidZoneSize(double? value) => Math.Clamp(value is > 0 ? value.Value : 1, .02, 1);
    private static string ValidColor(string value) => !string.IsNullOrWhiteSpace(value) && value.StartsWith('#') && value.Length is 7 or 9 ? value : "#FF7A00";
    private static string Protect(string value) => string.IsNullOrEmpty(value) ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), Entropy, DataProtectionScope.CurrentUser));
    private static string Unprotect(string value) { try { return string.IsNullOrEmpty(value) ? "" : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value), Entropy, DataProtectionScope.CurrentUser)); } catch { return ""; } }
}
