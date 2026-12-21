using System.Windows;
using System.Windows.Input;
using CamaraWidget.Models;
using CamaraWidget.Services;

namespace CamaraWidget.Dialogs;

public partial class PtzControlWindow : Window
{
    private readonly OnvifPtzService _ptz = new(); private CameraConfig? _camera; private bool _moving, _pressed;
    public event Action? ControlClosed;
    public PtzControlWindow() { InitializeComponent(); Closed += (_, _) => ControlClosed?.Invoke(); }
    public void SelectCamera(CameraConfig camera) { _camera = camera; SelectedName.Text = camera.Name; Status.Text = "Lista para controlar"; }
    private async Task Move(double x, double y, double z)
    {
        if (_camera == null) { Status.Text = "Primero hacé clic en la cámara que querés controlar."; return; }
        _pressed = true;
        try { Status.Text = "Conectando por ONVIF…"; await _ptz.EnsureReadyAsync(_camera); if (!_pressed) { Status.Text = "Lista para controlar"; return; } double s = Speed.Value; await _ptz.MoveAsync(_camera, x * s, y * s, z * s); _moving = true; Status.Text = "Moviendo " + _camera.Name; if (!_pressed) await Stop(); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
    private async Task Stop()
    {
        _pressed = false;
        if (_camera == null || !_moving) return;
        try { await _ptz.StopAsync(_camera); Status.Text = "Detenida"; } catch (Exception ex) { Status.Text = ex.Message; } finally { _moving = false; }
    }
    private async void Up_Down(object s, MouseButtonEventArgs e) => await Move(0, 1, 0);
    private async void Down_Down(object s, MouseButtonEventArgs e) => await Move(0, -1, 0);
    private async void Left_Down(object s, MouseButtonEventArgs e) => await Move(-1, 0, 0);
    private async void Right_Down(object s, MouseButtonEventArgs e) => await Move(1, 0, 0);
    private async void ZoomIn_Down(object s, MouseButtonEventArgs e) => await Move(0, 0, 1);
    private async void ZoomOut_Down(object s, MouseButtonEventArgs e) => await Move(0, 0, -1);
    private async void Move_Up(object s, MouseButtonEventArgs e) => await Stop();
    private async void Stop_Click(object s, RoutedEventArgs e) => await Stop();
    private async void Control_MouseLeave(object s, System.Windows.Input.MouseEventArgs e) => await Stop();
}
