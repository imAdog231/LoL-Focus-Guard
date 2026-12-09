using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using static LoLFocusGuard.Native.Win32Api;

namespace LoLFocusGuard.Services;

public static class ThemeService
{
    public const string Dark = "Dark";
    public const string Gray = "Gray";
    public const string Light = "Light";
    public const string Glass = "Glass";
    public const string Shadow = "Shadow";
    public const string Hextech = "Hextech";
    public const string Noxus = "Noxus";
    public const string Freljord = "Freljord";
    public const string Ionia = "Ionia";
    public const string Nailoong = "Nailoong";
    public const string Niloong = "Niloong";

    public static string CurrentTheme { get; private set; } = Dark;

    public static string NormalizeTheme(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Dark;

        if (name.Equals(Dark, StringComparison.OrdinalIgnoreCase) ||
            name.Equals("StrataDark", StringComparison.OrdinalIgnoreCase))
        {
            return Dark;
        }
        if (name.Equals(Gray, StringComparison.OrdinalIgnoreCase) ||
            name.Equals("MidnightSlate", StringComparison.OrdinalIgnoreCase))
        {
            return Gray;
        }
        if (name.Equals(Light, StringComparison.OrdinalIgnoreCase)) return Light;
        if (name.Equals(Glass, StringComparison.OrdinalIgnoreCase)) return Glass;
        if (name.Equals(Shadow, StringComparison.OrdinalIgnoreCase)) return Shadow;
        if (name.Equals(Hextech, StringComparison.OrdinalIgnoreCase) ||
            name.Equals("HextechBlue", StringComparison.OrdinalIgnoreCase))
        {
            return Hextech;
        }
        if (name.Equals(Noxus, StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Demacia", StringComparison.OrdinalIgnoreCase))
        {
            return Noxus;
        }
        if (name.Equals(Freljord, StringComparison.OrdinalIgnoreCase)) return Freljord;
        if (name.Equals(Ionia, StringComparison.OrdinalIgnoreCase) ||
            name.Equals("SakuraNight", StringComparison.OrdinalIgnoreCase))
        {
            return Ionia;
        }
        if (name.Equals(Nailoong, StringComparison.OrdinalIgnoreCase) ||
            name.Equals("奶龍", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("奶龙", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("奶龍（Nailoong）", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("奶龙（Nailoong）", StringComparison.OrdinalIgnoreCase))
        {
            return Nailoong;
        }
        if (name.Equals(Niloong, StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Ni-loong", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("尼龍", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("尼龙", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("尼龍（Ni-loong）", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("尼龍 (Ni-loong)", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("尼龙（Ni-loong）", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("尼龙 (Ni-loong)", StringComparison.OrdinalIgnoreCase))
        {
            return Niloong;
        }

        return Dark;
    }

    public static bool IsThemeAllowedForCurrentChannel(string? themeName)
    {
        string normalized = NormalizeTheme(themeName);
        if (normalized == Niloong)
            return FeatureFlags.IsEnabled(FeatureFlagKeys.NiloongTheme);
        return true;
    }

    public static string ResolveThemeForCurrentChannel(string? name)
    {
        string normalized = NormalizeTheme(name);
        return IsThemeAllowedForCurrentChannel(normalized) ? normalized : Dark;
    }

    public static void ApplyTheme(string? themeName)
    {
        string normalized = ResolveThemeForCurrentChannel(themeName);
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
            bool isLightTheme = CurrentTheme == Light || CurrentTheme == Nailoong;
            int darkTitleBar = isLightTheme ? 0 : 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkTitleBar, sizeof(int));

            HwndSource? source = HwndSource.FromHwnd(hwnd);

            if (CurrentTheme == Glass)
            {
                bool appliedBlur = false;

                if (Environment.OSVersion.Version.Build >= 22621)
                {
                    int backdrop = DWMSBT_TRANSIENTWINDOW;
                    int hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
                    if (hr == 0)
                    {
                        MARGINS margins = new() { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
                        DwmExtendFrameIntoClientArea(hwnd, ref margins);
                        appliedBlur = true;
                    }
                }

                if (!appliedBlur)
                {
                    appliedBlur = TrySetAcrylicBlur(hwnd, enable: true);
                    if (appliedBlur)
                    {
                        MARGINS margins = new() { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
                        DwmExtendFrameIntoClientArea(hwnd, ref margins);
                    }
                }

                if (appliedBlur)
                {
                    if (source?.CompositionTarget != null)
                    {
                        source.CompositionTarget.BackgroundColor = Colors.Transparent;
                    }
                    window.Opacity = 1.0;
                }
                else
                {
                    if (source?.CompositionTarget != null)
                    {
                        source.CompositionTarget.BackgroundColor = Color.FromRgb(28, 42, 66);
                    }
                    window.Opacity = 0.93;
                }
            }
            else
            {
                TrySetAcrylicBlur(hwnd, enable: false);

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
                        Shadow => Color.FromRgb(7, 13, 12),
                        Hextech => Color.FromRgb(9, 20, 40),
                        Noxus => Color.FromRgb(18, 12, 13),
                        Freljord => Color.FromRgb(9, 21, 34),
                        Ionia => Color.FromRgb(20, 16, 36),
                        Nailoong => Color.FromRgb(255, 248, 231),
                        Niloong => Color.FromRgb(23, 21, 18),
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

    private static bool TrySetAcrylicBlur(IntPtr hwnd, bool enable)
    {
        try
        {
            AccentPolicy accent = new()
            {
                AccentState = enable ? ACCENT_ENABLE_ACRYLICBLURBEHIND : ACCENT_DISABLED,
                AccentFlags = enable ? 2 : 0,
                GradientColor = enable ? 0x3322150Eu : 0u,
                AnimationId = 0
            };

            int size = Marshal.SizeOf(accent);
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, ptr, false);
                WindowCompositionAttributeData data = new()
                {
                    Attribute = WCA_ACCENT_POLICY,
                    SizeOfData = size,
                    Data = ptr
                };
                return SetWindowCompositionAttribute(hwnd, ref data) != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }
        catch
        {
            return false;
        }
    }
}
