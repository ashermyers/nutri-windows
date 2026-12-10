using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using nutri.Models;
using nutri.Services;

namespace nutri.Views;

public sealed partial class GoalsPage : Page
{
    private static readonly string[] MacroKeys = ["energy", "protein", "carbohydrate", "fat"];
    private static readonly string[] Kinds = ["target", "min", "max"];
    private static readonly string[] KindLabels = ["About", "At least", "At most"];

    private sealed class Row
    {
        public required NutrientInfo Info { get; init; }
        public required ToggleSwitch Enabled { get; init; }
        public required ComboBox Kind { get; init; }
        public required NumberBox Value { get; init; }
    }

    private readonly List<Row> _rows = [];
    private GoalsDto? _loaded;
    private bool _populating;

    public GoalsPage()
    {
        InitializeComponent();
        foreach (var info in Format.GoalNutrients)
        {
            var row = BuildRow(info);
            (MacroKeys.Contains(info.Key) ? MacroRows : OtherRows).Children.Add(row.Item1);
            _rows.Add(row.Item2);
        }
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await LoadAsync();
    }

    private (Border, Row) BuildRow(NutrientInfo info)
    {
        var toggle = new ToggleSwitch { OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        var kind = new ComboBox { ItemsSource = KindLabels, SelectedIndex = 0, Width = 120, VerticalAlignment = VerticalAlignment.Center };
        var value = new NumberBox
        {
            Width = 120,
            Minimum = 0.1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden,
            VerticalAlignment = VerticalAlignment.Center,
            PlaceholderText = "—",
        };
        var unit = new TextBlock
        {
            Text = info.Unit,
            Width = 36,
            VerticalAlignment = VerticalAlignment.Center,
            Style = (Style)Application.Current.Resources["MutedTextStyle"],
        };
        AutomationPropertiesHelper(info, kind, value);

        var title = new TextBlock { Text = info.Label, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center };
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < 4; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(title);
        Grid.SetColumn(kind, 1); grid.Children.Add(kind);
        Grid.SetColumn(value, 2); grid.Children.Add(value);
        Grid.SetColumn(unit, 3); grid.Children.Add(unit);
        Grid.SetColumn(toggle, 4); grid.Children.Add(toggle);

        var row = new Row { Info = info, Enabled = toggle, Kind = kind, Value = value };
        void Sync()
        {
            kind.IsEnabled = value.IsEnabled = toggle.IsOn;
            title.Opacity = toggle.IsOn ? 1 : 0.6;
            if (!_populating) MarkDirty();
        }
        toggle.Toggled += (_, _) =>
        {
            if (toggle.IsOn && double.IsNaN(value.Value)) value.Value = info.Unit == "kcal" ? 2000 : 50;
            Sync();
        };
        kind.SelectionChanged += (_, _) => { if (!_populating) MarkDirty(); };
        value.ValueChanged += (_, _) => { if (!_populating) MarkDirty(); };
        Sync();

        return (new Border { Style = (Style)Application.Current.Resources["RowCardStyle"], Child = grid }, row);
    }

    private static void AutomationPropertiesHelper(NutrientInfo info, ComboBox kind, NumberBox value)
    {
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(kind, $"{info.Label} goal type");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(value, $"{info.Label} goal in {info.Unit}");
    }

    private void MarkDirty()
    {
        SaveButton.IsEnabled = RevertButton.IsEnabled = true;
        StatusBar.IsOpen = false;
    }

    private async Task LoadAsync()
    {
        if (Session.Api is not { } api) return;
        LoadingBar.Visibility = Visibility.Visible;
        try
        {
            _loaded = await api.GoalsAsync();
            Populate(_loaded);
        }
        catch (NutriApiException ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Couldn't load goals", ex.Message);
        }
        finally
        {
            LoadingBar.Visibility = Visibility.Collapsed;
        }
    }

    private void Populate(GoalsDto dto)
    {
        _populating = true;
        foreach (var r in _rows)
        {
            if (dto.Goals.TryGetValue(r.Info.Key, out var g))
            {
                r.Enabled.IsOn = true;
                r.Value.Value = g.Value;
                r.Kind.SelectedIndex = Math.Max(0, Array.IndexOf(Kinds, g.Kind));
            }
            else
            {
                r.Enabled.IsOn = false;
                r.Value.Value = double.NaN;
                r.Kind.SelectedIndex = r.Info.Key is "sodium" or "addedSugars" or "saturatedFat" or "cholesterol" or "caffeine" ? 2 : 0;
            }
        }
        _populating = false;
        DefaultsBar.IsOpen = dto.IsDefault;
        SaveButton.IsEnabled = dto.IsDefault; // defaults can be saved as-is to make them explicit
        RevertButton.IsEnabled = false;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var req = new GoalsUpdateRequest();
        foreach (var r in _rows)
        {
            if (!r.Enabled.IsOn || double.IsNaN(r.Value.Value) || r.Value.Value <= 0)
            {
                req.Goals[r.Info.Key] = null;
                continue;
            }
            req.Goals[r.Info.Key] = new NutrientGoal { Value = r.Value.Value, Kind = Kinds[Math.Max(0, r.Kind.SelectedIndex)] };
        }
        SaveButton.IsEnabled = false;
        try
        {
            _loaded = await Session.Api!.UpdateGoalsAsync(req);
            Populate(_loaded);
            ShowStatus(InfoBarSeverity.Success, "Goals saved", $"In effect from {_loaded.EffectiveFrom ?? "today"}.");
        }
        catch (NutriApiException ex)
        {
            SaveButton.IsEnabled = true;
            ShowStatus(InfoBarSeverity.Error, "Couldn't save goals", ex.Message);
        }
    }

    private void Revert_Click(object sender, RoutedEventArgs e)
    {
        if (_loaded is not null) Populate(_loaded);
        StatusBar.IsOpen = false;
    }

    private void ShowStatus(InfoBarSeverity severity, string title, string message)
    {
        StatusBar.Severity = severity;
        StatusBar.Title = title;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
