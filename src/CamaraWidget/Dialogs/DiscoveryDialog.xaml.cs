using System.Windows;
using CamaraWidget.Services;

namespace CamaraWidget.Dialogs;
public partial class DiscoveryDialog : Window
{
    public string? SelectedAddress { get; private set; }
    public DiscoveryDialog() { InitializeComponent(); Loaded += async (_, _) => await Search(); Devices.SelectionChanged += (_, _) => UseButton.IsEnabled = Devices.SelectedItem is OnvifDevice; }
    private async Task Search()
    {
        try { var items = await new OnvifDiscoveryService().DiscoverAsync(TimeSpan.FromSeconds(4)); Devices.ItemsSource = items; if (items.Count == 0) Title = "ONVIF — no se encontraron dispositivos"; }
        catch (Exception ex) { Title = "ONVIF — error: " + ex.Message; }
    }
    private void Use_Click(object sender, RoutedEventArgs e) { if (Devices.SelectedItem is OnvifDevice d) { SelectedAddress = d.XAddr; DialogResult = true; } }
    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
