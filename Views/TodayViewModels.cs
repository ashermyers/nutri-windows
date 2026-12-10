using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using nutri.Models;
using nutri.Services;

namespace nutri.Views;

public sealed class MacroVm
{
    public string Label { get; init; } = "";
    public string ValueText { get; init; } = "";
    public string GoalText { get; init; } = "";
    public double Percent { get; init; }
    public Brush Brush { get; init; } = null!;
    public string Hint { get; init; } = "";
}

public sealed class MiniStatVm
{
    public string Label { get; init; } = "";
    public string Value { get; init; } = "";
    public string Hint { get; init; } = "";
}

public sealed class EntryVm
{
    public required Entry Entry { get; init; }
    public string Name => Entry.Food.Name;
    public string Detail { get; init; } = "";
    public string Kcal { get; init; } = "";
    public string Macros { get; init; } = "";
    public Visibility EstimatedVisibility { get; init; }
    public string ProviderLabel => Format.ProviderLabel(Entry.Food.Provider);
    public override string ToString() => $"{Name}, {Kcal}";

    public static EntryVm From(Entry e)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(e.Food.Brand)) parts.Add(e.Food.Brand!);
        if (!string.IsNullOrEmpty(e.Portion.Description)) parts.Add(e.Portion.Description);
        var kcal = e.Nutrients.Get("energy");
        return new EntryVm
        {
            Entry = e,
            Detail = string.Join(" · ", parts),
            Kcal = kcal is null ? "? kcal" : $"{Format.Number(kcal)} kcal",
            Macros = $"P {Format.Smart(e.Nutrients.Get("protein"))}  ·  C {Format.Smart(e.Nutrients.Get("carbohydrate"))}  ·  F {Format.Smart(e.Nutrients.Get("fat"))}",
            EstimatedVisibility = e.Quality?.Status is "estimated" or "unknown" ? Visibility.Visible : Visibility.Collapsed,
        };
    }
}

public sealed class MealVm
{
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public string Glyph { get; init; } = "";
    public string Kcal { get; init; } = "";
    public string Summary { get; init; } = "";
    public ObservableCollection<EntryVm> Entries { get; } = [];
    public Visibility EmptyVisibility => Entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ListVisibility => Entries.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    public override string ToString() => Label;
}

public sealed class DayVm
{
    public DateOnly Date { get; init; }
    public string Letter { get; init; } = "";
    public string Number { get; init; } = "";
    public string Kcal { get; init; } = "";
    public double BarHeight { get; init; }
    public Brush BarBrush { get; init; } = null!;
    public Brush Background { get; init; } = null!;
    public FontWeightHolder Weight { get; init; } = new();
    public string Tooltip { get; init; } = "";
    public override string ToString() => Tooltip;
}

/// <summary>Wraps a FontWeight so it can be x:Bound from a template.</summary>
public sealed class FontWeightHolder
{
    public Windows.UI.Text.FontWeight Value { get; init; } = Microsoft.UI.Text.FontWeights.Normal;
}

public sealed class FrequentVm
{
    public required TopFood Food { get; init; }
    public string Name => Food.Name;
    public string Detail { get; init; } = "";
    public override string ToString() => Name;
}
