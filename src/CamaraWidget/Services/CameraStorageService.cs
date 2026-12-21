using System.Text.Json;
using System.IO;
using CamaraWidget.Models;

namespace CamaraWidget.Services;

public static class CameraStorageService
{
    public const string Root = @"C:\Grabaciones Camaras";

    public static void EnsureRoot() => Directory.CreateDirectory(Root);

    public static string CreateEventSnapshotPath(CameraConfig camera, DateTimeOffset when)
    {
        string folder = Path.Combine(Root, "Historial", Safe(camera.Name), when.ToString("yyyy-MM-dd"));
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"{when:HH-mm-ss-fff}_movimiento.png");
    }

    public static void AppendEvent(CameraConfig camera, DateTimeOffset when, string snapshot)
    {
        EnsureRoot();
        string log = Path.Combine(Root, "Historial", "eventos.jsonl");
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        File.AppendAllText(log, JsonSerializer.Serialize(new { camera.Id, camera.Name, When = when, Type = "Movimiento", Snapshot = snapshot }) + Environment.NewLine);
    }

    public static string CreateRecordingPath(CameraConfig camera, DateTimeOffset when)
    {
        string folder = Path.Combine(Root, "Grabaciones", when.ToString("yyyy-MM-dd"));
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"{when:HH-mm-ss}_{Safe(camera.Name)}.ts");
    }

    private static string Safe(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "Camara" : name.Trim();
    }
}
