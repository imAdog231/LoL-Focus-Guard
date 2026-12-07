using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Security.Principal;
using System.Windows;
using System.Windows.Media;
using LoLFocusGuard.Helpers;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;

namespace LoLFocusGuard;

public partial class MainWindow : Window
{
    private const int MaxLogEntries = 200;

    private readonly ObservableCollection<LogEntry> _logs = new();
    private readonly SettingsService _settingsService = new();
    private readonly AppSettings _settings;
    private readonly FocusGuardService _focusGuard;
    private readonly LcuService _lcuService;
    private readonly GameProcessMonitor _gameMonitor;
    private readonly TrayService _trayService;
    private readonly bool _isAdminMode;

    private bool _isInitializing = true;
    private bool _isExiting;

    public MainWindow()
    {
        InitializeComponent();

        _isAdminMode = IsRunningAsAdministrator();
        Icon = IconGenerator.CreateWindowIcon();
        LogListBox.ItemsSource = _logs;

        ApplyPrivilegeBadge();

        _settings = _settingsService.Load();
        FocusGuardToggle.IsChecked = _settings.FocusGuardEnabled;
        AutoAcceptToggle.IsChecked = _settings.AutoAcceptEnabled;
        DelaySlider.Value = Math.Clamp(_settings.AutoAcceptDelaySeconds, 0.0, 5.0);
        DelayValueText.Text = $"{DelaySlider.Value:0.0}s";
        PostGameToggle.IsChecked = _settings.PostGameExemptionEnabled;
        MinimizeToTrayToggle.IsChecked = _settings.MinimizeToTrayOnClose;

        _lcuService = new LcuService
        {
            AutoAcceptEnabled = _settings.AutoAcceptEnabled,
            AutoAcceptDelaySeconds = _settings.AutoAcceptDelaySeconds
        };
        _lcuService.LogEmitted += OnLogReceived;
        _lcuService.ConnectionStateChanged += OnLcuConnectionChanged;

        _gameMonitor = new GameProcessMonitor(Dispatcher);
        _gameMonitor.LogEmitted += OnLogReceived;

        _focusGuard = new FocusGuardService(Dispatcher)
        {
            IsEnabled = _settings.FocusGuardEnabled,
            IsPostGameExempt = () =>
                _settings.PostGameExemptionEnabled &&
                (_lcuService.IsPostGamePhase || _gameMonitor.IsInPostGameFallbackWindow)
        };
        _focusGuard.LogEmitted += OnLogReceived;
        _focusGuard.LolClientStatusChanged += OnLolClientStatusChanged;

        _trayService = new TrayService(_isAdminMode);
        _trayService.UpdateMenuState(_settings.FocusGuardEnabled, _settings.AutoAcceptEnabled);
        _trayService.ShowWindowRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _trayService.ToggleFocusGuardRequested += () => Dispatcher.Invoke(() =>
        {
            FocusGuardToggle.IsChecked = !(FocusGuardToggle.IsChecked ?? false);
        });
        _trayService.ToggleAutoAcceptRequested += () => Dispatcher.Invoke(() =>
        {
            AutoAcceptToggle.IsChecked = !(AutoAcceptToggle.IsChecked ?? false);
        });
        _trayService.ExitRequested += () => Dispatcher.Invoke(ExitApplication);

        _isInitializing = false;

        AppendLog(new LogEntry(
            _isAdminMode ? LogCategory.Info : LogCategory.Warn,
            _isAdminMode
                ? "Running in Admin Mode: full compatibility with elevated windows."
                : "Running in Standard Mode: cannot restore focus to elevated (Admin) windows."));

        _focusGuard.Start();
        _gameMonitor.Start();
        _lcuService.Start();

        if (App.StartMinimized)
        {
            ShowInTaskbar = false;
            WindowState = WindowState.Minimized;
            Loaded += (_, _) => Hide();
        }
    }

    private static bool IsRunningAsAdministrator()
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

    private void ApplyPrivilegeBadge()
    {
        if (_isAdminMode)
        {
            Title = "LoL Focus Guard (Admin Mode)";
            ModeBadge.Background = new SolidColorBrush(Color.FromRgb(40, 34, 20));
            ModeBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(200, 155, 60));
            ModeBadgeText.Text = "Admin Mode";
            ModeBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(240, 198, 101));
        }
        else
        {
            Title = "LoL Focus Guard (Standard Mode)";
            ModeBadge.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
            ModeBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(59, 130, 246));
            ModeBadgeText.Text = "Standard Mode";
            ModeBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(147, 197, 253));
        }
    }

    private void OnLogReceived(LogEntry entry)
    {
        if (Dispatcher.CheckAccess())
        {
            AppendLog(entry);
        }
        else
        {
            Dispatcher.BeginInvoke(() => AppendLog(entry));
        }
    }

    private void AppendLog(LogEntry entry)
    {
        _logs.Add(entry);
        while (_logs.Count > MaxLogEntries)
        {
            _logs.RemoveAt(0);
        }

        LogCountText.Text = $"({_logs.Count} / {MaxLogEntries})";
        if (_logs.Count > 0)
        {
            LogListBox.ScrollIntoView(_logs[_logs.Count - 1]);
        }
    }

    private void OnLolClientStatusChanged(bool detected)
    {
        Dispatcher.BeginInvoke(() =>
        {
            LolStatusText.Text = detected ? "Detected" : "Not Running";
            LolDot.Fill = new SolidColorBrush(detected
                ? Color.FromRgb(63, 185, 80)
                : Color.FromRgb(100, 116, 139));
        });
    }

    private void OnLcuConnectionChanged(bool connected, int port, string phase)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (connected)
            {
                LcuStatusText.Text = string.IsNullOrEmpty(phase) ? $"Port {port}" : phase;
                LcuDot.Fill = new SolidColorBrush(Color.FromRgb(10, 200, 185));
            }
            else
            {
                LcuStatusText.Text = "Disconnected";
                LcuDot.Fill = new SolidColorBrush(Color.FromRgb(100, 116, 139));
            }
        });
    }

    private void OnSettingChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _settings.FocusGuardEnabled = FocusGuardToggle.IsChecked ?? true;
        _settings.AutoAcceptEnabled = AutoAcceptToggle.IsChecked ?? false;
        _settings.PostGameExemptionEnabled = PostGameToggle.IsChecked ?? true;
        _settings.MinimizeToTrayOnClose = MinimizeToTrayToggle.IsChecked ?? true;

        _focusGuard.IsEnabled = _settings.FocusGuardEnabled;
        _lcuService.AutoAcceptEnabled = _settings.AutoAcceptEnabled;
        _trayService.UpdateMenuState(_settings.FocusGuardEnabled, _settings.AutoAcceptEnabled);

        _settingsService.Save(_settings);
    }

    private void OnDelayChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (DelayValueText == null) return;
        double val = Math.Round(e.NewValue * 2.0, MidpointRounding.AwayFromZero) / 2.0;
        DelayValueText.Text = $"{val:0.0}s";

        if (_isInitializing) return;
        _settings.AutoAcceptDelaySeconds = val;
        _lcuService.AutoAcceptDelaySeconds = val;
        _settingsService.Save(_settings);
    }

    private void OnClearLogClick(object sender, RoutedEventArgs e)
    {
        _logs.Clear();
        LogCountText.Text = $"(0 / {MaxLogEntries})";
    }

    private void RestoreFromTray()
    {
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isExiting && _settings.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            Hide();
            _trayService.ShowBalloon("LoL Focus Guard", "Minimized to system tray. Right-click the tray icon to toggle or exit.");
            return;
        }

        _focusGuard.Dispose();
        _gameMonitor.Dispose();
        _lcuService.Dispose();
        _trayService.Dispose();

        base.OnClosing(e);
        Application.Current.Shutdown();
    }
}
