using System;
using System.Globalization;
using System.Linq;
using System.Windows;

namespace LoLFocusGuard.Services;

public static class LocalizationService
{
    public const string English = "en-US";
    public const string TraditionalChinese = "zh-TW";
    public const string SimplifiedChinese = "zh-CN";

    private static string _currentLanguage = English;

    public static string CurrentLanguage => _currentLanguage;
    public static event Action? LanguageChanged;

    public static string DetectSystemLanguage()
    {
        string ui = CultureInfo.CurrentUICulture.Name;
        if (ui.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
            ui.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
            ui.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase) ||
            ui.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase))
        {
            return TraditionalChinese;
        }

        if (ui.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
        {
            return SimplifiedChinese;
        }

        return English;
    }

    public static string NormalizeLanguage(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return DetectSystemLanguage();
        if (code.Equals(TraditionalChinese, StringComparison.OrdinalIgnoreCase)) return TraditionalChinese;
        if (code.Equals(SimplifiedChinese, StringComparison.OrdinalIgnoreCase)) return SimplifiedChinese;
        return English;
    }

    public static void ApplyLanguage(string? languageCode)
    {
        string normalized = NormalizeLanguage(languageCode);
        _currentLanguage = normalized;

        Application? app = Application.Current;
        if (app == null) return;

        string uriString = $"Resources/Strings/Strings.{normalized}.xaml";
        ResourceDictionary newDict = new()
        {
            Source = new Uri(uriString, UriKind.Relative)
        };

        var merged = app.Resources.MergedDictionaries;
        ResourceDictionary? existing = merged.FirstOrDefault(d =>
            d.Source != null && d.Source.OriginalString.Contains("Resources/Strings/Strings.", StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            int idx = merged.IndexOf(existing);
            merged[idx] = newDict;
        }
        else
        {
            merged.Add(newDict);
        }

        LanguageChanged?.Invoke();
    }

    public static string Get(string key)
    {
        Application? app = Application.Current;
        if (app != null)
        {
            object? res = app.TryFindResource(key);
            if (res is string s) return s;
        }
        return key;
    }

    public static string Format(string key, params object[] args)
    {
        string template = Get(key);
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }
}
