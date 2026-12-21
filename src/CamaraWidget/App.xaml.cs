using System.Threading;
using System.Windows;
using LibVLCSharp.Shared;

namespace CamaraWidget;

public partial class App : System.Windows.Application
{
    private Mutex? _mutex;
    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, "CamaraWidget.SingleInstance.v1", out bool first);
        if (!first)
        {
            System.Windows.MessageBox.Show("CamaraWidget ya se está ejecutando. Buscá su icono junto al reloj.", "CamaraWidget", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }
        try { Core.Initialize(); }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("No se pudo iniciar el motor de video.\n\n" + ex.Message, "CamaraWidget", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }
        base.OnStartup(e);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }
    protected override void OnExit(ExitEventArgs e) { _mutex?.ReleaseMutex(); _mutex?.Dispose(); base.OnExit(e); }
}
