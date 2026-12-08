using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using LoLFocusGuard.Models;
using Microsoft.Win32;
using static LoLFocusGuard.Native.Win32Api;

namespace LoLFocusGuard.Services;

public sealed class ZhuyinTraditionalSimplifiedService : IDisposable
{
    private const string RegistryPath = @"SOFTWARE\Microsoft\IME\15.0\IMETC";
    private const string ValueName = "Enable Simplified Chinese Output";
    private const string ValueTraditional = "0x00000000";
    private const string ValueSimplified = "0x00000001";

    private const int HotkeyId = 0x4C62;

    public static readonly IReadOnlyList<string> SupportedHotkeys = new[]
    {
        "Ctrl+Alt+T",
        "Ctrl+Shift+T",
        "Ctrl+Alt+S",
        "Ctrl+Shift+S",
        "F7",
        "F8",
        "F9",
        "F10",
        "F11",
        "Insert",
        "Home",
        "End",
        "PageUp",
        "PageDown"
    };

    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _refreshTimer;
    private readonly System.Windows.Forms.Form _focusWindow;

    private HwndSource? _hwndSource;
    private IntPtr _hwnd = IntPtr.Zero;
    private bool _hotkeyRegistered;
    private bool _recordingPaused;
    private bool _onlyInLol = true;
    private string _currentHotkey = "Ctrl+Alt+T";
    private DateTime _lastTriggerUtc = DateTime.MinValue;
    private DateTime _suppressFocusGuardUntilUtc = DateTime.MinValue;
    private IntPtr _previousWindow = IntPtr.Zero;
    private bool _pendingSimplifiedState;
    private bool _disposed;

    public bool IsFocusRefreshing =>
        _refreshTimer.IsEnabled || DateTime.UtcNow < _suppressFocusGuardUntilUtc;

    public event Action<bool>? StateChanged;
    public event Action<LogEntry>? LogEmitted;

    public ZhuyinTraditionalSimplifiedService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));

        _focusWindow = new System.Windows.Forms.Form
        {
            ShowInTaskbar = false,
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.None,
            StartPosition = System.Windows.Forms.FormStartPosition.Manual,
            Location = System.Drawing.Point.Empty,
            Size = new System.Drawing.Size(10, 10),
            Opacity = 0.01
        };

        _refreshTimer = new DispatcherTimer(DispatcherPriority.Input, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(120)
        };
        _refreshTimer.Tick += (_, _) => ReturnFocus();
    }

    public void AttachToWindow(Window window)
    {
        WindowInteropHelper helper = new(window);
        _hwnd = helper.Handle;
        if (_hwnd == IntPtr.Zero) return;

        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(WndProc);
    }

    public static bool TryGetCurrentState(out bool isSimplified)
    {
        isSimplified = false;
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryPath, writable: false);
            string? val = key?.GetValue(ValueName) as string;
            if (string.Equals(val, ValueSimplified, StringComparison.OrdinalIgnoreCase))
            {
                isSimplified = true;
                return true;
            }
            if (string.Equals(val, ValueTraditional, StringComparison.OrdinalIgnoreCase))
            {
                isSimplified = false;
                return true;
            }
        }
        catch
        {
            // Ignore registry access failures
        }
        return false;
    }

    public void SetRecordingPaused(bool paused)
    {
        if (_recordingPaused == paused) return;
        _recordingPaused = paused;
        if (paused)
        {
            UnregisterHotkey();
        }
    }

    public void ApplyConfiguration(bool featureAllowed, bool enabled, string? hotkey, bool onlyInLol)
    {
        UnregisterHotkey();
        _onlyInLol = onlyInLol;
        _currentHotkey = NormalizeHotkey(hotkey);

        if (_recordingPaused || !featureAllowed || !enabled || _hwnd == IntPtr.Zero)
            return;

        if (!TryParseHotkey(_currentHotkey, out uint modifiers, out uint vk))
            return;

        if (RegisterHotKey(_hwnd, HotkeyId, modifiers | MOD_NOREPEAT, vk))
        {
            _hotkeyRegistered = true;
        }
        else
        {
            int err = Marshal.GetLastWin32Error();
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Warn,
                LocalizationService.Format("Log_ZhuyinRegFail", _currentHotkey, err)));
        }
    }

    public static string NormalizeHotkey(string? hotkey)
    {
        if (HotkeyHelper.TryParse(hotkey, out HotkeyModifiers mods, out uint vk, out string canonical) &&
            !HotkeyHelper.IsForbiddenHotkey(mods, vk))
        {
            return canonical;
        }

        return "Ctrl+Alt+T";
    }

    private static bool TryParseHotkey(string hotkey, out uint modifiers, out uint vk)
    {
        modifiers = 0;
        vk = 0;

        if (!HotkeyHelper.TryParse(hotkey, out HotkeyModifiers parsedMods, out vk, out _) ||
            HotkeyHelper.IsForbiddenHotkey(parsedMods, vk))
        {
            return false;
        }

        modifiers = (uint)parsedMods;
        return true;
    }

    private void UnregisterHotkey()
    {
        if (_hotkeyRegistered && _hwnd != IntPtr.Zero)
        {
            UnregisterHotKey(_hwnd, HotkeyId);
        }
        _hotkeyRegistered = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _hotkeyRegistered && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            DateTime now = DateTime.UtcNow;
            if ((now - _lastTriggerUtc).TotalMilliseconds >= 250)
            {
                _lastTriggerUtc = now;
                ToggleNow(bypassForegroundCheck: false);
            }
        }
        return IntPtr.Zero;
    }

    public bool ToggleNow(bool bypassForegroundCheck)
    {
        if (_disposed || _refreshTimer.IsEnabled)
            return false;

        if (!bypassForegroundCheck && _onlyInLol && !IsLeagueWindowForeground())
            return false;

        bool nextSimplified;
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryPath, writable: true);
            string? current = key?.GetValue(ValueName) as string;
            if (current != ValueTraditional && current != ValueSimplified)
            {
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    LocalizationService.Get("Log_ZhuyinNotConfigured")));
                return false;
            }

            nextSimplified = string.Equals(current, ValueTraditional, StringComparison.OrdinalIgnoreCase);
            key!.SetValue(ValueName, nextSimplified ? ValueSimplified : ValueTraditional, RegistryValueKind.String);
        }
        catch (Exception ex)
        {
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Warn,
                LocalizationService.Format("Log_ZhuyinToggleFailed", ex.Message)));
            return false;
        }

        _pendingSimplifiedState = nextSimplified;
        _previousWindow = GetForegroundWindow();
        if (_previousWindow == IntPtr.Zero)
        {
            EmitToggleSuccess(nextSimplified, focusRestored: false);
            return true;
        }

        _suppressFocusGuardUntilUtc = DateTime.UtcNow.AddMilliseconds(450);
        _focusWindow.Show();
        _focusWindow.Activate();
        _refreshTimer.Start();
        return true;
    }

    private void ReturnFocus()
    {
        _refreshTimer.Stop();
        _suppressFocusGuardUntilUtc = DateTime.UtcNow.AddMilliseconds(350);

        bool restored = false;
        if (GetForegroundWindow() == _focusWindow.Handle && _previousWindow != IntPtr.Zero && IsWindow(_previousWindow))
        {
            restored = SetForegroundWindow(_previousWindow);
            if (!restored)
            {
                uint curThread = GetCurrentThreadId();
                uint fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
                uint targetThread = GetWindowThreadProcessId(_previousWindow, out _);

                bool attFg = fgThread != 0 && fgThread != curThread && AttachThreadInput(curThread, fgThread, true);
                bool attTarget = targetThread != 0 && targetThread != curThread && targetThread != fgThread && AttachThreadInput(curThread, targetThread, true);

                BringWindowToTop(_previousWindow);
                restored = SetForegroundWindow(_previousWindow);

                if (attTarget) AttachThreadInput(curThread, targetThread, false);
                if (attFg) AttachThreadInput(curThread, fgThread, false);
            }
        }

        _focusWindow.Hide();
        EmitToggleSuccess(_pendingSimplifiedState, restored);
    }

    private void EmitToggleSuccess(bool isSimplified, bool focusRestored)
    {
        StateChanged?.Invoke(isSimplified);

        string modeLabel = LocalizationService.Get(
            isSimplified ? "Str_ZhuyinModeSimplified" : "Str_ZhuyinModeTraditional");
        LogEmitted?.Invoke(new LogEntry(
            LogCategory.Info,
            LocalizationService.Format("Log_ZhuyinToggled", modeLabel)));
    }

    private static bool IsLeagueWindowForeground()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;

        GetWindowThreadProcessId(fg, out uint pid);
        if (pid == 0) return false;

        try
        {
            string procName = Process.GetProcessById((int)pid).ProcessName;
            return procName.Equals("League of Legends", StringComparison.OrdinalIgnoreCase) ||
                   procName.Equals("LeagueClientUx", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _refreshTimer.Stop();
        UnregisterHotkey();
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        _hwnd = IntPtr.Zero;
        _focusWindow.Dispose();
    }
}
