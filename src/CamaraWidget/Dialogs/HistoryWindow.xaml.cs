using System.Diagnostics;
using System.IO;
using System.Windows;
using CamaraWidget.Services;

namespace CamaraWidget.Dialogs;

public partial class HistoryWindow : Window
{
    public HistoryWindow()
    {
        InitializeComponent();
        string root = Path.Combine(CameraStorageService.Root, "Historial");
        var files = Directory.Exists(root) ? Directory.EnumerateFiles(root, "*.png", SearchOption.AllDirectories).OrderByDescending(File.GetCreationTime).Take(300).Select(p => new { Path = p, Camera = new DirectoryInfo(Path.GetDirectoryName(Path.GetDirectoryName(p)!)!).Name, When = File.GetCreationTime(p).ToString("dd/MM/yyyy HH:mm:ss") }).ToList() : [];
        Events.ItemsSource = files; Summary.Text = files.Count == 0 ? "Todavía no hay eventos guardados" : $"Últimos eventos ({files.Count})";
    }
    private void OpenEvent_Click(object sender, RoutedEventArgs e) { if (sender is System.Windows.Controls.Button { Tag: string path }) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
    private void OpenFolder_Click(object sender, RoutedEventArgs e) { CameraStorageService.EnsureRoot(); Process.Start(new ProcessStartInfo(CameraStorageService.Root) { UseShellExecute = true }); }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
