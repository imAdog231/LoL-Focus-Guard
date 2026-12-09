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
    private static readonly IntPtr SelfInjectedExtraInfo = new(0x4C4F4C51);

    public const int MinRepeatIntervalMs = 300;
    public const int MaxRepeatIntervalMs = 10000;

    private sealed class BoundHotkeyEntry
    {
        public HotkeyModifiers Modifiers { get; init; }
        public uint VirtualKey { get; init; }
        public QuickChatRule Rule { get; init; } = new();
    }

    private readonly Dispatcher _dispatcher;
    private readonly LowLevelKeyboardProc _hookProc;
    private readonly Dictionary<int, QuickChatRule> _activeHotkeys = new();
    private readonly List<BoundHotkeyEntry> _boundRules = new();
    private readonly List<string> _failedHotkeys = new();
    private readonly Random _rng = new();
    private readonly object _hookLock = new();
    private bool _recordingPaused;
    private bool _lastEnabled;
    private List<QuickChatRule> _lastRules = new();
    private HwndSource? _hwndSource;
    private IntPtr _hwnd = IntPtr.Zero;
    private IntPtr _hookHandle = IntPtr.Zero;
    private DateTime _lastTriggerUtc = DateTime.MinValue;
    private int _isSending;
    private CancellationTokenSource? _repeatCts;
    private QuickChatRule? _activeRepeatRule;
    private readonly object _repeatLock = new();

    private bool _randomPoolRegistered;
    private HotkeyModifiers _randomPoolModifiers;
    private uint _randomPoolVk;
    private QuickChatChannel _randomPoolChannel = QuickChatChannel.Team;
    private string _randomPoolKey = "F8";
    private bool _randomPoolAvoidRepeat = true;
    private List<string> _randomQuotes = new();
    private int _lastRandomQuoteIndex = -1;

    private bool _multiSearchRegistered;
    private HotkeyModifiers _multiSearchModifiers;
    private uint _multiSearchVk;
    private Action? _multiSearchCallback;

    private bool _disposed;

    public QuickChatChineseConvertMode ChineseConvertMode { get; set; } = QuickChatChineseConvertMode.Off;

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
        _hookProc = HookCallback;
    }

    public void AttachToWindow(Window window)
    {
        WindowInteropHelper helper = new(window);
        _hwnd = helper.Handle;
        if (_hwnd == IntPtr.Zero) return;

        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(WndProc);
        EnsureKeyboardHookInstalled();
    }

    private void EnsureKeyboardHookInstalled()
    {
        if (_disposed || _recordingPaused) return;
        bool needHook;
        lock (_hookLock)
        {
            needHook = _boundRules.Count > 0 || _randomPoolRegistered || _multiSearchRegistered;
        }

        if (!needHook)
        {
            UninstallKeyboardHook();
            return;
        }

        if (_hookHandle != IntPtr.Zero) return;

        using Process curProc = Process.GetCurrentProcess();
        using ProcessModule? curModule = curProc.MainModule;
        IntPtr hMod = GetModuleHandle(curModule?.ModuleName);
        _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, hMod, 0);
    }

    private void UninstallKeyboardHook()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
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

        if (_recordingPaused || !enabled || rules == null)
        {
            EnsureKeyboardHookInstalled();
            HotkeyConflictsChanged?.Invoke(Array.Empty<string>());
            return;
        }

        int index = 0;
        var nextEntries = new List<BoundHotkeyEntry>();
        foreach (QuickChatRule rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Message)) continue;
            if (!HotkeyHelper.TryResolveRule(rule, out HotkeyModifiers mods, out uint vk, out string canonicalName))
                continue;

            var clonedRule = new QuickChatRule
            {
                KeyName = canonicalName,
                Modifiers = mods,
                VirtualKey = (int)vk,
                Channel = rule.Channel,
                SendMode = rule.SendMode,
                RepeatIntervalMs = Math.Clamp(rule.RepeatIntervalMs, MinRepeatIntervalMs, MaxRepeatIntervalMs),
                Message = rule.Message
            };

            int id = HotkeyIdBase + index;
            index++;
            _activeHotkeys[id] = clonedRule;
            nextEntries.Add(new BoundHotkeyEntry
            {
                Modifiers = mods,
                VirtualKey = vk,
                Rule = clonedRule
            });
        }

        lock (_hookLock)
        {
            _boundRules.Clear();
            _boundRules.AddRange(nextEntries);
        }

        EnsureKeyboardHookInstalled();
        if (_hookHandle == IntPtr.Zero && nextEntries.Count > 0)
        {
            int err = Marshal.GetLastWin32Error();
            foreach (BoundHotkeyEntry entry in nextEntries)
            {
                _failedHotkeys.Add(entry.Rule.KeyName);
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    LocalizationService.Format("Log_QuickChatRegFail", entry.Rule.KeyName, err)));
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

        if (_recordingPaused || !quickChatEnabled || !featureUnlocked || !poolEnabled || _randomQuotes.Count == 0)
        {
            EnsureKeyboardHookInstalled();
            return;
        }

        if (!HotkeyHelper.TryParse(_randomPoolKey, out HotkeyModifiers mods, out uint vk, out _))
            return;

        lock (_hookLock)
        {
            _randomPoolModifiers = mods;
            _randomPoolVk = vk;
            _randomPoolRegistered = true;
        }
        EnsureKeyboardHookInstalled();
    }

    public void ApplyMultiSearchHotkey(bool featureUnlocked, string keyName, Action? callback)
    {
        UnregisterMultiSearchHotkey();
        _multiSearchCallback = callback;

        if (_recordingPaused ||
            !featureUnlocked ||
            callback == null ||
            string.IsNullOrWhiteSpace(keyName) ||
            string.Equals(keyName.Trim(), "None", StringComparison.OrdinalIgnoreCase))
        {
            EnsureKeyboardHookInstalled();
            return;
        }

        if (!HotkeyHelper.TryParse(keyName.Trim(), out HotkeyModifiers mods, out uint vk, out _))
            return;

        lock (_hookLock)
        {
            _multiSearchModifiers = mods;
            _multiSearchVk = vk;
            _multiSearchRegistered = true;
        }
        EnsureKeyboardHookInstalled();
    }

    private void UnregisterQuickChatRules()
    {
        lock (_hookLock)
        {
            _boundRules.Clear();
        }
        _activeHotkeys.Clear();
        EnsureKeyboardHookInstalled();
    }

    private void UnregisterRandomPoolHotkey()
    {
        lock (_hookLock)
        {
            _randomPoolRegistered = false;
            _randomPoolVk = 0;
            _randomPoolModifiers = HotkeyModifiers.None;
        }
        EnsureKeyboardHookInstalled();
    }

    private void UnregisterMultiSearchHotkey()
    {
        lock (_hookLock)
        {
            _multiSearchRegistered = false;
            _multiSearchVk = 0;
            _multiSearchModifiers = HotkeyModifiers.None;
        }
        EnsureKeyboardHookInstalled();
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !_recordingPaused)
        {
            int msg = wParam.ToInt32();
            if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
            {
                KBDLLHOOKSTRUCT kb = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                if (kb.dwExtraInfo != SelfInjectedExtraInfo)
                {
                    HotkeyModifiers currentMods = GetCurrentModifiers();
                    QuickChatRule? matchedRule = null;
                    bool matchedRandom = false;
                    bool matchedMultiSearch = false;

                    lock (_hookLock)
                    {
                        foreach (BoundHotkeyEntry entry in _boundRules)
                        {
                            if (entry.VirtualKey == kb.vkCode && entry.Modifiers == currentMods)
                            {
                                matchedRule = entry.Rule;
                                break;
                            }
                        }

                        if (matchedRule == null && _randomPoolRegistered &&
                            _randomPoolVk == kb.vkCode && _randomPoolModifiers == currentMods)
                        {
                            matchedRandom = true;
                        }
                        else if (matchedRule == null && !matchedRandom && _multiSearchRegistered &&
                                 _multiSearchVk == kb.vkCode && _multiSearchModifiers == currentMods)
                        {
                            matchedMultiSearch = true;
                        }
                    }

                    if (matchedRule != null)
                    {
                        QuickChatRule capturedRule = matchedRule;
                        _dispatcher.BeginInvoke(() => HandleHotkeyTriggered(capturedRule));
                    }
                    else if (matchedRandom)
                    {
                        _dispatcher.BeginInvoke(HandleRandomQuoteTriggered);
                    }
                    else if (matchedMultiSearch)
                    {
                        _dispatcher.BeginInvoke(() => _multiSearchCallback?.Invoke());
                    }
                }
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private static HotkeyModifiers GetCurrentModifiers()
    {
        HotkeyModifiers mods = HotkeyModifiers.None;
        if ((GetAsyncKeyState(0x11) & 0x8000) != 0) mods |= HotkeyModifiers.Control;
        if ((GetAsyncKeyState(0x12) & 0x8000) != 0) mods |= HotkeyModifiers.Alt;
        if ((GetAsyncKeyState(0x10) & 0x8000) != 0) mods |= HotkeyModifiers.Shift;
        if ((GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0) mods |= HotkeyModifiers.Win;
        return mods;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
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

        string finalText = BuildFinalChatText(rule, out _);
        await SetClipboardTextAsync(finalText);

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
                        await SendPreparedChatKeysAsync(ct);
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

        var clsSb = new System.Text.StringBuilder(64);
        GetClassName(fg, clsSb, clsSb.Capacity);
        if (clsSb.ToString().Equals("RiotWindowClass", StringComparison.OrdinalIgnoreCase))
            return true;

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

    private string BuildFinalChatText(QuickChatRule rule, out string outgoingMessage)
    {
        outgoingMessage = ChineseConvertMode switch
        {
            QuickChatChineseConvertMode.ToSimplified => ChineseConverter.ToSimplified(rule.Message),
            QuickChatChineseConvertMode.ToTraditional => ChineseConverter.ToTraditional(rule.Message),
            _ => rule.Message
        };

        return rule.Channel == QuickChatChannel.All
            ? $"/all {outgoingMessage}"
            : outgoingMessage;
    }

    private async Task SetClipboardTextAsync(string text)
    {
        await _dispatcher.InvokeAsync(() =>
        {
            try
            {
                Clipboard.SetText(text, TextDataFormat.UnicodeText);
            }
            catch
            {
                // Ignore transient clipboard lock errors
            }
        });
    }

    private static async Task SendPreparedChatKeysAsync(CancellationToken ct)
    {
        // 1. Open chat box (Enter)
        SendScanInputPair(SC_ENTER);
        await Task.Delay(30, ct);

        // 2. Paste Unicode text (Ctrl + V)
        INPUT[] pasteInputs =
        {
            CreateScanInput(SC_LCTRL, keyUp: false),
            CreateScanInput(SC_V, keyUp: false),
            CreateScanInput(SC_V, keyUp: true),
            CreateScanInput(SC_LCTRL, keyUp: true)
        };
        SendInput((uint)pasteInputs.Length, pasteInputs, Marshal.SizeOf<INPUT>());
        await Task.Delay(25, ct);

        // 3. Submit chat message (Enter)
        SendScanInputPair(SC_ENTER);
    }

    private async Task SendQuickChatOnceAsync(QuickChatRule rule, bool logEach, CancellationToken ct)
    {
        string finalText = BuildFinalChatText(rule, out string outgoingMessage);
        await SetClipboardTextAsync(finalText);
        await SendPreparedChatKeysAsync(ct);

        if (logEach)
        {
            string channelName = LocalizationService.Get(
                rule.Channel == QuickChatChannel.All ? "Str_ChannelAll" : "Str_ChannelTeam");
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Chat,
                LocalizationService.Format("Log_QuickChatSent", rule.KeyName, channelName, outgoingMessage)));
        }
    }

    private static void SendScanInputPair(ushort scanCode)
    {
        INPUT[] inputs =
        {
            CreateScanInput(scanCode, keyUp: false),
            CreateScanInput(scanCode, keyUp: true)
        };
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    private static INPUT CreateScanInput(ushort scanCode, bool keyUp)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = 0,
                    wScan = scanCode,
                    dwFlags = KEYEVENTF_SCANCODE | (keyUp ? KEYEVENTF_KEYUP : 0),
                    time = 0,
                    dwExtraInfo = SelfInjectedExtraInfo
                }
            }
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        StopRepeat();
        UnregisterQuickChatRules();
        UnregisterRandomPoolHotkey();
        UnregisterMultiSearchHotkey();
        UninstallKeyboardHook();
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        _hwnd = IntPtr.Zero;
    }
}
