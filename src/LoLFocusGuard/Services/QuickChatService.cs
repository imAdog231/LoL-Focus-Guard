using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using LoLFocusGuard.Models;
using static LoLFocusGuard.Native.Win32Api;

namespace LoLFocusGuard.Services;

public sealed class QuickChatService : IDisposable
{
    public static readonly IReadOnlyList<string> SupportedKeys = new[]
    {
        "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12",
        "Insert", "Home", "End", "PageUp", "PageDown"
    };

    private static readonly Dictionary<string, uint> KeyVkMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["F1"] = 0x70, ["F2"] = 0x71, ["F3"] = 0x72, ["F4"] = 0x73,
        ["F5"] = 0x74, ["F6"] = 0x75, ["F7"] = 0x76, ["F8"] = 0x77,
        ["F9"] = 0x78, ["F10"] = 0x79, ["F11"] = 0x7A, ["F12"] = 0x7B,
        ["Insert"] = 0x2D, ["Home"] = 0x24, ["End"] = 0x23,
        ["PageUp"] = 0x21, ["PageDown"] = 0x22
    };

    private const int HotkeyIdBase = 0x4C46; // 'LF'

    private readonly Dispatcher _dispatcher;
    private readonly Dictionary<int, QuickChatRule> _activeHotkeys = new();
    private HwndSource? _hwndSource;
    private IntPtr _hwnd = IntPtr.Zero;
    private DateTime _lastTriggerUtc = DateTime.MinValue;
    private int _isSending;
    private bool _disposed;

    public event Action<LogEntry>? LogEmitted;

    public QuickChatService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    public void AttachToWindow(Window window)
    {
        WindowInteropHelper helper = new(window);
        _hwnd = helper.Handle;
        if (_hwnd == IntPtr.Zero) return;

        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(WndProc);
    }

    public void ApplyConfiguration(bool enabled, IReadOnlyList<QuickChatRule> rules)
    {
        UnregisterAll();
        if (!enabled || _hwnd == IntPtr.Zero || rules == null) return;

        int index = 0;
        foreach (QuickChatRule rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Message)) continue;
            if (!KeyVkMap.TryGetValue(rule.KeyName ?? string.Empty, out uint vk)) continue;

            int id = HotkeyIdBase + index;
            index++;

            if (RegisterHotKey(_hwnd, id, MOD_NOREPEAT, vk))
            {
                _activeHotkeys[id] = new QuickChatRule
                {
                    KeyName = rule.KeyName ?? "F9",
                    Channel = rule.Channel,
                    Message = rule.Message
                };
            }
            else
            {
                int err = Marshal.GetLastWin32Error();
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    LocalizationService.Format("Log_QuickChatRegFail", rule.KeyName ?? string.Empty, err)));
            }
        }
    }

    private void UnregisterAll()
    {
        if (_hwnd != IntPtr.Zero)
        {
            foreach (int id in _activeHotkeys.Keys)
            {
                UnregisterHotKey(_hwnd, id);
            }
        }
        _activeHotkeys.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (_activeHotkeys.TryGetValue(id, out QuickChatRule? rule))
            {
                handled = true;
                HandleHotkeyTriggered(rule);
            }
        }
        return IntPtr.Zero;
    }

    private void HandleHotkeyTriggered(QuickChatRule rule)
    {
        DateTime now = DateTime.UtcNow;
        if ((now - _lastTriggerUtc).TotalMilliseconds < 300) return;
        if (!IsLeagueGameForeground()) return;

        if (Interlocked.CompareExchange(ref _isSending, 1, 0) != 0) return;
        _lastTriggerUtc = now;

        _ = SendQuickChatAsync(rule);
    }

    private static bool IsLeagueGameForeground()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;

        GetWindowThreadProcessId(fg, out uint pid);
        if (pid == 0) return false;

        try
        {
            string procName = Process.GetProcessById((int)pid).ProcessName;
            return procName.Equals("League of Legends", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private async Task SendQuickChatAsync(QuickChatRule rule)
    {
        string? previousClipboard = null;
        bool hadClipboardText = false;

        try
        {
            string finalText = rule.Channel == QuickChatChannel.All
                ? $"/all {rule.Message}"
                : rule.Message;

            await _dispatcher.InvokeAsync(() =>
            {
                try
                {
                    if (Clipboard.ContainsText(TextDataFormat.UnicodeText))
                    {
                        previousClipboard = Clipboard.GetText(TextDataFormat.UnicodeText);
                        hadClipboardText = true;
                    }
                    Clipboard.SetText(finalText, TextDataFormat.UnicodeText);
                }
                catch
                {
                    // Ignore transient clipboard lock errors
                }
            });

            // 1. Open chat box (Enter)
            SendScanKey(SC_ENTER, keyUp: false);
            SendScanKey(SC_ENTER, keyUp: true);
            await Task.Delay(45);

            // 2. Paste Unicode text (Ctrl + V)
            SendScanKey(SC_LCTRL, keyUp: false);
            SendScanKey(SC_V, keyUp: false);
            SendScanKey(SC_V, keyUp: true);
            SendScanKey(SC_LCTRL, keyUp: true);
            await Task.Delay(35);

            // 3. Submit chat message (Enter)
            SendScanKey(SC_ENTER, keyUp: false);
            SendScanKey(SC_ENTER, keyUp: true);

            string channelName = LocalizationService.Get(
                rule.Channel == QuickChatChannel.All ? "Str_ChannelAll" : "Str_ChannelTeam");
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Chat,
                LocalizationService.Format("Log_QuickChatSent", rule.KeyName, channelName, rule.Message)));

            // Restore user's previous clipboard after 150ms
            await Task.Delay(150);
            if (hadClipboardText && previousClipboard != null)
            {
                await _dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        Clipboard.SetText(previousClipboard, TextDataFormat.UnicodeText);
                    }
                    catch
                    {
                        // Ignore clipboard restore failures
                    }
                });
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isSending, 0);
        }
    }

    private static void SendScanKey(ushort scanCode, bool keyUp)
    {
        INPUT[] inputs = new INPUT[1];
        inputs[0].type = INPUT_KEYBOARD;
        inputs[0].U.ki = new KEYBDINPUT
        {
            wVk = 0,
            wScan = scanCode,
            dwFlags = KEYEVENTF_SCANCODE | (keyUp ? KEYEVENTF_KEYUP : 0),
            time = 0,
            dwExtraInfo = IntPtr.Zero
        };
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        UnregisterAll();
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        _hwnd = IntPtr.Zero;
    }
}
