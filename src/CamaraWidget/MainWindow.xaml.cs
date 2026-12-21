using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CamaraWidget.Dialogs;
using CamaraWidget.Models;
using CamaraWidget.Services;
using LibVLCSharp.Shared;
using Forms = System.Windows.Forms;

namespace CamaraWidget;

public partial class MainWindow : Window
{
    private readonly SettingsService _settingsService = new();
    private readonly LibVLC _libVlc = new("--no-video-title-show", "--avcodec-hw=none", "--quiet");
    private readonly Dictionary<Guid, CameraWindow> _windows = [];
    private readonly Forms.NotifyIcon _tray;
    private readonly DispatcherTimer _saveTimer, _modeTimer, _alertTimer;
    private readonly RecordingService _recordingService;
    private AppSettings _settings;
    private PtzControlWindow? _ptzWindow;
    private bool _exiting, _recording;

    public MainWindow()
    {
        InitializeComponent(); _settings = _settingsService.Load(); _settings.StartWithWindows = StartupService.IsEnabled(); _recordingService = new RecordingService(_libVlc);
        _tray = new Forms.NotifyIcon { Text = "CamaraWidget", Icon = System.Drawing.SystemIcons.Application, Visible = true };
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(ToggleAll);
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveNow(); };
        _modeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) }; _modeTimer.Tick += (_, _) => UpdateDetectionState(); _modeTimer.Start();
        _alertTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; _alertTimer.Tick += (_, _) => { _alertTimer.Stop(); _tray.Icon = System.Drawing.SystemIcons.Application; };
        Loaded += (_, _) => { Hide(); CreateCameraWindows(); UpdateDetectionState(); BuildTrayMenu(); };
    }

    private CameraWindow CreateCameraWindow(CameraConfig camera)
    {
        var window = new CameraWindow(_libVlc, camera, SaveDebounced);
        window.SnapTargets = () => _windows.Values.Where(other => other != window && other.IsVisible).Select(other => new Rect(other.Left, other.Top, other.ActualWidth, other.ActualHeight));
        window.Selected += selected => { if (_ptzWindow != null) _ptzWindow.SelectCamera(selected); };
        window.MotionDetected += HandleMotionDetected;
        _windows[camera.Id] = window; return window;
    }

    private void CreateCameraWindows()
    {
        foreach (var camera in _settings.Cameras) { var window = CreateCameraWindow(camera); if (camera.IsVisible) window.ShowCamera(_settings.AlwaysOnTop, _settings.DesktopMode); }
    }

    private void BuildTrayMenu()
    {
        var menu = new Forms.ContextMenuStrip(); bool anyVisible = _settings.Cameras.Any(c => c.IsVisible);
        menu.Items.Add(anyVisible ? "Ocultar todas las cámaras" : "Mostrar todas las cámaras", null, (_, _) => Dispatcher.Invoke(ToggleAll));
        var cameras = new Forms.ToolStripMenuItem("Cámaras") { Enabled = _settings.Cameras.Count > 0 };
        foreach (var camera in _settings.Cameras)
        {
            var cameraMenu = new Forms.ToolStripMenuItem(camera.Name);
            cameraMenu.DropDownItems.Add(camera.IsVisible ? "Ocultar" : "Mostrar", null, (_, _) => Dispatcher.Invoke(() => ToggleCamera(camera.Id)));
            var mute = new Forms.ToolStripMenuItem(camera.IsMuted ? "Activar audio" : "Silenciar") { Checked = camera.IsMuted };
            mute.Click += (_, _) => Dispatcher.Invoke(() => { if (_windows.TryGetValue(camera.Id, out var w)) w.SetMuted(!camera.IsMuted); BuildTrayMenu(); }); cameraMenu.DropDownItems.Add(mute);
            var locked = new Forms.ToolStripMenuItem("Bloquear posición") { Checked = camera.PositionLocked, CheckOnClick = true };
            locked.Click += (_, _) => Dispatcher.Invoke(() => { if (_windows.TryGetValue(camera.Id, out var w)) w.SetPositionLocked(locked.Checked); SaveNow(); }); cameraMenu.DropDownItems.Add(locked);
            var aspect = new Forms.ToolStripMenuItem("Mantener formato original") { Checked = camera.KeepAspectRatio, CheckOnClick = true };
            aspect.Click += (_, _) => Dispatcher.Invoke(() => { if (_windows.TryGetValue(camera.Id, out var w)) w.SetAspectLocked(aspect.Checked); SaveNow(); }); cameraMenu.DropDownItems.Add(aspect);
            var detection = new Forms.ToolStripMenuItem("Detección y resplandor");
            detection.DropDownItems.Add(camera.MotionEnabled ? "Configurar…" : "Activar y configurar…", null, (_, _) => Dispatcher.Invoke(() => ConfigureMotion(camera.Id)));
            detection.DropDownItems.Add("Elegir zona…", null, (_, _) => Dispatcher.Invoke(() => SelectMotionZone(camera.Id)));
            detection.DropDownItems.Add("Probar resplandor", null, (_, _) => Dispatcher.Invoke(() => { if (_windows.TryGetValue(camera.Id, out var w)) w.TestGlow(); }));
            cameraMenu.DropDownItems.Add(detection);
            cameraMenu.DropDownItems.Add("Reconectar", null, (_, _) => Dispatcher.Invoke(() => { if (_windows.TryGetValue(camera.Id, out var w)) w.Reconnect(); }));
            cameraMenu.DropDownItems.Add("Editar…", null, (_, _) => Dispatcher.Invoke(() => EditCamera(camera.Id)));
            cameraMenu.DropDownItems.Add("Quitar", null, (_, _) => Dispatcher.Invoke(() => RemoveCamera(camera.Id)));
            cameras.DropDownItems.Add(cameraMenu);
        }
        menu.Items.Add(cameras);
        menu.Items.Add("Agregar cámara…", null, (_, _) => Dispatcher.Invoke(() => AddCamera()));
        menu.Items.Add("Descubrir ONVIF…", null, (_, _) => Dispatcher.Invoke(Discover));
        menu.Items.Add("Reconectar todas", null, (_, _) => Dispatcher.Invoke(() => { foreach (var w in _windows.Values) w.Reconnect(); }));

        var detectionMenu = new Forms.ToolStripMenuItem("Detección de movimiento");
        detectionMenu.DropDownItems.Add(new Forms.ToolStripMenuItem("Activada") { Checked = _settings.DetectionEnabled, CheckOnClick = true });
        ((Forms.ToolStripMenuItem)detectionMenu.DropDownItems[0]).Click += (_, _) => Dispatcher.Invoke(() => { _settings.DetectionEnabled = ((Forms.ToolStripMenuItem)detectionMenu.DropDownItems[0]).Checked; if (_settings.DetectionEnabled) _settings.DetectionPausedUntil = null; UpdateDetectionState(); SaveNow(); BuildTrayMenu(); });
        detectionMenu.DropDownItems.Add("Pausar 10 minutos", null, (_, _) => Dispatcher.Invoke(() => PauseDetection(TimeSpan.FromMinutes(10))));
        detectionMenu.DropDownItems.Add("Pausar 1 hora", null, (_, _) => Dispatcher.Invoke(() => PauseDetection(TimeSpan.FromHours(1))));
        detectionMenu.DropDownItems.Add("Reactivar ahora", null, (_, _) => Dispatcher.Invoke(() => { _settings.DetectionEnabled = true; _settings.DetectionPausedUntil = null; UpdateDetectionState(); SaveNow(); BuildTrayMenu(); }));
        if (_settings.DetectionPausedUntil is DateTimeOffset paused && paused > DateTimeOffset.Now) detectionMenu.Text += $" — pausada hasta {paused:HH:mm}";
        menu.Items.Add(detectionMenu);

        var history = new Forms.ToolStripMenuItem("Guardar historial y capturas") { Checked = _settings.HistoryEnabled, CheckOnClick = true };
        history.Click += (_, _) => Dispatcher.Invoke(() => { _settings.HistoryEnabled = history.Checked; SaveNow(); BuildTrayMenu(); }); menu.Items.Add(history);
        menu.Items.Add("Ver historial…", null, (_, _) => Dispatcher.Invoke(() => new HistoryWindow().Show()));
        var eco = new Forms.ToolStripMenuItem("Modo Eco — solo cámaras") { Checked = _settings.EcoMode, CheckOnClick = true };
        eco.Click += (_, _) => Dispatcher.Invoke(() => { _settings.EcoMode = eco.Checked; UpdateDetectionState(); SaveNow(); BuildTrayMenu(); }); menu.Items.Add(eco);

        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Control PTZ…", null, (_, _) => Dispatcher.Invoke(OpenPtz));
        var record = new Forms.ToolStripMenuItem(_recording ? "Grabando todas las cámaras…" : "Grabar 1 minuto — todas las cámaras") { Enabled = !_recording && _settings.Cameras.Count > 0 };
        record.Click += (_, _) => Dispatcher.Invoke(RecordAllOneMinute); menu.Items.Add(record);
        menu.Items.Add("Abrir Grabaciones Camaras", null, (_, _) => Dispatcher.Invoke(OpenStorageFolder));

        var arrange = new Forms.ToolStripMenuItem("Organizar ventanas");
        arrange.DropDownItems.Add("En cascada", null, (_, _) => Dispatcher.Invoke(() => ArrangeWindows(Arrangement.Cascade)));
        arrange.DropDownItems.Add("Una al lado de otra", null, (_, _) => Dispatcher.Invoke(() => ArrangeWindows(Arrangement.Horizontal)));
        arrange.DropDownItems.Add("Cuadrícula 2 × 2", null, (_, _) => Dispatcher.Invoke(() => ArrangeWindows(Arrangement.Grid))); menu.Items.Add(arrange);
        menu.Items.Add(new Forms.ToolStripSeparator());
        var top = new Forms.ToolStripMenuItem("Siempre por encima de todas las ventanas") { Checked = _settings.AlwaysOnTop, CheckOnClick = true };
        top.Click += (_, _) => Dispatcher.Invoke(() => { _settings.AlwaysOnTop = top.Checked; if (top.Checked) _settings.DesktopMode = false; ApplyModes(); SaveNow(); BuildTrayMenu(); }); menu.Items.Add(top);
        var desktop = new Forms.ToolStripMenuItem("Fijar al escritorio") { Checked = _settings.DesktopMode, CheckOnClick = true };
        desktop.Click += (_, _) => Dispatcher.Invoke(() => { _settings.DesktopMode = desktop.Checked; if (desktop.Checked) _settings.AlwaysOnTop = false; ApplyModes(); SaveNow(); BuildTrayMenu(); }); menu.Items.Add(desktop);
        var startup = new Forms.ToolStripMenuItem("Iniciar con Windows") { Checked = _settings.StartWithWindows, CheckOnClick = true };
        startup.Click += (_, _) => Dispatcher.Invoke(() => { try { StartupService.SetEnabled(startup.Checked); _settings.StartWithWindows = startup.Checked; SaveNow(); } catch (Exception ex) { System.Windows.MessageBox.Show("No se pudo cambiar el inicio automático.\n" + ex.Message, "CamaraWidget"); startup.Checked = !startup.Checked; } }); menu.Items.Add(startup);
        menu.Items.Add(new Forms.ToolStripSeparator()); menu.Items.Add("Salir", null, (_, _) => Dispatcher.Invoke(ExitApplication));
        _tray.ContextMenuStrip?.Dispose(); _tray.ContextMenuStrip = menu;
    }

    private void ConfigureMotion(Guid id)
    {
        var camera = _settings.Cameras.FirstOrDefault(c => c.Id == id); if (camera == null) return;
        if (new MotionSettingsDialog(camera).ShowDialog() == true) { _windows[id].ResetMotionBaseline(); UpdateDetectionState(); SaveNow(); BuildTrayMenu(); }
    }

    private void SelectMotionZone(Guid id)
    {
        var camera = _settings.Cameras.FirstOrDefault(c => c.Id == id); if (camera == null || !_windows.TryGetValue(id, out var window)) return;
        string snapshot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CamaraWidget", "zone-selection-" + id + ".png");
        if (File.Exists(snapshot)) File.Delete(snapshot);
        if (!window.CaptureSnapshot(snapshot, 960, 0) || !File.Exists(snapshot)) { System.Windows.MessageBox.Show("Todavía no hay una imagen disponible. Esperá unos segundos y probá otra vez.", "CamaraWidget"); return; }
        if (new ZoneSelectionDialog(camera, snapshot).ShowDialog() == true) { window.ResetMotionBaseline(); SaveNow(); }
    }

    private void HandleMotionDetected(CameraConfig camera)
    {
        _tray.Icon = System.Drawing.SystemIcons.Warning; _alertTimer.Stop(); _alertTimer.Start();
        if (!_settings.HistoryEnabled || _settings.EcoMode || !_windows.TryGetValue(camera.Id, out var window)) return;
        try { var when = DateTimeOffset.Now; string path = CameraStorageService.CreateEventSnapshotPath(camera, when); if (window.CaptureSnapshot(path)) CameraStorageService.AppendEvent(camera, when, path); } catch { }
    }

    private void UpdateDetectionState()
    {
        if (_settings.DetectionPausedUntil <= DateTimeOffset.Now) _settings.DetectionPausedUntil = null;
        bool active = _settings.DetectionEnabled && !_settings.EcoMode && _settings.DetectionPausedUntil == null;
        foreach (var window in _windows.Values) window.SetDetectionActive(active, _settings.EcoMode);
    }
    private void PauseDetection(TimeSpan duration) { _settings.DetectionEnabled = true; _settings.DetectionPausedUntil = DateTimeOffset.Now.Add(duration); UpdateDetectionState(); SaveNow(); BuildTrayMenu(); }

    private void OpenPtz()
    {
        if (_ptzWindow != null) { _ptzWindow.Activate(); return; }
        _ptzWindow = new PtzControlWindow(); _ptzWindow.ControlClosed += () => _ptzWindow = null; _ptzWindow.Show();
    }

    private async void RecordAllOneMinute()
    {
        if (_recording) return; _recording = true; BuildTrayMenu(); _tray.ShowBalloonTip(3000, "CamaraWidget", "Grabación simultánea iniciada por 1 minuto.", Forms.ToolTipIcon.Info);
        try
        {
            var files = await _recordingService.RecordAllAsync(_settings.Cameras, TimeSpan.FromMinutes(1));
            _tray.ShowBalloonTip(5000, "Grabación finalizada", files.Count == _settings.Cameras.Count ? $"Se guardaron {files.Count} videos en C:\\Grabaciones Camaras." : $"Se guardaron {files.Count} de {_settings.Cameras.Count} videos. Revisá la conexión de las cámaras.", files.Count > 0 ? Forms.ToolTipIcon.Info : Forms.ToolTipIcon.Error);
        }
        catch (Exception ex) { System.Windows.MessageBox.Show("No se pudo grabar.\n" + ex.Message, "CamaraWidget"); }
        finally { _recording = false; BuildTrayMenu(); }
    }
    private void OpenStorageFolder() { try { CameraStorageService.EnsureRoot(); Process.Start(new ProcessStartInfo(CameraStorageService.Root) { UseShellExecute = true }); } catch (Exception ex) { System.Windows.MessageBox.Show("No se pudo abrir C:\\Grabaciones Camaras.\n" + ex.Message, "CamaraWidget"); } }

    private void AddCamera(string? initialUrl = null)
    {
        var dialog = new AddCameraDialog(initialUrl); if (dialog.ShowDialog() != true || dialog.Camera == null) return; var camera = dialog.Camera;
        int offset = _settings.Cameras.Count * 28; camera.Left = SystemParameters.WorkArea.Left + 50 + offset; camera.Top = SystemParameters.WorkArea.Top + 50 + offset; camera.Width = Math.Min(760, SystemParameters.WorkArea.Width * .55); camera.Height = camera.Width / camera.AspectRatio; camera.IsVisible = true;
        _settings.Cameras.Add(camera); var window = CreateCameraWindow(camera); window.ShowCamera(_settings.AlwaysOnTop, _settings.DesktopMode); UpdateDetectionState(); SaveNow(); BuildTrayMenu();
    }
    private void EditCamera(Guid id)
    {
        var existing = _settings.Cameras.FirstOrDefault(c => c.Id == id); if (existing == null) return; var dialog = new AddCameraDialog(existing: existing); if (dialog.ShowDialog() != true || dialog.Camera == null) return;
        existing.Name = dialog.Camera.Name; existing.Url = dialog.Camera.Url; existing.User = dialog.Camera.User; existing.Password = dialog.Camera.Password;
        bool visible = existing.IsVisible; if (_windows.Remove(id, out var old)) old.ClosePermanently(); var window = CreateCameraWindow(existing); if (visible) window.ShowCamera(_settings.AlwaysOnTop, _settings.DesktopMode); UpdateDetectionState(); SaveNow(); BuildTrayMenu();
    }
    private void Discover() { var dialog = new DiscoveryDialog(); if (dialog.ShowDialog() == true) AddCamera(dialog.SelectedAddress); }
    private void RemoveCamera(Guid id)
    {
        var camera = _settings.Cameras.FirstOrDefault(c => c.Id == id); if (camera == null) return; if (System.Windows.MessageBox.Show($"¿Quitar ‘{camera.Name}’?", "CamaraWidget", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        if (_windows.Remove(id, out var window)) window.ClosePermanently(); _settings.Cameras.Remove(camera); SaveNow(); BuildTrayMenu();
    }
    private void ToggleCamera(Guid id) { var camera = _settings.Cameras.FirstOrDefault(c => c.Id == id); if (camera == null || !_windows.TryGetValue(id, out var window)) return; if (camera.IsVisible) window.HideCamera(); else window.ShowCamera(_settings.AlwaysOnTop, _settings.DesktopMode); UpdateDetectionState(); SaveNow(); BuildTrayMenu(); }
    private void ToggleAll() { bool hide = _settings.Cameras.Any(c => c.IsVisible); foreach (var camera in _settings.Cameras) { if (!_windows.TryGetValue(camera.Id, out var window)) continue; if (hide) window.HideCamera(); else window.ShowCamera(_settings.AlwaysOnTop, _settings.DesktopMode); } UpdateDetectionState(); SaveNow(); BuildTrayMenu(); }

    private void ArrangeWindows(Arrangement arrangement)
    {
        var visible = _settings.Cameras.Where(c => c.IsVisible).ToList(); if (visible.Count == 0) return; var area = SystemParameters.WorkArea;
        for (int i = 0; i < visible.Count; i++)
        {
            var c = visible[i]; if (arrangement == Arrangement.Cascade) { c.Width = Math.Min(760, area.Width * .55); c.Height = c.Width / c.AspectRatio; c.Left = area.Left + 30 + i * 28; c.Top = area.Top + 30 + i * 28; }
            else if (arrangement == Arrangement.Horizontal) { c.Width = area.Width / visible.Count; c.Height = c.Width / c.AspectRatio; c.Left = area.Left + i * c.Width; c.Top = area.Top; }
            else { int col = i % 2, row = i / 2; c.Width = area.Width / 2; c.Height = c.Width / c.AspectRatio; c.Left = area.Left + col * c.Width; c.Top = area.Top + row * Math.Min(area.Height / 2, c.Height); }
            if (_windows.Remove(c.Id, out var old)) old.ClosePermanently(); var replacement = CreateCameraWindow(c); replacement.ShowCamera(_settings.AlwaysOnTop, _settings.DesktopMode);
        }
        UpdateDetectionState(); SaveNow();
    }

    private void ApplyModes() { foreach (var w in _windows.Values) w.ApplyModes(_settings.AlwaysOnTop, _settings.DesktopMode); }
    private void SaveDebounced() { _saveTimer.Stop(); _saveTimer.Start(); }
    private void SaveNow() { _saveTimer.Stop(); try { _settingsService.Save(_settings); } catch { } }
    private void ExitApplication() { _exiting = true; SaveNow(); _ptzWindow?.Close(); foreach (var w in _windows.Values.ToList()) w.ClosePermanently(); _windows.Clear(); _libVlc.Dispose(); _tray.Visible = false; _tray.Dispose(); Close(); System.Windows.Application.Current.Shutdown(); }
    protected override void OnClosing(CancelEventArgs e) { if (!_exiting) { e.Cancel = true; Hide(); } base.OnClosing(e); }
    private enum Arrangement { Cascade, Horizontal, Grid }
}
