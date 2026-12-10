using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using nutri.Controls;
using nutri.Models;
using nutri.Services;

namespace nutri.Views;

public sealed class TileVm
{
    public string Label { get; init; } = "";
    public string Value { get; init; } = "";
    public string Hint { get; init; } = "";
    public string Glyph { get; init; } = "";
    public Brush Accent { get; init; } = null!;
}

public sealed class TopFoodVm
{
    public string Rank { get; init; } = "";
    public string Name { get; init; } = "";
    public string Detail { get; init; } = "";
    public string Count { get; init; } = "";
    public override string ToString() => $"{Name}, {Count}";
}

public sealed class AdherenceVm
{
    public string Label { get; init; } = "";
    public string Summary { get; init; } = "";
    public GridLength MetWidth { get; init; }
    public GridLength MissedWidth { get; init; }
    public GridLength IncompleteWidth { get; init; }
}

public sealed partial class TrendsPage : Page
{
    private static readonly (string Key, string Label, string Unit, string Brush)[] ChartNutrients =
    [
        ("energy", "Calories", "kcal", "BrandBrush"),
        ("protein", "Protein", "g", "ProteinBrush"),
        ("carbohydrate", "Carbs", "g", "CarbsBrush"),
        ("fat", "Fat", "g", "FatBrush"),
    ];

    private TrendsResult? _trends;
    private NutritionSummary? _summary;
    private GoalsDto? _goals;
    private CancellationTokenSource? _cts;

    public TrendsPage()
    {
        InitializeComponent();
        NutrientBox.ItemsSource = ChartNutrients.Select(n => n.Label).ToList();
        NutrientBox.SelectedIndex = 0;
        // Brushes assigned in code don't follow theme changes on their own.
        ActualThemeChanged += (_, _) =>
        {
            if (_summary is not null) RenderSummary(_summary);
            if (_trends is not null) RenderChart();
        };
    }

    private Brush Res(string key) => nutri.Services.ThemeRes.Brush(this, key);

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await LoadAsync();
    }

    private int Days => RangeBar.SelectedItem is SelectorBarItem { Tag: string t } ? int.Parse(t) : 30;

    private async Task LoadAsync()
    {
        if (Session.Api is not { } api) return;
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        LoadingBar.Visibility = Visibility.Visible;
        LoadError.IsOpen = false;
        try
        {
            Session.Me ??= await api.MeAsync(cts.Token);
            var end = Format.ParseDate(Session.Me.Today);
            if (DateOnly.FromDateTime(DateTime.Now) > end) end = DateOnly.FromDateTime(DateTime.Now); // stale cache across midnight
            var start = end.AddDays(-(Days - 1));
            var (s, e) = (Format.Iso(start), Format.Iso(end));

            var summaryTask = api.SummaryAsync(s, e, cts.Token);
            var trendsTask = api.TrendsAsync(s, e, string.Join(",", ChartNutrients.Select(n => n.Key)), cts.Token);
            var goalsTask = api.GoalsAsync(cts.Token);
            await Task.WhenAll(summaryTask, trendsTask, goalsTask);
            if (cts.IsCancellationRequested) return;

            _trends = trendsTask.Result;
            _goals = goalsTask.Result;
            RangeText.Text = $"{start.ToString("MMM d", Format.Culture)} – {end.ToString("MMM d, yyyy", Format.Culture)}";
            RenderSummary(_summary = summaryTask.Result);
            RenderChart();
        }
        catch (OperationCanceledException) { }
        catch (NutriApiException ex)
        {
            LoadError.Message = ex.Message;
            LoadError.IsOpen = true;
        }
        finally
        {
            if (_cts == cts) LoadingBar.Visibility = Visibility.Collapsed;
        }
    }

    private void RenderSummary(NutritionSummary s)
    {
        string Avg(string key, string unit)
        {
            if (!s.Averages.TryGetValue(key, out var a) || a.Value is null) return "—";
            return $"{(a.Complete ? "" : "≥ ")}{Format.Number(a.Value)} {unit}";
        }
        var energyAdh = s.Adherence.FirstOrDefault(a => a.Nutrient == "energy");
        Tiles.ItemsSource = new List<TileVm>
        {
            new() { Label = "Avg. calories", Value = Avg("energy", "kcal"), Hint = "per logged day", Glyph = "", Accent = Res("BrandBrush") },
            new() { Label = "Avg. protein", Value = Avg("protein", "g"), Hint = $"carbs {Avg("carbohydrate", "g")} · fat {Avg("fat", "g")}", Glyph = "", Accent = Res("ProteinBrush") },
            new() { Label = "Days logged", Value = $"{s.LoggedDays} / {s.DayCount}", Hint = $"{s.EntryCount} entries", Glyph = "", Accent = Res("CarbsBrush") },
            new()
            {
                Label = "Calorie goal met",
                Value = energyAdh is { EvaluatedDays: > 0 } ? $"{Math.Round(100.0 * energyAdh.Met / energyAdh.EvaluatedDays)}%" : "—",
                Hint = energyAdh is null ? "no calorie goal" : $"{energyAdh.Met} of {energyAdh.EvaluatedDays} days",
                Glyph = "",
                Accent = Res("FatBrush"),
            },
        };

        var m = s.MacroSplit;
        var total = m.Total > 0 ? m.Total : 1;
        SplitProtein.Width = new GridLength(m.Protein ?? 0, GridUnitType.Star);
        SplitCarbs.Width = new GridLength(m.Carbohydrate ?? 0, GridUnitType.Star);
        SplitFat.Width = new GridLength(m.Fat ?? 0, GridUnitType.Star);
        SplitAlcohol.Width = new GridLength(m.Alcohol ?? 0, GridUnitType.Star);
        string Pct(double? v) => v is null || m.Total <= 0 ? "—" : $"{Math.Round(100 * v.Value / total)}%";
        SplitProteinText.Text = Pct(m.Protein);
        SplitCarbsText.Text = Pct(m.Carbohydrate);
        SplitFatText.Text = Pct(m.Fat);
        if (m.Total <= 0) SplitProtein.Width = SplitCarbs.Width = SplitFat.Width = new GridLength(1, GridUnitType.Star);

        var adh = s.Adherence.Where(a => a.EvaluatedDays > 0)
            .OrderBy(a => Array.FindIndex(Format.GoalNutrients, n => n.Key == a.Nutrient))
            .Select(a => new AdherenceVm
            {
                Label = Format.Info(a.Nutrient).Label + a.Kind switch { "min" => " (at least)", "max" => " (at most)", _ => "" },
                Summary = $"{a.Met} · {a.Missed} · {a.Incomplete}",
                MetWidth = new GridLength(a.Met, GridUnitType.Star),
                MissedWidth = new GridLength(a.Missed, GridUnitType.Star),
                IncompleteWidth = new GridLength(a.Incomplete, GridUnitType.Star),
            }).ToList();
        AdherenceList.ItemsSource = adh;
        NoAdherence.Visibility = adh.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        TopFoods.ItemsSource = s.TopFoods.Select((f, i) => new TopFoodVm
        {
            Rank = (i + 1).ToString(Format.Culture),
            Name = f.Name,
            Detail = string.Join(" · ", new[] { f.Brand, f.Energy is null ? null : $"{Format.Number(f.Energy)} kcal total" }.Where(x => !string.IsNullOrEmpty(x))),
            Count = $"{f.Count}×",
        }).ToList();
        NoTopFoods.Visibility = s.TopFoods.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RenderChart()
    {
        if (_trends is null) return;
        var n = ChartNutrients[Math.Max(0, NutrientBox.SelectedIndex)];
        ChartTitle.Text = $"{n.Label} per day";
        var today = Session.Me is null ? DateOnly.MinValue : Format.ParseDate(Session.Me.Today);
        var dense = _trends.Days.Count > 45;
        var points = _trends.Days.Select(d =>
        {
            var date = Format.ParseDate(d.Date);
            var v = d.Nutrients.TryGetValue(n.Key, out var x) ? x : null;
            var label = dense ? date.ToString("MMM d", Format.Culture)
                : _trends.Days.Count <= 7 ? date.ToString("ddd", Format.Culture) : date.ToString("M/d", Format.Culture);
            var tip = d.EntryCount == 0
                ? $"{date:dddd, MMM d}: nothing logged"
                : $"{date:dddd, MMM d}: {(v is { Complete: false } ? "≥ " : "")}{Format.Number(v?.Value)} {n.Unit}";
            return new BarPoint(label, d.EntryCount == 0 ? null : v?.Value, tip, v is { Complete: false } && d.EntryCount > 0, date == today);
        }).ToList();
        Chart.BarBrush = Res(n.Brush);
        Chart.OverBrush = Res("OverBrush");
        Chart.Unit = n.Unit;
        double? goal = _goals?.Goals.TryGetValue(n.Key, out var g) == true ? g.Value : null;
        Chart.SetData(points, goal);
    }

    private async void RangeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (IsLoaded) await LoadAsync();
    }

    private void NutrientBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => RenderChart();

    private void Chart_BarClicked(object? sender, int index)
    {
        // Jump to that day on the Today page.
        if (_trends is null || index < 0 || index >= _trends.Days.Count) return;
        if (App.Window?.Shell is { } shell) shell.ShowDay(Format.ParseDate(_trends.Days[index].Date));
    }
}
