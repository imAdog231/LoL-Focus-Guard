using System;
using System.Linq;
using System.Windows;

namespace LoLFocusGuard.Services;

public static class ThemeService
{
    public const string StrataDark = "StrataDark";
    public const string HextechBlue = "HextechBlue";
    public const string MidnightSlate = "MidnightSlate";
    public const string SakuraNight = "SakuraNight";

    public static string CurrentTheme { get; private set; } = StrataDark;

    public static string NormalizeTheme(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return StrataDark;
        if (name.Equals(HextechBlue, StringComparison.OrdinalIgnoreCase)) return HextechBlue;
        if (name.Equals(MidnightSlate, StringComparison.OrdinalIgnoreCase)) return MidnightSlate;
        if (name.Equals(SakuraNight, StringComparison.OrdinalIgnoreCase)) return SakuraNight;
        return StrataDark;
    }

    public static void ApplyTheme(string? themeName)
    {
        string normalized = NormalizeTheme(themeName);
        CurrentTheme = normalized;

        Application? app = Application.Current;
        if (app == null) return;

        string uriString = $"Resources/Themes/Theme.{normalized}.xaml";
        ResourceDictionary newDict = new()
        {
            Source = new Uri(uriString, UriKind.Relative)
        };

        var merged = app.Resources.MergedDictionaries;
        ResourceDictionary? existing = merged.FirstOrDefault(d =>
            d.Source != null && d.Source.OriginalString.Contains("Resources/Themes/Theme.", StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            int idx = merged.IndexOf(existing);
            merged[idx] = newDict;
        }
        else
        {
            merged.Add(newDict);
        }
    }
}
