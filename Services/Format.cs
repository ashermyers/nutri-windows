using System.Globalization;
using nutri.Models;

namespace nutri.Services;

public sealed record NutrientInfo(string Key, string Label, string Unit);

/// <summary>Display formatting and the small amount of nutrient metadata the app needs.</summary>
public static class Format
{
    public static readonly CultureInfo Culture = CultureInfo.CurrentCulture;

    public static readonly string[] Meals = ["breakfast", "lunch", "dinner", "snack"];

    public static readonly IReadOnlyDictionary<string, string> MealLabels = new Dictionary<string, string>
    {
        ["breakfast"] = "Breakfast",
        ["lunch"] = "Lunch",
        ["dinner"] = "Dinner",
        ["snack"] = "Snacks",
    };

    /// <summary>Segoe Fluent Icons glyphs for each meal.</summary>
    public static readonly IReadOnlyDictionary<string, string> MealGlyphs = new Dictionary<string, string>
    {
        ["breakfast"] = "", // sun
        ["lunch"] = "",     // partly sunny
        ["dinner"] = "",    // moon
        ["snack"] = "",     // coffee-ish (Cafe)
    };

    /// <summary>Nutrients editable on the Goals page, in display order.</summary>
    public static readonly NutrientInfo[] GoalNutrients =
    [
        new("energy", "Calories", "kcal"),
        new("protein", "Protein", "g"),
        new("carbohydrate", "Carbohydrates", "g"),
        new("fat", "Total fat", "g"),
        new("fiber", "Fiber", "g"),
        new("totalSugars", "Total sugars", "g"),
        new("addedSugars", "Added sugars", "g"),
        new("saturatedFat", "Saturated fat", "g"),
        new("sodium", "Sodium", "mg"),
        new("cholesterol", "Cholesterol", "mg"),
        new("potassium", "Potassium", "mg"),
        new("calcium", "Calcium", "mg"),
        new("iron", "Iron", "mg"),
        new("caffeine", "Caffeine", "mg"),
    ];

    public static NutrientInfo Info(string key) =>
        GoalNutrients.FirstOrDefault(n => n.Key == key) ?? new NutrientInfo(key, key, "");

    public static readonly (string Unit, string Label)[] PortionUnits =
    [
        ("g", "g"), ("oz", "oz"), ("kg", "kg"), ("lb", "lb"),
        ("ml", "ml"), ("fl_oz", "fl oz"), ("cup", "cup"), ("tbsp", "tbsp"), ("tsp", "tsp"), ("l", "L"),
    ];

    private static readonly Dictionary<string, double> Mass = new()
    {
        ["mg"] = 0.001, ["g"] = 1, ["kg"] = 1000, ["oz"] = 28.349523125, ["lb"] = 453.59237,
    };

    private static readonly Dictionary<string, double> Volume = new()
    {
        ["ml"] = 1, ["l"] = 1000, ["tsp"] = 4.92892159375, ["tbsp"] = 14.78676478125,
        ["fl_oz"] = 29.5735295625, ["cup"] = 236.5882365,
    };

    public static string Number(double? v, int decimals = 0) =>
        v is null ? "—" : Math.Round(v.Value, decimals).ToString("N" + decimals, Culture);

    /// <summary>Round for display, using 1 decimal for small values.</summary>
    public static string Smart(double? v) =>
        v is null ? "—" : Math.Abs(v.Value) < 10 && Math.Round(v.Value) != v.Value ? Number(v, 1) : Number(v);

    /// <summary>"≥ 1,234" when the total is missing data from some entries.</summary>
    public static string Total(NutrientTotal? t)
    {
        if (t is null || t.Value is null) return t is { EntryCount: > 0 } ? "?" : "0";
        return (t.Complete ? "" : "≥ ") + Smart(t.Value);
    }

    public static double? Get(this Dictionary<string, NutrientValue> map, string key) =>
        map.TryGetValue(key, out var v) ? v.Value : null;

    public static NutrientTotal? Get(this Dictionary<string, NutrientTotal> map, string key) =>
        map.TryGetValue(key, out var v) ? v : null;

    public static DateOnly ParseDate(string iso) =>
        DateOnly.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string FriendlyDay(DateOnly day, DateOnly today)
    {
        var diff = day.DayNumber - today.DayNumber;
        return diff switch
        {
            0 => "Today",
            -1 => "Yesterday",
            1 => "Tomorrow",
            _ => day.ToString(day.Year == today.Year ? "dddd, MMMM d" : "dddd, MMMM d, yyyy", Culture),
        };
    }

    public static string ProviderLabel(string provider) => provider switch
    {
        "usda" => "USDA",
        "off" => "Open Food Facts",
        "custom" => "My food",
        "quick_add" => "Quick add",
        _ => provider,
    };

    public static string Initials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "?";
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(parts.Take(2).Select(p => char.ToUpper(p[0], Culture)));
    }

    /// <summary>
    /// Client-side estimate of the nutrient scale factor for a portion, mirroring the
    /// server's portion rules for the common cases. Returns null when only the server
    /// can resolve it (the server always does the authoritative math on save).
    /// </summary>
    public static double? EstimateFactor(NutrientBasis basis, IReadOnlyList<Serving> servings, double qty, string unit, string? servingId)
    {
        double? grams = null, ml = null;
        if (unit == "serving")
        {
            var s = servings.FirstOrDefault(x => x.Id == servingId);
            if (s is null) return null;
            if (basis.Type == "serving") return basis.ServingId == s.Id ? qty : null;
            grams = s.Grams * qty;
            ml = s.Ml * qty;
        }
        else if (Mass.TryGetValue(unit, out var gPer)) grams = qty * gPer;
        else if (Volume.TryGetValue(unit, out var mlPer)) ml = qty * mlPer;

        switch (basis.Type)
        {
            case "mass" when grams is not null && basis.Grams > 0:
                return grams / basis.Grams;
            case "volume" when ml is not null && basis.Ml > 0:
                return ml / basis.Ml;
            case "serving":
                var b = servings.FirstOrDefault(x => x.Id == basis.ServingId);
                if (b?.Grams is > 0 && grams is not null) return grams / b.Grams;
                if (b?.Ml is > 0 && ml is not null) return ml / b.Ml;
                return null;
            default:
                return null;
        }
    }
}
