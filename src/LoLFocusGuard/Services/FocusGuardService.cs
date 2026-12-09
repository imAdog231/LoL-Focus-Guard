using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using LoLFocusGuard.Models;
using LoLFocusGuard.Native;
using static LoLFocusGuard.Native.Win32Api;

namespace LoLFocusGuard.Services;

public sealed class FocusGuardService : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private WinEventDelegate? _procDelegate;
    private IntPtr _hookFg = IntPtr.Zero;
    private LowLevelMouseProc? _mouseHookDelegate;
    private IntPtr _hookMouse = IntPtr.Zero;

    private DispatcherTimer? _inputTimer;
    private DispatcherTimer? _zTimer;
    private DispatcherTimer? _transitionTimer;

    private IntPtr _lastNormalHwnd = IntPtr.Zero;
    private IntPtr _lolHwnd = IntPtr.Zero;
    private bool _userAllowedLol;
    private uint _userClickGraceUntilTick;
    private uint _lcuTransitionGuardUntilTick;
    private string _lastFgClass = string.Empty;
    private uint _lastFgTick;

    private List<IntPtr> _savedAnchorsAboveLol = new();

    private bool _prevLDown;
    private bool _prevRDown;
    private uint _lastIntentTick;
    private uint _lastAnyClickTick;
    private bool _lastIntentWasLol;
    private bool _lastIntentWasTaskbar;
    private uint _lastSwitchKeyTick;

    private uint _lastBlockTick;
    private uint _lastZLogTick;
    private uint _lastCalmZCheckTick;
    private uint _lastFailLogTick;
    private uint _lastAllowLogTick;
    private uint _lastPhaseAllowLogTick;
    private const uint BlockCooldownMs = 900;
    private uint _blockCooldownUntilTick;
    private IntPtr _blockCooldownHwnd = IntPtr.Zero;
    private string _blockedPhaseKey = string.Empty;

    private bool _lastLolDetectedState;
    private bool _disposed;

    public bool IsEnabled { get; set; } = true;
    public bool BlockLoadingScreenPopup { get; set; } = false;
    public Func<bool>? IsPostGameExempt { get; set; }
    public Func<bool>? IsPopupAllowedNow { get; set; }
    public Func<bool>? IsGameLoadingPhaseNow { get; set; }
    public Func<bool>? IsCriticalWindowNow { get; set; }
    public Func<string>? GetCurrentPhaseKey { get; set; }
    public Func<bool>? IsRelaxedNonCriticalNow { get; set; }
    public Func<string>? GetPopupPolicyContext { get; set; }
    public Func<bool>? IsInternalFocusRefreshActive { get; set; }

    public event Action<LogEntry>? LogEmitted;
    public event Action<bool>? LolClientStatusChanged;

    public FocusGuardService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    public void Start()
    {
        IntPtr fg = GetRootWindow(GetForegroundWindow());
        if (fg != IntPtr.Zero && !IsLolProcess(fg))
        {
            _lastNormalHwnd = fg;
        }

        RefreshLolHwnd();
        if (_lolHwnd != IntPtr.Zero && fg != _lolHwnd)
        {
            CaptureAnchorsAboveLol();
        }

        GetAsyncKeyState(0x01);
        GetAsyncKeyState(0x02);

        _procDelegate = new WinEventDelegate(WinEventProc);
        _hookFg = SetWinEventHook(
            EVENT_SYSTEM_FOREGROUND,
            EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _procDelegate,
            0,
            0,
            WINEVENT_OUTOFCONTEXT);

        if (_hookFg == IntPtr.Zero)
        {
            EmitLog(LogCategory.Warn, LocalizationService.Format("Log_HookFailed", Marshal.GetLastWin32Error()));
        }

        _inputTimer = new DispatcherTimer(DispatcherPriority.Input, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(25)
        };
        _inputTimer.Tick += (_, _) => PollUserIntent();
        _inputTimer.Start();

        _zTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(150)
        };
        _zTimer.Tick += (_, _) => CheckZOrder(fromCriticalTimer: false);
        _zTimer.Start();

        _transitionTimer = new DispatcherTimer(DispatcherPriority.Input, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(40)
        };
        _transitionTimer.Tick += (_, _) => OnTransitionGuardTick();

        _mouseHookDelegate = new LowLevelMouseProc(MouseHookProc);
        _hookMouse = SetWindowsHookEx(WH_MOUSE_LL, _mouseHookDelegate, GetModuleHandle(null), 0);
        if (_hookMouse == IntPtr.Zero)
        {
            EmitLog(LogCategory.Warn, LocalizationService.Format("Log_HookFailed", Marshal.GetLastWin32Error()));
        }

        EmitLog(LogCategory.Info, LocalizationService.Get("Log_EngineStarted"));
    }

    private void EmitLog(LogCategory category, string message)
    {
        LogEmitted?.Invoke(new LogEntry(category, message));
    }

    private void UpdateLolDetectedState(bool detected)
    {
        if (detected != _lastLolDetectedState)
        {
            _lastLolDetectedState = detected;
            LolClientStatusChanged?.Invoke(detected);
        }
    }

    private static IntPtr GetRootWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return IntPtr.Zero;
        IntPtr root = GetAncestor(hwnd, GA_ROOT);
        return root != IntPtr.Zero ? root : hwnd;
    }

    private void RefreshLolHwnd()
    {
        try
        {
            Process[] procs = Process.GetProcessesByName("LeagueClientUx");
            foreach (Process p in procs)
            {
                if (p.MainWindowHandle != IntPtr.Zero)
                {
                    _lolHwnd = p.MainWindowHandle;
                    UpdateLolDetectedState(true);
                    return;
                }
            }
        }
        catch
        {
            // Ignore transient process inspection failures
        }

        if (_lolHwnd == IntPtr.Zero || !IsWindow(_lolHwnd))
        {
            _lolHwnd = IntPtr.Zero;
            UpdateLolDetectedState(false);
        }
    }

    private static string GetWinClass(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return string.Empty;
        StringBuilder sb = new(256);
        GetClassName(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static bool IsTaskbarClass(string cls)
    {
        return cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" ||
               cls == "TaskListThumbnailWnd" || cls == "NotifyIconOverflowWindow" ||
               cls == "TopLevelOverflowWindow";
    }

    private static bool IsSwitcherClass(string cls)
    {
        return cls == "XamlExplorerHostIslandWindow" || cls == "MultitaskingViewFrame" ||
               cls == "ForegroundStaging" || cls == "TaskSwitcherWnd";
    }

    private static string GetProcessName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return string.Empty;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0) return string.Empty;
        try
        {
            return Process.GetProcessById((int)pid).ProcessName;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool IsLolProcess(IntPtr hwnd)
    {
        string name = GetProcessName(hwnd);
        return name.StartsWith("LeagueClientUx", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetWindowTitleText(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return string.Empty;
        StringBuilder sb = new(256);
        GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static bool IsGameLoadingWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        string name = GetProcessName(hwnd);
        bool isGameProc = name.Equals("League of Legends", StringComparison.OrdinalIgnoreCase) ||
                          GetWinClass(hwnd).Equals("RiotWindowClass", StringComparison.OrdinalIgnoreCase);
        if (!isGameProc) return false;

        string title = GetWindowTitleText(hwnd);
        return title.IndexOf("League of Legends (TM) Client", StringComparison.OrdinalIgnoreCase) >= 0 ||
               GetWinClass(hwnd).Equals("RiotWindowClass", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsBlockedTargetWindow(IntPtr hwnd)
    {
        if (IsLolProcess(hwnd)) return true;
        return BlockLoadingScreenPopup &&
               IsGameLoadingPhaseNow?.Invoke() == true &&
               IsGameLoadingWindow(hwnd);
    }

    private static bool IsLolClientOrGameProcess(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        string name = GetProcessName(hwnd);
        if (name.StartsWith("LeagueClientUx", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("League of Legends", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return GetWinClass(hwnd) == "RiotWindowClass";
    }

    private bool IsWithinUserClickGrace(uint now)
    {
        return _userClickGraceUntilTick != 0 &&
               unchecked((int)(_userClickGraceUntilTick - now)) > 0;
    }

    private bool IsWithinBlockCooldown(IntPtr hwnd, uint now)
    {
        return hwnd != IntPtr.Zero &&
               hwnd == _blockCooldownHwnd &&
               _blockCooldownUntilTick != 0 &&
               unchecked((int)(_blockCooldownUntilTick - now)) > 0;
    }

    private void StartBlockCooldown(IntPtr hwnd, uint now)
    {
        _blockCooldownHwnd = hwnd;
        _blockCooldownUntilTick = unchecked(now + BlockCooldownMs);
    }

    private void ClearBlockCooldown()
    {
        _blockCooldownHwnd = IntPtr.Zero;
        _blockCooldownUntilTick = 0;
    }

    private string GetActivePhaseKey() => GetCurrentPhaseKey?.Invoke() ?? string.Empty;

    private bool IsCurrentPhaseAlreadyBlocked(out string phaseKey)
    {
        phaseKey = GetActivePhaseKey();
        return !string.IsNullOrEmpty(phaseKey) &&
               string.Equals(_blockedPhaseKey, phaseKey, StringComparison.OrdinalIgnoreCase);
    }

    private void MarkCurrentPhaseBlocked(string phaseKey)
    {
        if (!string.IsNullOrEmpty(phaseKey))
        {
            _blockedPhaseKey = phaseKey;
        }
    }

    public void NotifyLcuTransition(string transitionLabel, int guardWindowMs = 1800)
    {
        if (_disposed) return;

        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed || !IsEnabled) return;

            uint now = unchecked((uint)Environment.TickCount);
            int clampedMs = Math.Clamp(guardWindowMs, 500, 3000);
            _lcuTransitionGuardUntilTick = unchecked(now + (uint)clampedMs);

            string phaseKey = GetActivePhaseKey();
            if (!string.Equals(_blockedPhaseKey, phaseKey, StringComparison.OrdinalIgnoreCase))
            {
                _blockedPhaseKey = string.Empty;
            }

            if (!IsWithinUserClickGrace(now) &&
                IsPostGameExempt?.Invoke() != true &&
                IsPopupAllowedNow?.Invoke() != true)
            {
                IntPtr fgRoot = GetRootWindow(GetForegroundWindow());
                if (_lolHwnd != IntPtr.Zero && fgRoot != _lolHwnd)
                {
                    _userAllowedLol = false;
                }
            }

            if (_transitionTimer != null && !_transitionTimer.IsEnabled)
            {
                _transitionTimer.Start();
            }

            CheckZOrder(fromCriticalTimer: true);
        });
    }

    private void OnTransitionGuardTick()
    {
        if (_disposed)
        {
            _transitionTimer?.Stop();
            return;
        }

        uint now = unchecked((uint)Environment.TickCount);
        bool guardActive = _lcuTransitionGuardUntilTick != 0 &&
                           unchecked((int)(_lcuTransitionGuardUntilTick - now)) > 0;
        bool criticalNow = IsCriticalWindowNow?.Invoke() == true;
        if (!guardActive && !criticalNow)
        {
            _transitionTimer?.Stop();
            return;
        }

        CheckZOrder(fromCriticalTimer: true);
    }

    private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == (IntPtr)WM_LBUTTONDOWN || wParam == (IntPtr)WM_RBUTTONDOWN))
        {
            try
            {
                MSLLHOOKSTRUCT hookStruct = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                IntPtr underRoot = GetRootWindow(WindowFromPoint(hookStruct.pt));
                uint now = unchecked((uint)Environment.TickCount);

                _lastAnyClickTick = now;
                _lastIntentTick = now;
                _lastIntentWasTaskbar = IsTaskbarClass(GetWinClass(underRoot));
                bool clickedLol = IsLolClientOrGameProcess(underRoot);
                _lastIntentWasLol = clickedLol;

                if (clickedLol)
                {
                    _userAllowedLol = true;
                    _userClickGraceUntilTick = unchecked(now + 1500);
                    _savedAnchorsAboveLol.Clear();
                    ClearBlockCooldown();
                }
            }
            catch
            {
                // Ignore transient mouse hook inspection errors
            }
        }

        return CallNextHookEx(_hookMouse, nCode, wParam, lParam);
    }

    private static bool IsPointInWindow(IntPtr hwnd, POINT pt)
    {
        if (!GetWindowRect(hwnd, out RECT r)) return false;
        return pt.X >= r.Left && pt.X <= r.Right && pt.Y >= r.Top && pt.Y <= r.Bottom;
    }

    private static bool IsCloaked(IntPtr hwnd)
    {
        try
        {
            int cloaked = 0;
            if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out cloaked, Marshal.SizeOf(typeof(int))) == 0)
            {
                return cloaked != 0;
            }
        }
        catch
        {
            // Ignore DWM query failure
        }
        return false;
    }

    private bool IsValidAnchorWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || hwnd == _lolHwnd) return false;
        if (!IsWindow(hwnd) || !IsWindowVisible(hwnd) || IsIconic(hwnd)) return false;
        if (IsCloaked(hwnd)) return false;
        if (IsLolProcess(hwnd)) return false;

        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        if ((exStyle & WS_EX_TOPMOST) != 0) return false;
        if ((exStyle & WS_EX_TOOLWINDOW) != 0) return false;

        string cls = GetWinClass(hwnd);
        if (IsTaskbarClass(cls) || IsSwitcherClass(cls)) return false;
        if (GetWindowTextLength(hwnd) == 0) return false;

        if (!GetWindowRect(hwnd, out RECT r)) return false;
        if ((r.Right - r.Left) < 50 || (r.Bottom - r.Top) < 50) return false;

        return true;
    }

    private void CaptureAnchorsAboveLol()
    {
        if (_lolHwnd == IntPtr.Zero || !IsWindow(_lolHwnd) || !IsWindowVisible(_lolHwnd) || IsIconic(_lolHwnd))
            return;

        List<IntPtr> list = new();
        IntPtr cur = GetWindow(_lolHwnd, GW_HWNDPREV);
        int guard = 0;
        while (cur != IntPtr.Zero && guard < 500)
        {
            if (IsValidAnchorWindow(cur))
            {
                list.Add(cur);
            }
            cur = GetWindow(cur, GW_HWNDPREV);
            guard++;
        }
        _savedAnchorsAboveLol = list;
    }

    private IntPtr GetBestAnchorWindow()
    {
        for (int i = 0; i < _savedAnchorsAboveLol.Count; i++)
        {
            IntPtr h = _savedAnchorsAboveLol[i];
            if (IsValidAnchorWindow(h))
            {
                return h;
            }
        }

        if (IsValidAnchorWindow(_lastNormalHwnd))
        {
            return _lastNormalHwnd;
        }

        return IntPtr.Zero;
    }

    private void PollUserIntent()
    {
        uint now = unchecked((uint)Environment.TickCount);

        short lState = GetAsyncKeyState(0x01);
        short rState = GetAsyncKeyState(0x02);
        bool lDown = (lState & 0x8000) != 0;
        bool rDown = (rState & 0x8000) != 0;
        bool lTriggered = (!_prevLDown && lDown) || ((lState & 0x0001) != 0);
        bool rTriggered = (!_prevRDown && rDown) || ((rState & 0x0001) != 0);
        _prevLDown = lDown;
        _prevRDown = rDown;

        if (lTriggered || rTriggered)
        {
            GetCursorPos(out POINT pt);
            IntPtr underRoot = GetRootWindow(WindowFromPoint(pt));
            string cls = GetWinClass(underRoot);

            _lastAnyClickTick = now;
            _lastIntentTick = now;
            bool clickedLol = IsLolClientOrGameProcess(underRoot);
            _lastIntentWasLol = clickedLol;
            _lastIntentWasTaskbar = IsTaskbarClass(cls);

            if (clickedLol)
            {
                _userAllowedLol = true;
                _userClickGraceUntilTick = unchecked(now + 1500);
                _savedAnchorsAboveLol.Clear();
                ClearBlockCooldown();
            }
        }

        bool altDown = (GetAsyncKeyState(0x12) & 0x8000) != 0;
        bool tabDown = (GetAsyncKeyState(0x09) & 0x8000) != 0;
        bool winDown = ((GetAsyncKeyState(0x5B) & 0x8000) != 0) || ((GetAsyncKeyState(0x5C) & 0x8000) != 0);
        if ((altDown && tabDown) || winDown)
        {
            _lastSwitchKeyTick = now;
        }
    }

    private static bool IsWindowAbove(IntPtr upper, IntPtr lower)
    {
        if (upper == IntPtr.Zero || lower == IntPtr.Zero) return false;
        IntPtr cur = GetWindow(lower, GW_HWNDPREV);
        int guard = 0;
        while (cur != IntPtr.Zero && guard < 500)
        {
            if (cur == upper) return true;
            cur = GetWindow(cur, GW_HWNDPREV);
            guard++;
        }
        return false;
    }

    private static void RestoreForegroundWithAttach(IntPtr targetHwnd, bool forceAttach)
    {
        if (!forceAttach &&
            SetForegroundWindow(targetHwnd) &&
            GetRootWindow(GetForegroundWindow()) == targetHwnd)
        {
            return;
        }

        uint curThread = GetCurrentThreadId();
        uint fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        uint targetThread = GetWindowThreadProcessId(targetHwnd, out _);

        bool attFg = fgThread != 0 && fgThread != curThread && AttachThreadInput(curThread, fgThread, true);
        bool attTarget = targetThread != 0 && targetThread != curThread && targetThread != fgThread && AttachThreadInput(curThread, targetThread, true);

        BringWindowToTop(targetHwnd);
        SetForegroundWindow(targetHwnd);

        if (attTarget) AttachThreadInput(curThread, targetThread, false);
        if (attFg) AttachThreadInput(curThread, fgThread, false);
    }

    private bool PushLolToOriginalLayer(IntPtr lolHwnd, bool restoreFocus, out IntPtr usedAnchor, out int lastErr)
    {
        lastErr = 0;
        usedAnchor = GetBestAnchorWindow();
        IntPtr reference = usedAnchor != IntPtr.Zero ? usedAnchor : _lastNormalHwnd;

        if (reference == IntPtr.Zero || !IsWindow(reference))
        {
            SetWindowPos(lolHwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            bool okBottom = SetWindowPos(lolHwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            if (!okBottom) lastErr = Marshal.GetLastWin32Error();
            return okBottom;
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            SetWindowPos(lolHwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

            if (restoreFocus && _lastNormalHwnd != IntPtr.Zero && IsWindow(_lastNormalHwnd) && !IsIconic(_lastNormalHwnd))
            {
                RestoreForegroundWithAttach(_lastNormalHwnd, forceAttach: attempt > 0);
            }

            bool ok = SetWindowPos(lolHwnd, reference, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            if (!ok) lastErr = Marshal.GetLastWin32Error();

            if (IsWindowAbove(lolHwnd, reference))
            {
                ok = SetWindowPos(lolHwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                if (!ok) lastErr = Marshal.GetLastWin32Error();
            }

            if (!IsWindowAbove(lolHwnd, reference))
            {
                lastErr = 0;
                return true;
            }

            if (attempt == 0)
            {
                System.Threading.Thread.Sleep(15);
            }
        }

        return false;
    }

    private void CheckZOrder(bool fromCriticalTimer = false)
    {
        if (!IsEnabled) return;
        if (IsPostGameExempt?.Invoke() == true) return;
        if (IsPopupAllowedNow?.Invoke() == true) return;

        uint now = unchecked((uint)Environment.TickCount);
        if (_userAllowedLol || IsWithinUserClickGrace(now)) return;

        bool guardActive = _lcuTransitionGuardUntilTick != 0 &&
                           unchecked((int)(_lcuTransitionGuardUntilTick - now)) > 0;
        bool inCritical = fromCriticalTimer || guardActive || IsCriticalWindowNow?.Invoke() == true;
        if (!inCritical)
        {
            if (IsRelaxedNonCriticalNow?.Invoke() == true)
                return;
            if (unchecked(now - _lastCalmZCheckTick) < 400) return;
            _lastCalmZCheckTick = now;
        }

        if (IsCurrentPhaseAlreadyBlocked(out string activePhaseKey))
            return;

        if (_lolHwnd == IntPtr.Zero || !IsWindow(_lolHwnd))
        {
            RefreshLolHwnd();
            if (_lolHwnd == IntPtr.Zero) return;
        }
        else
        {
            UpdateLolDetectedState(true);
        }

        if (!IsWindowVisible(_lolHwnd) || IsIconic(_lolHwnd)) return;

        if (((GetAsyncKeyState(0x01) & 0x8000) != 0) || ((GetAsyncKeyState(0x02) & 0x8000) != 0))
        {
            GetCursorPos(out POINT pt);
            if (IsLolClientOrGameProcess(GetRootWindow(WindowFromPoint(pt))))
            {
                _userAllowedLol = true;
                _userClickGraceUntilTick = unchecked(now + 1500);
                _savedAnchorsAboveLol.Clear();
                ClearBlockCooldown();
                return;
            }
        }

        if (IsWithinBlockCooldown(_lolHwnd, now))
            return;

        IntPtr anchor = GetBestAnchorWindow();
        bool aboveAnchor = (anchor != IntPtr.Zero) && IsWindowAbove(_lolHwnd, anchor);
        bool aboveFg = (_lastNormalHwnd != IntPtr.Zero && IsWindow(_lastNormalHwnd) && !IsIconic(_lastNormalHwnd)) &&
                       IsWindowAbove(_lolHwnd, _lastNormalHwnd);

        if (aboveAnchor || aboveFg)
        {
            bool restoreFocus = GetRootWindow(GetForegroundWindow()) == _lolHwnd;
            bool pushed = PushLolToOriginalLayer(_lolHwnd, restoreFocus, out IntPtr usedAnchor, out int err);
            if (pushed)
            {
                MarkCurrentPhaseBlocked(activePhaseKey);
                StartBlockCooldown(_lolHwnd, now);
            }
            if (unchecked(now - _lastZLogTick) >= 2000)
            {
                _lastZLogTick = now;
                if (pushed)
                {
                    string targetName = usedAnchor != IntPtr.Zero ? GetProcessName(usedAnchor) : GetProcessName(_lastNormalHwnd);
                    string ctx = GetPopupPolicyContext?.Invoke() ?? string.Empty;
                    string msg = LocalizationService.Format("Log_ZOrderCorrected", targetName);
                    EmitLog(LogCategory.Block, string.IsNullOrEmpty(ctx) ? msg : $"{msg} [{ctx}]");
                }
                else
                {
                    EmitLog(LogCategory.Warn, LocalizationService.Format("Log_ZOrderFailed", err));
                }
            }
        }
        else
        {
            CaptureAnchorsAboveLol();
        }
    }

    private void WinEventProc(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        IntPtr root = GetRootWindow(hwnd);
        if (root == IntPtr.Zero) return;

        uint now = unchecked((uint)Environment.TickCount);
        string cls = GetWinClass(root);

        if (IsBlockedTargetWindow(root))
        {
            if (IsLolProcess(root))
            {
                _lolHwnd = root;
                UpdateLolDetectedState(true);
            }

            if (!IsEnabled || IsInternalFocusRefreshActive?.Invoke() == true)
            {
                _lastFgClass = cls;
                _lastFgTick = now;
                return;
            }

            if (IsPostGameExempt?.Invoke() == true)
            {
                _userAllowedLol = true;
                _savedAnchorsAboveLol.Clear();
                EmitLog(LogCategory.Allow, LocalizationService.Get("Log_PostGameAllow"));
                _lastFgClass = cls;
                _lastFgTick = now;
                return;
            }

            if (IsPopupAllowedNow?.Invoke() == true)
            {
                _userAllowedLol = true;
                _savedAnchorsAboveLol.Clear();
                if (unchecked(now - _lastAllowLogTick) >= 2000)
                {
                    _lastAllowLogTick = now;
                    string ctx = GetPopupPolicyContext?.Invoke() ?? string.Empty;
                    if (!string.IsNullOrEmpty(ctx))
                    {
                        EmitLog(LogCategory.Allow, $"Popup allowed [{ctx}]");
                    }
                }
                _lastFgClass = cls;
                _lastFgTick = now;
                return;
            }

            short lState = GetAsyncKeyState(0x01);
            short rState = GetAsyncKeyState(0x02);
            bool clickNow = ((lState & 0x8000) != 0) || ((rState & 0x8000) != 0);
            if (clickNow) _lastAnyClickTick = now;

            GetCursorPos(out POINT pt);
            IntPtr underRoot = GetRootWindow(WindowFromPoint(pt));
            string cursorCls = GetWinClass(underRoot);
            bool cursorOnLol = IsLolClientOrGameProcess(underRoot);
            bool cursorOnTaskbar = IsTaskbarClass(cursorCls);

            bool recentClick = unchecked(now - _lastIntentTick) < 500;
            bool fromLolClick = IsWithinUserClickGrace(now) || (clickNow && cursorOnLol) || (recentClick && _lastIntentWasLol);
            bool fromTaskbar = (clickNow && cursorOnTaskbar) || (recentClick && _lastIntentWasTaskbar);
            bool fromKeyboard = (IsSwitcherClass(_lastFgClass) && unchecked(now - _lastFgTick) < 800) ||
                                unchecked(now - _lastSwitchKeyTick) < 800;

            bool humanRetryUnlock = unchecked(now - _lastBlockTick) < 1500 &&
                                    IsPointInWindow(root, pt) &&
                                    (clickNow || unchecked(now - _lastAnyClickTick) < 600);

            if (fromLolClick || fromTaskbar || fromKeyboard || humanRetryUnlock)
            {
                _userAllowedLol = true;
                _savedAnchorsAboveLol.Clear();
                ClearBlockCooldown();
                string reason = humanRetryUnlock ? "retry-click unlock"
                              : fromLolClick ? "direct click"
                              : fromTaskbar ? "taskbar click"
                              : "Alt+Tab/Win switch";
                EmitLog(LogCategory.Allow, LocalizationService.Format("Log_UserAllow", reason));
            }
            else if (IsCurrentPhaseAlreadyBlocked(out string activePhaseKey))
            {
                _userAllowedLol = true;
                _savedAnchorsAboveLol.Clear();
                if (unchecked(now - _lastPhaseAllowLogTick) >= 2000)
                {
                    _lastPhaseAllowLogTick = now;
                    string ctx = GetPopupPolicyContext?.Invoke() ?? activePhaseKey;
                    EmitLog(LogCategory.Allow, LocalizationService.Format("Log_PhaseAlreadyBlockedAllow", ctx));
                }
            }
            else if (IsRelaxedNonCriticalNow?.Invoke() == true)
            {
                _userAllowedLol = true;
                _savedAnchorsAboveLol.Clear();
                if (unchecked(now - _lastPhaseAllowLogTick) >= 2000)
                {
                    _lastPhaseAllowLogTick = now;
                    string ctx = GetPopupPolicyContext?.Invoke() ?? activePhaseKey;
                    EmitLog(LogCategory.Allow, LocalizationService.Format("Log_NonCriticalWindowAllow", ctx));
                }
            }
            else if (!IsWithinBlockCooldown(root, now))
            {
                _userAllowedLol = false;
                _lastBlockTick = now;
                bool pushed = PushLolToOriginalLayer(root, true, out IntPtr usedAnchor, out int err);
                if (pushed)
                {
                    MarkCurrentPhaseBlocked(activePhaseKey);
                    StartBlockCooldown(root, now);
                    string fgProc = GetProcessName(_lastNormalHwnd);
                    string anchorProc = usedAnchor != IntPtr.Zero ? GetProcessName(usedAnchor) : fgProc;
                    string ctx = GetPopupPolicyContext?.Invoke() ?? string.Empty;
                    string msg = LocalizationService.Format("Log_FocusBlocked", fgProc, anchorProc);
                    EmitLog(LogCategory.Block, string.IsNullOrEmpty(ctx) ? msg : $"{msg} [{ctx}]");
                }
                else
                {
                    if (unchecked(now - _lastFailLogTick) >= 2000)
                    {
                        _lastFailLogTick = now;
                        string hint = err == 5
                            ? "Error 5 / Access Denied"
                            : $"Win32 error {err}";
                        EmitLog(LogCategory.Warn, LocalizationService.Format("Log_BlockFail", hint));
                    }
                }
            }
        }
        else
        {
            if (IsInternalFocusRefreshActive?.Invoke() == true)
            {
                _lastFgClass = cls;
                _lastFgTick = now;
                return;
            }

            if (!IsTaskbarClass(cls) && !IsSwitcherClass(cls))
            {
                _lastNormalHwnd = root;
                _userAllowedLol = false;
            }
        }

        _lastFgClass = cls;
        _lastFgTick = now;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _inputTimer?.Stop();
        _zTimer?.Stop();
        _transitionTimer?.Stop();

        if (_hookFg != IntPtr.Zero)
        {
            UnhookWinEvent(_hookFg);
            _hookFg = IntPtr.Zero;
        }

        if (_hookMouse != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookMouse);
            _hookMouse = IntPtr.Zero;
        }

        _procDelegate = null;
        _mouseHookDelegate = null;
    }
}
