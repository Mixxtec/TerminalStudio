using System.Windows;
using TerminalStudio.Services;

namespace TerminalStudio;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private SingleInstanceService? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        _singleInstance = new SingleInstanceService();
        if (!_singleInstance.TryAcquirePrimary())
        {
            _singleInstance.SignalPrimaryInstance();
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        NativeMethods.FreeConsole();
        base.OnStartup(e);

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;

        _singleInstance.StartListening(() =>
            Dispatcher.BeginInvoke(new Action(mainWindow.ShowAndActivateWindow)));

        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        _singleInstance = null;
        base.OnExit(e);
    }
}
