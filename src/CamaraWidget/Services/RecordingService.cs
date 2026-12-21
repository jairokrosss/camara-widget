using CamaraWidget.Models;
using System.IO;
using LibVLCSharp.Shared;

namespace CamaraWidget.Services;

public sealed class RecordingService
{
    private readonly LibVLC _libVlc;
    public RecordingService(LibVLC libVlc) => _libVlc = libVlc;

    public async Task<IReadOnlyList<string>> RecordAllAsync(IEnumerable<CameraConfig> cameras, TimeSpan duration, CancellationToken cancellationToken = default)
    {
        CameraStorageService.EnsureRoot(); var sessions = new List<(CameraConfig Camera, string Path, Media Media, MediaPlayer Player)>(); var now = DateTimeOffset.Now;
        try
        {
            foreach (var camera in cameras)
            {
                string path = CameraStorageService.CreateRecordingPath(camera, now);
                var media = new Media(_libVlc, BuildPlaybackUri(camera));
                media.AddOption(":rtsp-tcp"); media.AddOption(":network-caching=1000");
                if (!string.IsNullOrWhiteSpace(camera.User)) { media.AddOption(":rtsp-user=" + camera.User); media.AddOption(":http-user=" + camera.User); }
                if (!string.IsNullOrEmpty(camera.Password)) { media.AddOption(":rtsp-pwd=" + camera.Password); media.AddOption(":http-pwd=" + camera.Password); }
                string escaped = path.Replace("\\", "/").Replace("'", "\\'");
                media.AddOption($":sout=#std{{access=file,mux=ts,dst='{escaped}'}}"); media.AddOption(":sout-keep");
                var player = new MediaPlayer(_libVlc); sessions.Add((camera, path, media, player)); player.Play(media);
            }
            await Task.Delay(duration, cancellationToken);
        }
        finally
        {
            foreach (var session in sessions) { try { session.Player.Stop(); } catch { } session.Player.Dispose(); session.Media.Dispose(); }
        }
        return sessions.Where(s => File.Exists(s.Path) && new FileInfo(s.Path).Length > 0).Select(s => s.Path).ToList();
    }

    private static Uri BuildPlaybackUri(CameraConfig camera)
    {
        var uri = new Uri(camera.Url);
        if (!uri.Scheme.StartsWith("rtsp", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(camera.User)) return uri;
        return new UriBuilder(uri) { UserName = camera.User, Password = camera.Password }.Uri;
    }
}
