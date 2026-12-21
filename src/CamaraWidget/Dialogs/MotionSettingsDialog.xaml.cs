using System.Windows;
using CamaraWidget.Models;
using Forms = System.Windows.Forms;

namespace CamaraWidget.Dialogs;

public partial class MotionSettingsDialog : Window
{
    private readonly CameraConfig _camera;
    public MotionSettingsDialog(CameraConfig camera)
    {
        InitializeComponent(); _camera = camera; Title = "Detección — " + camera.Name;
        EnabledBox.IsChecked = camera.MotionEnabled; Sensitivity.Value = camera.MotionSensitivity; ColorBox.Text = camera.GlowColor;
        DurationBox.Text = camera.GlowDurationSeconds.ToString(); CooldownBox.Text = camera.EventCooldownSeconds.ToString();
    }
    private void Color_Click(object sender, RoutedEventArgs e)
    {
        using var picker = new Forms.ColorDialog { FullOpen = true };
        try { picker.Color = System.Drawing.ColorTranslator.FromHtml(ColorBox.Text); } catch { }
        if (picker.ShowDialog() == Forms.DialogResult.OK) ColorBox.Text = $"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(ColorBox.Text.Trim(), "^#[0-9a-fA-F]{6}$")) { ErrorText.Text = "Elegí un color válido."; return; }
        if (!int.TryParse(DurationBox.Text, out int duration) || duration is < 1 or > 30) { ErrorText.Text = "La duración debe estar entre 1 y 30 segundos."; return; }
        if (!int.TryParse(CooldownBox.Text, out int cooldown) || cooldown is < 2 or > 120) { ErrorText.Text = "La espera debe estar entre 2 y 120 segundos."; return; }
        _camera.MotionEnabled = EnabledBox.IsChecked == true; _camera.MotionSensitivity = (int)Sensitivity.Value; _camera.GlowColor = ColorBox.Text.ToUpperInvariant(); _camera.GlowDurationSeconds = duration; _camera.EventCooldownSeconds = cooldown; DialogResult = true;
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
