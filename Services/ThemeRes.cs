using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace nutri.Services;

/// <summary>
/// Looks up theme brushes for the theme an element actually renders in.
/// <c>Application.Current.Resources[key]</c> always answers for the system theme,
/// which is wrong when the user picks Light or Dark in Settings.
/// </summary>
internal static class ThemeRes
{
    public static Brush Brush(FrameworkElement element, string key) => (Brush)Get(element, key);

    public static object Get(FrameworkElement element, string key)
    {
        var themeKey = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast
            ? "HighContrast"
            : element.ActualTheme == ElementTheme.Light ? "Light" : "Dark";
        return Find(Application.Current.Resources, themeKey, key) ?? Application.Current.Resources[key];
    }

    private static object? Find(ResourceDictionary dict, string themeKey, string key)
    {
        if (TryTheme(dict, themeKey, key, out var value)) return value;
        foreach (var merged in dict.MergedDictionaries)
            if (Find(merged, themeKey, key) is { } found) return found;
        return null;
    }

    private static bool TryTheme(ResourceDictionary dict, string themeKey, string key, out object? value)
    {
        value = null;
        // Dark is stored as "Default" in the framework's dictionaries.
        foreach (var name in themeKey == "Dark" ? new[] { "Dark", "Default" } : [themeKey])
        {
            if (dict.ThemeDictionaries.TryGetValue(name, out var td) && td is ResourceDictionary theme
                && theme.TryGetValue(key, out value))
                return true;
        }
        return false;
    }
}
