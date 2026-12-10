using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;

namespace nutri.Views;

public sealed partial class ShellPage : Page
{
    public ShellPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (Nav.SelectedItem is null) Nav.SelectedItem = TodayItem;
        };
    }

    public void TogglePane() => Nav.IsPaneOpen = !Nav.IsPaneOpen;

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var target = args.IsSettingsSelected
            ? typeof(SettingsPage)
            : (args.SelectedItem as NavigationViewItem)?.Tag switch
            {
                "trends" => typeof(TrendsPage),
                "goals" => typeof(GoalsPage),
                _ => typeof(TodayPage),
            };
        if (ContentFrame.CurrentSourcePageType == target) return;
        ContentFrame.Navigate(target, null, new EntranceNavigationTransitionInfo());
    }

    private void Select(string tag)
    {
        foreach (var item in Nav.MenuItems.OfType<NavigationViewItem>())
            if ((string)item.Tag == tag) Nav.SelectedItem = item;
    }

    /// <summary>Open the "Log food" dialog on the Today page, optionally pre-searching.</summary>
    public async Task OpenAddFoodAsync(string? query, string? foodRef = null)
    {
        Select("today");
        // Navigation is synchronous; the page instance is available right after.
        if (ContentFrame.Content is TodayPage today) await today.OpenAddFoodAsync(query, foodRef: foodRef);
    }

    public async void ShowDay(DateOnly date)
    {
        Select("today");
        if (ContentFrame.Content is TodayPage today) await today.ShowDateAsync(date);
    }

    private void FocusSearch_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        App.Window?.FocusSearch();
    }

    private async void AddFood_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await OpenAddFoodAsync(null);
    }

    private void GoToday_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; Select("today"); }
    private void GoTrends_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; Select("trends"); }
    private void GoGoals_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; Select("goals"); }
}
