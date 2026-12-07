using System;
using System.Linq;
using System.Threading;
using System.Windows;

namespace LoLFocusGuard;

public partial class App : Application
{
    private Mutex? _instanceMutex;

    public static bool StartMinimized { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        StartMinimized = e.Args.Any(arg =>
            string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase));

        _instanceMutex = new Mutex(false, "LoLFocusGuardMutex");
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceMutex?.Dispose();
        _instanceMutex = null;
        base.OnExit(e);
    }
}
