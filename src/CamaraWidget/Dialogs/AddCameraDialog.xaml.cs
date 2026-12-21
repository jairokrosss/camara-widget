using System.Windows;
using CamaraWidget.Models;
using CamaraWidget.Services;

namespace CamaraWidget.Dialogs;
public partial class AddCameraDialog : Window
{
    private readonly CameraConfig? _existing;
    public CameraConfig? Camera { get; private set; }
    public AddCameraDialog(string? initialUrl = null, CameraConfig? existing = null)
    {
        InitializeComponent();
        _existing = existing;
        if (existing != null)
        {
            Title = "Editar cámara"; SaveButton.Content = "Guardar"; NameBox.Text = existing.Name; UrlBox.Text = existing.Url; UserBox.Text = existing.User;
            PasswordLabel.Text = "Contraseña (vacío = conservar)";
        }
        else if (!string.IsNullOrWhiteSpace(initialUrl)) UrlBox.Text = initialUrl;
    }
    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text)) { ErrorText.Text = "Ingresá un nombre."; return; }
        string url = UrlBox.Text.Trim();
        if (!SettingsService.IsSupportedUrl(url)) { ErrorText.Text = "La URL debe comenzar con rtsp://, rtsps://, http:// o https://"; return; }
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme.StartsWith("http", StringComparison.OrdinalIgnoreCase) && uri.AbsolutePath == "/")
        {
            var answer = System.Windows.MessageBox.Show("Esta dirección parece ser el panel web de la cámara, no el video.\n\n¿Querés convertirla a RTSP usando el puerto 554 y /stream1?\n\nElegí No solamente si es un flujo MJPEG/HLS real.", "Posible panel administrativo", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
            if (answer == MessageBoxResult.Cancel) return;
            if (answer == MessageBoxResult.Yes) url = $"rtsp://{uri.Host}:554/stream1";
        }
        Camera = new() { Id = _existing?.Id ?? Guid.NewGuid(), Name = NameBox.Text.Trim(), Url = url, User = UserBox.Text.Trim(), Password = string.IsNullOrEmpty(PasswordBox.Password) && _existing != null ? _existing.Password : PasswordBox.Password }; DialogResult = true;
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
