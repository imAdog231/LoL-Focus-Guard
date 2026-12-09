using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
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
    private static readonly IntPtr SelfInjectedExtraInfo = new(0x4C4F4C46);

    public static readonly IReadOnlyList<string> SupportedHotkeys = new[]
    {
        "F8",
        "F7",
        "F9",
        "F10",
        "F11",
        "Ctrl+Alt+T",
        "Ctrl+Shift+T",
        "Ctrl+Alt+S",
        "Ctrl+Shift+S",
        "Insert",
        "Home",
        "End",
        "PageUp",
        "PageDown"
    };

    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _refreshTimer;
    private readonly System.Windows.Forms.Form _focusWindow;
    private readonly LowLevelKeyboardProc _hookProc;

    private HwndSource? _hwndSource;
    private IntPtr _hwnd = IntPtr.Zero;
    private IntPtr _hookHandle = IntPtr.Zero;
    private HotkeyModifiers _hookModifiers;
    private uint _hookVk;
    private bool _recordingPaused;
    private bool _onlyInLol = true;
    private string _currentHotkey = "F8";
    private DateTime _lastTriggerUtc = DateTime.MinValue;
    private DateTime _suppressFocusGuardUntilUtc = DateTime.MinValue;
    private IntPtr _previousWindow = IntPtr.Zero;
    private bool _pendingSimplifiedState;
    private string _pendingTargetName = string.Empty;
    private volatile bool _isInjectingShortcut;
    private bool _disposed;

    public bool IsFocusRefreshing =>
        _refreshTimer.IsEnabled || DateTime.UtcNow < _suppressFocusGuardUntilUtc;

    public event Action<bool>? StateChanged;
    public event Action<LogEntry>? LogEmitted;

    public ZhuyinTraditionalSimplifiedService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _hookProc = HookCallback;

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
            UninstallHook();
        }
    }

    public void ApplyConfiguration(bool featureAllowed, bool enabled, string? hotkey, bool onlyInLol)
    {
        UninstallHook();
        _onlyInLol = onlyInLol;
        _currentHotkey = NormalizeHotkey(hotkey);

        if (_recordingPaused || !featureAllowed || !enabled)
            return;

        if (!HotkeyHelper.TryParse(_currentHotkey, out HotkeyModifiers mods, out uint vk, out _) ||
            HotkeyHelper.IsForbiddenHotkey(mods, vk))
        {
            return;
        }

        _hookModifiers = mods;
        _hookVk = vk;

        using Process curProc = Process.GetCurrentProcess();
        using ProcessModule? curModule = curProc.MainModule;
        IntPtr hMod = GetModuleHandle(curModule?.ModuleName);
        _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, hMod, 0);
        if (_hookHandle == IntPtr.Zero)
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

        return "F8";
    }

    private void UninstallHook()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
        _hookVk = 0;
        _hookModifiers = HotkeyModifiers.None;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _hookVk != 0 && !_recordingPaused && !_isInjectingShortcut)
        {
            int msg = wParam.ToInt32();
            if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
            {
                KBDLLHOOKSTRUCT kb = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                if (kb.dwExtraInfo != SelfInjectedExtraInfo &&
                    kb.vkCode == _hookVk &&
                    IsModifierStateMatch(_hookModifiers))
                {
                    DateTime now = DateTime.UtcNow;
                    if ((now - _lastTriggerUtc).TotalMilliseconds >= 250)
                    {
                        _lastTriggerUtc = now;
                        _dispatcher.BeginInvoke(() => ToggleNow(bypassForegroundCheck: false));
                    }
                }
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private static bool IsModifierStateMatch(HotkeyModifiers required)
    {
        bool ctrlDown = (GetAsyncKeyState(0x11) & 0x8000) != 0;  // VK_CONTROL
        bool altDown = (GetAsyncKeyState(0x12) & 0x8000) != 0;   // VK_MENU
        bool shiftDown = (GetAsyncKeyState(0x10) & 0x8000) != 0; // VK_SHIFT
        bool winDown = (GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0;

        return ctrlDown == required.HasFlag(HotkeyModifiers.Control) &&
               altDown == required.HasFlag(HotkeyModifiers.Alt) &&
               shiftDown == required.HasFlag(HotkeyModifiers.Shift) &&
               winDown == required.HasFlag(HotkeyModifiers.Win);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        return IntPtr.Zero;
    }

    public bool ToggleNow(bool bypassForegroundCheck)
    {
        if (_disposed || _refreshTimer.IsEnabled)
            return false;

        (bool isLeague, bool isGameWindow, string targetProcessName) = GetForegroundWindowInfo();
        if (!bypassForegroundCheck && _onlyInLol && !isLeague)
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

        IntPtr fgHwnd = GetForegroundWindow();
        if (!isGameWindow)
        {
            IntPtr targetFocusHwnd = ResolveFocusedWindow(fgHwnd);
            RefreshTargetWindowIme(targetFocusHwnd);
        }

        _pendingSimplifiedState = nextSimplified;
        _pendingTargetName = targetProcessName;
        _previousWindow = fgHwnd;

        if (isGameWindow || _previousWindow == IntPtr.Zero)
        {
            if (isGameWindow)
            {
                _ = InjectNativeZhuyinTradSimpShortcutAsync();
            }
            EmitToggleSuccess(nextSimplified, targetProcessName);
            return true;
        }

        _suppressFocusGuardUntilUtc = DateTime.UtcNow.AddMilliseconds(450);
        _focusWindow.Show();
        _focusWindow.Activate();
        _refreshTimer.Start();
        return true;
    }

    private async System.Threading.Tasks.Task InjectNativeZhuyinTradSimpShortcutAsync()
    {
        try
        {
            await System.Threading.Tasks.Task.Delay(35);
            _isInjectingShortcut = true;

            INPUT[] downInputs =
            {
                CreateKeyInput(VK_LCONTROL, SC_LCTRL, isKeyUp: false),
                CreateKeyInput(VK_LSHIFT, SC_LSHIFT, isKeyUp: false),
                CreateKeyInput(VK_F, SC_F, isKeyUp: false)
            };
            SendInput((uint)downInputs.Length, downInputs, Marshal.SizeOf<INPUT>());

            await System.Threading.Tasks.Task.Delay(25);

            INPUT[] upInputs =
            {
                CreateKeyInput(VK_F, SC_F, isKeyUp: true),
                CreateKeyInput(VK_LSHIFT, SC_LSHIFT, isKeyUp: true),
                CreateKeyInput(VK_LCONTROL, SC_LCTRL, isKeyUp: true)
            };
            SendInput((uint)upInputs.Length, upInputs, Marshal.SizeOf<INPUT>());
        }
        catch
        {
            // Ignore transient SendInput errors
        }
        finally
        {
            _isInjectingShortcut = false;
        }
    }

    private static INPUT CreateKeyInput(ushort vk, ushort scanCode, bool isKeyUp)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = scanCode,
                    dwFlags = KEYEVENTF_SCANCODE | (isKeyUp ? KEYEVENTF_KEYUP : 0),
                    time = 0,
                    dwExtraInfo = SelfInjectedExtraInfo
                }
            }
        };
    }

    private static IntPtr ResolveFocusedWindow(IntPtr fgHwnd)
    {
        if (fgHwnd == IntPtr.Zero) return IntPtr.Zero;
        uint fgThread = GetWindowThreadProcessId(fgHwnd, out _);
        if (fgThread == 0) return fgHwnd;

        GUITHREADINFO gui = new()
        {
            cbSize = Marshal.SizeOf<GUITHREADINFO>()
        };
        if (GetGUIThreadInfo(fgThread, ref gui) && gui.hwndFocus != IntPtr.Zero)
            return gui.hwndFocus;

        return fgHwnd;
    }

    private static void RefreshTargetWindowIme(IntPtr targetHwnd)
    {
        try
        {
            if (targetHwnd != IntPtr.Zero)
            {
                IntPtr imeWnd = ImmGetDefaultIMEWnd(targetHwnd);
                if (imeWnd != IntPtr.Zero)
                {
                    SendMessageTimeout(imeWnd, WM_IME_CONTROL, new IntPtr(IMC_GETOPENSTATUS), IntPtr.Zero, SMTO_ABORTIFHUNG, 150, out IntPtr openStatus);
                    SendMessageTimeout(imeWnd, WM_IME_CONTROL, new IntPtr(IMC_GETCONVERSIONMODE), IntPtr.Zero, SMTO_ABORTIFHUNG, 150, out IntPtr convMode);

                    if (openStatus != IntPtr.Zero)
                    {
                        SendMessageTimeout(imeWnd, WM_IME_CONTROL, new IntPtr(IMC_SETOPENSTATUS), IntPtr.Zero, SMTO_ABORTIFHUNG, 150, out _);
                        SendMessageTimeout(imeWnd, WM_IME_CONTROL, new IntPtr(IMC_SETOPENSTATUS), new IntPtr(1), SMTO_ABORTIFHUNG, 150, out _);
                    }

                    SendMessageTimeout(imeWnd, WM_IME_CONTROL, new IntPtr(IMC_SETCONVERSIONMODE), convMode, SMTO_ABORTIFHUNG, 150, out _);
                }
            }

            SendNotifyMessage(HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero, "International");
        }
        catch
        {
            // Ignore transient IME control errors
        }
    }

    private void ReturnFocus()
    {
        _refreshTimer.Stop();
        _suppressFocusGuardUntilUtc = DateTime.UtcNow.AddMilliseconds(350);

        if (GetForegroundWindow() == _focusWindow.Handle && _previousWindow != IntPtr.Zero && IsWindow(_previousWindow))
        {
            bool restored = SetForegroundWindow(_previousWindow);
            if (!restored)
            {
                uint curThread = GetCurrentThreadId();
                uint fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
                uint targetThread = GetWindowThreadProcessId(_previousWindow, out _);

                bool attFg = fgThread != 0 && fgThread != curThread && AttachThreadInput(curThread, fgThread, true);
                bool attTarget = targetThread != 0 && targetThread != curThread && targetThread != fgThread && AttachThreadInput(curThread, targetThread, true);

                BringWindowToTop(_previousWindow);
                SetForegroundWindow(_previousWindow);

                if (attTarget) AttachThreadInput(curThread, targetThread, false);
                if (attFg) AttachThreadInput(curThread, fgThread, false);
            }
        }

        _focusWindow.Hide();
        EmitToggleSuccess(_pendingSimplifiedState, _pendingTargetName);
    }

    private void EmitToggleSuccess(bool isSimplified, string targetProcessName)
    {
        StateChanged?.Invoke(isSimplified);

        string modeLabel = LocalizationService.Get(
            isSimplified ? "Str_ZhuyinModeSimplified" : "Str_ZhuyinModeTraditional");
        string message = string.IsNullOrWhiteSpace(targetProcessName)
            ? LocalizationService.Format("Log_ZhuyinToggled", modeLabel)
            : LocalizationService.Format("Log_ZhuyinToggledTarget", modeLabel, targetProcessName);
        LogEmitted?.Invoke(new LogEntry(LogCategory.Info, message));
    }

    private static (bool IsLeague, bool IsGameWindow, string ProcessName) GetForegroundWindowInfo()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return (false, false, string.Empty);

        var classSb = new StringBuilder(128);
        GetClassName(fg, classSb, classSb.Capacity);
        string className = classSb.ToString();
        bool isRiotClass = className.Equals("RiotWindowClass", StringComparison.OrdinalIgnoreCase);

        GetWindowThreadProcessId(fg, out uint pid);
        if (pid == 0) return (isRiotClass, isRiotClass, isRiotClass ? "League of Legends" : string.Empty);

        try
        {
            string procName = Process.GetProcessById((int)pid).ProcessName;
            bool isGame = isRiotClass || procName.Equals("League of Legends", StringComparison.OrdinalIgnoreCase);
            bool isClient = procName.Equals("LeagueClientUx", StringComparison.OrdinalIgnoreCase) ||
                            procName.Equals("LeagueClient", StringComparison.OrdinalIgnoreCase);
            return (isGame || isClient, isGame, procName);
        }
        catch
        {
            return (isRiotClass, isRiotClass, isRiotClass ? "League of Legends" : string.Empty);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _refreshTimer.Stop();
        UninstallHook();
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        _hwnd = IntPtr.Zero;
        _focusWindow.Dispose();
    }
}
