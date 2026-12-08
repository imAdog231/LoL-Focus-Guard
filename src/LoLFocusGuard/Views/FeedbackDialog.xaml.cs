using System;
using System.IO;
using System.Text;
using System.Windows;
using LoLFocusGuard.Services;
using Microsoft.Win32;

namespace LoLFocusGuard.Views;

public partial class FeedbackDialog : Window
{
    public FeedbackDialog(string initialDiagnostics)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyWindowChrome(this);

        DiagnosticsTextBox.Text = initialDiagnostics;
        UpdateDiagnosticsPreviewState();
    }

    private void OnIncludeDiagnosticsChanged(object sender, RoutedEventArgs e)
    {
        UpdateDiagnosticsPreviewState();
    }

    private void UpdateDiagnosticsPreviewState()
    {
        if (DiagnosticsTextBox == null || IncludeDiagnosticsCheckBox == null)
            return;

        bool include = IncludeDiagnosticsCheckBox.IsChecked == true;
        DiagnosticsTextBox.IsEnabled = include;
        DiagnosticsTextBox.Opacity = include ? 1.0 : 0.45;
    }

    private string BuildReportFromInputs()
    {
        bool isBug = BugRadio.IsChecked == true;
        bool includeDiag = IncludeDiagnosticsCheckBox.IsChecked == true;
        return DiagnosticsService.BuildFullReportText(
            isBug,
            DescriptionTextBox.Text,
            DiagnosticsTextBox.Text,
            includeDiag);
    }

    private void ShowStatus(string message)
    {
        StatusText.Text = message;
        StatusText.Visibility = Visibility.Visible;
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        string report = BuildReportFromInputs();
        Clipboard.SetText(report);
        ShowStatus(LocalizationService.Get("Str_FeedbackCopied"));
    }

    private void OnExportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = LocalizationService.Get("Str_FeedbackExport"),
            Filter = "Text / Log files (*.txt;*.log)|*.txt;*.log|All files (*.*)|*.*",
            DefaultExt = ".txt",
            FileName = $"LoLFocusGuard-diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        string report = BuildReportFromInputs();
        File.WriteAllText(dialog.FileName, report, Encoding.UTF8);
        ShowStatus(LocalizationService.Format("Str_FeedbackExported", Path.GetFileName(dialog.FileName)));
    }

    private void OnOpenGitHubClick(object sender, RoutedEventArgs e)
    {
        bool isBug = BugRadio.IsChecked == true;
        bool includeDiag = IncludeDiagnosticsCheckBox.IsChecked == true;

        string url = DiagnosticsService.BuildGitHubIssueUrl(
            isBug,
            DescriptionTextBox.Text,
            DiagnosticsTextBox.Text,
            includeDiag,
            out bool truncatedForClipboard);

        if (truncatedForClipboard && includeDiag && !string.IsNullOrWhiteSpace(DiagnosticsTextBox.Text))
        {
            Clipboard.SetText(DiagnosticsService.SanitizeText(DiagnosticsTextBox.Text.Trim()));
            ShowStatus(LocalizationService.Get("Str_FeedbackCopiedForGitHub"));
        }

        UpdateCheckService.OpenUrlInBrowser(url);
    }
}
