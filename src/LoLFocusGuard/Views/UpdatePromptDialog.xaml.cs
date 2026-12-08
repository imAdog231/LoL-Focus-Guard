using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;

namespace LoLFocusGuard.Views;

public partial class UpdatePromptDialog : Window
{
    private readonly UpdateCheckService _updateService;
    private readonly UpdateCheckResult _update;
    private readonly Action<LogEntry>? _logCallback;
    private CancellationTokenSource? _downloadCts;

    public bool ShouldExitApp { get; private set; }

    public UpdatePromptDialog(
        UpdateCheckService updateService,
        UpdateCheckResult update,
        Action<LogEntry>? logCallback = null,
        bool autoStartUpdate = false)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyWindowChrome(this);

        _updateService = updateService;
        _update = update;
        _logCallback = logCallback;

        VersionBadgeText.Text = $"v{update.LatestVersion}";
        HeaderText.Text = LocalizationService.Format(
            "Str_UpdateDialogHeader",
            update.LatestVersion,
            update.CurrentVersion);

        string resolvedNotes = UpdateCheckService.ResolveLocalizedReleaseNotes(update);
        NotesText.Text = string.IsNullOrWhiteSpace(resolvedNotes)
            ? LocalizationService.Get("Str_UpdateNotesEmpty")
            : resolvedNotes;

        var highlights = new List<string>();
        foreach (string h in UpdateCheckService.ResolveLocalizedHighlights(update))
        {
            if (!string.IsNullOrWhiteSpace(h) && !highlights.Contains(h, StringComparer.OrdinalIgnoreCase))
                highlights.Add(h.Trim());
        }
        if (update.NewlyUnlockedFeatures != null)
        {
            foreach (string f in update.NewlyUnlockedFeatures)
            {
                if (!string.IsNullOrWhiteSpace(f) && !highlights.Contains(f, StringComparer.OrdinalIgnoreCase))
                    highlights.Add(f.Trim());
            }
        }

        if (highlights.Count > 0)
        {
            ChannelHighlightsList.ItemsSource = highlights.Select(h => $"• {h}").ToList();
            ChannelHighlightsPanel.Visibility = Visibility.Visible;
        }

        bool supportsAutoUpdate = update.PackageType == UpdatePackageType.Zip && AppChannelService.IsPreReleaseChannel;
        if (!supportsAutoUpdate)
        {
            UpdateNowButton.Visibility = Visibility.Collapsed;
            UpdateNowButton.IsDefault = false;
            ManualDownloadButton.Content = LocalizationService.Get("Str_UpdateGoDownload");
            ManualDownloadButton.Style = (Style)FindResource("PrimaryButtonStyle");
            ManualDownloadButton.IsDefault = true;
        }
        else if (autoStartUpdate)
        {
            Loaded += (_, _) => OnUpdateNowClick(UpdateNowButton, new RoutedEventArgs());
        }
    }

    private async void OnUpdateNowClick(object sender, RoutedEventArgs e)
    {
        UpdateNowButton.IsEnabled = false;
        ManualDownloadButton.IsEnabled = false;
        ProgressPanel.Visibility = Visibility.Visible;
        DownloadProgressBar.Value = 0;
        StatusText.Foreground = (Brush)FindResource("AccentSelectedText");
        StatusText.Text = LocalizationService.Format("Str_UpdateDownloading", 0);

        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();

        Progress<int> progress = new(pct =>
        {
            DownloadProgressBar.Value = pct;
            StatusText.Text = LocalizationService.Format("Str_UpdateDownloading", pct);
        });

        UpdateDownloadResult dl = await _updateService.DownloadAndVerifyUpdateAsync(
            _update,
            progress,
            status => Dispatcher.BeginInvoke(() => StatusText.Text = status),
            _downloadCts.Token);

        if (_downloadCts.IsCancellationRequested)
        {
            return;
        }

        if (dl.Success && !string.IsNullOrWhiteSpace(dl.InstallerPath))
        {
            DownloadProgressBar.Value = 100;
            StatusText.Text = LocalizationService.Get("Str_UpdateLaunching");

            if (UpdateCheckService.LaunchUpdate(_update, dl, out string? launchErr))
            {
                ShouldExitApp = true;
                DialogResult = true;
                Close();
                return;
            }

            _logCallback?.Invoke(new LogEntry(
                LogCategory.Warn,
                LocalizationService.Format("Log_UpdateAutoFailed", launchErr ?? "Launch failed")));
            ShowFailureAndFallback(LocalizationService.Format("Str_UpdateDownloadFailedUi", launchErr ?? "Launch failed"));
            return;
        }

        string errMsg = dl.ErrorMessage ?? "Download failed";
        _logCallback?.Invoke(new LogEntry(
            LogCategory.Warn,
            LocalizationService.Format("Log_UpdateAutoFailed", errMsg)));

        string uiMsg = dl.IsHashMismatch
            ? LocalizationService.Get("Str_UpdateHashFailedUi")
            : LocalizationService.Format("Str_UpdateDownloadFailedUi", errMsg);
        ShowFailureAndFallback(uiMsg);
    }

    private void ShowFailureAndFallback(string message)
    {
        StatusText.Foreground = (Brush)FindResource("WarnBannerTitle");
        StatusText.Text = message;
        UpdateNowButton.IsEnabled = true;
        ManualDownloadButton.IsEnabled = true;
        UpdateCheckService.OpenUrlInBrowser(_update.ReleaseUrl);
    }

    private void OnManualDownloadClick(object sender, RoutedEventArgs e)
    {
        UpdateCheckService.OpenUrlInBrowser(_update.ReleaseUrl);
        DialogResult = false;
        Close();
    }

    private void OnLaterClick(object sender, RoutedEventArgs e)
    {
        _downloadCts?.Cancel();
        DialogResult = false;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = null;
        base.OnClosed(e);
    }
}
