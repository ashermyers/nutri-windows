using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace nutri;

public partial class App : Application
{
    public static MainWindow? Window { get; private set; }
    public static DispatcherQueue? MainDispatcher { get; private set; }

    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "nutri", "crash.log");

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            Log(e.Exception);
            // Keep the app alive for recoverable UI errors; surface them in the window.
            e.Handled = true;
            Window?.ShowError(e.Exception?.Message ?? "Something went wrong.");
        };
        DebugSettings.XamlResourceReferenceFailed += (_, e) => Log(new Exception("XAML resource: " + e.Message));
        DebugSettings.BindingFailed += (_, e) => Log(new Exception("Binding: " + e.Message));
    }

    /// <summary>Append an exception to %LOCALAPPDATA%\nutri\crash.log (best effort).</summary>
    public static void Log(Exception? ex)
    {
        if (ex is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, $"[{DateTime.Now:O}] {ex}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainDispatcher = DispatcherQueue.GetForCurrentThread();
        try
        {
            Window = new MainWindow();
            Window.Activate();
        }
        catch (Exception ex)
        {
            Log(ex);
            throw;
        }
    }
}
