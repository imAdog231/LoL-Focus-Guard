using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public enum UpdatePackageType
{
    SetupExe,
    Zip
}

public sealed class UpdateCheckResult
{
    public bool Success { get; init; }
    public bool UpdateAvailable { get; init; }
    public string Channel { get; init; } = AppChannelService.ChannelName;
    public UpdatePackageType PackageType { get; init; } = UpdatePackageType.SetupExe;
    public string CurrentVersion { get; init; } = "1.0.0";
    public string LatestVersion { get; init; } = string.Empty;
    public string ReleaseUrl { get; init; } = "https://github.com/imAdog231/LoL-Focus-Guard/releases/latest";
    public string SetupDownloadUrl { get; init; } = "https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe";
    public string? ChecksumsDownloadUrl { get; init; }
    public string? ExpectedSha256 { get; init; }
    public string? PackageFileName { get; init; }
    public string ReleaseNotes { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, string> LocalizedReleaseNotes { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<string> EnabledFeatures { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ChannelHighlights { get; init; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, IReadOnlyList<string>> LocalizedChannelHighlights { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<string> NewlyUnlockedFeatures { get; init; } = Array.Empty<string>();
}

public sealed class UpdateDownloadResult
{
    public bool Success { get; init; }
    public bool IsHashMismatch { get; init; }
    public string? InstallerPath { get; init; }
    public string? StagedDirectoryPath { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed class UpdateCheckService
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/imAdog231/LoL-Focus-Guard/releases/latest";
    private const string ReleasesListApiUrl = "https://api.github.com/repos/imAdog231/LoL-Focus-Guard/releases?per_page=25";
    private const string ChannelManifestBaseUrl = "https://raw.githubusercontent.com/imAdog231/LoL-Focus-Guard/main/channels";

    private sealed class ChannelManifestDto
    {
        public string? Channel { get; set; }
        public string? Version { get; set; }
        public string? Tag { get; set; }
        public string? ReleaseUrl { get; set; }
        public string? ZipDownloadUrl { get; set; }
        public string? Sha256 { get; set; }
        public JsonElement? ReleaseNotes { get; set; }
        public Dictionary<string, string>? ReleaseNotesI18n { get; set; }
        public List<string>? EnabledFeatures { get; set; }
        public JsonElement? ChannelHighlights { get; set; }
        public Dictionary<string, List<string>>? ChannelHighlightsI18n { get; set; }
    }

    public event Action<LogEntry>? LogEmitted;

    public static string GetCurrentVersionString()
    {
        Version? v = Assembly.GetExecutingAssembly().GetName().Version;
        if (v == null) return "1.0.0";
        return $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
    }

    public async Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken ct = default)
    {
        string currentStr = GetCurrentVersionString();

        if (AppChannelService.IsPreReleaseChannel)
        {
            return await CheckPreReleaseUpdateAsync(currentStr, AppChannelService.ChannelName, ct);
        }

        return await CheckStableUpdateAsync(currentStr, ct);
    }

    private async Task<UpdateCheckResult> CheckStableUpdateAsync(string currentStr, CancellationToken ct)
    {
        try
        {
            using HttpClient client = CreateGitHubClient(TimeSpan.FromSeconds(6));
            using HttpResponseMessage resp = await client.GetAsync(ReleasesListApiUrl, ct);
            if (!resp.IsSuccessStatusCode)
            {
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Info,
                    LocalizationService.Format("Log_UpdateCheckError", $"HTTP {(int)resp.StatusCode}")));
                return new UpdateCheckResult { Success = false, CurrentVersion = currentStr };
            }

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);

            UpdateCheckResult? bestCandidate = null;
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement rel in doc.RootElement.EnumerateArray())
                {
                    bool draft = rel.TryGetProperty("draft", out JsonElement dEl) && dEl.GetBoolean();
                    bool isPrerelease = rel.TryGetProperty("prerelease", out JsonElement preEl) && preEl.GetBoolean();
                    string rawTag = rel.TryGetProperty("tag_name", out JsonElement tagEl)
                        ? tagEl.GetString() ?? string.Empty
                        : string.Empty;

                    if (draft || isPrerelease || IsPreReleaseTag(rawTag))
                        continue;

                    string candidateVer = rawTag.Trim().TrimStart('v', 'V');
                    if (string.IsNullOrWhiteSpace(candidateVer))
                        continue;

                    if (bestCandidate != null && !IsNewerVersion(candidateVer, bestCandidate.LatestVersion))
                        continue;

                    string releaseUrl = rel.TryGetProperty("html_url", out JsonElement urlEl) &&
                                        !string.IsNullOrWhiteSpace(urlEl.GetString())
                        ? urlEl.GetString()!
                        : "https://github.com/imAdog231/LoL-Focus-Guard/releases/latest";

                    string releaseNotes = rel.TryGetProperty("body", out JsonElement bodyEl)
                        ? (bodyEl.GetString() ?? string.Empty).Trim()
                        : string.Empty;

                    string setupUrl = $"https://github.com/imAdog231/LoL-Focus-Guard/releases/download/{rawTag}/LoL-Focus-Guard-Setup.exe";
                    string? portableZipUrl = null;
                    string? portableZipName = null;
                    string? checksumsUrl = null;
                    if (rel.TryGetProperty("assets", out JsonElement assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement asset in assetsEl.EnumerateArray())
                        {
                            string assetName = asset.TryGetProperty("name", out JsonElement nameEl)
                                ? nameEl.GetString() ?? string.Empty
                                : string.Empty;
                            string? dl = asset.TryGetProperty("browser_download_url", out JsonElement dlEl)
                                ? dlEl.GetString()
                                : null;

                            if (assetName.Equals("LoL-Focus-Guard-Setup.exe", StringComparison.OrdinalIgnoreCase) &&
                                !string.IsNullOrWhiteSpace(dl))
                            {
                                setupUrl = dl;
                            }
                            else if (assetName.EndsWith("-Portable.zip", StringComparison.OrdinalIgnoreCase) &&
                                     !string.IsNullOrWhiteSpace(dl))
                            {
                                portableZipUrl = dl;
                                portableZipName = assetName;
                            }
                            else if (assetName.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase) &&
                                     !string.IsNullOrWhiteSpace(dl))
                            {
                                checksumsUrl = dl;
                            }
                        }
                    }

                    bool preferPortableZip = IsPortableInstall() && !string.IsNullOrWhiteSpace(portableZipUrl);
                    bool isNewer = IsNewerVersion(candidateVer, currentStr);
                    bestCandidate = new UpdateCheckResult
                    {
                        Success = true,
                        UpdateAvailable = isNewer,
                        Channel = "stable",
                        PackageType = preferPortableZip ? UpdatePackageType.Zip : UpdatePackageType.SetupExe,
                        CurrentVersion = currentStr,
                        LatestVersion = candidateVer,
                        ReleaseUrl = releaseUrl,
                        SetupDownloadUrl = preferPortableZip ? portableZipUrl! : setupUrl,
                        ChecksumsDownloadUrl = checksumsUrl,
                        PackageFileName = preferPortableZip ? portableZipName : "LoL-Focus-Guard-Setup.exe",
                        ReleaseNotes = releaseNotes
                    };
                }
            }

            if (bestCandidate != null)
            {
                LogUpdateCheckOutcome(bestCandidate.UpdateAvailable, bestCandidate.LatestVersion, currentStr);
                return bestCandidate;
            }

            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_UpdateUpToDate", currentStr)));
            return new UpdateCheckResult
            {
                Success = true,
                UpdateAvailable = false,
                Channel = "stable",
                PackageType = UpdatePackageType.SetupExe,
                CurrentVersion = currentStr,
                LatestVersion = currentStr
            };
        }
        catch (Exception ex)
        {
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_UpdateCheckError", ex.Message)));
            return new UpdateCheckResult { Success = false, CurrentVersion = currentStr };
        }
    }

    private async Task<UpdateCheckResult> CheckPreReleaseUpdateAsync(string currentStr, string channelName, CancellationToken ct)
    {
        string displayCurrent = $"{currentStr}-{channelName}";
        string channelAssetLabel = string.Equals(channelName, "dev", StringComparison.OrdinalIgnoreCase) ? "Dev" : "Beta";
        IReadOnlyList<string> manifestFeatures = Array.Empty<string>();
        IReadOnlyList<string> manifestHighlights = Array.Empty<string>();
        IReadOnlyDictionary<string, string> manifestLocalizedNotes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyDictionary<string, IReadOnlyList<string>> manifestLocalizedHighlights = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        UpdateCheckResult? bestCandidate = null;

        try
        {
            string manifestUrl = string.IsNullOrWhiteSpace(AppChannelService.ManifestUrlOverride)
                ? $"{ChannelManifestBaseUrl}/{channelName}.json"
                : AppChannelService.ManifestUrlOverride!;

            using HttpClient client = CreateGitHubClient(TimeSpan.FromSeconds(6));

            // 1. Read channels/<channel>.json for enabledFeatures, channelHighlights, and optional direct zip candidate
            try
            {
                using HttpResponseMessage manifestResp = await client.GetAsync(manifestUrl, ct);
                if (manifestResp.IsSuccessStatusCode)
                {
                    string manifestJson = await manifestResp.Content.ReadAsStringAsync(ct);
                    ChannelManifestDto? manifest = JsonSerializer.Deserialize<ChannelManifestDto>(
                        manifestJson,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (manifest != null)
                    {
                        manifestFeatures = NormalizeFeatureList(manifest.EnabledFeatures);
                        manifestLocalizedNotes = ParseLocalizedReleaseNotes(manifest, out string manifestDefaultNotes);
                        manifestLocalizedHighlights = ParseLocalizedHighlights(manifest, out manifestHighlights);

                        string candidateVer = !string.IsNullOrWhiteSpace(manifest.Tag)
                            ? manifest.Tag.Trim().TrimStart('v', 'V')
                            : (manifest.Version ?? string.Empty).Trim().TrimStart('v', 'V');

                        if (!string.IsNullOrWhiteSpace(manifest.ZipDownloadUrl) &&
                            !string.IsNullOrWhiteSpace(candidateVer))
                        {
                            bool isNewer = IsNewerVersion(candidateVer, displayCurrent);
                            bestCandidate = new UpdateCheckResult
                            {
                                Success = true,
                                UpdateAvailable = isNewer,
                                Channel = channelName,
                                PackageType = UpdatePackageType.Zip,
                                CurrentVersion = displayCurrent,
                                LatestVersion = candidateVer,
                                ReleaseUrl = string.IsNullOrWhiteSpace(manifest.ReleaseUrl)
                                    ? "https://github.com/imAdog231/LoL-Focus-Guard/releases"
                                    : manifest.ReleaseUrl!,
                                SetupDownloadUrl = manifest.ZipDownloadUrl.Trim(),
                                ExpectedSha256 = string.IsNullOrWhiteSpace(manifest.Sha256)
                                    ? null
                                    : manifest.Sha256.Trim(),
                                PackageFileName = ExtractFileNameFromUrl(manifest.ZipDownloadUrl),
                                ReleaseNotes = manifestDefaultNotes,
                                LocalizedReleaseNotes = manifestLocalizedNotes,
                                EnabledFeatures = manifestFeatures,
                                ChannelHighlights = manifestHighlights,
                                LocalizedChannelHighlights = manifestLocalizedHighlights,
                                NewlyUnlockedFeatures = ComputeNewlyUnlockedFeatures(manifestFeatures)
                            };
                        }
                    }
                }
            }
            catch
            {
                // Fall back to GitHub /releases API if manifest is unreachable or incomplete
            }

            // 2. Query GitHub /releases and pick the highest eligible version for this channel
            //    beta: -beta releases OR newer stable releases
            //    dev : -dev releases OR newer -beta / stable releases
            using HttpResponseMessage relResp = await client.GetAsync(ReleasesListApiUrl, ct);
            if (relResp.IsSuccessStatusCode)
            {
                string relJson = await relResp.Content.ReadAsStringAsync(ct);
                using JsonDocument doc = JsonDocument.Parse(relJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement rel in doc.RootElement.EnumerateArray())
                    {
                        bool draft = rel.TryGetProperty("draft", out JsonElement dEl) && dEl.GetBoolean();
                        bool prerelease = rel.TryGetProperty("prerelease", out JsonElement pEl) && pEl.GetBoolean();
                        string rawTag = rel.TryGetProperty("tag_name", out JsonElement tEl)
                            ? tEl.GetString() ?? string.Empty
                            : string.Empty;

                        if (draft || !IsReleaseEligibleForChannel(channelName, prerelease, rawTag))
                            continue;

                        string latestStr = rawTag.Trim().TrimStart('v', 'V');
                        if (string.IsNullOrWhiteSpace(latestStr))
                            continue;

                        if (bestCandidate != null && !IsNewerVersion(latestStr, bestCandidate.LatestVersion))
                            continue;

                        string releaseUrl = rel.TryGetProperty("html_url", out JsonElement urlEl) &&
                                            !string.IsNullOrWhiteSpace(urlEl.GetString())
                            ? urlEl.GetString()!
                            : "https://github.com/imAdog231/LoL-Focus-Guard/releases";
                        string releaseNotes = rel.TryGetProperty("body", out JsonElement bodyEl)
                            ? (bodyEl.GetString() ?? string.Empty).Trim()
                            : string.Empty;

                        (string? zipUrl, string? zipName, string? checksumsUrl) = FindChannelReleaseAssets(rel, channelAssetLabel);
                        if (string.IsNullOrWhiteSpace(zipUrl))
                            continue;

                        IReadOnlyList<string> releaseFeatures = manifestFeatures.Count > 0
                            ? manifestFeatures
                            : ParseFeaturesFromReleaseBody(releaseNotes);
                        IReadOnlyList<string> highlights = manifestHighlights.Count > 0
                            ? manifestHighlights
                            : ParseHighlightsFromReleaseBody(releaseNotes);

                        bool isNewer = IsNewerVersion(latestStr, displayCurrent);
                        bestCandidate = new UpdateCheckResult
                        {
                            Success = true,
                            UpdateAvailable = isNewer,
                            Channel = channelName,
                            PackageType = UpdatePackageType.Zip,
                            CurrentVersion = displayCurrent,
                            LatestVersion = latestStr,
                            ReleaseUrl = releaseUrl,
                            SetupDownloadUrl = zipUrl,
                            ChecksumsDownloadUrl = checksumsUrl,
                            PackageFileName = zipName,
                            ReleaseNotes = releaseNotes,
                            LocalizedReleaseNotes = manifestLocalizedNotes,
                            EnabledFeatures = releaseFeatures,
                            ChannelHighlights = highlights,
                            LocalizedChannelHighlights = manifestLocalizedHighlights,
                            NewlyUnlockedFeatures = ComputeNewlyUnlockedFeatures(releaseFeatures)
                        };
                    }
                }
            }
            else if (bestCandidate == null && manifestFeatures.Count == 0)
            {
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Info,
                    LocalizationService.Format("Log_UpdateCheckError", $"HTTP {(int)relResp.StatusCode}")));
                return new UpdateCheckResult { Success = false, Channel = channelName, CurrentVersion = displayCurrent };
            }

            if (bestCandidate != null)
            {
                LogUpdateCheckOutcome(bestCandidate.UpdateAvailable, bestCandidate.LatestVersion, displayCurrent);
                return bestCandidate;
            }

            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_UpdateUpToDate", displayCurrent)));
            return new UpdateCheckResult
            {
                Success = true,
                UpdateAvailable = false,
                Channel = channelName,
                PackageType = UpdatePackageType.Zip,
                CurrentVersion = displayCurrent,
                LatestVersion = displayCurrent,
                LocalizedReleaseNotes = manifestLocalizedNotes,
                EnabledFeatures = manifestFeatures,
                ChannelHighlights = manifestHighlights,
                LocalizedChannelHighlights = manifestLocalizedHighlights
            };
        }
        catch (Exception ex)
        {
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_UpdateCheckError", ex.Message)));
            return new UpdateCheckResult { Success = false, Channel = channelName, CurrentVersion = displayCurrent };
        }
    }

    internal static bool IsPreReleaseTag(string? rawTag)
    {
        if (string.IsNullOrWhiteSpace(rawTag)) return false;
        return rawTag.Contains("-beta", StringComparison.OrdinalIgnoreCase) ||
               rawTag.Contains("-dev", StringComparison.OrdinalIgnoreCase) ||
               rawTag.Contains("-friend", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsReleaseEligibleForChannel(string channelName, bool isPrerelease, string? rawTag)
    {
        string tag = rawTag ?? string.Empty;
        bool isBetaTag = tag.Contains("-beta", StringComparison.OrdinalIgnoreCase) ||
                         tag.Contains("-friend", StringComparison.OrdinalIgnoreCase);
        bool isDevTag = tag.Contains("-dev", StringComparison.OrdinalIgnoreCase);
        bool isStableRelease = !isPrerelease && !isBetaTag && !isDevTag;

        if (string.Equals(channelName, "dev", StringComparison.OrdinalIgnoreCase))
        {
            return isDevTag || isBetaTag || isStableRelease;
        }

        if (string.Equals(channelName, "beta", StringComparison.OrdinalIgnoreCase))
        {
            return isBetaTag || isStableRelease;
        }

        return isStableRelease;
    }

    private void LogUpdateCheckOutcome(bool isNewer, string latestStr, string currentStr)
    {
        if (isNewer)
        {
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_UpdateFound", latestStr, currentStr)));
        }
        else
        {
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_UpdateUpToDate", currentStr)));
        }
    }

    private static HttpClient CreateGitHubClient(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LoL-Focus-Guard");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private static (string? zipUrl, string? zipName, string? checksumsUrl) FindChannelReleaseAssets(JsonElement rel, string channelAssetLabel)
    {
        string? fallbackZipUrl = null;
        string? fallbackZipName = null;
        string? preferredZipUrl = null;
        string? preferredZipName = null;
        string? checksumsUrl = null;

        if (!rel.TryGetProperty("assets", out JsonElement assetsEl) || assetsEl.ValueKind != JsonValueKind.Array)
            return (null, null, null);

        foreach (JsonElement asset in assetsEl.EnumerateArray())
        {
            string name = asset.TryGetProperty("name", out JsonElement nameEl)
                ? nameEl.GetString() ?? string.Empty
                : string.Empty;
            string? dl = asset.TryGetProperty("browser_download_url", out JsonElement dlEl)
                ? dlEl.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(dl)) continue;

            if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                if (fallbackZipUrl == null)
                {
                    fallbackZipUrl = dl;
                    fallbackZipName = name;
                }

                if (name.Contains(channelAssetLabel, StringComparison.OrdinalIgnoreCase))
                {
                    preferredZipUrl = dl;
                    preferredZipName = name;
                }
            }
            else if (name.Contains("SHA256SUMS", StringComparison.OrdinalIgnoreCase) &&
                     name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            {
                checksumsUrl = dl;
            }
        }

        return (preferredZipUrl ?? fallbackZipUrl, preferredZipName ?? fallbackZipName, checksumsUrl);
    }

    private static IReadOnlyList<string> NormalizeFeatureList(IEnumerable<string>? items)
    {
        if (items == null) return Array.Empty<string>();
        return items
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IReadOnlyList<string> ParseFeaturesFromReleaseBody(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return Array.Empty<string>();
        Match m = Regex.Match(body, @"enabledFeatures\s*:\s*([^\r\n>]+)", RegexOptions.IgnoreCase);
        if (!m.Success) return Array.Empty<string>();

        return m.Groups[1].Value
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static string ResolveLocalizedReleaseNotes(UpdateCheckResult update, string? languageCode = null)
    {
        if (update == null) return string.Empty;
        string lang = LocalizationService.NormalizeLanguage(languageCode ?? LocalizationService.CurrentLanguage);

        if (TryLookupLocale(update.LocalizedReleaseNotes, lang, out string? localized) &&
            !string.IsNullOrWhiteSpace(localized))
        {
            return FormatReleaseNotesForDisplay(localized);
        }

        string? block = ExtractLanguageTaggedBlock(update.ReleaseNotes, lang);
        if (!string.IsNullOrWhiteSpace(block))
        {
            return FormatReleaseNotesForDisplay(block);
        }

        if (TryLookupLocale(update.LocalizedReleaseNotes, "en-US", out string? enNotes) &&
            !string.IsNullOrWhiteSpace(enNotes))
        {
            return FormatReleaseNotesForDisplay(enNotes);
        }

        string? enBlock = ExtractLanguageTaggedBlock(update.ReleaseNotes, "en-US");
        if (!string.IsNullOrWhiteSpace(enBlock))
        {
            return FormatReleaseNotesForDisplay(enBlock);
        }

        return FormatReleaseNotesForDisplay(update.ReleaseNotes);
    }

    public static IReadOnlyList<string> ResolveLocalizedHighlights(UpdateCheckResult update, string? languageCode = null)
    {
        if (update == null) return Array.Empty<string>();
        string lang = LocalizationService.NormalizeLanguage(languageCode ?? LocalizationService.CurrentLanguage);

        if (TryLookupLocale(update.LocalizedChannelHighlights, lang, out IReadOnlyList<string>? localized) &&
            localized is { Count: > 0 })
        {
            return NormalizeHighlightList(localized);
        }

        if (TryLookupLocale(update.LocalizedChannelHighlights, "en-US", out IReadOnlyList<string>? fallback) &&
            fallback is { Count: > 0 })
        {
            return NormalizeHighlightList(fallback);
        }

        return NormalizeHighlightList(update.ChannelHighlights);
    }

    private static bool TryLookupLocale<T>(IReadOnlyDictionary<string, T>? dict, string lang, out T? value)
    {
        value = default;
        if (dict == null || dict.Count == 0) return false;
        if (dict.TryGetValue(lang, out value)) return true;

        string prefix = lang.Split('-')[0];
        foreach (var kv in dict)
        {
            if (kv.Key.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kv.Key, prefix, StringComparison.OrdinalIgnoreCase))
            {
                value = kv.Value;
                return true;
            }
        }
        return false;
    }

    private static string? ExtractLanguageTaggedBlock(string? body, string lang)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;

        string escaped = Regex.Escape(lang);
        Match tagMatch = Regex.Match(
            body,
            $@"<!--\s*lang:{escaped}\s*-->(.*?)<!--\s*/lang\s*-->",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (tagMatch.Success)
            return tagMatch.Groups[1].Value.Trim();

        Match sectionMatch = Regex.Match(
            body,
            $@"^#{{1,3}}\s*\[{escaped}\][^\r\n]*\r?\n(.*?)(?=^#{{1,3}}\s*\[|\z)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Multiline);
        if (sectionMatch.Success)
            return sectionMatch.Groups[1].Value.Trim();

        return null;
    }

    internal static string FormatReleaseNotesForDisplay(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

        string text = raw.Replace("\r\n", "\n");
        int verifyIdx = text.IndexOf("## Verification", StringComparison.OrdinalIgnoreCase);
        if (verifyIdx >= 0)
        {
            text = text[..verifyIdx];
        }

        var lines = new List<string>();
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.TrimEnd();
            if (line.TrimStart().StartsWith("**Full Changelog**:", StringComparison.OrdinalIgnoreCase))
                continue;
            if (IsDevOnlyHighlight(line))
                continue;

            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("### ", StringComparison.Ordinal))
                line = trimmed[4..];
            else if (trimmed.StartsWith("## ", StringComparison.Ordinal))
                line = trimmed[3..];
            else if (trimmed.StartsWith("# ", StringComparison.Ordinal))
                line = trimmed[2..];
            else if (trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal))
                line = "• " + trimmed[2..];

            line = line.Replace("**", string.Empty).Replace("`", string.Empty);
            lines.Add(line);
        }

        string joined = string.Join("\n", lines);
        joined = Regex.Replace(joined, @"\n{3,}", "\n\n");
        return joined.Trim();
    }

    private static IReadOnlyDictionary<string, string> ParseLocalizedReleaseNotes(
        ChannelManifestDto manifest,
        out string defaultNotes)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string plain = string.Empty;

        if (manifest.ReleaseNotes.HasValue)
        {
            JsonElement el = manifest.ReleaseNotes.Value;
            if (el.ValueKind == JsonValueKind.String)
            {
                plain = (el.GetString() ?? string.Empty).Trim();
            }
            else if (el.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in el.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        string val = (prop.Value.GetString() ?? string.Empty).Trim();
                        if (!string.IsNullOrWhiteSpace(val) && !IsDevOnlyHighlight(val))
                        {
                            map[prop.Name] = val;
                        }
                    }
                }
            }
        }

        if (manifest.ReleaseNotesI18n != null)
        {
            foreach (var kv in manifest.ReleaseNotesI18n)
            {
                string val = (kv.Value ?? string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(val) && !IsDevOnlyHighlight(val))
                {
                    map[kv.Key] = val;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(plain))
            defaultNotes = plain;
        else if (map.TryGetValue("en-US", out string? en))
            defaultNotes = en;
        else
            defaultNotes = map.Values.FirstOrDefault() ?? string.Empty;

        return map;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ParseLocalizedHighlights(
        ChannelManifestDto manifest,
        out IReadOnlyList<string> defaultHighlights)
    {
        var map = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<string> plain = Array.Empty<string>();

        if (manifest.ChannelHighlights.HasValue)
        {
            JsonElement el = manifest.ChannelHighlights.Value;
            if (el.ValueKind == JsonValueKind.Array)
            {
                var list = new List<string>();
                foreach (JsonElement item in el.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        string? s = item.GetString();
                        if (!string.IsNullOrWhiteSpace(s)) list.Add(s);
                    }
                }
                plain = NormalizeHighlightList(list);
            }
            else if (el.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in el.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        var list = new List<string>();
                        foreach (JsonElement item in prop.Value.EnumerateArray())
                        {
                            if (item.ValueKind == JsonValueKind.String)
                            {
                                string? s = item.GetString();
                                if (!string.IsNullOrWhiteSpace(s)) list.Add(s);
                            }
                        }
                        IReadOnlyList<string> norm = NormalizeHighlightList(list);
                        if (norm.Count > 0) map[prop.Name] = norm;
                    }
                }
            }
        }

        if (manifest.ChannelHighlightsI18n != null)
        {
            foreach (var kv in manifest.ChannelHighlightsI18n)
            {
                IReadOnlyList<string> norm = NormalizeHighlightList(kv.Value);
                if (norm.Count > 0) map[kv.Key] = norm;
            }
        }

        if (plain.Count > 0)
            defaultHighlights = plain;
        else if (map.TryGetValue("en-US", out IReadOnlyList<string>? en))
            defaultHighlights = en;
        else
            defaultHighlights = map.Values.FirstOrDefault() ?? Array.Empty<string>();

        return map;
    }

    private static bool IsDevOnlyHighlight(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        return text.Contains("(Dev only)", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("dev-only", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("dev.sandbox", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("dev.channel-matrix", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("dev.auto-transfer-owner", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("Channel Feature Matrix", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("Auto Transfer", StringComparison.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<string> NormalizeHighlightList(IEnumerable<string>? items)
    {
        if (items == null) return Array.Empty<string>();
        return items
            .Where(s => !string.IsNullOrWhiteSpace(s) && !IsDevOnlyHighlight(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IReadOnlyList<string> ParseHighlightsFromReleaseBody(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return Array.Empty<string>();
        Match m = Regex.Match(body, @"channelHighlights\s*:\s*([^\r\n>]+)", RegexOptions.IgnoreCase);
        if (!m.Success) return Array.Empty<string>();

        return m.Groups[1].Value
            .Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s) && !IsDevOnlyHighlight(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IReadOnlyList<string> ComputeNewlyUnlockedFeatures(IReadOnlyList<string> remoteFeatures)
    {
        if (remoteFeatures == null || remoteFeatures.Count == 0)
            return Array.Empty<string>();

        var active = new HashSet<string>(FeatureFlags.GetActiveFlags(), StringComparer.OrdinalIgnoreCase);
        var matrixLookup = FeatureFlags.GetFeatureMatrix()
            .ToDictionary(e => e.Key, e => e, StringComparer.OrdinalIgnoreCase);

        var newlyUnlocked = new List<string>();
        foreach (string flag in remoteFeatures)
        {
            if (flag.StartsWith("dev.", StringComparison.OrdinalIgnoreCase))
                continue;

            if (matrixLookup.TryGetValue(flag, out FeatureMatrixEntry? entry) &&
                entry.MinimumChannel >= AppChannel.Dev)
                continue;

            if (active.Contains(flag))
                continue;

            string display = entry != null
                ? LocalizationService.Get(entry.NameResourceKey)
                : flag;
            newlyUnlocked.Add(display);
        }

        return newlyUnlocked;
    }

    private static string ExtractFileNameFromUrl(string url)
    {
        try
        {
            var uri = new Uri(url);
            string name = Path.GetFileName(uri.LocalPath);
            return string.IsNullOrWhiteSpace(name) ? "update.zip" : name;
        }
        catch
        {
            return "update.zip";
        }
    }

    internal static bool IsNewerVersion(string latest, string current)
    {
        if (!TryParseVersionWithSuffix(latest, out Version? latestVer, out _, out int latestFriendBuild))
            return false;
        if (!TryParseVersionWithSuffix(current, out Version? currentVer, out _, out int currentFriendBuild))
            return false;

        if (latestVer! > currentVer!) return true;
        if (latestVer < currentVer) return false;

        // Same core version (e.g. 2.4.5 vs 2.4.5-dev / 2.4.5-beta / 2.4.5-beta.1):
        // Do not re-prompt for stable or -beta.1 when the installed binary already has the same core version,
        // unless both carry explicit pre-release build numbers and latest > current.
        return latestFriendBuild > 0 && currentFriendBuild > 0 && latestFriendBuild > currentFriendBuild;
    }

    public static bool HasSameCoreVersion(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
            return false;
        if (!TryParseVersionWithSuffix(a, out Version? verA, out _, out _))
            return false;
        if (!TryParseVersionWithSuffix(b, out Version? verB, out _, out _))
            return false;
        return verA == verB;
    }

    private static bool TryParseVersionWithSuffix(string raw, out Version? version, out int channelRank, out int friendBuild)
    {
        version = null;
        channelRank = 3; // 3 = stable, 2 = beta, 1 = dev
        friendBuild = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        string trimmed = raw.Trim().TrimStart('v', 'V');
        string[] split = trimmed.Split('-', 2);
        string core = split[0].Trim();
        string[] parts = core.Split('.');
        if (parts.Length == 2) core += ".0";
        else if (parts.Length == 1) core += ".0.0";

        if (!Version.TryParse(core, out Version? parsed))
            return false;

        version = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));

        if (split.Length > 1)
        {
            string suffix = split[1];
            if (suffix.Contains("dev", StringComparison.OrdinalIgnoreCase))
                channelRank = 1;
            else if (suffix.Contains("beta", StringComparison.OrdinalIgnoreCase) ||
                     suffix.Contains("friend", StringComparison.OrdinalIgnoreCase))
                channelRank = 2;

            Match m = Regex.Match(suffix, @"(?:beta|dev|friend)\.(\d+)", RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, out int buildNum))
            {
                friendBuild = buildNum;
            }
        }

        return true;
    }

    public Task<UpdateDownloadResult> DownloadAndVerifySetupAsync(
        UpdateCheckResult update,
        IProgress<int>? progress = null,
        Action<string>? statusCallback = null,
        CancellationToken ct = default)
    {
        return DownloadAndVerifyUpdateAsync(update, progress, statusCallback, ct);
    }

    public async Task<UpdateDownloadResult> DownloadAndVerifyUpdateAsync(
        UpdateCheckResult update,
        IProgress<int>? progress = null,
        Action<string>? statusCallback = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(update.SetupDownloadUrl))
        {
            return new UpdateDownloadResult { Success = false, ErrorMessage = "Missing download URL." };
        }

        string tempDir = Path.Combine(Path.GetTempPath(), "LoL-Focus-Guard-Update");
        Directory.CreateDirectory(tempDir);

        string safeVer = SanitizeFileToken(update.LatestVersion);
        string targetFileName = update.PackageType == UpdatePackageType.Zip
            ? $"LoL-Focus-Guard-Channel-{safeVer}.zip"
            : $"LoL-Focus-Guard-Setup-{safeVer}.exe";
        string destPath = Path.Combine(tempDir, targetFileName);
        string checksumPath = Path.Combine(tempDir, $"SHA256SUMS-{safeVer}.txt");
        string stagedDir = Path.Combine(tempDir, $"staged-{safeVer}");

        try
        {
            using HttpClient client = new()
            {
                Timeout = TimeSpan.FromSeconds(120)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LoL-Focus-Guard");

            using HttpResponseMessage resp = await client.GetAsync(
                update.SetupDownloadUrl,
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateDownloadResult
                {
                    Success = false,
                    ErrorMessage = $"HTTP {(int)resp.StatusCode}"
                };
            }

            long? totalBytes = resp.Content.Headers.ContentLength;
            await using (Stream contentStream = await resp.Content.ReadAsStreamAsync(ct))
            await using (FileStream fs = new(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                byte[] buffer = new byte[81920];
                long totalRead = 0;
                int lastPercent = -1;
                int bytesRead;

                while ((bytesRead = await contentStream.ReadAsync(buffer, ct)) > 0)
                {
                    await fs.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
                    totalRead += bytesRead;

                    if (totalBytes.HasValue && totalBytes.Value > 0)
                    {
                        int pct = (int)Math.Clamp((totalRead * 100L) / totalBytes.Value, 0, 100);
                        if (pct != lastPercent)
                        {
                            lastPercent = pct;
                            progress?.Report(pct);
                        }
                    }
                }
            }

            // Mandatory SHA-256 verification
            statusCallback?.Invoke(LocalizationService.Get("Str_UpdateVerifying"));
            string expectedFile = update.PackageFileName
                ?? (update.PackageType == UpdatePackageType.Zip ? ".zip" : "LoL-Focus-Guard-Setup.exe");

            string? expectedHash = !string.IsNullOrWhiteSpace(update.ExpectedSha256)
                ? update.ExpectedSha256.Trim()
                : await DownloadAndParseHashAsync(
                    client,
                    !string.IsNullOrWhiteSpace(update.ChecksumsDownloadUrl)
                        ? update.ChecksumsDownloadUrl!
                        : $"https://github.com/imAdog231/LoL-Focus-Guard/releases/download/v{update.LatestVersion}/SHA256SUMS.txt",
                    checksumPath,
                    expectedFile,
                    ct);

            if (string.IsNullOrWhiteSpace(expectedHash))
            {
                SafeDeleteFile(destPath);
                SafeDeleteFile(checksumPath);
                SafeDeleteDirectory(stagedDir);
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    LocalizationService.Format("Log_UpdateHashMismatch", "unavailable", "aborted")));
                return new UpdateDownloadResult
                {
                    Success = false,
                    IsHashMismatch = true,
                    ErrorMessage = "SHA-256 checksum unavailable."
                };
            }

            string actualHash;
            await using (FileStream verifyStream = File.OpenRead(destPath))
            {
                byte[] hashBytes = await SHA256.HashDataAsync(verifyStream, ct);
                actualHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
            {
                SafeDeleteFile(destPath);
                SafeDeleteFile(checksumPath);
                SafeDeleteDirectory(stagedDir);
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    LocalizationService.Format("Log_UpdateHashMismatch", expectedHash, actualHash)));
                return new UpdateDownloadResult
                {
                    Success = false,
                    IsHashMismatch = true,
                    ErrorMessage = "SHA-256 verification failed."
                };
            }

            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_UpdateHashVerified", actualHash[..12])));

            if (update.PackageType == UpdatePackageType.Zip)
            {
                if (Directory.Exists(stagedDir))
                {
                    Directory.Delete(stagedDir, recursive: true);
                }
                Directory.CreateDirectory(stagedDir);
                ExtractZipSafely(destPath, stagedDir);

                return new UpdateDownloadResult
                {
                    Success = true,
                    InstallerPath = destPath,
                    StagedDirectoryPath = stagedDir
                };
            }

            return new UpdateDownloadResult { Success = true, InstallerPath = destPath };
        }
        catch (Exception ex)
        {
            SafeDeleteFile(destPath);
            SafeDeleteFile(checksumPath);
            SafeDeleteDirectory(stagedDir);
            return new UpdateDownloadResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    private static void ExtractZipSafely(string zipPath, string destinationDir)
    {
        string fullDestRoot = Path.GetFullPath(destinationDir)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        using ZipArchive archive = ZipFile.OpenRead(zipPath);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue;

            string destFile = Path.GetFullPath(Path.Combine(destinationDir, entry.FullName));
            if (!destFile.StartsWith(fullDestRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Blocked unsafe archive entry path: {entry.FullName}");
            }

            string? parent = Path.GetDirectoryName(destFile);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            entry.ExtractToFile(destFile, overwrite: true);
        }
    }

    private static string SanitizeFileToken(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "latest";
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            raw = raw.Replace(c, '_');
        }
        return raw;
    }

    private static async Task<string?> DownloadAndParseHashAsync(
        HttpClient client,
        string checksumsUrl,
        string checksumPath,
        string targetFileName,
        CancellationToken ct)
    {
        try
        {
            string text = await client.GetStringAsync(checksumsUrl, ct);
            await File.WriteAllTextAsync(checksumPath, text, ct);

            foreach (string rawLine in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                if (line.EndsWith(targetFileName, StringComparison.OrdinalIgnoreCase))
                {
                    string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 1 && parts[0].Length == 64)
                    {
                        return parts[0].Trim();
                    }
                }
            }
        }
        catch
        {
            // Handled by caller as mandatory verification failure
        }
        return null;
    }

    private static void SafeDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Ignore cleanup failure
        }
    }

    private static void SafeDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup failure
        }
    }

    public static void CleanupPostUpdateArtifacts()
    {
        var dirsToClean = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(AppContext.BaseDirectory))
        {
            dirsToClean.Add(AppContext.BaseDirectory);
        }
        dirsToClean.Add(AppChannelService.GetDefaultChannelInstallDir(AppChannel.Beta));
        dirsToClean.Add(AppChannelService.GetDefaultChannelInstallDir(AppChannel.Dev));

        foreach (string dir in dirsToClean)
        {
            try
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string oldFile in Directory.EnumerateFiles(dir, "*.old", SearchOption.AllDirectories))
                {
                    SafeDeleteFile(oldFile);
                }
            }
            catch
            {
                // Ignore cleanup errors
            }
        }

        SafeDeleteDirectory(Path.Combine(Path.GetTempPath(), "LoL-Focus-Guard-Update"));
    }

    public static bool LaunchUpdate(UpdateCheckResult update, UpdateDownloadResult download, out string? error)
    {
        if (update.PackageType == UpdatePackageType.Zip)
        {
            return ApplyZipUpdateInPlace(download.StagedDirectoryPath, download.InstallerPath, out error);
        }

        return LaunchInstaller(download.InstallerPath ?? string.Empty, out error);
    }

    private static bool ApplyZipUpdateInPlace(string? stagedDir, string? zipPath, out string? error)
    {
        error = null;
        try
        {
            if (string.IsNullOrWhiteSpace(stagedDir) || !Directory.Exists(stagedDir))
            {
                error = "Staged update directory not found.";
                return false;
            }

            string contentRoot = ResolveStagedContentRoot(stagedDir);
            string targetDir = Path.GetFullPath(AppContext.BaseDirectory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            string currentExeName = Path.GetFileName(Environment.ProcessPath ?? "LoL-Focus-Guard.exe");
            bool isAdmin = IsCurrentProcessAdmin();

            // If updating an installed LoL-Focus-Guard.exe from a Portable zip (which ships
            // LoL-Focus-Guard-Admin.exe & LoL-Focus-Guard-Standard.exe), map the matching edition
            // directly onto LoL-Focus-Guard.exe inside contentRoot before replacing targetDir.
            if (currentExeName.Equals("LoL-Focus-Guard.exe", StringComparison.OrdinalIgnoreCase) &&
                !File.Exists(Path.Combine(contentRoot, "LoL-Focus-Guard.exe")))
            {
                string preferredVariant = isAdmin ? "LoL-Focus-Guard-Admin.exe" : "LoL-Focus-Guard-Standard.exe";
                string fallbackVariant = isAdmin ? "LoL-Focus-Guard-Standard.exe" : "LoL-Focus-Guard-Admin.exe";
                string? sourceExe = File.Exists(Path.Combine(contentRoot, preferredVariant))
                    ? Path.Combine(contentRoot, preferredVariant)
                    : (File.Exists(Path.Combine(contentRoot, fallbackVariant)) ? Path.Combine(contentRoot, fallbackVariant) : null);

                if (sourceExe != null)
                {
                    File.Copy(sourceExe, Path.Combine(contentRoot, "LoL-Focus-Guard.exe"), overwrite: true);
                    SafeDeleteFile(Path.Combine(contentRoot, preferredVariant));
                    SafeDeleteFile(Path.Combine(contentRoot, fallbackVariant));
                }
            }

            string? expectedTargetExe = ResolveTargetExecutable(contentRoot, currentExeName);
            string relaunchExeName = expectedTargetExe != null ? Path.GetFileName(expectedTargetExe) : currentExeName;
            string targetExePath = Path.Combine(targetDir, relaunchExeName);

            bool needsElevation = !isAdmin && (IsProtectedSystemDirectory(targetDir) || !HasDirectoryWriteAccess(targetDir));
            string relaunchArgs = AppChannelService.HasCliOverride
                ? $"--updated --channel {AppChannelService.ChannelName}"
                : "--updated";

            string tempRoot = Path.Combine(Path.GetTempPath(), "LoL-Focus-Guard-Update");
            Directory.CreateDirectory(tempRoot);
            string scriptPath = Path.Combine(tempRoot, $"apply-update-{Environment.ProcessId}.ps1");

            string scriptBody = BuildExternalUpdateScript(
                oldPid: Environment.ProcessId,
                sourceDir: contentRoot,
                targetDir: targetDir,
                targetExePath: targetExePath,
                relaunchArgs: relaunchArgs,
                zipPath: zipPath ?? string.Empty,
                stagedDir: stagedDir);

            File.WriteAllText(scriptPath, scriptBody, System.Text.Encoding.UTF8);

            var psi = new ProcessStartInfo("powershell.exe")
            {
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = tempRoot
            };
            if (needsElevation)
            {
                psi.Verb = "runas";
            }

            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string BuildExternalUpdateScript(
        int oldPid,
        string sourceDir,
        string targetDir,
        string targetExePath,
        string relaunchArgs,
        string zipPath,
        string stagedDir)
    {
        static string Esc(string v) => v.Replace("'", "''");
        return $@"$ErrorActionPreference = 'Stop'
$oldPid = {oldPid}
$sourceDir = '{Esc(sourceDir)}'
$targetDir = '{Esc(targetDir)}'
$targetExe = '{Esc(targetExePath)}'
$relaunchArgs = '{Esc(relaunchArgs)}'
$zipPath = '{Esc(zipPath)}'
$stagedDir = '{Esc(stagedDir)}'

try {{
    $proc = Get-Process -Id $oldPid -ErrorAction SilentlyContinue
    if ($proc) {{
        $null = $proc.WaitForExit(3500)
    }}
}} catch {{}}

# Force-close any remaining LoL-Focus-Guard processes (including tray-resident instances)
for ($w = 0; $w -lt 10; $w++) {{
    $running = @(Get-Process -Name 'LoL-Focus-Guard*' -ErrorAction SilentlyContinue)
    if ($running.Count -eq 0) {{ break }}
    foreach ($p in $running) {{
        try {{ Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }} catch {{}}
    }}
    Start-Sleep -Milliseconds 350
}}
Start-Sleep -Milliseconds 400

if (-not (Test-Path $targetDir)) {{
    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
}}

Get-ChildItem -Path $targetDir -Filter '*.old' -Recurse -ErrorAction SilentlyContinue | ForEach-Object {{
    Remove-Item -LiteralPath $_.FullName -Force -ErrorAction SilentlyContinue
}}

Get-ChildItem -Path $sourceDir -File -Recurse | ForEach-Object {{
    $rel = $_.FullName.Substring($sourceDir.Length).TrimStart('\', '/')
    if ($rel -imatch '^(settings(\.[^.]+)?\.json|profiles(\.[^.]+)?\.json)$') {{ return }}
    $dest = Join-Path $targetDir $rel
    $destParent = Split-Path -Parent $dest
    if ($destParent -and -not (Test-Path $destParent)) {{
        New-Item -ItemType Directory -Path $destParent -Force | Out-Null
    }}
    for ($i = 0; $i -lt 10; $i++) {{
        try {{
            Copy-Item -LiteralPath $_.FullName -Destination $dest -Force
            break
        }} catch {{
            if ($i -eq 9) {{ throw }}
            Start-Sleep -Milliseconds 300
        }}
    }}
}}

if ($zipPath -and (Test-Path $zipPath)) {{ Remove-Item -LiteralPath $zipPath -Force -ErrorAction SilentlyContinue }}
if ($stagedDir -and (Test-Path $stagedDir)) {{ Remove-Item -LiteralPath $stagedDir -Recurse -Force -ErrorAction SilentlyContinue }}

if (Test-Path $targetExe) {{
    Start-Process -FilePath $targetExe -ArgumentList $relaunchArgs -WorkingDirectory $targetDir
}}
";
    }

    private static bool IsPortableInstall()
    {
        string exeName = Path.GetFileName(Environment.ProcessPath ?? string.Empty);
        if (exeName.Equals("LoL-Focus-Guard-Admin.exe", StringComparison.OrdinalIgnoreCase) ||
            exeName.Equals("LoL-Focus-Guard-Standard.exe", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string baseDir = Path.GetFullPath(AppContext.BaseDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return !IsProtectedSystemDirectory(baseDir) &&
               !File.Exists(Path.Combine(baseDir, "unins000.exe"));
    }

    private static bool IsCurrentProcessAdmin()
    {
        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static string ResolveStagedContentRoot(string stagedDir)
    {
        string[] topFiles = Directory.GetFiles(stagedDir);
        string[] topDirs = Directory.GetDirectories(stagedDir);
        if (topFiles.Length == 0 && topDirs.Length == 1)
        {
            return topDirs[0];
        }
        return stagedDir;
    }

    private static void CopyWithRenameSwap(string srcFile, string destFile)
    {
        if (!File.Exists(destFile))
        {
            File.Copy(srcFile, destFile, overwrite: true);
            return;
        }

        try
        {
            File.Copy(srcFile, destFile, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            // Windows allows renaming a running .exe/.dll even when overwriting it is locked
            string backupPath = destFile + ".old";
            SafeDeleteFile(backupPath);
            if (File.Exists(backupPath))
            {
                backupPath = $"{destFile}.{Environment.ProcessId}.old";
            }

            File.Move(destFile, backupPath);
            File.Copy(srcFile, destFile, overwrite: true);
        }
    }

    private static string? ResolveTargetExecutable(string targetDir, string preferredExeName)
    {
        string[] candidates =
        {
            preferredExeName,
            "LoL-Focus-Guard.exe",
            "LoL-Focus-Guard-Admin.exe",
            "LoL-Focus-Guard-Standard.exe"
        };

        foreach (string name in candidates)
        {
            if (string.IsNullOrWhiteSpace(name)) continue;
            string full = Path.Combine(targetDir, name);
            if (File.Exists(full))
            {
                return full;
            }
        }

        return Directory.EnumerateFiles(targetDir, "LoL-Focus-Guard*.exe", SearchOption.TopDirectoryOnly)
            .FirstOrDefault();
    }

    private static bool HasDirectoryWriteAccess(string dirPath)
    {
        try
        {
            string probe = Path.Combine(dirPath, $".write-probe-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsProtectedSystemDirectory(string fullPath)
    {
        string normalized = Path.GetFullPath(fullPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        Environment.SpecialFolder[] protectedFolders =
        {
            Environment.SpecialFolder.Windows,
            Environment.SpecialFolder.System,
            Environment.SpecialFolder.SystemX86,
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86
        };

        foreach (Environment.SpecialFolder folder in protectedFolders)
        {
            string baseDir = Environment.GetFolderPath(folder);
            if (string.IsNullOrWhiteSpace(baseDir)) continue;

            string normBase = Path.GetFullPath(baseDir)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(normalized, normBase, StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith(normBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool LaunchInstaller(string setupPath, out string? error)
    {
        error = null;
        try
        {
            Process.Start(new ProcessStartInfo(setupPath)
            {
                Arguments = "/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
                UseShellExecute = true,
                Verb = "runas"
            });
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static void OpenUrlInBrowser(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell launch errors
        }
    }
}
