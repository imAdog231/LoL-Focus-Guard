using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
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
    private const int RandomPoolHotkeyId = 0x4C60;
    private const int MultiSearchHotkeyId = 0x4C61;

    public const int MinRepeatIntervalMs = 300;
    public const int MaxRepeatIntervalMs = 10000;

    private readonly Dispatcher _dispatcher;
    private readonly Dictionary<int, QuickChatRule> _activeHotkeys = new();
    private readonly List<string> _failedHotkeys = new();
    private readonly Random _rng = new();
    private bool _recordingPaused;
    private bool _lastEnabled;
    private List<QuickChatRule> _lastRules = new();
    private HwndSource? _hwndSource;
    private IntPtr _hwnd = IntPtr.Zero;
    private DateTime _lastTriggerUtc = DateTime.MinValue;
    private int _isSending;
    private CancellationTokenSource? _repeatCts;
    private QuickChatRule? _activeRepeatRule;
    private readonly object _repeatLock = new();

    private bool _randomPoolRegistered;
    private QuickChatChannel _randomPoolChannel = QuickChatChannel.Team;
    private string _randomPoolKey = "F8";
    private bool _randomPoolAvoidRepeat = true;
    private List<string> _randomQuotes = new();
    private int _lastRandomQuoteIndex = -1;

    private bool _multiSearchRegistered;
    private Action? _multiSearchCallback;

    private bool _disposed;

    public bool AutoConvertToSimplified { get; set; }

    public bool IsRepeating
    {
        get
        {
            lock (_repeatLock)
            {
                return _repeatCts != null;
            }
        }
    }

    public QuickChatRule? ActiveRepeatRule
    {
        get
        {
            lock (_repeatLock)
            {
                return _activeRepeatRule;
            }
        }
    }

    public event Action<LogEntry>? LogEmitted;
    public event Action<bool, QuickChatRule?>? RepeatStateChanged;
    public event Action<IReadOnlyList<string>>? HotkeyConflictsChanged;

    public IReadOnlyList<string> FailedHotkeys => _failedHotkeys.ToList();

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

    public void SetRecordingPaused(bool paused)
    {
        if (_recordingPaused == paused) return;
        _recordingPaused = paused;
        if (paused)
        {
            StopRepeat();
            UnregisterQuickChatRules();
            UnregisterRandomPoolHotkey();
            UnregisterMultiSearchHotkey();
        }
        else
        {
            ApplyConfiguration(_lastEnabled, _lastRules);
        }
    }

    public void ApplyConfiguration(bool enabled, IReadOnlyList<QuickChatRule> rules)
    {
        _lastEnabled = enabled;
        _lastRules = rules?.ToList() ?? new List<QuickChatRule>();

        StopRepeat();
        UnregisterQuickChatRules();
        _failedHotkeys.Clear();

        if (_recordingPaused || !enabled || _hwnd == IntPtr.Zero || rules == null)
        {
            HotkeyConflictsChanged?.Invoke(Array.Empty<string>());
            return;
        }

        int index = 0;
        foreach (QuickChatRule rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Message)) continue;
            if (!HotkeyHelper.TryResolveRule(rule, out HotkeyModifiers mods, out uint vk, out string canonicalName))
                continue;

            int id = HotkeyIdBase + index;
            index++;

            if (RegisterHotKey(_hwnd, id, (uint)mods | MOD_NOREPEAT, vk))
            {
                _activeHotkeys[id] = new QuickChatRule
                {
                    KeyName = canonicalName,
                    Modifiers = mods,
                    VirtualKey = (int)vk,
                    Channel = rule.Channel,
                    SendMode = rule.SendMode,
                    RepeatIntervalMs = Math.Clamp(rule.RepeatIntervalMs, MinRepeatIntervalMs, MaxRepeatIntervalMs),
                    Message = rule.Message
                };
            }
            else
            {
                int err = Marshal.GetLastWin32Error();
                _failedHotkeys.Add(canonicalName);
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    LocalizationService.Format("Log_QuickChatRegFail", canonicalName, err)));
            }
        }

        HotkeyConflictsChanged?.Invoke(_failedHotkeys.ToList());
    }

    public void StopRepeat(string? reason = null)
    {
        CancellationTokenSource? ctsToCancel = null;
        QuickChatRule? stoppedRule = null;

        lock (_repeatLock)
        {
            if (_repeatCts != null)
            {
                ctsToCancel = _repeatCts;
                stoppedRule = _activeRepeatRule;
                _repeatCts = null;
                _activeRepeatRule = null;
            }
        }

        if (ctsToCancel != null)
        {
            try
            {
                ctsToCancel.Cancel();
            }
            catch
            {
                // Ignore
            }
            ctsToCancel.Dispose();

            if (stoppedRule != null)
            {
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Chat,
                    LocalizationService.Format("Log_RepeatStopped", stoppedRule.KeyName, reason ?? "stopped")));
            }

            RepeatStateChanged?.Invoke(false, null);
        }
    }

    public void ApplyRandomQuotePoolConfiguration(
        bool quickChatEnabled,
        bool featureUnlocked,
        bool poolEnabled,
        string keyName,
        QuickChatChannel channel,
        bool avoidRepeat,
        IReadOnlyList<string> quotes)
    {
        UnregisterRandomPoolHotkey();
        _randomPoolChannel = channel;
        _randomPoolKey = string.IsNullOrWhiteSpace(keyName) ? "F8" : keyName.Trim();
        _randomPoolAvoidRepeat = avoidRepeat;
        _randomQuotes = (quotes ?? Array.Empty<string>())
            .Where(q => !string.IsNullOrWhiteSpace(q))
            .Select(q => q.Trim())
            .ToList();
        _lastRandomQuoteIndex = -1;

        if (_recordingPaused || !quickChatEnabled || !featureUnlocked || !poolEnabled || _hwnd == IntPtr.Zero || _randomQuotes.Count == 0)
            return;

        if (!HotkeyHelper.TryParse(_randomPoolKey, out HotkeyModifiers mods, out uint vk, out string canonicalName))
            return;

        if (RegisterHotKey(_hwnd, RandomPoolHotkeyId, (uint)mods | MOD_NOREPEAT, vk))
        {
            _randomPoolRegistered = true;
        }
        else
        {
            int err = Marshal.GetLastWin32Error();
            if (!_failedHotkeys.Contains(canonicalName, StringComparer.OrdinalIgnoreCase))
            {
                _failedHotkeys.Add(canonicalName);
                HotkeyConflictsChanged?.Invoke(_failedHotkeys.ToList());
            }
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Warn,
                LocalizationService.Format("Log_QuickChatRegFail", canonicalName, err)));
        }
    }

    public void ApplyMultiSearchHotkey(bool featureUnlocked, string keyName, Action? callback)
    {
        UnregisterMultiSearchHotkey();
        _multiSearchCallback = callback;

        if (_recordingPaused ||
            !featureUnlocked ||
            _hwnd == IntPtr.Zero ||
            callback == null ||
            string.IsNullOrWhiteSpace(keyName) ||
            string.Equals(keyName.Trim(), "None", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!HotkeyHelper.TryParse(keyName.Trim(), out HotkeyModifiers mods, out uint vk, out string canonicalName))
            return;

        if (RegisterHotKey(_hwnd, MultiSearchHotkeyId, (uint)mods | MOD_NOREPEAT, vk))
        {
            _multiSearchRegistered = true;
        }
        else
        {
            int err = Marshal.GetLastWin32Error();
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Warn,
                LocalizationService.Format("Log_QuickChatRegFail", canonicalName, err)));
        }
    }

    private void UnregisterQuickChatRules()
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

    private void UnregisterRandomPoolHotkey()
    {
        if (_randomPoolRegistered && _hwnd != IntPtr.Zero)
        {
            UnregisterHotKey(_hwnd, RandomPoolHotkeyId);
        }
        _randomPoolRegistered = false;
    }

    private void UnregisterMultiSearchHotkey()
    {
        if (_multiSearchRegistered && _hwnd != IntPtr.Zero)
        {
            UnregisterHotKey(_hwnd, MultiSearchHotkeyId);
        }
        _multiSearchRegistered = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == RandomPoolHotkeyId && _randomPoolRegistered)
            {
                handled = true;
                HandleRandomQuoteTriggered();
            }
            else if (id == MultiSearchHotkeyId && _multiSearchRegistered)
            {
                handled = true;
                _dispatcher.BeginInvoke(() => _multiSearchCallback?.Invoke());
            }
            else if (_activeHotkeys.TryGetValue(id, out QuickChatRule? rule))
            {
                handled = true;
                HandleHotkeyTriggered(rule);
            }
        }
        return IntPtr.Zero;
    }

    private void HandleRandomQuoteTriggered()
    {
        if (_randomQuotes.Count == 0) return;
        DateTime now = DateTime.UtcNow;
        if ((now - _lastTriggerUtc).TotalMilliseconds < 250) return;
        _lastTriggerUtc = now;

        if (!IsLeagueGameForeground()) return;
        if (Interlocked.CompareExchange(ref _isSending, 1, 0) != 0) return;

        int idx;
        if (_randomQuotes.Count == 1)
        {
            idx = 0;
        }
        else
        {
            do
            {
                idx = _rng.Next(0, _randomQuotes.Count);
            }
            while (_randomPoolAvoidRepeat && idx == _lastRandomQuoteIndex);
        }
        _lastRandomQuoteIndex = idx;

        var rule = new QuickChatRule
        {
            KeyName = _randomPoolKey,
            Channel = _randomPoolChannel,
            SendMode = QuickChatSendMode.Single,
            Message = _randomQuotes[idx]
        };

        _ = SendSingleQuickChatAsync(rule);
    }

    private void HandleHotkeyTriggered(QuickChatRule rule)
    {
        DateTime now = DateTime.UtcNow;
        if ((now - _lastTriggerUtc).TotalMilliseconds < 250) return;
        _lastTriggerUtc = now;

        if (rule.SendMode == QuickChatSendMode.ToggleRepeat)
        {
            bool sameKeyActive = false;
            lock (_repeatLock)
            {
                sameKeyActive = _repeatCts != null &&
                                _activeRepeatRule != null &&
                                string.Equals(_activeRepeatRule.KeyName, rule.KeyName, StringComparison.OrdinalIgnoreCase);
            }

            if (sameKeyActive)
            {
                StopRepeat("hotkey");
                return;
            }

            if (!IsLeagueGameForeground()) return;

            StopRepeat("switched");

            CancellationTokenSource cts = new();
            lock (_repeatLock)
            {
                _repeatCts = cts;
                _activeRepeatRule = rule;
            }

            RepeatStateChanged?.Invoke(true, rule);
            _ = RunRepeatLoopAsync(rule, cts);
            return;
        }

        if (!IsLeagueGameForeground()) return;
        if (Interlocked.CompareExchange(ref _isSending, 1, 0) != 0) return;

        _ = SendSingleQuickChatAsync(rule);
    }

    private async Task SendSingleQuickChatAsync(QuickChatRule rule)
    {
        string? previousClipboard = null;
        bool hadClipboardText = false;
        try
        {
            await CaptureClipboardAsync(prev =>
            {
                previousClipboard = prev;
                hadClipboardText = prev != null;
            });

            await SendQuickChatOnceAsync(rule, logEach: true, CancellationToken.None);

            await Task.Delay(150);
            if (hadClipboardText && previousClipboard != null)
            {
                await RestoreClipboardAsync(previousClipboard);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isSending, 0);
        }
    }

    private async Task RunRepeatLoopAsync(QuickChatRule rule, CancellationTokenSource cts)
    {
        CancellationToken ct = cts.Token;
        int intervalMs = Math.Clamp(rule.RepeatIntervalMs, MinRepeatIntervalMs, MaxRepeatIntervalMs);
        string? previousClipboard = null;
        bool hadClipboardText = false;

        LogEmitted?.Invoke(new LogEntry(
            LogCategory.Chat,
            LocalizationService.Format("Log_RepeatStarted", rule.KeyName, intervalMs)));

        await CaptureClipboardAsync(prev =>
        {
            previousClipboard = prev;
            hadClipboardText = prev != null;
        });

        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (!IsLeagueGameForeground())
                {
                    StopRepeat("focus lost");
                    break;
                }

                if (Interlocked.CompareExchange(ref _isSending, 1, 0) == 0)
                {
                    try
                    {
                        await SendQuickChatOnceAsync(rule, logEach: false, ct);
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _isSending, 0);
                    }
                }

                await Task.Delay(intervalMs, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal cancellation via StopRepeat
        }
        finally
        {
            if (hadClipboardText && previousClipboard != null)
            {
                await RestoreClipboardAsync(previousClipboard);
            }

            bool clearedHere = false;
            lock (_repeatLock)
            {
                if (ReferenceEquals(_repeatCts, cts))
                {
                    _repeatCts = null;
                    _activeRepeatRule = null;
                    clearedHere = true;
                }
            }

            if (clearedHere)
            {
                cts.Dispose();
                RepeatStateChanged?.Invoke(false, null);
            }
        }
    }

    private async Task CaptureClipboardAsync(Action<string?> onCaptured)
    {
        await _dispatcher.InvokeAsync(() =>
        {
            try
            {
                if (Clipboard.ContainsText(TextDataFormat.UnicodeText))
                {
                    onCaptured(Clipboard.GetText(TextDataFormat.UnicodeText));
                    return;
                }
            }
            catch
            {
                // Ignore transient clipboard lock errors
            }
            onCaptured(null);
        });
    }

    private async Task RestoreClipboardAsync(string text)
    {
        await _dispatcher.InvokeAsync(() =>
        {
            try
            {
                Clipboard.SetText(text, TextDataFormat.UnicodeText);
            }
            catch
            {
                // Ignore clipboard restore failures
            }
        });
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

    private async Task SendQuickChatOnceAsync(QuickChatRule rule, bool logEach, CancellationToken ct)
    {
        string outgoingMessage = AutoConvertToSimplified
            ? ChineseConverter.ToSimplified(rule.Message)
            : rule.Message;
        string finalText = rule.Channel == QuickChatChannel.All
            ? $"/all {outgoingMessage}"
            : outgoingMessage;

        await _dispatcher.InvokeAsync(() =>
        {
            try
            {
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
        await Task.Delay(45, ct);

        // 2. Paste Unicode text (Ctrl + V)
        SendScanKey(SC_LCTRL, keyUp: false);
        SendScanKey(SC_V, keyUp: false);
        SendScanKey(SC_V, keyUp: true);
        SendScanKey(SC_LCTRL, keyUp: true);
        await Task.Delay(35, ct);

        // 3. Submit chat message (Enter)
        SendScanKey(SC_ENTER, keyUp: false);
        SendScanKey(SC_ENTER, keyUp: true);

        if (logEach)
        {
            string channelName = LocalizationService.Get(
                rule.Channel == QuickChatChannel.All ? "Str_ChannelAll" : "Str_ChannelTeam");
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Chat,
                LocalizationService.Format("Log_QuickChatSent", rule.KeyName, channelName, outgoingMessage)));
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

        StopRepeat();
        UnregisterQuickChatRules();
        UnregisterRandomPoolHotkey();
        UnregisterMultiSearchHotkey();
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        _hwnd = IntPtr.Zero;
    }
}
