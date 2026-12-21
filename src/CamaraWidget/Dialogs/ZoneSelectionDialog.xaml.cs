using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Controls;
using CamaraWidget.Models;

namespace CamaraWidget.Dialogs;

public partial class ZoneSelectionDialog : Window
{
    private readonly CameraConfig _camera; private System.Windows.Point _start; private bool _drawing;
    public ZoneSelectionDialog(CameraConfig camera, string snapshot)
    {
        InitializeComponent(); _camera = camera; Title = "Zona de detección — " + camera.Name;
        var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.UriSource = new Uri(snapshot); image.EndInit(); Frame.Source = image;
        Loaded += (_, _) => DrawExisting();
    }
    private void DrawExisting() { SetRect(_camera.MotionZoneX * Surface.ActualWidth, _camera.MotionZoneY * Surface.ActualHeight, _camera.MotionZoneWidth * Surface.ActualWidth, _camera.MotionZoneHeight * Surface.ActualHeight); }
    private void Surface_Down(object sender, MouseButtonEventArgs e) { _start = e.GetPosition(Surface); _drawing = true; Surface.CaptureMouse(); SetRect(_start.X, _start.Y, 0, 0); }
    private void Surface_Move(object sender, System.Windows.Input.MouseEventArgs e) { if (!_drawing) return; var p = e.GetPosition(Surface); SetRect(Math.Min(_start.X, p.X), Math.Min(_start.Y, p.Y), Math.Abs(p.X - _start.X), Math.Abs(p.Y - _start.Y)); }
    private void Surface_Up(object sender, MouseButtonEventArgs e) { _drawing = false; Surface.ReleaseMouseCapture(); }
    private void SetRect(double x, double y, double w, double h) { Canvas.SetLeft(Selection, x); Canvas.SetTop(Selection, y); Selection.Width = w; Selection.Height = h; }
    private void Full_Click(object sender, RoutedEventArgs e) => SetRect(0, 0, Surface.ActualWidth, Surface.ActualHeight);
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (Selection.Width < 10 || Selection.Height < 10) { System.Windows.MessageBox.Show("Marcá una zona más grande.", "CamaraWidget"); return; }
        _camera.MotionZoneX = Canvas.GetLeft(Selection) / Surface.ActualWidth; _camera.MotionZoneY = Canvas.GetTop(Selection) / Surface.ActualHeight; _camera.MotionZoneWidth = Selection.Width / Surface.ActualWidth; _camera.MotionZoneHeight = Selection.Height / Surface.ActualHeight; DialogResult = true;
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
