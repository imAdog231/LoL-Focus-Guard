using System;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LoLFocusGuard.Models;
using static LoLFocusGuard.Native.Win32Api;

namespace LoLFocusGuard.Services;

public sealed class LcuService : IDisposable
{
    private static readonly Regex PortRegex = new(@"--app-port=(\d+)", RegexOptions.Compiled);
    private static readonly Regex TokenRegex = new(@"--remoting-auth-token=([\w\-_]+)", RegexOptions.Compiled);

    private readonly CancellationTokenSource _cts = new();
    private HttpClient? _httpClient;
    private int _port;
    private string _token = string.Empty;
    private string _currentPhase = "None";

    private DateTime? _readyCheckDetectedUtc;
    private bool _readyCheckAccepted;
    private bool _disposed;

    public bool AutoAcceptEnabled { get; set; }
    public double AutoAcceptDelaySeconds { get; set; } = 1.0;

    public bool IsConnected => _httpClient != null && _port > 0;
    public string CurrentPhase => _currentPhase;

    public bool IsPostGamePhase =>
        _currentPhase.Equals("WaitingForStats", StringComparison.OrdinalIgnoreCase) ||
        _currentPhase.Equals("PreEndOfGame", StringComparison.OrdinalIgnoreCase) ||
        _currentPhase.Equals("EndOfGame", StringComparison.OrdinalIgnoreCase);

    public event Action<bool, int, string>? ConnectionStateChanged;
    public event Action<LogEntry>? LogEmitted;

    public void Start()
    {
        _ = Task.Run(() => PollLoopAsync(_cts.Token));
    }

    private void EmitLog(LogCategory category, string message)
    {
        LogEmitted?.Invoke(new LogEntry(category, message));
    }

    private async Task PollLoopAsync(CancellationToken ct)
    {
        DateTime lastDiscoveryAttempt = DateTime.MinValue;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (_httpClient == null)
                {
                    if ((DateTime.UtcNow - lastDiscoveryAttempt).TotalMilliseconds >= 2000)
                    {
                        lastDiscoveryAttempt = DateTime.UtcNow;
                        TryConnect();
                    }

                    await Task.Delay(500, ct);
                    continue;
                }

                await PollLcuEndpointsAsync(ct);
                await Task.Delay(800, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                Disconnect("LCU connection lost.");
                await Task.Delay(1000, ct);
            }
        }
    }

    private void TryConnect()
    {
        if (!TryDiscoverCredentials(out int port, out string token))
            return;

        HttpClientHandler handler = new()
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };

        HttpClient client = new(handler)
        {
            BaseAddress = new Uri($"https://127.0.0.1:{port}"),
            Timeout = TimeSpan.FromSeconds(2)
        };

        string authBytes = Convert.ToBase64String(Encoding.ASCII.GetBytes($"riot:{token}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authBytes);

        _httpClient = client;
        _port = port;
        _token = token;
        _currentPhase = "Connected";

        EmitLog(LogCategory.Lcu, $"Connected to local LCU API on port {port}.");
        ConnectionStateChanged?.Invoke(true, port, _currentPhase);
    }

    private void Disconnect(string? reason = null)
    {
        if (_httpClient == null) return;

        _httpClient.Dispose();
        _httpClient = null;
        _port = 0;
        _token = string.Empty;
        _currentPhase = "Disconnected";
        _readyCheckDetectedUtc = null;
        _readyCheckAccepted = false;

        if (!string.IsNullOrEmpty(reason))
        {
            EmitLog(LogCategory.Lcu, reason);
        }
        ConnectionStateChanged?.Invoke(false, 0, _currentPhase);
    }

    private async Task PollLcuEndpointsAsync(CancellationToken ct)
    {
        if (_httpClient == null) return;

        using HttpResponseMessage phaseResp = await _httpClient.GetAsync("/lol-gameflow/v1/gameflow-phase", ct);
        if (!phaseResp.IsSuccessStatusCode)
        {
            if ((int)phaseResp.StatusCode == 401 || (int)phaseResp.StatusCode == 403)
            {
                Disconnect("LCU session token expired; reconnecting.");
            }
            return;
        }

        string rawPhase = (await phaseResp.Content.ReadAsStringAsync(ct)).Trim().Trim('"');
        if (!string.Equals(rawPhase, _currentPhase, StringComparison.Ordinal))
        {
            _currentPhase = rawPhase;
            ConnectionStateChanged?.Invoke(true, _port, _currentPhase);
            if (IsPostGamePhase)
            {
                EmitLog(LogCategory.Lcu, $"Gameflow phase -> {_currentPhase} (Post-Game focus exemption active).");
            }
        }

        if (!AutoAcceptEnabled)
        {
            _readyCheckDetectedUtc = null;
            _readyCheckAccepted = false;
            return;
        }

        if (!string.Equals(_currentPhase, "ReadyCheck", StringComparison.OrdinalIgnoreCase))
        {
            _readyCheckDetectedUtc = null;
            _readyCheckAccepted = false;
            return;
        }

        using HttpResponseMessage rcResp = await _httpClient.GetAsync("/lol-matchmaking/v1/ready-check", ct);
        if (!rcResp.IsSuccessStatusCode) return;

        string json = await rcResp.Content.ReadAsStringAsync(ct);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        string state = root.TryGetProperty("state", out JsonElement sEl) ? sEl.GetString() ?? string.Empty : string.Empty;
        string playerResponse = root.TryGetProperty("playerResponse", out JsonElement pEl) ? pEl.GetString() ?? string.Empty : string.Empty;

        if (!string.Equals(state, "InProgress", StringComparison.OrdinalIgnoreCase))
        {
            _readyCheckDetectedUtc = null;
            _readyCheckAccepted = false;
            return;
        }

        if (!string.Equals(playerResponse, "None", StringComparison.OrdinalIgnoreCase))
        {
            _readyCheckAccepted = true;
            return;
        }

        if (_readyCheckAccepted) return;

        _readyCheckDetectedUtc ??= DateTime.UtcNow;
        double elapsed = (DateTime.UtcNow - _readyCheckDetectedUtc.Value).TotalSeconds;
        double delay = Math.Clamp(AutoAcceptDelaySeconds, 0.0, 5.0);

        if (elapsed >= delay)
        {
            using HttpResponseMessage acceptResp = await _httpClient.PostAsync("/lol-matchmaking/v1/ready-check/accept", null, ct);
            if (acceptResp.IsSuccessStatusCode)
            {
                _readyCheckAccepted = true;
                EmitLog(LogCategory.Lcu, $"Match Ready-Check auto-accepted (delay {delay:0.0}s).");
            }
        }
    }

    private static bool TryDiscoverCredentials(out int port, out string token)
    {
        port = 0;
        token = string.Empty;

        // Primary: inspect LeagueClientUx.exe command-line arguments via WMI
        try
        {
            using ManagementObjectSearcher searcher = new("SELECT CommandLine FROM Win32_Process WHERE Name = 'LeagueClientUx.exe'");
            foreach (ManagementBaseObject obj in searcher.Get())
            {
                string? cmd = obj["CommandLine"]?.ToString();
                if (string.IsNullOrEmpty(cmd)) continue;

                Match pm = PortRegex.Match(cmd);
                Match tm = TokenRegex.Match(cmd);
                if (pm.Success && tm.Success && int.TryParse(pm.Groups[1].Value, out port))
                {
                    token = tm.Groups[1].Value;
                    return true;
                }
            }
        }
        catch
        {
            // Fallback to lockfile below
        }

        // Fallback: read lockfile from LeagueClientUx process directory
        try
        {
            Process[] procs = Process.GetProcessesByName("LeagueClientUx");
            foreach (Process p in procs)
            {
                string? exePath = TryGetProcessPath(p.Id);
                if (string.IsNullOrEmpty(exePath)) continue;

                string? dir = Path.GetDirectoryName(exePath);
                if (string.IsNullOrEmpty(dir)) continue;

                string lockfilePath = Path.Combine(dir, "lockfile");
                if (!File.Exists(lockfilePath)) continue;

                using FileStream fs = new(lockfilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using StreamReader sr = new(fs, Encoding.UTF8);
                string content = sr.ReadToEnd().Trim();
                string[] parts = content.Split(':');
                if (parts.Length >= 5 && int.TryParse(parts[2], out port) && !string.IsNullOrEmpty(parts[3]))
                {
                    token = parts[3];
                    return true;
                }
            }
        }
        catch
        {
            // Ignore lockfile access failures
        }

        return false;
    }

    private static string? TryGetProcessPath(int pid)
    {
        IntPtr handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return null;

        try
        {
            StringBuilder sb = new(1024);
            int size = sb.Capacity;
            if (QueryFullProcessImageName(handle, 0, sb, ref size))
            {
                return sb.ToString();
            }
        }
        finally
        {
            CloseHandle(handle);
        }

        return null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        _httpClient?.Dispose();
        _cts.Dispose();
    }
}
