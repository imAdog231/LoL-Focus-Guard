using System;
using System.Diagnostics;
using System.Windows.Threading;

namespace LoLFocusGuard.Services;

public sealed class GameProcessMonitor : IDisposable
{
    private readonly DispatcherTimer _timer;
    private bool _wasGameRunning;
    private bool _disposed;

    public event Action? GameProcessExited;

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
            GameProcessExited?.Invoke();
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
