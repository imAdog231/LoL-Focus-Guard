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
    public const string StrataDark = "StrataDark";
    public const string HextechBlue = "HextechBlue";
    public const string MidnightSlate = "MidnightSlate";
    public const string SakuraNight = "SakuraNight";

    public static string CurrentTheme { get; private set; } = Dark;

    public static string NormalizeTheme(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Dark;
        if (name.Equals(Light, StringComparison.OrdinalIgnoreCase)) return Light;
        if (name.Equals(Gray, StringComparison.OrdinalIgnoreCase)) return Gray;
        if (name.Equals(Glass, StringComparison.OrdinalIgnoreCase)) return Glass;
        if (name.Equals(StrataDark, StringComparison.OrdinalIgnoreCase)) return StrataDark;
        if (name.Equals(HextechBlue, StringComparison.OrdinalIgnoreCase)) return HextechBlue;
        if (name.Equals(MidnightSlate, StringComparison.OrdinalIgnoreCase)) return MidnightSlate;
        if (name.Equals(SakuraNight, StringComparison.OrdinalIgnoreCase)) return SakuraNight;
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
                    // Fallback for systems without DWM Acrylic support: sleek translucent slate-blue
                    if (source?.CompositionTarget != null)
                    {
                        source.CompositionTarget.BackgroundColor = Color.FromRgb(22, 34, 53);
                    }
                    window.Opacity = 0.94;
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
                        StrataDark => Color.FromRgb(12, 15, 20),
                        HextechBlue => Color.FromRgb(7, 16, 28),
                        MidnightSlate => Color.FromRgb(17, 21, 28),
                        SakuraNight => Color.FromRgb(20, 15, 26),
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
                GradientColor = enable ? 0x5522150Eu : 0u, // AABBGGRR translucent dark-blue tint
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
