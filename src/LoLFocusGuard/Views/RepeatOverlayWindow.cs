using System;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static LoLFocusGuard.Native.Win32Api;

namespace LoLFocusGuard.Views;

public sealed class RepeatOverlayWindow : Window
{
    private readonly DispatcherTimer _trackTimer;

    public RepeatOverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        IsHitTestVisible = false;
        ResizeMode = ResizeMode.NoResize;

        Content = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromArgb(205, 239, 68, 68)),
            BorderThickness = new Thickness(4),
            Background = Brushes.Transparent,
            IsHitTestVisible = false
        };

        _trackTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _trackTimer.Tick += (_, _) =>
        {
            if (!RefreshBounds())
            {
                HideOverlay();
            }
        };

        SourceInitialized += (_, _) =>
        {
            ApplyClickThroughStyle();
            RefreshBounds();
        };
        Loaded += (_, _) => RefreshBounds();
        Closed += (_, _) => _trackTimer.Stop();
    }

    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;

    private void ApplyClickThroughStyle()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        HwndSource.FromHwnd(hwnd)?.AddHook(OverlayWndProc);
    }

    private static IntPtr OverlayWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(MA_NOACTIVATE);
        }
        return IntPtr.Zero;
    }

    public void ShowOverlay()
    {
        if (!RefreshBounds())
        {
            HideOverlay();
            return;
        }

        if (!IsVisible)
        {
            Show();
        }
        RefreshBounds();
        if (!_trackTimer.IsEnabled)
        {
            _trackTimer.Start();
        }
    }

    public void HideOverlay()
    {
        _trackTimer.Stop();
        if (IsVisible)
        {
            Hide();
        }
    }

    public bool RefreshBounds()
    {
        if (!TryGetLeagueGameWindowRect(out RECT rect))
        {
            return false;
        }

        double left = rect.Left;
        double top = rect.Top;
        double width = rect.Right - rect.Left;
        double height = rect.Bottom - rect.Top;

        PresentationSource? source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget != null)
        {
            Matrix transform = source.CompositionTarget.TransformFromDevice;
            Point topLeft = transform.Transform(new Point(rect.Left, rect.Top));
            Point bottomRight = transform.Transform(new Point(rect.Right, rect.Bottom));
            left = topLeft.X;
            top = topLeft.Y;
            width = Math.Max(1, bottomRight.X - topLeft.X);
            height = Math.Max(1, bottomRight.Y - topLeft.Y);
        }

        if (Math.Abs(Left - left) > 0.5) Left = left;
        if (Math.Abs(Top - top) > 0.5) Top = top;
        if (Math.Abs(Width - width) > 0.5) Width = width;
        if (Math.Abs(Height - height) > 0.5) Height = height;
        return true;
    }

    private bool TryGetLeagueGameWindowRect(out RECT rect)
    {
        rect = default;
        IntPtr fg = GetForegroundWindow();
        IntPtr targetHwnd = IntPtr.Zero;

        if (fg != IntPtr.Zero && IsLeagueGameWindow(fg))
        {
            targetHwnd = fg;
        }
        else
        {
            IntPtr selfHwnd = new WindowInteropHelper(this).Handle;
            if (fg != IntPtr.Zero && fg == selfHwnd)
            {
                targetHwnd = FindLeagueGameProcessWindow();
            }
        }

        if (targetHwnd == IntPtr.Zero || !IsWindow(targetHwnd) || IsIconic(targetHwnd))
            return false;

        if (!GetWindowRect(targetHwnd, out rect))
            return false;

        return rect.Right > rect.Left && rect.Bottom > rect.Top;
    }

    private static bool IsLeagueGameWindow(IntPtr hwnd)
    {
        var clsSb = new StringBuilder(64);
        GetClassName(hwnd, clsSb, clsSb.Capacity);
        if (clsSb.ToString().Equals("RiotWindowClass", StringComparison.OrdinalIgnoreCase))
            return true;

        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0) return false;

        try
        {
            using Process proc = Process.GetProcessById((int)pid);
            return proc.ProcessName.Equals("League of Legends", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static IntPtr FindLeagueGameProcessWindow()
    {
        try
        {
            foreach (Process proc in Process.GetProcessesByName("League of Legends"))
            {
                using (proc)
                {
                    if (proc.MainWindowHandle != IntPtr.Zero && IsWindow(proc.MainWindowHandle))
                        return proc.MainWindowHandle;
                }
            }
        }
        catch
        {
            // Ignore process enumeration issues
        }
        return IntPtr.Zero;
    }
}
