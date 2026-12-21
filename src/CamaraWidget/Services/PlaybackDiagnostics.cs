using System.IO;

namespace CamaraWidget.Services;

public static class PlaybackDiagnostics
{
    private static readonly object Sync = new();
    private static readonly string PathName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CamaraWidget", "playback-status.txt");

    public static void Write(string cameraName, string state)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
                File.WriteAllText(PathName, $"{DateTimeOffset.Now:O}\n{cameraName}\n{state}\n");
            }
        }
        catch { }
    }
}
