using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using CamaraWidget.Models;
using CamaraWidget.Services;
using LibVLCSharp.Shared;

namespace CamaraWidget;

public partial class CameraWindow : Window
{
    private readonly CameraConfig _camera;
    private readonly Action _changed;
    private readonly Controls.CameraTile _cameraView;
    private readonly GlowWindow _glow = new();
    private readonly MotionAnalyzer _motionAnalyzer = new();
    private readonly DispatcherTimer _motionTimer;
    private bool _allowClose, _desktopMode, _adjustingAspect, _motionBusy, _detectionActive = true, _ecoMode, _fullscreen;
    private double _lastWidth, _lastHeight;
    private DateTimeOffset _lastMotion = DateTimeOffset.MinValue;
    private Rect _restoreRect;
    private const int GwlExstyle = -20, WsExToolwindow = 0x80;
    private static readonly IntPtr HwndBottom = new(1);
    private const uint SwpNoMove = 0x2, SwpNoSize = 0x1, SwpNoActivate = 0x10;
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    public event Action<CameraConfig>? Selected;
    public event Action<CameraConfig>? MotionDetected;
    public CameraConfig Camera => _camera;
    public Func<IEnumerable<Rect>>? SnapTargets { get; set; }

    public CameraWindow(LibVLC libVlc, CameraConfig camera, Action changed)
    {
        InitializeComponent();
        _camera = camera; _changed = changed; Title = camera.Name;
        _cameraView = new Controls.CameraTile(libVlc, camera); VideoHost.Children.Add(_cameraView);
        _cameraView.AspectRatioDetected += ratio => Dispatcher.Invoke(() => SetDetectedAspectRatio(ratio));
        _cameraView.PlaybackFailed += () => { if (!_ecoMode) _glow.Pulse(this, "#FF3344", 4, Topmost); };
        _motionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1100) };
        _motionTimer.Tick += MotionTimer_Tick;
        RestoreSavedBounds(); _lastWidth = Width; _lastHeight = Height;
        LocationChanged += (_, _) => { SnapToScreen(); StoreBounds(); FollowGlow(); };
        SizeChanged += (_, _) => { KeepAspect(); StoreBounds(); FollowGlow(); };
        SourceInitialized += (_, _) => MarkAsToolWindow();
    }

    private void RestoreSavedBounds()
    {
        Width = Math.Max(MinWidth, _camera.Width); Height = Math.Max(MinHeight, _camera.Height);
        var virtualArea = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        Left = virtualArea.Contains(new System.Windows.Point(_camera.Left, _camera.Top)) ? _camera.Left : SystemParameters.WorkArea.Left + 40;
        Top = virtualArea.Contains(new System.Windows.Point(_camera.Left, _camera.Top)) ? _camera.Top : SystemParameters.WorkArea.Top + 40;
        if (_camera.KeepAspectRatio) Height = Width / _camera.AspectRatio;
    }

    private void KeepAspect()
    {
        if (_adjustingAspect || !_camera.KeepAspectRatio || _fullscreen || ActualWidth <= 0 || ActualHeight <= 0) { _lastWidth = ActualWidth; _lastHeight = ActualHeight; return; }
        _adjustingAspect = true;
        try
        {
            double widthChange = Math.Abs(ActualWidth - _lastWidth), heightChange = Math.Abs(ActualHeight - _lastHeight);
            if (widthChange >= heightChange) Height = Math.Max(MinHeight, ActualWidth / _camera.AspectRatio);
            else Width = Math.Max(MinWidth, ActualHeight * _camera.AspectRatio);
            _lastWidth = Width; _lastHeight = Height;
        }
        finally { _adjustingAspect = false; }
    }

    private void SetDetectedAspectRatio(double ratio)
    {
        if (Math.Abs(_camera.AspectRatio - ratio) < .005) return;
        _camera.AspectRatio = ratio;
        if (_camera.KeepAspectRatio && !_fullscreen) { _adjustingAspect = true; Height = Math.Max(MinHeight, Width / ratio); _adjustingAspect = false; }
        _changed();
    }

    private void SnapToScreen()
    {
        if (_camera.PositionLocked || _desktopMode || _fullscreen) return;
        const double snap = 10; Rect area = SystemParameters.WorkArea;
        if (Math.Abs(Left - area.Left) <= snap) Left = area.Left;
        if (Math.Abs(Top - area.Top) <= snap) Top = area.Top;
        if (Math.Abs((Left + ActualWidth) - area.Right) <= snap) Left = area.Right - ActualWidth;
        if (Math.Abs((Top + ActualHeight) - area.Bottom) <= snap) Top = area.Bottom - ActualHeight;
        if (SnapTargets == null) return;
        foreach (var target in SnapTargets())
        {
            if (Math.Abs(Left - target.Right) <= snap) Left = target.Right;
            if (Math.Abs((Left + ActualWidth) - target.Left) <= snap) Left = target.Left - ActualWidth;
            if (Math.Abs(Top - target.Bottom) <= snap) Top = target.Bottom;
            if (Math.Abs((Top + ActualHeight) - target.Top) <= snap) Top = target.Top - ActualHeight;
            if (Math.Abs(Left - target.Left) <= snap) Left = target.Left;
            if (Math.Abs(Top - target.Top) <= snap) Top = target.Top;
        }
    }

    private void StoreBounds()
    {
        if (WindowState != WindowState.Normal || _fullscreen) return;
        _camera.Left = Left; _camera.Top = Top; _camera.Width = ActualWidth; _camera.Height = ActualHeight; _changed();
    }

    public void ApplyModes(bool alwaysOnTop, bool desktopMode)
    {
        _desktopMode = desktopMode;
        ResizeMode = desktopMode || _camera.PositionLocked || _fullscreen ? ResizeMode.NoResize : ResizeMode.CanResize;
        Topmost = alwaysOnTop && !desktopMode; _glow.Topmost = Topmost;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero && desktopMode) SetWindowPos(hwnd, HwndBottom, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    public void ShowCamera(bool alwaysOnTop, bool desktopMode)
    {
        _camera.IsVisible = true; Show(); WindowState = WindowState.Normal; ApplyModes(alwaysOnTop, desktopMode); _cameraView.Play(); UpdateMotionTimer();
    }

    public void HideCamera() { _camera.IsVisible = false; _motionTimer.Stop(); _glow.Hide(); _cameraView.Stop(); Hide(); }
    public void Reconnect() => _cameraView.Reconnect();
    public void SetMuted(bool muted) { _camera.IsMuted = muted; _cameraView.ApplyMute(); _changed(); }
    public void SetPositionLocked(bool locked) { _camera.PositionLocked = locked; ApplyModes(Topmost, _desktopMode); _changed(); }
    public void SetAspectLocked(bool locked) { _camera.KeepAspectRatio = locked; if (locked) { _adjustingAspect = true; Height = Width / _camera.AspectRatio; _adjustingAspect = false; } _changed(); }
    public void SetDetectionActive(bool active, bool ecoMode) { _detectionActive = active; _ecoMode = ecoMode; if (ecoMode) _glow.StopGlow(); UpdateMotionTimer(); }
    public void TestGlow() { if (!_ecoMode) _glow.Pulse(this, _camera.GlowColor, _camera.GlowDurationSeconds, Topmost); }
    public void ResetMotionBaseline() => _motionAnalyzer.Reset();
    public bool CaptureSnapshot(string path, uint width = 0, uint height = 0) => _cameraView.CaptureSnapshot(path, width, height);

    private void UpdateMotionTimer()
    {
        if (IsVisible && _camera.MotionEnabled && _detectionActive && !_ecoMode) _motionTimer.Start(); else _motionTimer.Stop();
    }

    private async void MotionTimer_Tick(object? sender, EventArgs e)
    {
        if (_motionBusy || !_camera.MotionEnabled || !_detectionActive || _ecoMode || !IsVisible) return;
        _motionBusy = true;
        string temp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CamaraWidget", "motion", _camera.Id + ".png");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(temp)!); if (File.Exists(temp)) File.Delete(temp);
            if (!CaptureSnapshot(temp, 320, 0)) return;
            await Task.Delay(120);
            if (!File.Exists(temp) || !_motionAnalyzer.Analyze(temp, _camera)) return;
            var now = DateTimeOffset.Now;
            if ((now - _lastMotion).TotalSeconds < _camera.EventCooldownSeconds) return;
            _lastMotion = now; _glow.Pulse(this, _camera.GlowColor, _camera.GlowDurationSeconds, Topmost); MotionDetected?.Invoke(_camera);
        }
        catch { }
        finally { _motionBusy = false; }
    }

    private void FollowGlow() { if (_glow.IsVisible) _glow.Follow(this, Topmost); }
    public void ToggleFullscreen()
    {
        if (!_fullscreen)
        {
            _restoreRect = new Rect(Left, Top, Width, Height); _fullscreen = true; ResizeMode = ResizeMode.NoResize;
            Left = SystemParameters.WorkArea.Left; Top = SystemParameters.WorkArea.Top; Width = SystemParameters.WorkArea.Width; Height = SystemParameters.WorkArea.Height;
        }
        else
        {
            _fullscreen = false; Left = _restoreRect.Left; Top = _restoreRect.Top; Width = _restoreRect.Width; Height = _restoreRect.Height; ApplyModes(Topmost, _desktopMode);
        }
    }

    public void ClosePermanently() { _allowClose = true; _motionTimer.Stop(); _cameraView.Dispose(); _glow.Close(); Close(); }
    private void MarkAsToolWindow() { var hwnd = new WindowInteropHelper(this).Handle; SetWindowLong(hwnd, GwlExstyle, GetWindowLong(hwnd, GwlExstyle) | WsExToolwindow); }
    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        Selected?.Invoke(_camera);
        if (e.ClickCount == 2) { ToggleFullscreen(); return; }
        if (e.ButtonState == MouseButtonState.Pressed && !_camera.PositionLocked && !_desktopMode && !_fullscreen) DragMove();
    }
    protected override void OnClosing(CancelEventArgs e) { if (!_allowClose) { e.Cancel = true; HideCamera(); _changed(); } base.OnClosing(e); }
}
