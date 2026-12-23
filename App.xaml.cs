using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GameLauncher;

public partial class App : Application
{
    private const string InstanceName = "GameLauncher.SingleInstance";
    private EventWaitHandle? _showSignal;

    protected override void OnStartup(StartupEventArgs e)
    {
        // A second start just brings back the first one, which may be sitting in the tray.
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName, out var first);
        if (!first)
        {
            _showSignal.Set();
            Shutdown();
            return;
        }

        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        try { Platform.Startup.Repair(); }
        catch (Exception x) when (x is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }

        // Without a cap, WPF animates at the monitor's full refresh rate.
        Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(60));

        UI.Scrolling.Start();

        UI.Theming.Apply(UI.Theming.All[0], oled: true); // The window needs colors before it has read the settings.
        var window = new MainWindow();
        MainWindow = window;
        window.Closed += (_, _) => Shutdown();
        SessionEnding += (_, _) => window.PrepareToExit(); // Windows is shutting down, so don't hide in the tray.
        if (e.Args.Contains(Platform.Startup.TrayArgument)) window.StartInTray();
        else window.Show();

        ThreadPool.RegisterWaitForSingleObject(_showSignal,
            (_, _) => Dispatcher.BeginInvoke(window.Restore), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.Data);
            File.AppendAllText(AppPaths.ErrorLog, $"{DateTime.Now:u}\n{e.Exception}\n\n");
        }
        catch (IOException) { }

        MessageBox.Show($"Something went wrong:\n\n{e.Exception.Message}\n\nDetails are in {AppPaths.ErrorLog}",
            "Game Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;

        // Nothing useful is on screen if the window itself failed to open.
        if (Current.MainWindow is not { IsLoaded: true }) Current.Shutdown(1);
    }
}

public static class AppPaths
{
    public static readonly string Data = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameLauncher");
    public static readonly string Covers = Path.Combine(Data, "covers");
    public static readonly string GridDbKey = Path.Combine(Data, "steamgriddb.key");
    public static readonly string ErrorLog = Path.Combine(Data, "errors.log");
}
