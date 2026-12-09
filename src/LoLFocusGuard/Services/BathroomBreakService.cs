using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using LoLFocusGuard.Models;
using static LoLFocusGuard.Native.Win32Api;

namespace LoLFocusGuard.Services;

/// <summary>
/// Automatically closes the game client (League of Legends.exe) on match load
/// and calls LCU /lol-gameflow/v1/reconnect after a configurable countdown.
/// </summary>
public sealed class BathroomBreakService : IDisposable
{
    public const int MinReconnectSeconds = 10;
    public const int MaxReconnectSeconds = 300;
    private const int HotkeyId = 0x4C62;

    private readonly Func<CancellationToken, Task<(bool Success, int StatusCode, string Error)>> _postReconnectAsync;
    private readonly object _syncLock = new();

    private HwndSource? _hwndSource;
    private IntPtr _hwnd = IntPtr.Zero;
    private bool _hotkeyRegistered;
    private bool _recordingPaused;
    private bool _enabled;
    private int _reconnectSeconds = 45;
    private string _hotkeyText = "F6";

    private bool _triggeredForCurrentMatch;
    private CancellationTokenSource? _countdownCts;
    private bool _disposed;

    public event Action<LogEntry>? LogEmitted;
    public event Action? HotkeyTriggered;
    public event Action? ReconnectInitiated;
    public event Action<int?>? CountdownStateChanged;

    public BathroomBreakService(Func<CancellationToken, Task<(bool Success, int StatusCode, string Error)>> postReconnectAsync)
    {
        _postReconnectAsync = postReconnectAsync;
    }

    public void AttachToWindow(Window window)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        _hwnd = handle;
        _hwndSource = HwndSource.FromHwnd(handle);
        _hwndSource?.AddHook(WndProc);
        ApplyHotkeyRegistration();
    }

    public void SetRecordingPaused(bool paused)
    {
        _recordingPaused = paused;
        ApplyHotkeyRegistration();
    }

    public void ApplyConfiguration(bool enabled, int reconnectSeconds, string? hotkeyText)
    {
        bool wasEnabled = _enabled;
        _enabled = enabled;
        _reconnectSeconds = Math.Clamp(reconnectSeconds, MinReconnectSeconds, MaxReconnectSeconds);
        _hotkeyText = string.IsNullOrWhiteSpace(hotkeyText) ? "None" : hotkeyText.Trim();

        if (wasEnabled && !enabled)
        {
            CancelCountdown(logIfActive: true);
        }

        ApplyHotkeyRegistration();
    }

    public void OnDisconnected()
    {
        lock (_syncLock)
        {
            _triggeredForCurrentMatch = false;
        }
        CancelCountdown(logIfActive: false);
    }

    public void OnLcuPhasePolled(string phase)
    {
        if (_disposed || string.IsNullOrWhiteSpace(phase)) return;

        // Reset per-match trigger only outside active match/reconnect phases
        if (!phase.Equals("InProgress", StringComparison.OrdinalIgnoreCase) &&
            !phase.Equals("GameStart", StringComparison.OrdinalIgnoreCase) &&
            !phase.Equals("Reconnect", StringComparison.OrdinalIgnoreCase))
        {
            lock (_syncLock)
            {
                _triggeredForCurrentMatch = false;
            }
            CancelCountdown(logIfActive: false);
            return;
        }

        if (!_enabled) return;

        // Strict safety guard: ONLY trigger during InProgress (never ChampSelect, ReadyCheck, Lobby, or GameStart)
        if (!phase.Equals("InProgress", StringComparison.OrdinalIgnoreCase))
            return;

        lock (_syncLock)
        {
            if (_triggeredForCurrentMatch || _countdownCts != null)
                return;
        }

        Process[] gameProcs = Process.GetProcessesByName("League of Legends");
        if (gameProcs.Length == 0)
            return;

        try
        {
            lock (_syncLock)
            {
                if (_triggeredForCurrentMatch || _countdownCts != null)
                    return;
                _triggeredForCurrentMatch = true;
            }

            foreach (Process proc in gameProcs)
            {
                try
                {
                    if (!proc.HasExited)
                    {
                        proc.Kill(entireProcessTree: false);
                    }
                }
                catch
                {
                    // Ignore process exit race
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
        catch
        {
            foreach (Process proc in gameProcs)
            {
                proc.Dispose();
            }
            return;
        }

        StartCountdownAndReconnect(_reconnectSeconds);
    }

    public bool TriggerManual(string? currentPhase, int? overrideSeconds = null)
    {
        if (_disposed) return false;

        lock (_syncLock)
        {
            if (_countdownCts != null)
                return false;
        }

        string phase = string.IsNullOrWhiteSpace(currentPhase) ? "None" : currentPhase.Trim();
        if (!phase.Equals("InProgress", StringComparison.OrdinalIgnoreCase))
        {
            EmitLog(LogCategory.Info, LocalizationService.Format("Log_BathroomBreakManualSkippedPhase", phase));
            return false;
        }

        Process[] gameProcs = Process.GetProcessesByName("League of Legends");
        if (gameProcs.Length == 0)
        {
            EmitLog(LogCategory.Info, LocalizationService.Get("Log_BathroomBreakManualSkippedNoProcess"));
            return false;
        }

        try
        {
            lock (_syncLock)
            {
                if (_countdownCts != null)
                {
                    foreach (Process p in gameProcs) p.Dispose();
                    return false;
                }
                _triggeredForCurrentMatch = true;
            }

            foreach (Process proc in gameProcs)
            {
                try
                {
                    if (!proc.HasExited)
                    {
                        proc.Kill(entireProcessTree: false);
                    }
                }
                catch
                {
                    // Ignore process exit race
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
        catch
        {
            foreach (Process proc in gameProcs) proc.Dispose();
            return false;
        }

        int seconds = Math.Clamp(overrideSeconds ?? _reconnectSeconds, MinReconnectSeconds, MaxReconnectSeconds);
        StartCountdownAndReconnect(seconds);
        return true;
    }

    private void StartCountdownAndReconnect(int seconds)
    {
        CancellationTokenSource cts;
        lock (_syncLock)
        {
            _countdownCts?.Cancel();
            _countdownCts?.Dispose();
            cts = new CancellationTokenSource();
            _countdownCts = cts;
        }

        EmitLog(LogCategory.Lcu, LocalizationService.Format("Log_BathroomBreakStarted", seconds));

        _ = Task.Run(async () =>
        {
            try
            {
                for (int remaining = seconds; remaining > 0; remaining--)
                {
                    CountdownStateChanged?.Invoke(remaining);
                    await Task.Delay(1000, cts.Token);
                }

                ReconnectInitiated?.Invoke();
                EmitLog(LogCategory.Lcu, LocalizationService.Get("Log_BathroomBreakReconnecting"));

                int lastStatus = 0;
                string lastError = string.Empty;
                for (int attempt = 1; attempt <= 10; attempt++)
                {
                    cts.Token.ThrowIfCancellationRequested();

                    (bool success, int statusCode, string error) = await _postReconnectAsync(cts.Token);
                    if (success)
                    {
                        EmitLog(LogCategory.Lcu, LocalizationService.Format("Log_BathroomBreakReconnected", attempt));
                        return;
                    }

                    lastStatus = statusCode;
                    lastError = error;

                    if (attempt < 10)
                    {
                        await Task.Delay(1000, cts.Token);
                    }
                }

                EmitLog(
                    LogCategory.Warn,
                    LocalizationService.Format("Log_BathroomBreakReconnectFailed", lastStatus, string.IsNullOrWhiteSpace(lastError) ? "Unknown" : lastError));
            }
            catch (OperationCanceledException)
            {
                // Cancelled cleanly
            }
            catch (Exception ex)
            {
                EmitLog(LogCategory.Warn, $"[BathroomBreak] {ex.Message}");
            }
            finally
            {
                lock (_syncLock)
                {
                    if (ReferenceEquals(_countdownCts, cts))
                    {
                        _countdownCts = null;
                    }
                }
                CountdownStateChanged?.Invoke(null);
                cts.Dispose();
            }
        });
    }

    private void CancelCountdown(bool logIfActive)
    {
        CancellationTokenSource? cts;
        lock (_syncLock)
        {
            cts = _countdownCts;
            _countdownCts = null;
        }

        if (cts != null)
        {
            try { cts.Cancel(); } catch { }
            if (logIfActive)
            {
                EmitLog(LogCategory.Info, LocalizationService.Get("Log_BathroomBreakCancelled"));
            }
        }
    }

    private void ApplyHotkeyRegistration()
    {
        if (_hwnd == IntPtr.Zero) return;

        if (_hotkeyRegistered)
        {
            UnregisterHotKey(_hwnd, HotkeyId);
            _hotkeyRegistered = false;
        }

        if (_recordingPaused ||
            string.IsNullOrWhiteSpace(_hotkeyText) ||
            _hotkeyText.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (HotkeyHelper.TryParse(_hotkeyText, out HotkeyModifiers mods, out uint vk, out string canonical))
        {
            if (RegisterHotKey(_hwnd, HotkeyId, (uint)mods, vk))
            {
                _hotkeyRegistered = true;
            }
            else
            {
                EmitLog(LogCategory.Warn, LocalizationService.Format("Log_BathroomBreakHotkeyFailed", canonical));
            }
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HotkeyId && !_recordingPaused)
        {
            HotkeyTriggered?.Invoke();
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void EmitLog(LogCategory category, string message)
    {
        LogEmitted?.Invoke(new LogEntry(category, message));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        CancelCountdown(logIfActive: false);

        if (_hwnd != IntPtr.Zero && _hotkeyRegistered)
        {
            UnregisterHotKey(_hwnd, HotkeyId);
            _hotkeyRegistered = false;
        }

        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
    }
}
