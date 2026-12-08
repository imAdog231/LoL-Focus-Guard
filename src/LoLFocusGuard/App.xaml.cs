using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using LoLFocusGuard.Services;

namespace LoLFocusGuard;

public partial class App : Application
{
    private const string MutexName = "LoLFocusGuardMutex";
    private const string WakeEventName = "LoLFocusGuardWakeEvent";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _wakeEvent;
    private CancellationTokenSource? _shutdownCts;
    private MainWindow? _mainWindow;

    public static bool StartMinimized { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        bool isPostUpdate = e.Args.Any(arg =>
            string.Equals(arg, "--updated", StringComparison.OrdinalIgnoreCase));

        WaitForPreviousProcessIfRequested(e.Args);

        bool createdNew;
        _instanceMutex = new Mutex(true, MutexName, out createdNew);

        if (!createdNew && isPostUpdate)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                _instanceMutex.Dispose();
                Thread.Sleep(250);
                _instanceMutex = new Mutex(true, MutexName, out createdNew);
                if (createdNew) break;
            }
        }

        if (!createdNew)
        {
            try
            {
                using EventWaitHandle existingWake = EventWaitHandle.OpenExisting(WakeEventName);
                existingWake.Set();
            }
            catch
            {
                // Ignore if wake event is not yet registered
            }

            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown();
            return;
        }

        _ = Task.Run(async () =>
        {
            if (isPostUpdate)
            {
                await Task.Delay(1500);
                UpdateCheckService.CleanupPostUpdateArtifacts();
                await Task.Delay(3500);
            }
            UpdateCheckService.CleanupPostUpdateArtifacts();
        });

        AppChannelService.ApplyCommandLineOverride(e.Args);

        _wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName);
        _shutdownCts = new CancellationTokenSource();

        StartMinimized = e.Args.Any(arg =>
            string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase));
        bool watchLol = e.Args.Any(arg =>
            string.Equals(arg, "--watch-lol", StringComparison.OrdinalIgnoreCase));

        base.OnStartup(e);

        StartWakeListener(_shutdownCts.Token);

        if (watchLol)
        {
            _ = WaitForLolAndLaunchAsync(_shutdownCts.Token);
        }
        else
        {
            ShowOrCreateMainWindow(startMinimized: StartMinimized);
        }
    }

    private static void WaitForPreviousProcessIfRequested(string[] args)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (!string.Equals(args[i], "--wait-pid", StringComparison.OrdinalIgnoreCase))
                continue;

            if (int.TryParse(args[i + 1], out int pid) && pid > 0 && pid != Environment.ProcessId)
            {
                try
                {
                    using Process oldProc = Process.GetProcessById(pid);
                    oldProc.WaitForExit(8000);
                }
                catch
                {
                    // Process already exited
                }
            }
            break;
        }
    }

    private void StartWakeListener(CancellationToken ct)
    {
        _ = Task.Run(() =>
        {
            while (!ct.IsCancellationRequested && _wakeEvent != null)
            {
                int idx = WaitHandle.WaitAny(new[] { _wakeEvent, ct.WaitHandle });
                if (idx == 0)
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        StartMinimized = false;
                        ShowOrCreateMainWindow(startMinimized: false);
                    });
                }
                else
                {
                    break;
                }
            }
        }, ct);
    }

    private async Task WaitForLolAndLaunchAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (IsLolClientRunning())
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (_mainWindow == null)
                        {
                            StartMinimized = true;
                            ShowOrCreateMainWindow(startMinimized: true);
                        }
                    });
                    break;
                }

                await Task.Delay(2500, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // App exiting
        }
    }

    private static bool IsLolClientRunning()
    {
        try
        {
            return Process.GetProcessesByName("LeagueClientUx").Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private void ShowOrCreateMainWindow(bool startMinimized)
    {
        if (_mainWindow == null)
        {
            _mainWindow = new MainWindow();
            MainWindow = _mainWindow;
            _mainWindow.Show();
        }
        else if (!startMinimized)
        {
            _mainWindow.RestoreWindowFromExternalWake();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shutdownCts?.Cancel();
        _shutdownCts?.Dispose();
        _shutdownCts = null;

        _wakeEvent?.Dispose();
        _wakeEvent = null;

        _instanceMutex?.Dispose();
        _instanceMutex = null;
        base.OnExit(e);
    }
}
