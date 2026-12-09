using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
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

    public const int MinRepeatIntervalMs = 100;
    public const int MaxRepeatIntervalMs = 10000;

    private sealed class BoundHotkeyEntry
    {
        public HotkeyModifiers Modifiers { get; init; }
        public uint VirtualKey { get; init; }
        public QuickChatRule Rule { get; init; } = new();
    }

    private readonly record struct ForegroundGameInfo(
        IntPtr Hwnd,
        uint Pid,
        string ClassName,
        string ProcessName,
        bool IsAdmin);

    private sealed class SendExecutionStats
    {
        public string ChatOpenMode { get; set; } = "Unknown";
        public string InputMethod { get; set; } = "UnicodeDirect";
        public int OpenChatRequested { get; set; }
        public int OpenChatInserted { get; set; }
        public int TextRequested { get; set; }
        public int TextInserted { get; set; }
        public int SubmitChatRequested { get; set; }
        public int SubmitChatInserted { get; set; }
        public int RequestedInputs => OpenChatRequested + TextRequested + SubmitChatRequested;
        public int InsertedInputs => OpenChatInserted + TextInserted + SubmitChatInserted;
    }

    private readonly Dispatcher _dispatcher;
    private readonly LowLevelKeyboardProc _hookProc;
    private readonly Dictionary<int, QuickChatRule> _activeHotkeys = new();
    private readonly List<BoundHotkeyEntry> _boundRules = new();
    private readonly List<string> _failedHotkeys = new();
    private readonly HashSet<uint> _suppressedKeys = new();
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
    private volatile bool _inGameChatOpen;
    private IntPtr _lastTrackedGameHwnd = IntPtr.Zero;
    private DateTime _inGameChatStateUtc = DateTime.MinValue;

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
            if (string.IsNullOrWhiteSpace(rule.Message))
            {
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    $"[QuickChat] Rule skipped [{rule.KeyName}]: empty message."));
                continue;
            }
            if (!HotkeyHelper.TryResolveRule(rule, out HotkeyModifiers mods, out uint vk, out string canonicalName))
            {
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    $"[QuickChat] Rule skipped [{rule.KeyName}]: invalid hotkey."));
                continue;
            }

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
            KBDLLHOOKSTRUCT kb = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);

            if (kb.dwExtraInfo != SelfInjectedExtraInfo)
            {
                if (msg == 0x0101 || msg == 0x0105) // WM_KEYUP / WM_SYSKEYUP
                {
                    bool wasSuppressed;
                    lock (_hookLock)
                    {
                        wasSuppressed = _suppressedKeys.Remove(kb.vkCode);
                    }
                    if (wasSuppressed)
                    {
                        return new IntPtr(1);
                    }
                }
                else if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    HotkeyModifiers currentMods = GetCurrentModifiers();
                    TrackInGameChatState(kb.vkCode, currentMods);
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
                        bool inGame = IsLeagueGameForeground();
                        _dispatcher.BeginInvoke(() => HandleHotkeyTriggered(capturedRule));
                        if (inGame)
                        {
                            lock (_hookLock)
                            {
                                _suppressedKeys.Add(kb.vkCode);
                            }
                            return new IntPtr(1);
                        }
                    }
                    else if (matchedRandom)
                    {
                        bool inGame = IsLeagueGameForeground();
                        _dispatcher.BeginInvoke(HandleRandomQuoteTriggered);
                        if (inGame)
                        {
                            lock (_hookLock)
                            {
                                _suppressedKeys.Add(kb.vkCode);
                            }
                            return new IntPtr(1);
                        }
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

    private void TrackInGameChatState(uint vkCode, HotkeyModifiers currentMods)
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return;

        if (!IsLeagueGameWindowHwnd(fg, out _))
        {
            _inGameChatOpen = false;
            _lastTrackedGameHwnd = IntPtr.Zero;
            return;
        }

        if (_lastTrackedGameHwnd != fg)
        {
            _lastTrackedGameHwnd = fg;
            _inGameChatOpen = false;
        }

        if (vkCode == 0x1B) // Esc closes chat
        {
            _inGameChatOpen = false;
            return;
        }

        if (vkCode == 0x0D && currentMods == HotkeyModifiers.None) // Enter toggles chat
        {
            _inGameChatOpen = !_inGameChatOpen;
            _inGameChatStateUtc = DateTime.UtcNow;
            return;
        }

        if (_inGameChatOpen)
        {
            _inGameChatStateUtc = DateTime.UtcNow;
        }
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
            if (!TryGetForegroundLeagueGameWindow(out ForegroundGameInfo target))
                return;

            await CaptureClipboardAsync(prev =>
            {
                previousClipboard = prev;
                hadClipboardText = prev != null;
            });

            await SendQuickChatOnceAsync(rule, target, logEach: true, CancellationToken.None);

            await Task.Delay(150);
            if (hadClipboardText && previousClipboard != null)
            {
                await RestoreClipboardAsync(previousClipboard);
            }
        }
        catch (Exception ex)
        {
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Warn,
                $"[QuickChat] Single send failed [{rule.KeyName}]: {ex.Message}"));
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

        try
        {
            await CaptureClipboardAsync(prev =>
            {
                previousClipboard = prev;
                hadClipboardText = prev != null;
            });

            string finalText = BuildFinalChatText(rule, out _);
            bool useClipboardPaste = ContainsNonAscii(finalText) && await SetClipboardTextAsync(finalText);
            await Task.Delay(15, ct);

            bool loggedFirstSend = false;
            while (!ct.IsCancellationRequested)
            {
                if (!TryGetForegroundLeagueGameWindow(out ForegroundGameInfo target))
                {
                    StopRepeat("focus lost");
                    break;
                }

                bool sentOk = true;
                if (Interlocked.CompareExchange(ref _isSending, 1, 0) == 0)
                {
                    try
                    {
                        var stats = new SendExecutionStats();
                        sentOk = await SendPreparedChatKeysAsync(target, finalText, useClipboardPaste, stats, ct);
                        if (sentOk && !loggedFirstSend)
                        {
                            loggedFirstSend = true;
                            LogEmitted?.Invoke(new LogEntry(
                                LogCategory.Chat,
                                $"[QuickChat] Repeat active [{rule.KeyName}] len={finalText.Length} [{stats.InputMethod}/{stats.ChatOpenMode}, Open={stats.OpenChatInserted}/{stats.OpenChatRequested}, Text={stats.TextInserted}/{stats.TextRequested}, Submit={stats.SubmitChatInserted}/{stats.SubmitChatRequested}, hwnd=0x{target.Hwnd.ToInt64():X}, pid={target.Pid}]"));
                        }
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _isSending, 0);
                    }
                }

                if (!sentOk)
                {
                    StopRepeat("send failed");
                    break;
                }

                await Task.Delay(intervalMs, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal cancellation via StopRepeat
        }
        catch (Exception ex)
        {
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Warn,
                $"[QuickChat] Repeat loop error [{rule.KeyName}]: {ex.Message}"));
            StopRepeat("error");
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
        return TryGetForegroundLeagueGameWindow(out _);
    }

    private static bool IsLeagueGameWindowHwnd(IntPtr hwnd, out uint pid)
    {
        pid = 0;
        if (hwnd == IntPtr.Zero) return false;

        GetWindowThreadProcessId(hwnd, out pid);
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

    private static bool TryGetForegroundLeagueGameWindow(out ForegroundGameInfo info)
    {
        info = default;
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;

        var clsSb = new StringBuilder(64);
        GetClassName(fg, clsSb, clsSb.Capacity);
        string className = clsSb.ToString();

        GetWindowThreadProcessId(fg, out uint pid);
        if (pid == 0) return false;

        try
        {
            using Process proc = Process.GetProcessById((int)pid);
            string procName = proc.ProcessName;
            if (!procName.Equals("League of Legends", StringComparison.OrdinalIgnoreCase))
                return false;

            info = new ForegroundGameInfo(fg, pid, className, procName, IsCurrentProcessAdmin());
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsCurrentProcessAdmin()
    {
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            WindowsPrincipal principal = new(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static string DescribeForegroundWindow()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return "hwnd=0x0";

        var clsSb = new StringBuilder(64);
        GetClassName(fg, clsSb, clsSb.Capacity);
        GetWindowThreadProcessId(fg, out uint pid);
        string procName = "unknown";
        if (pid != 0)
        {
            try
            {
                using Process p = Process.GetProcessById((int)pid);
                procName = p.ProcessName;
            }
            catch
            {
                // Ignore exited process
            }
        }

        return $"hwnd=0x{fg.ToInt64():X} class={clsSb} pid={pid} proc={procName} admin={IsCurrentProcessAdmin()}";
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

    private async Task<bool> SetClipboardTextAsync(string text)
    {
        const int maxAttempts = 8;
        int lastErr = 0;
        string? lastExMessage = null;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            (bool ok, int err, string? exMsg) = await _dispatcher.InvokeAsync(() =>
            {
                try
                {
                    Clipboard.SetDataObject(text, true);
                    if (Clipboard.ContainsText(TextDataFormat.UnicodeText))
                        return (true, 0, (string?)null);
                }
                catch (Exception ex)
                {
                    lastExMessage = ex.Message;
                }

                if (TrySetClipboardWin32(text, out int win32Err))
                    return (true, 0, (string?)null);

                return (false, win32Err, lastExMessage);
            });

            if (ok) return true;
            lastErr = err;
            lastExMessage = exMsg;

            if (attempt + 1 < maxAttempts)
            {
                await Task.Delay(20);
            }
        }

        string ownerDesc = DescribeOpenClipboardOwner();
        LogEmitted?.Invoke(new LogEntry(
            LogCategory.Warn,
            $"[QuickChat] Clipboard write failed after {maxAttempts} attempts: err={lastErr} ex={lastExMessage ?? "none"} {ownerDesc}"));
        return false;
    }

    private bool TrySetClipboardWin32(string text, out int win32Error)
    {
        win32Error = 0;
        IntPtr ownerHwnd = _hwnd;
        if (!OpenClipboard(ownerHwnd))
        {
            win32Error = Marshal.GetLastWin32Error();
            return false;
        }

        IntPtr hGlobal = IntPtr.Zero;
        try
        {
            if (!EmptyClipboard())
            {
                win32Error = Marshal.GetLastWin32Error();
                return false;
            }

            int byteCount = (text.Length + 1) * 2;
            hGlobal = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)byteCount);
            if (hGlobal == IntPtr.Zero)
            {
                win32Error = Marshal.GetLastWin32Error();
                return false;
            }

            IntPtr ptr = GlobalLock(hGlobal);
            if (ptr == IntPtr.Zero)
            {
                win32Error = Marshal.GetLastWin32Error();
                GlobalFree(hGlobal);
                hGlobal = IntPtr.Zero;
                return false;
            }

            try
            {
                Marshal.Copy(text.ToCharArray(), 0, ptr, text.Length);
                Marshal.WriteInt16(ptr, text.Length * 2, 0);
            }
            finally
            {
                GlobalUnlock(hGlobal);
            }

            if (SetClipboardData(CF_UNICODETEXT, hGlobal) == IntPtr.Zero)
            {
                win32Error = Marshal.GetLastWin32Error();
                GlobalFree(hGlobal);
                hGlobal = IntPtr.Zero;
                return false;
            }

            // Clipboard owns hGlobal after successful SetClipboardData
            hGlobal = IntPtr.Zero;
            return true;
        }
        finally
        {
            CloseClipboard();
            if (hGlobal != IntPtr.Zero)
            {
                GlobalFree(hGlobal);
            }
        }
    }

    private static string DescribeOpenClipboardOwner()
    {
        IntPtr owner = GetOpenClipboardWindow();
        if (owner == IntPtr.Zero) return "clipboardOwner=0x0";

        var clsSb = new StringBuilder(64);
        GetClassName(owner, clsSb, clsSb.Capacity);
        GetWindowThreadProcessId(owner, out uint pid);
        string procName = "unknown";
        if (pid != 0)
        {
            try
            {
                using Process p = Process.GetProcessById((int)pid);
                procName = p.ProcessName;
            }
            catch
            {
                // Ignore exited process
            }
        }

        return $"clipboardOwner=0x{owner.ToInt64():X} class={clsSb} pid={pid} proc={procName}";
    }

    private async Task<bool> VerifyTargetForegroundAsync(ForegroundGameInfo target, string stage, CancellationToken ct)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                if (fg == target.Hwnd)
                    return true;
                if (IsLeagueGameWindowHwnd(fg, out uint pid) && pid == target.Pid)
                    return true;

                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    $"[QuickChat] Focus changed before {stage}; expected hwnd=0x{target.Hwnd.ToInt64():X} pid={target.Pid}, actual {DescribeForegroundWindow()}"));
                return false;
            }

            if (attempt < 2)
            {
                await Task.Delay(15, ct);
            }
        }

        LogEmitted?.Invoke(new LogEntry(
            LogCategory.Warn,
            $"[QuickChat] Focus changed before {stage}; expected hwnd=0x{target.Hwnd.ToInt64():X} pid={target.Pid}, actual hwnd=0x0"));
        return false;
    }

    private async Task<bool> SendInputsCheckedAsync(
        INPUT[] inputs,
        string stage,
        ForegroundGameInfo target,
        Action<int, int>? recordStageCounts,
        CancellationToken ct)
    {
        if (!await VerifyTargetForegroundAsync(target, stage, ct))
            return false;

        int cbSize = Marshal.SizeOf<INPUT>();
        uint inserted = SendInput((uint)inputs.Length, inputs, cbSize);
        recordStageCounts?.Invoke(inputs.Length, (int)inserted);
        if (inserted == inputs.Length)
            return true;

        int err = Marshal.GetLastWin32Error();
        LogEmitted?.Invoke(new LogEntry(
            LogCategory.Warn,
            $"[QuickChat] SendInput[{stage}] incomplete: requested={inputs.Length} inserted={inserted} err={err} cbSize={cbSize} hwnd=0x{target.Hwnd.ToInt64():X} class={target.ClassName} pid={target.Pid} proc={target.ProcessName} admin={target.IsAdmin}"));
        return false;
    }

    private async Task<bool> SendScanKeyWithHoldAsync(
        ushort scanCode,
        string stage,
        ForegroundGameInfo target,
        Action<int, int>? recordStageCounts,
        CancellationToken ct,
        int holdMs = 40)
    {
        if (!await SendInputsCheckedAsync(new[] { CreateScanInput(scanCode, keyUp: false) }, $"{stage}:Down", target, recordStageCounts, ct))
            return false;
        await Task.Delay(holdMs, ct);
        if (!await SendInputsCheckedAsync(new[] { CreateScanInput(scanCode, keyUp: true) }, $"{stage}:Up", target, recordStageCounts, ct))
            return false;
        return true;
    }

    private static bool ContainsNonAscii(string text)
    {
        foreach (char c in text)
        {
            if (c > 0x7F) return true;
        }
        return false;
    }

    private async Task<bool> SendPreparedChatKeysAsync(
        ForegroundGameInfo target,
        string text,
        bool useClipboardPaste,
        SendExecutionStats stats,
        CancellationToken ct)
    {
        bool chatAlreadyOpen = _inGameChatOpen &&
                               _lastTrackedGameHwnd == target.Hwnd &&
                               (DateTime.UtcNow - _inGameChatStateUtc) <= TimeSpan.FromSeconds(15);

        stats.ChatOpenMode = chatAlreadyOpen ? "AlreadyOpen" : "OpenChat";

        // 1. Open chat box only when it is not already open
        if (!chatAlreadyOpen)
        {
            bool opened = await SendScanKeyWithHoldAsync(
                SC_ENTER,
                "OpenChat",
                target,
                (req, ins) =>
                {
                    stats.OpenChatRequested += req;
                    stats.OpenChatInserted += ins;
                },
                ct,
                holdMs: 40);
            if (!opened)
            {
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    $"[QuickChat] Stage failed at OpenChat ({stats.OpenChatInserted}/{stats.OpenChatRequested}) hwnd=0x{target.Hwnd.ToInt64():X}."));
                return false;
            }
            _lastTrackedGameHwnd = target.Hwnd;
            _inGameChatOpen = true;
            _inGameChatStateUtc = DateTime.UtcNow;
            await Task.Delay(180, ct);
        }
        else
        {
            await Task.Delay(40, ct);
        }

        // 2. For non-ASCII (e.g. Simplified/Traditional Chinese), use UTF-16 clipboard paste
        //    when available so IME/code-page translation cannot drop characters; keep
        //    UnicodeDirect for ASCII and as fallback when clipboard is locked.
        if (useClipboardPaste)
        {
            stats.InputMethod = "ClipboardPaste";
            Action<int, int> recordPaste = (req, ins) =>
            {
                stats.TextRequested += req;
                stats.TextInserted += ins;
            };

            if (!await SendInputsCheckedAsync(new[] { CreateScanInput(SC_LCTRL, keyUp: false) }, "Paste:CtrlDown", target, recordPaste, ct))
                return false;
            await Task.Delay(25, ct);

            if (!await SendInputsCheckedAsync(new[] { CreateScanInput(SC_V, keyUp: false) }, "Paste:VDown", target, recordPaste, ct))
            {
                await SendInputsCheckedAsync(new[] { CreateScanInput(SC_LCTRL, keyUp: true) }, "Paste:CtrlUpCleanup", target, recordPaste, CancellationToken.None);
                return false;
            }
            await Task.Delay(25, ct);

            if (!await SendInputsCheckedAsync(new[] { CreateScanInput(SC_V, keyUp: true) }, "Paste:VUp", target, recordPaste, ct))
            {
                await SendInputsCheckedAsync(new[] { CreateScanInput(SC_LCTRL, keyUp: true) }, "Paste:CtrlUpCleanup", target, recordPaste, CancellationToken.None);
                return false;
            }
            await Task.Delay(25, ct);

            if (!await SendInputsCheckedAsync(new[] { CreateScanInput(SC_LCTRL, keyUp: true) }, "Paste:CtrlUp", target, recordPaste, ct))
                return false;

            await Task.Delay(150, ct);
        }
        else
        {
            stats.InputMethod = ContainsNonAscii(text) ? "UnicodeFallback" : "UnicodeDirect";
            if (!await SendUnicodeTextAsync(text, target, stats, ct))
            {
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    $"[QuickChat] Stage failed at TextInput ({stats.TextInserted}/{stats.TextRequested}) hwnd=0x{target.Hwnd.ToInt64():X}."));
                return false;
            }

            await Task.Delay(150, ct);
        }

        // 3. Submit chat message (Enter)
        bool submitted = await SendScanKeyWithHoldAsync(
            SC_ENTER,
            "SubmitChat",
            target,
            (req, ins) =>
            {
                stats.SubmitChatRequested += req;
                stats.SubmitChatInserted += ins;
            },
            ct,
            holdMs: 40);
        if (!submitted)
        {
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Warn,
                $"[QuickChat] Stage failed at SubmitChat ({stats.SubmitChatInserted}/{stats.SubmitChatRequested}) hwnd=0x{target.Hwnd.ToInt64():X}."));
            return false;
        }

        _inGameChatOpen = false;
        return true;
    }

    private async Task<bool> SendUnicodeTextAsync(
        string text,
        ForegroundGameInfo target,
        SendExecutionStats stats,
        CancellationToken ct)
    {
        Action<int, int> record = (req, ins) =>
        {
            stats.TextRequested += req;
            stats.TextInserted += ins;
        };

        foreach (char character in text)
        {
            if (character == '\r' || character == '\n')
                continue;

            if (!await SendInputsCheckedAsync(new[] { CreateUnicodeInput(character, keyUp: false) }, "UnicodeText:Down", target, record, ct))
                return false;
            await Task.Delay(14, ct);

            if (!await SendInputsCheckedAsync(new[] { CreateUnicodeInput(character, keyUp: true) }, "UnicodeText:Up", target, record, ct))
                return false;
            await Task.Delay(14, ct);
        }

        return true;
    }

    private async Task<bool> SendQuickChatOnceAsync(QuickChatRule rule, ForegroundGameInfo target, bool logEach, CancellationToken ct)
    {
        string finalText = BuildFinalChatText(rule, out string outgoingMessage);
        bool useClipboardPaste = ContainsNonAscii(finalText) && await SetClipboardTextAsync(finalText);
        await Task.Delay(15, ct);

        var stats = new SendExecutionStats();
        bool sentOk = await SendPreparedChatKeysAsync(target, finalText, useClipboardPaste, stats, ct);
        if (!sentOk)
            return false;

        if (logEach)
        {
            string channelName = LocalizationService.Get(
                rule.Channel == QuickChatChannel.All ? "Str_ChannelAll" : "Str_ChannelTeam");
            string baseMsg = LocalizationService.Format("Log_QuickChatSent", rule.KeyName, channelName, outgoingMessage);
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Chat,
                $"{baseMsg} [len={finalText.Length}, {stats.InputMethod}/{stats.ChatOpenMode}, Open={stats.OpenChatInserted}/{stats.OpenChatRequested}, Text={stats.TextInserted}/{stats.TextRequested}, Submit={stats.SubmitChatInserted}/{stats.SubmitChatRequested}, hwnd=0x{target.Hwnd.ToInt64():X}, pid={target.Pid}]"));
        }

        return true;
    }

    private static INPUT CreateScanInput(ushort scanCode, bool keyUp)
    {
        ushort vk = scanCode switch
        {
            SC_ENTER => 0x0D,
            SC_LCTRL => VK_LCONTROL,
            SC_V => 0x56,
            _ => 0
        };

        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = scanCode,
                    dwFlags = KEYEVENTF_SCANCODE | (keyUp ? KEYEVENTF_KEYUP : 0),
                    time = 0,
                    dwExtraInfo = SelfInjectedExtraInfo
                }
            }
        };
    }

    private static INPUT CreateUnicodeInput(char character, bool keyUp)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = 0,
                    wScan = character,
                    dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0),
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
