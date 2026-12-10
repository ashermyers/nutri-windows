using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using nutri.Models;
using nutri.Services;

namespace nutri.Views;

public sealed partial class QuickAddDialog : ContentDialog
{
    private readonly string _date;
    private string _key = "win-" + Guid.NewGuid().ToString("N");

    public Entry? Logged { get; private set; }

    public QuickAddDialog(string date, string meal)
    {
        InitializeComponent();
        _date = date;
        MealBox.ItemsSource = Format.Meals.Select(m => Format.MealLabels[m]).ToList();
        MealBox.SelectedIndex = Math.Max(0, Array.IndexOf(Format.Meals, meal));
        Opened += (_, _) => NameBox.Focus(FocusState.Programmatic);
    }

    private static double? Val(NumberBox b) => double.IsNaN(b.Value) ? null : b.Value;

    private async void Add_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        ErrorBar.IsOpen = false;
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            ShowError("Give this entry a name.");
            args.Cancel = true;
            return;
        }
        var nutrients = new Dictionary<string, double?>
        {
            ["energy"] = Val(KcalBox),
            ["protein"] = Val(ProteinBox),
            ["carbohydrate"] = Val(CarbsBox),
            ["fat"] = Val(FatBox),
        };
        // Omit unknowns entirely: an absent key means "unknown", never zero.
        foreach (var k in nutrients.Where(kv => kv.Value is null).Select(kv => kv.Key).ToList()) nutrients.Remove(k);

        var deferral = args.GetDeferral();
        try
        {
            var res = await Session.Api!.QuickAddAsync(new QuickAddRequest
            {
                Name = NameBox.Text.Trim(),
                Date = _date,
                Meal = Format.Meals[Math.Max(0, MealBox.SelectedIndex)],
                Nutrients = nutrients,
                DataQuality = QualityBox.SelectedIndex switch { 1 => "label", 2 => "database", _ => "estimated" },
                IdempotencyKey = _key,
            });
            Logged = res.Entry;
        }
        catch (NutriApiException ex)
        {
            ShowError(ex.Message);
            args.Cancel = true;
            if (ex.Status != 0) _key = "win-" + Guid.NewGuid().ToString("N");
        }
        finally
        {
            deferral.Complete();
        }
    }

    private void ShowError(string message)
    {
        ErrorBar.Title = "Couldn't add this";
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }
}
