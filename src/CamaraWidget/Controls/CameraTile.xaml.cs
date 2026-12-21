using System.Windows;
using System.IO;
using System.Windows.Controls;
using System.Windows.Threading;
using CamaraWidget.Models;
using CamaraWidget.Services;
using LibVLCSharp.Shared;

namespace CamaraWidget.Controls;
public partial class CameraTile : System.Windows.Controls.UserControl, IDisposable
{
    private readonly LibVLC _libVlc; private readonly CameraConfig _camera; private readonly DispatcherTimer _watchdog; private MediaPlayer? _player; private Media? _media; private bool _disposed; private int _lastDisplayed = -1; private int _stalledChecks;
    public event Action<double>? AspectRatioDetected;
    public event Action? PlaybackFailed;
    public CameraTile(LibVLC libVlc, CameraConfig camera) { InitializeComponent(); _libVlc = libVlc; _camera = camera; _watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; _watchdog.Tick += Watchdog_Tick; Loaded += (_, _) => Play(); Unloaded += (_, _) => Stop(); }
    public void Play()
    {
        if (_disposed || _player is { IsPlaying: true }) return; Stop();
        try
        {
            PlaybackDiagnostics.Write(_camera.Name, "CONECTANDO"); _player = new MediaPlayer(_libVlc); Video.MediaPlayer = _player;
            _player.Playing += (_, _) => Dispatcher.InvokeAsync(async () => { ApplyMute(); PlaybackDiagnostics.Write(_camera.Name, "EN VIVO"); await Task.Delay(900); DetectAspectRatio(); });
            _player.EncounteredError += (_, _) => { PlaybackDiagnostics.Write(_camera.Name, "ERROR DE REPRODUCCIÓN"); Dispatcher.InvokeAsync(() => PlaybackFailed?.Invoke()); };
            _media = new Media(_libVlc, BuildPlaybackUri()); _media.AddOption(":network-caching=1000"); _media.AddOption(":live-caching=1000"); _media.AddOption(":clock-jitter=0"); _media.AddOption(":clock-synchro=0"); _media.AddOption(":rtsp-tcp");
            if (!string.IsNullOrWhiteSpace(_camera.User)) { _media.AddOption(":http-user=" + _camera.User); _media.AddOption(":rtsp-user=" + _camera.User); }
            if (!string.IsNullOrEmpty(_camera.Password)) { _media.AddOption(":http-pwd=" + _camera.Password); _media.AddOption(":rtsp-pwd=" + _camera.Password); }
            if (!_player.Play(_media)) PlaybackDiagnostics.Write(_camera.Name, "NO SE PUDO INICIAR");
            else { _lastDisplayed = -1; _stalledChecks = 0; _watchdog.Start(); }
        }
        catch { PlaybackDiagnostics.Write(_camera.Name, "NO SE PUDO ABRIR"); }
    }
    private void Watchdog_Tick(object? sender, EventArgs e)
    {
        if (_media == null || _player == null || !_player.IsPlaying) return;
        try
        {
            int displayed = _media.Statistics.DisplayedPictures;
            if (displayed > _lastDisplayed) { _lastDisplayed = displayed; _stalledChecks = 0; PlaybackDiagnostics.Write(_camera.Name, $"EN VIVO - CUADROS {displayed}"); return; }
            if (_lastDisplayed >= 0 && ++_stalledChecks >= 2) { PlaybackDiagnostics.Write(_camera.Name, "RECONEXIÓN AUTOMÁTICA POR IMAGEN CONGELADA"); Reconnect(); }
        }
        catch { }
    }
    public void Stop() { _watchdog.Stop(); try { Video.MediaPlayer = null; _player?.Stop(); } catch { } _media?.Dispose(); _media = null; _player?.Dispose(); _player = null; }
    private Uri BuildPlaybackUri()
    {
        var uri = new Uri(_camera.Url);
        if (!uri.Scheme.StartsWith("rtsp", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(_camera.User)) return uri;
        var builder = new UriBuilder(uri) { UserName = _camera.User, Password = _camera.Password };
        return builder.Uri;
    }
    public void Reconnect() { Stop(); Play(); }
    public void ApplyMute() { if (_player != null) _player.Mute = _camera.IsMuted; }
    public bool CaptureSnapshot(string path, uint width = 0, uint height = 0)
    {
        try
        {
            if (_player is not { IsPlaying: true }) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return _player.TakeSnapshot(0, path, width, height);
        }
        catch { return false; }
    }
    private void DetectAspectRatio()
    {
        try
        {
            uint width = 0, height = 0;
            if (_player != null && _player.Size(0, ref width, ref height) && width > 0 && height > 0)
            {
                double ratio = (double)width / height;
                if (ratio is > .3 and < 4) AspectRatioDetected?.Invoke(ratio);
            }
        }
        catch { }
    }
    public void Dispose() { if (_disposed) return; _disposed = true; Stop(); }
}
