using System;
using System.Diagnostics;
using System.Windows.Threading;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public sealed class GameProcessMonitor : IDisposable
{
    private readonly DispatcherTimer _timer;
    private bool _wasGameRunning;
    private DateTime _postGameFallbackUntilUtc = DateTime.MinValue;
    private bool _disposed;

    public bool IsInPostGameFallbackWindow => DateTime.UtcNow < _postGameFallbackUntilUtc;

    public event Action<LogEntry>? LogEmitted;

    public GameProcessMonitor(Dispatcher dispatcher)
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(1000)
        };
        _timer.Tick += (_, _) => PollGameProcess();
    }

    public void Start()
    {
        PollGameProcess();
        _timer.Start();
    }

    private void PollGameProcess()
    {
        bool isRunning = false;
        try
        {
            Process[] procs = Process.GetProcessesByName("League of Legends");
            isRunning = procs.Length > 0;
        }
        catch
        {
            // Ignore transient process query failures
        }

        if (_wasGameRunning && !isRunning)
        {
            _postGameFallbackUntilUtc = DateTime.UtcNow.AddSeconds(15);
            LogEmitted?.Invoke(new LogEntry(LogCategory.Lcu, "Game process exited -> 15s post-game focus exemption window activated."));
        }

        _wasGameRunning = isRunning;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
    }
}
