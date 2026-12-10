using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using nutri.Models;
using nutri.Services;

namespace nutri.Views;

public sealed class ResultVm
{
    public required FoodSearchItem Item { get; init; }
    public string Name => Item.Name;
    public string Detail { get; init; } = "";
    public string Kcal { get; init; } = "";
    public string Source { get; init; } = "";
    public Visibility VerifiedVisibility => Item.Verified ? Visibility.Visible : Visibility.Collapsed;
    public override string ToString() => $"{Name}, {Kcal}, {Source}";

    public static ResultVm From(FoodSearchItem i)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(i.Brand)) parts.Add(i.Brand!);
        if (!string.IsNullOrEmpty(i.Location)) parts.Add(i.Location!);
        if (!string.IsNullOrEmpty(i.Preview.Per)) parts.Add("per " + i.Preview.Per);
        return new ResultVm
        {
            Item = i,
            Detail = string.Join(" · ", parts),
            Kcal = i.Preview.Energy is null ? "—" : $"{Format.Number(i.Preview.Energy)} kcal",
            Source = i.InLibrary ? "My foods" : Format.ProviderLabel(i.Provider),
        };
    }
}

public sealed record UnitOption(string Unit, string? ServingId, string Label);

public sealed partial class AddFoodDialog : ContentDialog
{
    private readonly string _date;
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _detailCts;
    private FoodSearchItem? _food;
    private string _idempotencyKey = NewKey();

    private static string NewKey() => "win-" + Guid.NewGuid().ToString("N");

    /// <summary>The entry that was logged, or null if the dialog was cancelled.</summary>
    public Entry? Logged { get; private set; }

    public AddFoodDialog(string date, string meal, string? query, string? foodRef)
    {
        InitializeComponent();
        _date = date;
        MealBox.ItemsSource = Format.Meals.Select(m => Format.MealLabels[m]).ToList();
        MealBox.SelectedIndex = Math.Max(0, Array.IndexOf(Format.Meals, meal));
        _debounce.Tick += async (_, _) => { _debounce.Stop(); await SearchAsync(); };

        Opened += async (_, _) =>
        {
            SearchBox.Focus(FocusState.Programmatic);
            if (!string.IsNullOrWhiteSpace(query))
            {
                SearchBox.Text = query;
                await SearchAsync();
            }
            if (foodRef is not null) await SelectAsync(null, foodRef);
        };
        Closed += (_, _) => { _searchCts?.Cancel(); _detailCts?.Cancel(); _debounce.Stop(); };
    }

    private IEnumerable<string> Sources()
    {
        if (SrcLibrary.IsChecked == true) yield return "library";
        if (SrcUsda.IsChecked == true) yield return "usda";
        if (SrcOff.IsChecked == true) yield return "off";
    }

    private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        _debounce.Stop();
        _debounce.Start();
    }

    private async void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        _debounce.Stop();
        await SearchAsync();
    }

    private async void Source_Click(object sender, RoutedEventArgs e)
    {
        if (!Sources().Any()) SrcLibrary.IsChecked = true;
        await SearchAsync();
    }

    private async Task SearchAsync()
    {
        var q = SearchBox.Text.Trim();
        _searchCts?.Cancel();
        if (q.Length < 2)
        {
            Results.ItemsSource = null;
            ShowEmpty("Search your foods and nutrition databases.");
            return;
        }
        var cts = _searchCts = new CancellationTokenSource();
        SearchBusy.IsActive = true;
        try
        {
            var digits = q.All(char.IsDigit) && q.Length is >= 6 and <= 14;
            var res = await Session.Api!.SearchFoodsAsync(q, Sources(), cts.Token);
            if (cts.IsCancellationRequested) return;
            var items = res.Results.Select(ResultVm.From).ToList();
            Results.ItemsSource = items;
            var failed = res.Providers.Where(p => p.Error is not null).Select(p => $"{Format.ProviderLabel(p.Id)}: {p.Error}").ToList();
            if (items.Count == 0)
                ShowEmpty(failed.Count > 0 ? string.Join("\n", failed) : digits ? "No food found for that barcode." : $"No results for “{q}”. Try fewer words, or turn on another source.");
            else EmptyState.Visibility = Visibility.Collapsed;
        }
        catch (OperationCanceledException) { }
        catch (NutriApiException ex)
        {
            if (!cts.IsCancellationRequested) ShowEmpty(ex.Message);
        }
        finally
        {
            if (_searchCts == cts) SearchBusy.IsActive = false;
        }
    }

    private void ShowEmpty(string text)
    {
        EmptyText.Text = text;
        EmptyState.Visibility = Visibility.Visible;
    }

    private async void Results_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Results.SelectedItem is ResultVm vm) await SelectAsync(vm.Item, null);
    }

    private async Task SelectAsync(FoodSearchItem? item, string? foodRef)
    {
        _detailCts?.Cancel();
        var cts = _detailCts = new CancellationTokenSource();
        LogError.IsOpen = false;
        NoSelection.Visibility = Visibility.Collapsed;

        // External search hits can be abridged; fetch full servings and nutrients.
        if (item is null || item.Partial)
        {
            DetailPanel.Visibility = Visibility.Collapsed;
            DetailBusy.IsActive = true;
            IsPrimaryButtonEnabled = false;
            try
            {
                item = await Session.Api!.FoodDetailsAsync(item?.Ref ?? foodRef!, cts.Token);
            }
            catch (OperationCanceledException) { return; }
            catch (NutriApiException ex)
            {
                if (cts.IsCancellationRequested) return;
                if (item is null)
                {
                    NoSelection.Text = ex.Message;
                    NoSelection.Visibility = Visibility.Visible;
                    return;
                }
            }
            finally
            {
                if (_detailCts == cts) DetailBusy.IsActive = false;
            }
            if (cts.IsCancellationRequested) return;
        }

        _food = item;
        FoodName.Text = item.Name;
        var meta = new List<string>();
        if (!string.IsNullOrEmpty(item.Brand)) meta.Add(item.Brand!);
        meta.Add(item.InLibrary ? "My foods" : Format.ProviderLabel(item.Provider));
        if (!string.IsNullOrEmpty(item.DataType)) meta.Add(item.DataType!);
        if (item.Verified) meta.Add("Verified");
        FoodMeta.Text = string.Join(" · ", meta);

        var options = new List<UnitOption>();
        foreach (var s in item.Servings) options.Add(new UnitOption("serving", s.Id, s.Grams is { } g ? $"{s.Label} ({Format.Smart(g)} g)" : s.Label));
        var hasMass = item.Basis.Type == "mass" || item.Servings.Any(s => s.Grams is not null);
        var hasVolume = item.Basis.Type == "volume" || item.Servings.Any(s => s.Ml is not null);
        foreach (var (unit, label) in Format.PortionUnits)
        {
            var isMass = unit is "g" or "oz" or "kg" or "lb";
            if ((isMass && hasMass) || (!isMass && hasVolume)) options.Add(new UnitOption(unit, null, label));
        }
        if (options.Count == 0) options.Add(new UnitOption("g", null, "g"));
        UnitBox.ItemsSource = options;

        var def = options.FindIndex(o => o.ServingId == item.DefaultServingId && o.ServingId is not null);
        if (def < 0) def = options.FindIndex(o => o.ServingId is not null);
        if (def >= 0)
        {
            QuantityBox.Value = 1;
            UnitBox.SelectedIndex = def;
        }
        else
        {
            var basisUnit = item.Basis.Type == "volume" ? "ml" : "g";
            QuantityBox.Value = item.Basis.Type == "volume" ? item.Basis.Ml ?? 100 : item.Basis.Grams ?? 100;
            UnitBox.SelectedIndex = Math.Max(0, options.FindIndex(o => o.Unit == basisUnit));
        }

        DetailPanel.Visibility = Visibility.Visible;
        IsPrimaryButtonEnabled = true;
        UpdatePreview();
    }

    private void Portion_Changed(NumberBox sender, NumberBoxValueChangedEventArgs args) => UpdatePreview();

    private void Unit_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePreview();

    private void UpdatePreview()
    {
        if (_food is null || UnitBox.SelectedItem is not UnitOption unit) return;
        var qty = double.IsNaN(QuantityBox.Value) ? 0 : QuantityBox.Value;
        IsPrimaryButtonEnabled = qty > 0;
        var factor = Format.EstimateFactor(_food.Basis, _food.Servings, qty, unit.Unit, unit.ServingId);
        double? V(string k) => factor is null ? null : _food.Nutrients.Get(k) * factor;
        if (factor is null)
        {
            PreviewKcal.Text = "— kcal";
            PreviewNote.Text = "Nutrients are calculated when you log this portion.";
        }
        else
        {
            var kcal = V("energy");
            PreviewKcal.Text = kcal is null ? "? kcal" : $"{Format.Number(kcal)} kcal";
            var unknown = _food.Quality?.CoreCompleteness < 1;
            PreviewNote.Text = kcal is null ? "Calories aren't listed for this food."
                : unknown ? "Some nutrients aren't listed for this food." : "For this portion";
        }
        PreviewProtein.Text = $"{Format.Smart(V("protein"))} g";
        PreviewCarbs.Text = $"{Format.Smart(V("carbohydrate"))} g";
        PreviewFat.Text = $"{Format.Smart(V("fat"))} g";
    }

    private async void Log_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (_food is null || UnitBox.SelectedItem is not UnitOption unit) { args.Cancel = true; return; }
        var deferral = args.GetDeferral();
        try
        {
            var res = await Session.Api!.LogFoodAsync(new LogFoodRequest
            {
                Food = _food.Ref,
                Quantity = QuantityBox.Value,
                Unit = unit.Unit,
                ServingId = unit.ServingId,
                Date = _date,
                Meal = Format.Meals[Math.Max(0, MealBox.SelectedIndex)],
                IdempotencyKey = _idempotencyKey,
            });
            Logged = res.Entry;
        }
        catch (NutriApiException ex)
        {
            LogError.Title = "Couldn't log this food";
            LogError.Message = ex.Message;
            LogError.IsOpen = true;
            args.Cancel = true;
            // The server rejected this request; a corrected retry is a new request.
            if (ex.Status != 0) _idempotencyKey = NewKey();
        }
        finally
        {
            deferral.Complete();
        }
    }
}
