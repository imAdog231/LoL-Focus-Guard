using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using static LoLFocusGuard.Native.Win32Api;

namespace LoLFocusGuard.Services;

public static class ThemeService
{
    public const string Light = "Light";
    public const string Gray = "Gray";
    public const string Dark = "Dark";
    public const string Glass = "Glass";

    public static string CurrentTheme { get; private set; } = Dark;

    public static string NormalizeTheme(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Dark;
        if (name.Equals(Light, StringComparison.OrdinalIgnoreCase)) return Light;
        if (name.Equals(Gray, StringComparison.OrdinalIgnoreCase) ||
            name.Equals("MidnightSlate", StringComparison.OrdinalIgnoreCase))
        {
            return Gray;
        }
        if (name.Equals(Glass, StringComparison.OrdinalIgnoreCase)) return Glass;
        return Dark;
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

        foreach (Window win in app.Windows)
        {
            ApplyWindowChrome(win);
        }
    }

    public static void ApplyWindowChrome(Window window)
    {
        if (window == null) return;
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        try
        {
            int darkTitleBar = CurrentTheme == Light ? 0 : 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkTitleBar, sizeof(int));

            HwndSource? source = HwndSource.FromHwnd(hwnd);

            if (CurrentTheme == Glass)
            {
                if (Environment.OSVersion.Version.Build >= 22621)
                {
                    int backdrop = DWMSBT_TRANSIENTWINDOW;
                    int hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
                    if (hr == 0)
                    {
                        MARGINS margins = new() { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
                        DwmExtendFrameIntoClientArea(hwnd, ref margins);
                        if (source?.CompositionTarget != null)
                        {
                            source.CompositionTarget.BackgroundColor = Colors.Transparent;
                        }
                        window.Opacity = 1.0;
                        return;
                    }
                }

                // Fallback for Windows 10 or systems without DWM backdrop support
                if (source?.CompositionTarget != null)
                {
                    source.CompositionTarget.BackgroundColor = Color.FromRgb(12, 20, 36);
                }
                window.Opacity = 0.96;
            }
            else
            {
                if (Environment.OSVersion.Version.Build >= 22621)
                {
                    int none = DWMSBT_NONE;
                    DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref none, sizeof(int));
                }

                MARGINS zero = new() { cxLeftWidth = 0, cxRightWidth = 0, cyTopHeight = 0, cyBottomHeight = 0 };
                DwmExtendFrameIntoClientArea(hwnd, ref zero);

                if (source?.CompositionTarget != null)
                {
                    Color bgColor = CurrentTheme switch
                    {
                        Light => Color.FromRgb(243, 245, 248),
                        Gray => Color.FromRgb(43, 46, 51),
                        _ => Color.FromRgb(15, 20, 25)
                    };
                    source.CompositionTarget.BackgroundColor = bgColor;
                }
                window.Opacity = 1.0;
            }
        }
        catch
        {
            // Ignore DWM errors on unsupported OS builds
        }
    }
}
