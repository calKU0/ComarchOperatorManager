using System.Windows;
using System.Windows.Threading;
using ComarchOperatorManager.Configuration;
using ComarchOperatorManager.Services;
using ComarchOperatorManager.ViewModels;
using ComarchOperatorManager.Views;

namespace ComarchOperatorManager;

public partial class App : Application
{
    private AppSession? _session;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnUnhandledException;

        AppSettings settings;
        try
        {
            settings = AppSettings.Load();
        }
        catch (Exception ex)
        {
            MessageWindow.Show(null, MessageKind.Error, "Nie można wczytać konfiguracji", ex.Message);
            Shutdown(1);
            return;
        }

        // No logon screen: the account and the database come straight from appsettings.json.
        try
        {
            _session = await AppSession.StartAsync(settings);
        }
        catch (Exception ex)
        {
            MessageWindow.Show(null, MessageKind.Error,
                $"Nie udało się połączyć z bazą {settings.Comarch.Database}",
                ex.Message);
            Shutdown(1);
            return;
        }

        var window = new MainWindow(new MainViewModel(_session));
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _session?.Dispose();
        base.OnExit(e);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        MessageWindow.Show(MainWindow, MessageKind.Error, "Wystąpił nieoczekiwany błąd", e.Exception.Message);
    }
}
