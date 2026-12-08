using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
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
    public string? ChecksumsDownloadUrl { get; init; }
    public string ReleaseNotes { get; init; } = string.Empty;
}

public sealed class UpdateDownloadResult
{
    public bool Success { get; init; }
    public bool IsHashMismatch { get; init; }
    public string? InstallerPath { get; init; }
    public string? ErrorMessage { get; init; }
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

            string releaseNotes = root.TryGetProperty("body", out JsonElement bodyEl)
                ? (bodyEl.GetString() ?? string.Empty).Trim()
                : string.Empty;

            string setupUrl = $"https://github.com/imAdog231/LoL-Focus-Guard/releases/download/{rawTag}/LoL-Focus-Guard-Setup.exe";
            string? checksumsUrl = null;
            if (root.TryGetProperty("assets", out JsonElement assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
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
                    else if (assetName.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase) &&
                             !string.IsNullOrWhiteSpace(dl))
                    {
                        checksumsUrl = dl;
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
                SetupDownloadUrl = setupUrl,
                ChecksumsDownloadUrl = checksumsUrl,
                ReleaseNotes = releaseNotes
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

    public async Task<UpdateDownloadResult> DownloadAndVerifySetupAsync(
        UpdateCheckResult update,
        IProgress<int>? progress = null,
        Action<string>? statusCallback = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(update.SetupDownloadUrl))
        {
            return new UpdateDownloadResult { Success = false, ErrorMessage = "Missing setup download URL." };
        }

        string tempDir = Path.Combine(Path.GetTempPath(), "LoL-Focus-Guard-Update");
        Directory.CreateDirectory(tempDir);
        string destPath = Path.Combine(tempDir, $"LoL-Focus-Guard-Setup-{update.LatestVersion}.exe");
        string checksumPath = Path.Combine(tempDir, $"SHA256SUMS-{update.LatestVersion}.txt");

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
            string checksumsUrl = !string.IsNullOrWhiteSpace(update.ChecksumsDownloadUrl)
                ? update.ChecksumsDownloadUrl
                : $"https://github.com/imAdog231/LoL-Focus-Guard/releases/download/v{update.LatestVersion}/SHA256SUMS.txt";

            string? expectedHash = await DownloadAndParseSetupHashAsync(client, checksumsUrl, checksumPath, ct);
            if (string.IsNullOrWhiteSpace(expectedHash))
            {
                SafeDeleteFile(destPath);
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    LocalizationService.Format("Log_UpdateHashMismatch", "unavailable", "aborted")));
                return new UpdateDownloadResult
                {
                    Success = false,
                    IsHashMismatch = true,
                    ErrorMessage = "SHA256SUMS.txt unavailable or missing Setup hash."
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

            return new UpdateDownloadResult { Success = true, InstallerPath = destPath };
        }
        catch (Exception ex)
        {
            SafeDeleteFile(destPath);
            return new UpdateDownloadResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    private static async Task<string?> DownloadAndParseSetupHashAsync(
        HttpClient client,
        string checksumsUrl,
        string checksumPath,
        CancellationToken ct)
    {
        try
        {
            string text = await client.GetStringAsync(checksumsUrl, ct);
            await File.WriteAllTextAsync(checksumPath, text, ct);

            foreach (string rawLine in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                if (line.EndsWith("LoL-Focus-Guard-Setup.exe", StringComparison.OrdinalIgnoreCase))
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
