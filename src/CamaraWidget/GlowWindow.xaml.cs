using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CamaraWidget;

public partial class GlowWindow : Window
{
    private const int GwlExstyle = -20, WsExTransparent = 0x20, WsExToolwindow = 0x80, WsExNoactivate = 0x08000000;
    private const uint SwpNoActivate = 0x10;
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    public GlowWindow() { InitializeComponent(); SourceInitialized += (_, _) => MakeClickThrough(); }

    public void Follow(Window camera, bool topmost)
    {
        Left = camera.Left - 28; Top = camera.Top - 28; Width = camera.ActualWidth + 56; Height = camera.ActualHeight + 56; Topmost = topmost;
        if (!IsVisible) Show();
        var glow = new WindowInteropHelper(this).Handle; var video = new WindowInteropHelper(camera).Handle;
        if (glow != IntPtr.Zero && video != IntPtr.Zero) SetWindowPos(glow, video, (int)Left, (int)Top, (int)Width, (int)Height, SwpNoActivate);
    }

    public void Pulse(Window camera, string color, int seconds, bool topmost)
    {
        try { var c = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(color); GlowEffect.Color = c; GlowBorder.BorderBrush = new SolidColorBrush(c); } catch { GlowEffect.Color = Colors.Orange; GlowBorder.BorderBrush = System.Windows.Media.Brushes.Orange; }
        Follow(camera, topmost); Opacity = 0;
        var animation = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(Math.Max(1, seconds)) };
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(0)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(.12)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(.82, KeyTime.FromPercent(.72)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1)));
        BeginAnimation(OpacityProperty, animation);
    }

    public void StopGlow() { BeginAnimation(OpacityProperty, null); Opacity = 0; }
    private void MakeClickThrough() { var hwnd = new WindowInteropHelper(this).Handle; SetWindowLong(hwnd, GwlExstyle, GetWindowLong(hwnd, GwlExstyle) | WsExTransparent | WsExToolwindow | WsExNoactivate); }
}
