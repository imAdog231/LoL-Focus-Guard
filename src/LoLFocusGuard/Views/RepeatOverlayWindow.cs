using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static LoLFocusGuard.Native.Win32Api;

namespace LoLFocusGuard.Views;

public sealed class RepeatOverlayWindow : Window
{
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;

    private static readonly int SelfPid = Environment.ProcessId;
    private static RepeatOverlayWindow? _activeInstance;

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
        Width = 0;
        Height = 0;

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
        Closed += (_, _) =>
        {
            _trackTimer.Stop();
            if (ReferenceEquals(_activeInstance, this))
            {
                _activeInstance = null;
            }
        };
    }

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
        EnsureSingleOverlayInstance();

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

    private void EnsureSingleOverlayInstance()
    {
        if (_activeInstance != null && !ReferenceEquals(_activeInstance, this))
        {
            try
            {
                _activeInstance.HideOverlay();
                _activeInstance.Close();
            }
            catch
            {
                // Ignore cleanup issues on stale overlay
            }
        }

        if (Application.Current != null)
        {
            foreach (RepeatOverlayWindow other in Application.Current.Windows.OfType<RepeatOverlayWindow>().ToList())
            {
                if (!ReferenceEquals(other, this))
                {
                    try
                    {
                        other.HideOverlay();
                        other.Close();
                    }
                    catch
                    {
                        // Ignore cleanup issues on stale overlay
                    }
                }
            }
        }

        _activeInstance = this;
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

    private static bool TryGetLeagueGameWindowRect(out RECT rect)
    {
        rect = default;
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || !IsLeagueGameWindow(fg))
            return false;

        if (!IsWindow(fg) || IsIconic(fg))
            return false;

        if (!GetWindowRect(fg, out rect))
            return false;

        return rect.Right > rect.Left && rect.Bottom > rect.Top;
    }

    private static bool IsLeagueGameWindow(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == (uint)SelfPid) return false;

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
}
