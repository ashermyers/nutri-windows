using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using nutri.Services;
using nutri.Views;
using Windows.Graphics;

namespace nutri;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;

        var scale = (RootGrid.XamlRoot?.RasterizationScale) ?? GetDpiScale();
        AppWindow.Resize(new SizeInt32((int)(1240 * scale), (int)(860 * scale)));
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.PreferredMinimumWidth = (int)(560 * scale);
            p.PreferredMinimumHeight = (int)(520 * scale);
        }
        CenterOnScreen();

        ApplyTheme(Session.Local.Theme);
        ApplyBackdrop(Session.Local.Backdrop);

        Session.Changed += (_, _) => DispatcherQueue.TryEnqueue(ShowStartPage);
        if (Session.TryRestore()) ShowShell(); else ShowSignIn();

        StartUpdateChecks();
    }

    // ---- Updates -----------------------------------------------------------

    private bool _updateBarDismissed;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _updateTimer; // kept alive for the window's lifetime

    private void StartUpdateChecks()
    {
        if (Updater.State == UpdateState.NotInstalled) return;
        Updater.Changed += (_, _) => DispatcherQueue.TryEnqueue(ShowUpdateState);
        UpdateBar.Closed += (_, _) => _updateBarDismissed = true;

        // First check shortly after launch, then every few hours while the app stays open.
        var first = DispatcherQueue.CreateTimer();
        first.IsRepeating = false;
        first.Interval = TimeSpan.FromSeconds(5);
        first.Tick += (_, _) => _ = Updater.CheckAndDownloadAsync();
        first.Start();

        _updateTimer = DispatcherQueue.CreateTimer();
        _updateTimer.Interval = TimeSpan.FromHours(4);
        _updateTimer.Tick += (_, _) => _ = Updater.CheckAndDownloadAsync();
        _updateTimer.Start();
    }

    private void ShowUpdateState()
    {
        if (Updater.State != UpdateState.Ready || _updateBarDismissed) return;
        UpdateBar.Message = $"nutri {Updater.PendingVersion} has been downloaded. Restart to finish updating, or it installs next time you open nutri.";
        UpdateBar.IsOpen = true;
    }

    private void RestartToUpdate_Click(object sender, RoutedEventArgs e) => Updater.RestartToUpdate();

    private double GetDpiScale()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        return GetDpiForWindow(hwnd) / 96.0;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    private void CenterOnScreen()
    {
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest)?.WorkArea;
        if (area is not { } a) return;
        AppWindow.Move(new PointInt32(a.X + (a.Width - AppWindow.Size.Width) / 2, a.Y + (a.Height - AppWindow.Size.Height) / 2));
    }

    private void ShowStartPage()
    {
        if (Session.Api is null) ShowSignIn(); else ShowShell();
    }

    private void ShowSignIn()
    {
        TitleSearch.Visibility = Visibility.Collapsed;
        AccountButton.Visibility = Visibility.Collapsed;
        AppTitleBar.IsPaneToggleButtonVisible = false;
        AppTitleBar.Subtitle = "";
        RootFrame.Navigate(typeof(SignInPage), null, new DrillInNavigationTransitionInfo());
        RootFrame.BackStack.Clear();
    }

    private void ShowShell()
    {
        TitleSearch.Visibility = Visibility.Visible;
        AccountButton.Visibility = Visibility.Visible;
        AppTitleBar.IsPaneToggleButtonVisible = true;
        var name = Session.Local.UserName ?? Session.Local.Email ?? "";
        AccountPicture.DisplayName = FlyoutPicture.DisplayName = name;
        FlyoutName.Text = name;
        FlyoutEmail.Text = Session.Local.Email ?? "";
        FlyoutServer.Text = Session.Api?.BaseUri.Host ?? "";
        RootFrame.Navigate(typeof(ShellPage), null, new DrillInNavigationTransitionInfo());
        RootFrame.BackStack.Clear();
    }

    public ShellPage? Shell => RootFrame.Content as ShellPage;

    public void FocusSearch() => TitleSearch.Focus(FocusState.Keyboard);

    private void TitleSearch_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var q = args.QueryText.Trim();
        sender.Text = "";
        _ = Shell?.OpenAddFoodAsync(q.Length > 0 ? q : null);
    }

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args) => Shell?.TogglePane();

    private async void SignOut_Click(object sender, RoutedEventArgs e)
    {
        if (AccountButton.Flyout is { } f) f.Hide();
        await Session.SignOutAsync();
    }

    public void ShowError(string message)
    {
        ErrorBar.Severity = InfoBarSeverity.Error;
        ErrorBar.Title = "Something went wrong";
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }

    public void ApplyTheme(string theme)
    {
        var t = theme switch { "light" => ElementTheme.Light, "dark" => ElementTheme.Dark, _ => ElementTheme.Default };
        RootGrid.RequestedTheme = t;
        AppWindow.TitleBar.PreferredTheme = t switch
        {
            ElementTheme.Light => TitleBarTheme.Light,
            ElementTheme.Dark => TitleBarTheme.Dark,
            _ => TitleBarTheme.UseDefaultAppMode,
        };
    }

    public void ApplyBackdrop(string backdrop)
    {
        SystemBackdrop = backdrop switch
        {
            "micaAlt" => new MicaBackdrop { Kind = MicaKind.BaseAlt },
            "acrylic" => new DesktopAcrylicBackdrop(),
            _ => new MicaBackdrop(),
        };
    }
}
