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
    public const string Japanese = "ja-JP";
    public const string Korean = "ko-KR";
    public const string Spanish = "es-ES";
    public const string German = "de-DE";
    public const string French = "fr-FR";

    private static string _currentLanguage = English;

    public static string CurrentLanguage => _currentLanguage;
    public static bool IsCurrentLanguageChinese => IsChineseLanguage(_currentLanguage);
    public static bool ShowDevInBetaBadge { get; set; }
    public static event Action? LanguageChanged;

    public static bool IsChineseLanguage(string? code)
    {
        return string.Equals(code, TraditionalChinese, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(code, SimplifiedChinese, StringComparison.OrdinalIgnoreCase);
    }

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

        if (ui.StartsWith("ja", StringComparison.OrdinalIgnoreCase)) return Japanese;
        if (ui.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) return Korean;
        if (ui.StartsWith("es", StringComparison.OrdinalIgnoreCase)) return Spanish;
        if (ui.StartsWith("de", StringComparison.OrdinalIgnoreCase)) return German;
        if (ui.StartsWith("fr", StringComparison.OrdinalIgnoreCase)) return French;

        return English;
    }

    public static string NormalizeLanguage(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return English;
        if (code.Equals(TraditionalChinese, StringComparison.OrdinalIgnoreCase)) return TraditionalChinese;
        if (code.Equals(SimplifiedChinese, StringComparison.OrdinalIgnoreCase)) return SimplifiedChinese;
        if (code.Equals(Japanese, StringComparison.OrdinalIgnoreCase) || code.Equals("ja", StringComparison.OrdinalIgnoreCase)) return Japanese;
        if (code.Equals(Korean, StringComparison.OrdinalIgnoreCase) || code.Equals("ko", StringComparison.OrdinalIgnoreCase)) return Korean;
        if (code.Equals(Spanish, StringComparison.OrdinalIgnoreCase) || code.Equals("es", StringComparison.OrdinalIgnoreCase)) return Spanish;
        if (code.Equals(German, StringComparison.OrdinalIgnoreCase) || code.Equals("de", StringComparison.OrdinalIgnoreCase)) return German;
        if (code.Equals(French, StringComparison.OrdinalIgnoreCase) || code.Equals("fr", StringComparison.OrdinalIgnoreCase)) return French;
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

        ApplyChannelTerminologyOverrides(newDict, normalized);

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

    public static string ApplyZhTwChannelTerminology(string text, AppChannel channel)
    {
        if (string.IsNullOrEmpty(text) || channel != AppChannel.Stable)
            return text;

        if (text.Contains("一鍵摳字（遊戲內熱鍵發話）", StringComparison.Ordinal))
            return text.Replace("一鍵摳字（遊戲內熱鍵發話）", "遊戲內熱鍵發話", StringComparison.Ordinal);

        return text.Replace("一鍵摳字", "熱鍵發話", StringComparison.Ordinal);
    }

    private static void ApplyChannelTerminologyOverrides(ResourceDictionary dict, string normalizedLanguage)
    {
        bool showDevBadge = AppChannelService.IsDevChannel || ShowDevInBetaBadge;
        dict["Str_BetaBadge"] = showDevBadge ? "Beta / Dev" : "Beta";

        if (!string.Equals(normalizedLanguage, TraditionalChinese, StringComparison.OrdinalIgnoreCase))
            return;

        AppChannel channel = AppChannelService.CurrentChannel;
        if (channel != AppChannel.Stable)
            return;

        var keysToUpdate = dict.Keys.Cast<object>().OfType<string>().ToList();
        foreach (string key in keysToUpdate)
        {
            if (dict[key] is string val && val.Contains("一鍵摳字", StringComparison.Ordinal))
            {
                dict[key] = ApplyZhTwChannelTerminology(val, channel);
            }
        }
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
