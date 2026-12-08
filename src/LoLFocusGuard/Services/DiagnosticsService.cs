using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public static class DiagnosticsService
{
    private const string RepoIssueNewUrl = "https://github.com/imAdog231/LoL-Focus-Guard/issues/new";
    private const int MaxGitHubUrlLength = 3800;

    public static string BuildDiagnosticsReport(
        AppSettings settings,
        bool isAdminMode,
        bool lolDetected,
        bool lcuConnected,
        string? lcuPhase,
        IReadOnlyList<LogEntry> logs)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== LoL Focus Guard Diagnostics ===");
        sb.AppendLine($"Generated (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"App Version    : {AppChannelService.GetDisplayVersion(UpdateCheckService.GetCurrentVersionString())}");
        sb.AppendLine($"Channel        : {AppChannelService.ChannelName}");
        sb.AppendLine($"Feature Flags  : {(FeatureFlags.GetActiveFlags().Count == 0 ? "None" : string.Join(", ", FeatureFlags.GetActiveFlags()))}");
        sb.AppendLine($"Run Mode       : {(isAdminMode ? "Admin" : "Standard")}");
        sb.AppendLine($"Language       : {LocalizationService.CurrentLanguage}");
        sb.AppendLine($"Theme          : {settings.Theme}");
        sb.AppendLine();
        sb.AppendLine("--- Environment ---");
        sb.AppendLine($"OS             : {RuntimeInformation.OSDescription} (Build {Environment.OSVersion.Version})");
        sb.AppendLine($".NET Runtime   : {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"Architecture   : {RuntimeInformation.ProcessArchitecture}");
        sb.AppendLine();
        sb.AppendLine("--- LoL & LCU State ---");
        sb.AppendLine($"LoL Client     : {(lolDetected ? "Detected" : "Not detected")}");
        sb.AppendLine($"LCU API        : {(lcuConnected ? "Connected" : "Disconnected")}");
        sb.AppendLine($"Gameflow Phase : {(string.IsNullOrWhiteSpace(lcuPhase) ? "None" : lcuPhase)}");
        sb.AppendLine();
        sb.AppendLine("--- Settings Summary (Non-Sensitive) ---");
        sb.AppendLine($"FocusGuardEnabled              : {settings.FocusGuardEnabled}");
        sb.AppendLine($"AutoAcceptEnabled              : {settings.AutoAcceptEnabled} (Delay={settings.AutoAcceptDelaySeconds}s)");
        sb.AppendLine($"PostGameExemptionEnabled       : {settings.PostGameExemptionEnabled} (Duration={settings.PostGameExemptionDurationSeconds}s)");
        sb.AppendLine($"MinimizeToTrayOnClose          : {settings.MinimizeToTrayOnClose}");
        sb.AppendLine($"StartWithWindowsEnabled        : {settings.StartWithWindowsEnabled}");
        sb.AppendLine($"AutoLaunchWithLolEnabled       : {settings.AutoLaunchWithLolEnabled}");
        sb.AppendLine($"AramBenchSniperEnabled         : {settings.AramBenchSniperEnabled} (WishlistCount={settings.AramWishlistChampionIds.Count})");
        sb.AppendLine($"AramAutoSummonerSpellsEnabled  : {settings.AramAutoSummonerSpellsEnabled} (Default={settings.AramDefaultSpellEnabled} [{settings.AramDefaultSpell1Id}/{settings.AramDefaultSpell2Id}], RuleCount={settings.AramChampionSpellRules.Count})");
        sb.AppendLine($"AutoBanEnabled                 : {settings.AutoBanEnabled} (BanCount={settings.AutoBanChampionIds.Count})");
        sb.AppendLine($"AutoHoverEnabled               : {settings.AutoHoverEnabled} (HoverCount={settings.AutoHoverChampionIds.Count}, AutoLock={settings.AutoLockInEnabled})");
        sb.AppendLine($"AutoSummonerSpellsEnabled      : {settings.AutoSummonerSpellsEnabled} (RuleCount={settings.ChampionSpellRules.Count})");
        sb.AppendLine($"QuickChatEnabled               : {settings.QuickChatEnabled} (RuleCount={settings.QuickChatRules.Count})");
        sb.AppendLine();
        sb.AppendLine("--- Recent Event Log (Last 40) ---");

        if (logs.Count == 0)
        {
            sb.AppendLine("(No log entries)");
        }
        else
        {
            foreach (var entry in logs.TakeLast(40))
            {
                sb.AppendLine($"[{entry.TimeText}] [{entry.Tag}] {entry.Message}");
            }
        }

        return SanitizeText(sb.ToString().TrimEnd());
    }

    public static string SanitizeText(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        var result = input;

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
        {
            result = Regex.Replace(
                result,
                Regex.Escape(userProfile),
                "%USERPROFILE%",
                RegexOptions.IgnoreCase);
        }

        result = Regex.Replace(
            result,
            @"([A-Za-z]:\\Users\\)([^\\/\r\n]+)",
            "$1<USER>",
            RegexOptions.IgnoreCase);

        var userName = Environment.UserName;
        if (!string.IsNullOrWhiteSpace(userName) && userName.Length >= 2)
        {
            result = Regex.Replace(
                result,
                Regex.Escape(userName),
                "<USER>",
                RegexOptions.IgnoreCase);
        }

        var machineName = Environment.MachineName;
        if (!string.IsNullOrWhiteSpace(machineName) && machineName.Length >= 2)
        {
            result = Regex.Replace(
                result,
                Regex.Escape(machineName),
                "<PC>",
                RegexOptions.IgnoreCase);
        }

        return result;
    }

    public static string BuildEnvironmentHeader(bool isAdminMode)
    {
        string version = AppChannelService.GetDisplayVersion(UpdateCheckService.GetCurrentVersionString());
        string channel = AppChannelService.ChannelName;
        string edition = isAdminMode ? "Admin" : "Standard";
        string language = LocalizationService.CurrentLanguage;

        return $"- **Channel**: `{channel}`\n" +
               $"- **Version**: `{version}`\n" +
               $"- **Edition**: `{edition}`\n" +
               $"- **Language**: `{language}`";
    }

    public static string BuildFullReportText(
        bool isBugReport,
        string? description,
        string? diagnosticsText,
        bool includeDiagnostics,
        bool isAdminMode = false)
    {
        var sb = new StringBuilder();
        sb.AppendLine(isBugReport ? "## Bug Report" : "## Feature Request");
        sb.AppendLine();
        sb.AppendLine("### Environment");
        sb.AppendLine(BuildEnvironmentHeader(isAdminMode));
        sb.AppendLine();
        sb.AppendLine("### Description");
        sb.AppendLine(string.IsNullOrWhiteSpace(description)
            ? "(Please describe the issue or suggestion here)"
            : SanitizeText(description.Trim()));

        if (includeDiagnostics && !string.IsNullOrWhiteSpace(diagnosticsText))
        {
            sb.AppendLine();
            sb.AppendLine("### System & Event Diagnostics");
            sb.AppendLine("```text");
            sb.AppendLine(SanitizeText(diagnosticsText.Trim()));
            sb.AppendLine("```");
        }

        return sb.ToString().TrimEnd();
    }

    public static string BuildGitHubIssueUrl(
        bool isBugReport,
        string? description,
        string? diagnosticsText,
        bool includeDiagnostics,
        out bool truncatedForClipboard,
        bool isAdminMode = false)
    {
        truncatedForClipboard = false;

        var firstLine = (description ?? string.Empty)
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?.Trim() ?? string.Empty;
        firstLine = SanitizeText(firstLine);
        if (firstLine.Length > 70)
            firstLine = firstLine[..67] + "...";

        var titlePrefix = isBugReport ? "[Bug]: " : "[Feature]: ";
        var title = string.IsNullOrWhiteSpace(firstLine)
            ? (isBugReport ? "[Bug]: Describe issue here" : "[Feature]: Describe suggestion here")
            : titlePrefix + firstLine;

        var label = isBugReport ? "bug" : "enhancement";
        var fullBody = BuildFullReportText(isBugReport, description, diagnosticsText, includeDiagnostics, isAdminMode);
        var fullUrl = ComposeIssueUrl(title, label, fullBody);

        if (fullUrl.Length <= MaxGitHubUrlLength || !includeDiagnostics || string.IsNullOrWhiteSpace(diagnosticsText))
            return fullUrl;

        truncatedForClipboard = true;
        var placeholderBody = BuildFullReportText(
            isBugReport,
            description,
            "Diagnostics copied to clipboard — press Ctrl+V here to paste.",
            includeDiagnostics: true,
            isAdminMode);

        return ComposeIssueUrl(title, label, placeholderBody);
    }

    private static string ComposeIssueUrl(string title, string label, string body)
    {
        return $"{RepoIssueNewUrl}?title={Uri.EscapeDataString(title)}&labels={Uri.EscapeDataString(label)}&body={Uri.EscapeDataString(body)}";
    }
}
