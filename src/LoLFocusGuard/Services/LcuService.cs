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

    private readonly GameDataService _gameDataService;
    private readonly ChampSelectService _champSelectService;
    private readonly CancellationTokenSource _cts = new();

    private HttpClient? _httpClient;
    private int _port;
    private string _currentPhase = "None";
    private bool _wasPostGamePhase;
    private bool _wasChampSelect;

    private DateTime? _readyCheckDetectedUtc;
    private bool _readyCheckAccepted;
    private bool _disposed;

    public bool AutoAcceptEnabled { get; set; }
    public double AutoAcceptDelaySeconds { get; set; } = 1.0;

    public bool IsConnected => _httpClient != null && _port > 0;
    public string CurrentPhase => _currentPhase;

    public event Action<bool, int, string>? ConnectionStateChanged;
    public event Action<string>? PostGamePhaseEntered;
    public event Action<LogEntry>? LogEmitted;

    public LcuService(GameDataService gameDataService, ChampSelectService champSelectService)
    {
        _gameDataService = gameDataService;
        _champSelectService = champSelectService;
    }

    public void Start()
    {
        _ = Task.Run(() => PollLoopAsync(_cts.Token));
    }

    public async Task<bool> RefreshGameDataNowAsync()
    {
        HttpClient? client = _httpClient;
        if (client == null) return false;
        return await _gameDataService.RefreshFromLcuAsync(client, _cts.Token);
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
                        TryConnect(ct);
                    }

                    await Task.Delay(500, ct);
                    continue;
                }

                await PollLcuEndpointsAsync(ct);
                int delayMs = _wasChampSelect ? 400 : 800;
                await Task.Delay(delayMs, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                Disconnect(LocalizationService.Get("Log_LcuLost"));
                await Task.Delay(1000, ct);
            }
        }
    }

    private void TryConnect(CancellationToken ct)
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
        _currentPhase = "Connected";
        _wasPostGamePhase = false;
        _wasChampSelect = false;

        EmitLog(LogCategory.Lcu, LocalizationService.Format("Log_LcuConnected", port));
        ConnectionStateChanged?.Invoke(true, port, _currentPhase);

        _ = Task.Run(() => _gameDataService.RefreshFromLcuAsync(client, ct), ct);
    }

    private void Disconnect(string? reason = null)
    {
        if (_httpClient == null) return;

        _httpClient.Dispose();
        _httpClient = null;
        _port = 0;
        _currentPhase = "Disconnected";
        _wasPostGamePhase = false;
        if (_wasChampSelect)
        {
            _wasChampSelect = false;
            _champSelectService.ResetSessionState();
        }
        _readyCheckDetectedUtc = null;
        _readyCheckAccepted = false;

        if (!string.IsNullOrEmpty(reason))
        {
            EmitLog(LogCategory.Lcu, reason);
        }
        ConnectionStateChanged?.Invoke(false, 0, _currentPhase);
    }

    private static bool IsPostGamePhaseName(string phase)
    {
        return phase.Equals("WaitingForStats", StringComparison.OrdinalIgnoreCase) ||
               phase.Equals("PreEndOfGame", StringComparison.OrdinalIgnoreCase) ||
               phase.Equals("EndOfGame", StringComparison.OrdinalIgnoreCase);
    }

    private async Task PollLcuEndpointsAsync(CancellationToken ct)
    {
        HttpClient? client = _httpClient;
        if (client == null) return;

        using HttpResponseMessage phaseResp = await client.GetAsync("/lol-gameflow/v1/gameflow-phase", ct);
        if (!phaseResp.IsSuccessStatusCode)
        {
            if ((int)phaseResp.StatusCode == 401 || (int)phaseResp.StatusCode == 403)
            {
                Disconnect(LocalizationService.Get("Log_LcuExpired"));
            }
            return;
        }

        string rawPhase = (await phaseResp.Content.ReadAsStringAsync(ct)).Trim().Trim('"');
        if (!string.Equals(rawPhase, _currentPhase, StringComparison.Ordinal))
        {
            _currentPhase = rawPhase;
            ConnectionStateChanged?.Invoke(true, _port, _currentPhase);
        }

        bool isPostGame = IsPostGamePhaseName(_currentPhase);
        if (isPostGame && !_wasPostGamePhase)
        {
            PostGamePhaseEntered?.Invoke(_currentPhase);
        }
        _wasPostGamePhase = isPostGame;

        bool isChampSelect = _currentPhase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase);
        if (_wasChampSelect && !isChampSelect)
        {
            _champSelectService.ResetSessionState();
        }
        _wasChampSelect = isChampSelect;

        if (isChampSelect)
        {
            await _champSelectService.PollChampSelectAsync(client, ct);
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

        using HttpResponseMessage rcResp = await client.GetAsync("/lol-matchmaking/v1/ready-check", ct);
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
            using HttpResponseMessage acceptResp = await client.PostAsync("/lol-matchmaking/v1/ready-check/accept", null, ct);
            if (acceptResp.IsSuccessStatusCode)
            {
                _readyCheckAccepted = true;
                EmitLog(LogCategory.Lcu, LocalizationService.Format("Log_AutoAccepted", delay));
            }
        }
    }

    private static bool TryDiscoverCredentials(out int port, out string token)
    {
        port = 0;
        token = string.Empty;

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
