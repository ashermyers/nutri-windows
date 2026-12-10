using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using nutri.Models;
using nutri.Services;

namespace nutri.Views;

public sealed partial class TodayPage : Page
{
    private DateOnly _today = DateOnly.FromDateTime(DateTime.Now);
    private DateOnly _date = DateOnly.FromDateTime(DateTime.Now);
    private Overview? _overview;
    private CancellationTokenSource? _loadCts;
    private bool _suppressPicker;
    private bool _dateChosen;
    private Entry? _undoEntry;
    private EntryVm? _menuTarget;
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(7) };

    public TodayPage()
    {
        InitializeComponent();
        _toastTimer.Tick += (_, _) => { ToastBar.IsOpen = false; _toastTimer.Stop(); };
        // Brushes assigned in code don't follow theme changes on their own.
        ActualThemeChanged += (_, _) => { if (_overview is not null) Render(_overview); };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await LoadAsync();
    }

    private Brush Res(string key) => nutri.Services.ThemeRes.Brush(this, key);

    // ---- Loading ---------------------------------------------------------

    private async Task LoadAsync(bool quiet = false)
    {
        if (Session.Api is not { } api) return;
        _loadCts?.Cancel();
        var cts = _loadCts = new CancellationTokenSource();
        if (!quiet) LoadingBar.Visibility = Visibility.Visible;
        LoadError.IsOpen = false;
        try
        {
            var ov = await api.OverviewAsync(_dateChosen ? Format.Iso(_date) : null, cts.Token);
            if (cts.IsCancellationRequested) return;
            _overview = ov;
            _today = Format.ParseDate(ov.Today);
            _date = Format.ParseDate(ov.Date);
            Render(ov);
        }
        catch (OperationCanceledException) { }
        catch (NutriApiException ex)
        {
            LoadError.Message = ex.Message;
            LoadError.IsOpen = true;
        }
        finally
        {
            if (_loadCts == cts) LoadingBar.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Show a specific day (used by Trends when a bar is clicked).</summary>
    public Task ShowDateAsync(DateOnly date) => GoToAsync(date);

    private async Task GoToAsync(DateOnly date)
    {
        _date = date;
        _dateChosen = true;
        RenderHeader(null);
        await LoadAsync();
    }

    // ---- Rendering -------------------------------------------------------

    private void RenderHeader(Overview? ov)
    {
        DayTitle.Text = Format.FriendlyDay(_date, _today);
        var count = ov?.Daily.EntryCount;
        // Relative titles ("Today") get the full date underneath; absolute titles already show it.
        var relative = Math.Abs(_date.DayNumber - _today.DayNumber) <= 1;
        var parts = new List<string>();
        if (relative) parts.Add(_date.ToString("dddd, MMMM d", Format.Culture));
        if (count is not null) parts.Add(count == 0 ? "Nothing logged yet" : $"{count} item{(count == 1 ? "" : "s")} logged");
        DaySubtitle.Text = string.Join("  ·  ", parts);
        TodayButton.Visibility = _date == _today ? Visibility.Collapsed : Visibility.Visible;

        _suppressPicker = true;
        DatePicker.Date = new DateTimeOffset(_date.ToDateTime(TimeOnly.MinValue));
        _suppressPicker = false;
    }

    private void Render(Overview ov)
    {
        var d = ov.Daily;
        RenderHeader(ov);

        // Calories
        var energy = d.Totals.Get("energy");
        var eaten = energy?.Value ?? 0;
        var goal = d.Goals.TryGetValue("energy", out var eg) ? eg.Value : (double?)null;
        CalorieRing.Maximum = goal ?? Math.Max(eaten, 1);
        CalorieRing.Value = eaten;
        KcalEaten.Text = Format.Total(energy);
        KcalOf.Text = goal is null ? "kcal eaten" : $"of {Format.Number(goal)} kcal";
        GoalValue.Text = goal is null ? "Not set" : $"{Format.Number(goal)} kcal";
        if (goal is null)
        {
            RemainingLabel.Text = "Remaining";
            RemainingValue.Text = "—";
        }
        else if (eaten > goal)
        {
            RemainingLabel.Text = "Over goal by";
            RemainingValue.Text = $"{Format.Number(eaten - goal)} kcal";
            RemainingValue.Foreground = Res("OverBrush");
        }
        else
        {
            RemainingLabel.Text = energy is { Complete: false } ? "At most remaining" : "Remaining";
            RemainingValue.Text = $"{Format.Number(goal - eaten)} kcal";
            RemainingValue.Foreground = Res("TextFillColorPrimaryBrush");
        }
        MacroKcalValue.Text = d.EntryCount == 0 ? "—" : $"{Format.Number(d.MacroEnergy.Total)} kcal";

        // Macros
        MacroList.ItemsSource = new List<MacroVm>
        {
            Macro("Protein", "protein", "ProteinBrush", d),
            Macro("Carbs", "carbohydrate", "CarbsBrush", d),
            Macro("Fat", "fat", "FatBrush", d),
        };
        MiniStats.ItemsSource = new[] { ("Fiber", "fiber", "g"), ("Added sugar", "addedSugars", "g"), ("Sodium", "sodium", "mg"), ("Sat. fat", "saturatedFat", "g") }
            .Select(x =>
            {
                var t = d.Totals.Get(x.Item2);
                var g = d.Goals.TryGetValue(x.Item2, out var gg) ? gg : null;
                return new MiniStatVm
                {
                    Label = x.Item1,
                    Value = $"{Format.Total(t)} {x.Item3}" + (g is null ? "" : $" / {Format.Number(g.Value)}"),
                    Hint = g is null ? "No goal set" : GoalKindText(g.Kind, g.Value, x.Item3),
                };
            }).ToList();

        // Completeness
        if (d.IncompleteCore.Count > 0 && d.EntryCount > 0)
        {
            var names = d.IncompleteCore.Select(k => Format.Info(k).Label.ToLower(Format.Culture));
            IncompleteBar.Message = $"Some foods don't list {string.Join(", ", names)}. Totals marked ≥ only include known values — nothing is counted as zero.";
            IncompleteBar.IsOpen = true;
        }
        else IncompleteBar.IsOpen = false;

        // Week
        var maxKcal = Math.Max(goal ?? 0, ov.Week.Max(w => w.Nutrients.TryGetValue("energy", out var n) ? n.Value ?? 0 : 0));
        WeekStrip.ItemsSource = ov.Week.Select(w =>
        {
            var date = Format.ParseDate(w.Date);
            var kcal = w.Nutrients.TryGetValue("energy", out var n) ? n.Value : null;
            var selected = date == _date;
            var over = goal is > 0 && kcal > goal * 1.1;
            return new DayVm
            {
                Date = date,
                Letter = date.ToString("ddd", Format.Culture),
                Number = date.Day.ToString(Format.Culture),
                BarHeight = maxKcal > 0 ? Math.Max(kcal > 0 ? 6 : 0, 56 * (kcal ?? 0) / maxKcal) : 0,
                BarBrush = over ? Res("OverBrush") : Res("BrandBrush"),
                Background = selected ? Res("SubtleFillColorSecondaryBrush") : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                Weight = new FontWeightHolder { Value = selected ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal },
                Tooltip = w.EntryCount == 0 ? $"{date:dddd}: nothing logged" : $"{date:dddd}: {(n is { Complete: false } ? "≥ " : "")}{Format.Number(kcal)} kcal",
            };
        }).ToList();

        // Meals
        MealList.ItemsSource = d.Meals.Select(m =>
        {
            var t = m.Totals;
            var vm = new MealVm
            {
                Key = m.Meal,
                Label = Format.MealLabels.GetValueOrDefault(m.Meal, m.Meal),
                Glyph = Format.MealGlyphs.GetValueOrDefault(m.Meal, ""),
                Kcal = m.Entries.Count == 0 ? "" : $"{Format.Total(t.Get("energy"))} kcal",
                Summary = m.Entries.Count == 0
                    ? "Add something you ate"
                    : $"Protein {Format.Total(t.Get("protein"))} g  ·  Carbs {Format.Total(t.Get("carbohydrate"))} g  ·  Fat {Format.Total(t.Get("fat"))} g",
            };
            foreach (var e in m.Entries) vm.Entries.Add(EntryVm.From(e));
            return vm;
        }).ToList();

        // Frequent foods (library foods only — quick adds have no food to re-log)
        var frequent = ov.FrequentFoods.Where(f => f.FoodId is not null).Take(8).Select(f => new FrequentVm
        {
            Food = f,
            Detail = $"{(string.IsNullOrEmpty(f.Brand) ? "" : f.Brand + " · ")}logged {f.Count}×",
        }).ToList();
        FrequentList.ItemsSource = frequent;
        FrequentSection.Visibility = frequent.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string GoalKindText(string kind, double value, string unit) => kind switch
    {
        "min" => $"Goal: at least {Format.Number(value)} {unit}",
        "max" => $"Goal: at most {Format.Number(value)} {unit}",
        _ => $"Goal: about {Format.Number(value)} {unit}",
    };

    private MacroVm Macro(string label, string key, string brush, DailyNutrition d)
    {
        var t = d.Totals.Get(key);
        var g = d.Goals.TryGetValue(key, out var gg) ? gg : null;
        var p = d.Progress.FirstOrDefault(x => x.Nutrient == key);
        var hint = g is null ? "No goal set" : p?.Status switch
        {
            "met" => g.Kind == "max" ? "Within your limit" : "Goal reached",
            "over" => "Over your goal",
            "under" => $"{Format.Number(g.Value - (t?.Value ?? 0))} g to go",
            "incomplete" => "Some values unknown",
            _ => GoalKindText(g.Kind, g.Value, "g"),
        };
        return new MacroVm
        {
            Label = label,
            ValueText = $"{Format.Total(t)} g",
            GoalText = g is null ? "" : $" / {Format.Number(g.Value)} g",
            Percent = g is null || g.Value <= 0 ? 0 : Math.Min(100, 100 * (t?.Value ?? 0) / g.Value),
            Brush = Res(brush),
            Hint = hint,
        };
    }

    // ---- Dialogs ---------------------------------------------------------

    private static string DefaultMeal()
    {
        var h = DateTime.Now.TimeOfDay;
        if (h < TimeSpan.FromHours(10.5)) return "breakfast";
        if (h < TimeSpan.FromHours(15)) return "lunch";
        if (h < TimeSpan.FromHours(17)) return "snack";
        if (h < TimeSpan.FromHours(21.5)) return "dinner";
        return "snack";
    }

    public async Task OpenAddFoodAsync(string? query, string? meal = null, string? foodRef = null)
    {
        var dialog = new AddFoodDialog(Format.Iso(_date), meal ?? DefaultMeal(), query, foodRef) { XamlRoot = XamlRoot };
        await dialog.ShowAsync();
        if (dialog.Logged is { } entry)
        {
            ShowToast($"Logged {entry.Food.Name} to {Format.MealLabels.GetValueOrDefault(entry.Meal, entry.Meal)}", null);
            await LoadAsync(quiet: true);
        }
    }

    private async Task OpenQuickAddAsync(string? meal = null)
    {
        var dialog = new QuickAddDialog(Format.Iso(_date), meal ?? DefaultMeal()) { XamlRoot = XamlRoot };
        await dialog.ShowAsync();
        if (dialog.Logged is { } entry)
        {
            ShowToast($"Added {entry.Food.Name}", null);
            await LoadAsync(quiet: true);
        }
    }

    private async Task EditAsync(Entry entry)
    {
        var dialog = new EditEntryDialog(entry) { XamlRoot = XamlRoot };
        await dialog.ShowAsync();
        if (dialog.Deleted) ShowToast($"Deleted {entry.Food.Name}", entry);
        else if (dialog.Saved) ShowToast($"Updated {entry.Food.Name}", null);
        if (dialog.Deleted || dialog.Saved) await LoadAsync(quiet: true);
    }

    private async Task DeleteAsync(Entry entry)
    {
        try
        {
            await Session.Api!.DeleteEntryAsync(entry.Id);
            ShowToast($"Deleted {entry.Food.Name}", entry);
            await LoadAsync(quiet: true);
        }
        catch (NutriApiException ex) { App.Window?.ShowError(ex.Message); }
    }

    private void ShowToast(string message, Entry? undo)
    {
        _undoEntry = undo;
        ToastBar.Severity = InfoBarSeverity.Success;
        ToastBar.Title = message;
        ToastBar.Message = "";
        UndoButton.Visibility = undo is null ? Visibility.Collapsed : Visibility.Visible;
        ToastBar.IsOpen = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // ---- Events ----------------------------------------------------------

    private async void Prev_Click(object sender, RoutedEventArgs e) => await GoToAsync(_date.AddDays(-1));
    private async void Next_Click(object sender, RoutedEventArgs e) => await GoToAsync(_date.AddDays(1));
    private async void Today_Click(object sender, RoutedEventArgs e) => await GoToAsync(_today);
    private async void Retry_Click(object sender, RoutedEventArgs e) => await LoadAsync();
    private async void AddFood_Click(object sender, RoutedEventArgs e) => await OpenAddFoodAsync(null);
    private async void QuickAdd_Click(object sender, RoutedEventArgs e) => await OpenQuickAddAsync();

    private async void Prev_Invoked(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; await GoToAsync(_date.AddDays(-1)); }
    private async void Next_Invoked(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; await GoToAsync(_date.AddDays(1)); }
    private async void Today_Invoked(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; await GoToAsync(_today); }
    private async void Refresh_Invoked(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; await LoadAsync(); }
    private async void QuickAdd_Invoked(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; await OpenQuickAddAsync(); }

    private async void DatePicker_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (_suppressPicker || args.NewDate is not { } d) return;
        var date = DateOnly.FromDateTime(d.Date);
        if (date != _date) await GoToAsync(date);
    }

    private async void Day_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: DateOnly date } && date != _date) await GoToAsync(date);
    }

    private async void AddToMeal_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string meal }) await OpenAddFoodAsync(null, meal);
    }

    private async void Entry_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is EntryVm vm) await EditAsync(vm.Entry);
    }

    private void EntryMenu_Opening(object sender, object e)
    {
        var flyout = (MenuFlyout)sender;
        _menuTarget = (flyout.Target as ListViewItem)?.Content as EntryVm
                      ?? (flyout.Target as FrameworkElement)?.DataContext as EntryVm;
        if (flyout.Items[1] is MenuFlyoutItem dup)
            dup.Text = _date == _today ? "Log again" : "Log again today";
    }

    private async void EntryEdit_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is { } vm) await EditAsync(vm.Entry);
    }

    private async void EntryDuplicate_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not { } vm) return;
        try
        {
            var copy = await Session.Api!.DuplicateEntryAsync(vm.Entry.Id, Format.Iso(_today), null);
            ShowToast($"Logged {copy.Food.Name} again" + (_date == _today ? "" : " today"), null);
            await LoadAsync(quiet: true);
        }
        catch (NutriApiException ex) { App.Window?.ShowError(ex.Message); }
    }

    private async void EntryDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is { } vm) await DeleteAsync(vm.Entry);
    }

    private async void Frequent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string foodId }) await OpenAddFoodAsync(null, foodRef: foodId);
    }

    private async void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (_undoEntry is not { } entry) return;
        ToastBar.IsOpen = false;
        _undoEntry = null;
        try
        {
            await Session.Api!.RestoreEntryAsync(entry.Id);
            await LoadAsync(quiet: true);
        }
        catch (NutriApiException ex) { App.Window?.ShowError(ex.Message); }
    }
}
