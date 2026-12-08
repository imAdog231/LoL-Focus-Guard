using System;
using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public sealed class UpdateCheckResult
{
    public bool Success { get; init; }
    public bool UpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = "1.0.0";
    public string LatestVersion { get; init; } = string.Empty;
    public string ReleaseUrl { get; init; } = "https://github.com/imAdog231/LoL-Focus-Guard/releases/latest";
    public string SetupDownloadUrl { get; init; } = "https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe";
}

public sealed class UpdateCheckService
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/imAdog231/LoL-Focus-Guard/releases/latest";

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

        try
        {
            using HttpClient client = new()
            {
                Timeout = TimeSpan.FromSeconds(5)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LoL-Focus-Guard");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            using HttpResponseMessage resp = await client.GetAsync(LatestReleaseApiUrl, ct);
            if (!resp.IsSuccessStatusCode)
            {
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Info,
                    LocalizationService.Format("Log_UpdateCheckError", $"HTTP {(int)resp.StatusCode}")));
                return new UpdateCheckResult { Success = false, CurrentVersion = currentStr };
            }

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            string rawTag = root.TryGetProperty("tag_name", out JsonElement tagEl)
                ? tagEl.GetString() ?? string.Empty
                : string.Empty;

            string latestStr = rawTag.Trim().TrimStart('v', 'V');
            if (string.IsNullOrWhiteSpace(latestStr))
            {
                return new UpdateCheckResult { Success = false, CurrentVersion = currentStr };
            }

            string releaseUrl = root.TryGetProperty("html_url", out JsonElement urlEl) &&
                                !string.IsNullOrWhiteSpace(urlEl.GetString())
                ? urlEl.GetString()!
                : "https://github.com/imAdog231/LoL-Focus-Guard/releases/latest";

            string setupUrl = $"https://github.com/imAdog231/LoL-Focus-Guard/releases/download/{rawTag}/LoL-Focus-Guard-Setup.exe";
            if (root.TryGetProperty("assets", out JsonElement assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement asset in assetsEl.EnumerateArray())
                {
                    string assetName = asset.TryGetProperty("name", out JsonElement nameEl)
                        ? nameEl.GetString() ?? string.Empty
                        : string.Empty;
                    if (assetName.Equals("LoL-Focus-Guard-Setup.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        string? dl = asset.TryGetProperty("browser_download_url", out JsonElement dlEl)
                            ? dlEl.GetString()
                            : null;
                        if (!string.IsNullOrWhiteSpace(dl))
                        {
                            setupUrl = dl;
                        }
                        break;
                    }
                }
            }

            bool isNewer = IsNewerVersion(latestStr, currentStr);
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

            return new UpdateCheckResult
            {
                Success = true,
                UpdateAvailable = isNewer,
                CurrentVersion = currentStr,
                LatestVersion = latestStr,
                ReleaseUrl = releaseUrl,
                SetupDownloadUrl = setupUrl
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

    private static bool IsNewerVersion(string latest, string current)
    {
        if (TryParseSemVer(latest, out Version? latestVer) && TryParseSemVer(current, out Version? currentVer))
        {
            return latestVer > currentVer;
        }
        return false;
    }

    private static bool TryParseSemVer(string raw, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        string clean = raw.Split('-', '+')[0].Trim();
        string[] parts = clean.Split('.');
        if (parts.Length == 2) clean += ".0";
        else if (parts.Length == 1) clean += ".0.0";

        if (Version.TryParse(clean, out Version? parsed))
        {
            version = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
            return true;
        }
        return false;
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
