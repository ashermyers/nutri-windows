using Velopack;
using Velopack.Sources;

namespace nutri.Services;

public enum UpdateState { NotInstalled, Idle, Checking, UpToDate, Downloading, Ready, Failed }

/// <summary>
/// Checks GitHub Releases for new versions, downloads them in the background and
/// restarts into them. Only active in an installed copy (not when run from Visual Studio).
/// </summary>
public static class Updater
{
    public const string RepoUrl = "https://github.com/ashermyers/nutri-windows";

    private static readonly UpdateManager Manager = new(new GithubSource(RepoUrl, accessToken: null, prerelease: false));
    private static UpdateInfo? _pending;
    private static Task? _running;

    public static UpdateState State { get; private set; } = Manager.IsInstalled ? UpdateState.Idle : UpdateState.NotInstalled;
    public static int Progress { get; private set; }
    public static string? Error { get; private set; }

    /// <summary>The version the update will install, once one is downloaded.</summary>
    public static string? PendingVersion => _pending?.TargetFullRelease.Version.ToString();

    public static string CurrentVersion =>
        Manager.CurrentVersion?.ToString() ?? typeof(App).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>Raised on the calling thread's context whenever <see cref="State"/> or progress changes.</summary>
    public static event EventHandler? Changed;

    /// <summary>Check for an update and download it. Safe to call repeatedly.</summary>
    public static Task CheckAndDownloadAsync() =>
        State is UpdateState.NotInstalled or UpdateState.Ready ? Task.CompletedTask : _running ??= RunAsync();

    private static async Task RunAsync()
    {
        try
        {
            Set(UpdateState.Checking);
            var update = await Manager.CheckForUpdatesAsync();
            if (update is null)
            {
                Set(UpdateState.UpToDate);
                return;
            }
            Set(UpdateState.Downloading);
            var context = SynchronizationContext.Current;
            await Manager.DownloadUpdatesAsync(update, p =>
            {
                Progress = p;
                if (context is null) Changed?.Invoke(null, EventArgs.Empty);
                else context.Post(_ => Changed?.Invoke(null, EventArgs.Empty), null);
            });
            _pending = update;
            Set(UpdateState.Ready);
        }
        catch (Exception ex)
        {
            App.Log(ex);
            Error = ex is HttpRequestException ? "Couldn't reach GitHub to check for updates." : ex.Message;
            Set(UpdateState.Failed);
        }
        finally
        {
            _running = null;
        }
    }

    /// <summary>Install the downloaded update and relaunch.</summary>
    public static void RestartToUpdate()
    {
        if (_pending is not null) Manager.ApplyUpdatesAndRestart(_pending.TargetFullRelease);
    }

    private static void Set(UpdateState state)
    {
        State = state;
        Changed?.Invoke(null, EventArgs.Empty);
    }
}
