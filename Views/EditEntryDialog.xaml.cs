using Microsoft.UI.Xaml.Controls;
using nutri.Models;
using nutri.Services;

namespace nutri.Views;

public sealed partial class EditEntryDialog : ContentDialog
{
    private readonly Entry _entry;
    private readonly bool _quickAdd;

    public bool Saved { get; private set; }
    public bool Deleted { get; private set; }

    public EditEntryDialog(Entry entry)
    {
        InitializeComponent();
        _entry = entry;
        _quickAdd = entry.Food.Provider == "quick_add";

        TitleText.Text = entry.Food.Name;
        var meta = new List<string>();
        if (!string.IsNullOrEmpty(entry.Food.Brand)) meta.Add(entry.Food.Brand!);
        meta.Add(Format.ProviderLabel(entry.Food.Provider));
        if (DateTime.TryParse(entry.LoggedAt, out var at)) meta.Add("logged " + at.ToLocalTime().ToString("MMM d, h:mm tt", Format.Culture));
        MetaText.Text = string.Join(" · ", meta);

        MealBox.ItemsSource = Format.Meals.Select(m => Format.MealLabels[m]).ToList();
        MealBox.SelectedIndex = Math.Max(0, Array.IndexOf(Format.Meals, entry.Meal));
        NotesBox.Text = entry.Notes ?? "";

        if (_quickAdd)
        {
            PortionGrid.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        }
        else
        {
            var options = new List<UnitOption>();
            foreach (var s in entry.Food.Servings) options.Add(new UnitOption("serving", s.Id, s.Label));
            var hasMass = entry.Grams is not null || entry.Food.Basis.Type == "mass" || entry.Food.Servings.Any(s => s.Grams is not null);
            var hasVolume = entry.Ml is not null || entry.Food.Basis.Type == "volume" || entry.Food.Servings.Any(s => s.Ml is not null);
            foreach (var (unit, label) in Format.PortionUnits)
            {
                var isMass = unit is "g" or "oz" or "kg" or "lb";
                if ((isMass && hasMass) || (!isMass && hasVolume)) options.Add(new UnitOption(unit, null, label));
            }
            UnitBox.ItemsSource = options;
            QuantityBox.Value = entry.Portion.Quantity;
            var idx = options.FindIndex(o => o.Unit == entry.Portion.Unit && o.ServingId == entry.Portion.ServingId);
            if (idx < 0)
            {
                options.Add(new UnitOption(entry.Portion.Unit, entry.Portion.ServingId, entry.Portion.Unit));
                idx = options.Count - 1;
            }
            UnitBox.SelectedIndex = idx;
        }
        UpdatePreview();
    }

    private void Portion_Changed(NumberBox sender, NumberBoxValueChangedEventArgs args) => UpdatePreview();
    private void Unit_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePreview();

    private void UpdatePreview()
    {
        if (KcalText is null) return;
        double? factor = 1;
        if (!_quickAdd && UnitBox.SelectedItem is UnitOption u && _entry.Factor > 0)
        {
            var est = Format.EstimateFactor(_entry.Food.Basis, _entry.Food.Servings, QuantityBox.Value, u.Unit, u.ServingId);
            factor = est is null ? null : est / _entry.Factor;
        }
        // Scale current values (which include any per-entry corrections) by the change in portion.
        double? V(string k) => factor is null ? null : _entry.Nutrients.Get(k) * factor;
        KcalText.Text = factor is null ? "—" : $"{Format.Number(V("energy"))}";
        ProteinText.Text = $"{Format.Smart(V("protein"))} g";
        CarbsText.Text = $"{Format.Smart(V("carbohydrate"))} g";
        FatText.Text = $"{Format.Smart(V("fat"))} g";
    }

    private async void Save_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var req = new UpdateEntryRequest();
        var meal = Format.Meals[Math.Max(0, MealBox.SelectedIndex)];
        if (meal != _entry.Meal) req.Meal = meal;
        if (NotesBox.Text.Trim() != (_entry.Notes ?? "")) req.Notes = NotesBox.Text.Trim();
        if (!_quickAdd && UnitBox.SelectedItem is UnitOption u &&
            (Math.Abs(QuantityBox.Value - _entry.Portion.Quantity) > 1e-9 || u.Unit != _entry.Portion.Unit || u.ServingId != _entry.Portion.ServingId))
        {
            if (double.IsNaN(QuantityBox.Value) || QuantityBox.Value <= 0)
            {
                ShowError("Enter an amount greater than zero.");
                args.Cancel = true;
                return;
            }
            req.Quantity = QuantityBox.Value;
            req.Unit = u.Unit;
            req.ServingId = u.ServingId;
        }
        if (req.Meal is null && req.Notes is null && req.Quantity is null) return; // nothing changed

        var deferral = args.GetDeferral();
        try
        {
            await Session.Api!.UpdateEntryAsync(_entry.Id, req);
            Saved = true;
        }
        catch (NutriApiException ex)
        {
            ShowError(ex.Message);
            args.Cancel = true;
        }
        finally { deferral.Complete(); }
    }

    private async void Delete_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            await Session.Api!.DeleteEntryAsync(_entry.Id);
            Deleted = true;
        }
        catch (NutriApiException ex)
        {
            ShowError(ex.Message);
            args.Cancel = true;
        }
        finally { deferral.Complete(); }
    }

    private void ShowError(string message)
    {
        ErrorBar.Title = "Couldn't save";
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }
}
