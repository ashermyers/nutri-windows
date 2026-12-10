using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using nutri.Models;
using nutri.Services;

namespace nutri.Views;

public sealed partial class SettingsPage : Page
{
    private static readonly string[] Themes = ["system", "light", "dark"];
    private static readonly string[] Backdrops = ["mica", "micaAlt", "acrylic"];
    private bool _populating = true;

    public SettingsPage()
    {
        InitializeComponent();
        ThemeBox.SelectedIndex = Math.Max(0, Array.IndexOf(Themes, Session.Local.Theme));
        BackdropBox.SelectedIndex = Math.Max(0, Array.IndexOf(Backdrops, Session.Local.Backdrop));
        VersionText.Text = $"Version {Updater.CurrentVersion}";
        ReleaseNotesLink.NavigateUri = new Uri(Updater.RepoUrl + "/releases");

        EventHandler onUpdate = (_, _) => DispatcherQueue.TryEnqueue(ShowUpdateState);
        Loaded += (_, _) => { Updater.Changed += onUpdate; ShowUpdateState(); };
        Unloaded += (_, _) => Updater.Changed -= onUpdate;
    }

    private void ShowUpdateState()
    {
        UpdateButton.IsEnabled = Updater.State is not (UpdateState.NotInstalled or UpdateState.Checking or UpdateState.Downloading);
        UpdateButton.Content = Updater.State == UpdateState.Ready ? "Restart to update" : "Check for updates";
        UpdateButton.Style = Updater.State == UpdateState.Ready ? (Style)Application.Current.Resources["AccentButtonStyle"] : null;
        UpdateStatus.Text = Updater.State switch
        {
            UpdateState.NotInstalled => "Automatic updates work in the installed app (this copy is a development build).",
            UpdateState.Checking => "Checking for updates…",
            UpdateState.Downloading => $"Downloading update… {Updater.Progress}%",
            UpdateState.Ready => $"Version {Updater.PendingVersion} is ready to install.",
            UpdateState.UpToDate => "You're up to date.",
            UpdateState.Failed => Updater.Error ?? "Couldn't check for updates.",
            _ => "nutri checks for updates automatically.",
        };
    }

    private void UpdateButton_Click(object sender, RoutedEventArgs e)
    {
        if (Updater.State == UpdateState.Ready) Updater.RestartToUpdate();
        else _ = Updater.CheckAndDownloadAsync();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        UserName.Text = Session.Local.UserName ?? "";
        UserEmail.Text = Session.Local.Email ?? "";
        Avatar.DisplayName = Session.Local.UserName ?? Session.Local.Email ?? "";
        if (Session.Api is { } api)
        {
            ServerLink.Content = api.BaseUri.Authority;
            ServerLink.NavigateUri = api.BaseUri;
            try
            {
                Session.Me = await api.MeAsync();
                UserName.Text = Session.Me.User.Name;
                UserEmail.Text = Session.Me.User.Email;
                Populate(Session.Me.Settings);
            }
            catch (NutriApiException ex)
            {
                ShowStatus(InfoBarSeverity.Error, "Couldn't load your settings", ex.Message);
            }
        }
        _populating = false;
    }

    private void Populate(UserSettings s)
    {
        _populating = true;
        WeightBox.SelectedIndex = s.Units.Weight == "oz" ? 1 : 0;
        VolumeBox.SelectedIndex = s.Units.Volume == "us" ? 1 : 0;
        TimeZoneText.Text = s.Timezone;
        var local = LocalIana();
        UseLocalTz.Visibility = local is null || local == s.Timezone ? Visibility.Collapsed : Visibility.Visible;
        TimeZoneHint.Text = local is not null && local != s.Timezone
            ? $"Your account uses {s.Timezone}, but this PC is set to {local}"
            : "Decides which day entries belong to";
        _populating = false;
    }

    private static string? LocalIana()
    {
        var tz = TimeZoneInfo.Local;
        if (tz.HasIanaId) return tz.Id;
        return TimeZoneInfo.TryConvertWindowsIdToIanaId(tz.Id, out var iana) ? iana : null;
    }

    private void ThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var theme = Themes[Math.Max(0, ThemeBox.SelectedIndex)];
        if (theme == Session.Local.Theme) return;
        Session.Local.Theme = theme;
        Session.SaveLocal();
        App.Window?.ApplyTheme(theme);
    }

    private void BackdropBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var b = Backdrops[Math.Max(0, BackdropBox.SelectedIndex)];
        if (b == Session.Local.Backdrop) return;
        Session.Local.Backdrop = b;
        Session.SaveLocal();
        App.Window?.ApplyBackdrop(b);
    }

    private async void Units_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_populating || Session.Api is not { } api) return;
        try
        {
            var s = await api.UpdateSettingsAsync(new SettingsPatch
            {
                Units = new UnitPrefs { Weight = WeightBox.SelectedIndex == 1 ? "oz" : "g", Volume = VolumeBox.SelectedIndex == 1 ? "us" : "ml" },
            });
            if (Session.Me is not null) Session.Me.Settings = s;
            ShowStatus(InfoBarSeverity.Success, "Saved", "Unit preferences updated on all your devices.");
        }
        catch (NutriApiException ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Couldn't save", ex.Message);
        }
    }

    private async void UseLocalTz_Click(object sender, RoutedEventArgs e)
    {
        if (Session.Api is not { } api || LocalIana() is not { } tz) return;
        try
        {
            var s = await api.UpdateSettingsAsync(new SettingsPatch { Timezone = tz });
            Session.Me = await api.MeAsync();
            Populate(s);
            ShowStatus(InfoBarSeverity.Success, "Time zone updated", $"Days now follow {tz}.");
        }
        catch (NutriApiException ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Couldn't update time zone", ex.Message);
        }
    }

    private async void SignOut_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"],
            Title = "Sign out of nutri?",
            Content = "This removes this PC's access token. Your diary stays on your server.",
            PrimaryButtonText = "Sign out",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) await Session.SignOutAsync();
    }

    private void ShowStatus(InfoBarSeverity severity, string title, string message)
    {
        StatusBar.Severity = severity;
        StatusBar.Title = title;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
