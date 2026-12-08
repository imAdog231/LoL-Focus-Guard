using System;
using System.Collections.Generic;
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
    private string _currentGameMode = string.Empty;
    private DateTime _lastModeFetchUtc = DateTime.MinValue;
    private bool _wasPostGamePhase;
    private bool _wasChampSelect;

    private DateTime? _readyCheckDetectedUtc;
    private bool _readyCheckAccepted;
    private bool _playAgainTriggeredForCurrentEnd;
    private bool _requeueTriggeredAfterPlayAgain;
    private DateTime _endOfGameEnteredUtc = DateTime.MinValue;
    private DateTime _lobbyReturnedUtc = DateTime.MinValue;
    private DateTime _lobbyLeaderSeenUtc = DateTime.MinValue;
    private bool _ownershipTransferredThisLobby;
    private bool _returnedFromGameForTransfer;
    private bool _disposed;

    public bool AutoAcceptEnabled { get; set; }
    public double AutoAcceptDelaySeconds { get; set; } = 1.0;
    public bool AutoPlayAgainEnabled { get; set; }
    public bool AutoRequeueEnabled { get; set; }
    public bool AutoTransferOwnerEnabled { get; set; }
    public string AutoTransferOwnerTargetName { get; set; } = string.Empty;
    public bool AutoTransferOwnerFallbackFirst { get; set; } = true;
    public bool AutoTransferOwnerOnlyAfterGame { get; set; }
    public int AutoTransferOwnerDelaySeconds { get; set; } = 3;

    public bool IsConnected => _httpClient != null && _port > 0;
    public string CurrentPhase => _currentPhase;
    public string CurrentGameMode => _currentGameMode;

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
        _currentGameMode = string.Empty;
        _lastModeFetchUtc = DateTime.MinValue;
        _wasPostGamePhase = false;
        if (_wasChampSelect)
        {
            _wasChampSelect = false;
            _champSelectService.ResetSessionState();
        }
        _readyCheckDetectedUtc = null;
        _readyCheckAccepted = false;
        _playAgainTriggeredForCurrentEnd = false;
        _requeueTriggeredAfterPlayAgain = false;
        _endOfGameEnteredUtc = DateTime.MinValue;
        _lobbyReturnedUtc = DateTime.MinValue;
        _lobbyLeaderSeenUtc = DateTime.MinValue;
        _ownershipTransferredThisLobby = false;
        _returnedFromGameForTransfer = false;

        if (!string.IsNullOrEmpty(reason))
        {
            EmitLog(LogCategory.Lcu, reason);
        }
        ConnectionStateChanged?.Invoke(false, 0, _currentPhase);
    }

    private static async Task<string> FetchCurrentGameModeAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage resp = await client.GetAsync("/lol-gameflow/v1/session", ct);
            if (!resp.IsSuccessStatusCode) return string.Empty;

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("gameData", out JsonElement gd) &&
                gd.TryGetProperty("queue", out JsonElement q) &&
                q.TryGetProperty("gameMode", out JsonElement gm))
            {
                return gm.GetString() ?? string.Empty;
            }
        }
        catch
        {
            // Ignore transient gameflow query failures
        }
        return string.Empty;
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
            if (_currentPhase.Equals("None", StringComparison.OrdinalIgnoreCase))
            {
                _currentGameMode = string.Empty;
            }
            ConnectionStateChanged?.Invoke(true, _port, _currentPhase);
        }

        if ((_currentPhase.Equals("Lobby", StringComparison.OrdinalIgnoreCase) ||
             _currentPhase.Equals("Matchmaking", StringComparison.OrdinalIgnoreCase) ||
             _currentPhase.Equals("ReadyCheck", StringComparison.OrdinalIgnoreCase) ||
             _currentPhase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase)) &&
            (DateTime.UtcNow - _lastModeFetchUtc).TotalSeconds >= 2.5)
        {
            _lastModeFetchUtc = DateTime.UtcNow;
            _currentGameMode = await FetchCurrentGameModeAsync(client, ct);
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

        if (_currentPhase.Equals("InProgress", StringComparison.OrdinalIgnoreCase) ||
            _currentPhase.Equals("GameStart", StringComparison.OrdinalIgnoreCase) ||
            isChampSelect)
        {
            _playAgainTriggeredForCurrentEnd = false;
            _requeueTriggeredAfterPlayAgain = false;
            _endOfGameEnteredUtc = DateTime.MinValue;
            _lobbyReturnedUtc = DateTime.MinValue;
            if (_currentPhase.Equals("InProgress", StringComparison.OrdinalIgnoreCase))
            {
                _returnedFromGameForTransfer = true;
            }
        }

        if (!_currentPhase.Equals("Lobby", StringComparison.OrdinalIgnoreCase))
        {
            _lobbyLeaderSeenUtc = DateTime.MinValue;
            _ownershipTransferredThisLobby = false;
        }

        if (_currentPhase.Equals("EndOfGame", StringComparison.OrdinalIgnoreCase))
        {
            _returnedFromGameForTransfer = true;
            if (_endOfGameEnteredUtc == DateTime.MinValue)
            {
                _endOfGameEnteredUtc = DateTime.UtcNow;
            }

            if (AutoPlayAgainEnabled &&
                !_playAgainTriggeredForCurrentEnd &&
                (DateTime.UtcNow - _endOfGameEnteredUtc).TotalSeconds >= 2.0)
            {
                using HttpResponseMessage playAgainResp = await client.PostAsync("/lol-lobby/v2/play-again", null, ct);
                if (playAgainResp.IsSuccessStatusCode)
                {
                    _playAgainTriggeredForCurrentEnd = true;
                    _lobbyReturnedUtc = DateTime.UtcNow;
                    EmitLog(LogCategory.Lcu, LocalizationService.Get("Log_AutoPlayAgain"));
                }
            }
        }
        else if (_currentPhase.Equals("Lobby", StringComparison.OrdinalIgnoreCase))
        {
            if (AutoTransferOwnerEnabled && !_ownershipTransferredThisLobby)
            {
                await TryAutoTransferOwnershipAsync(client, ct);
            }

            if (AutoRequeueEnabled &&
                !_ownershipTransferredThisLobby &&
                _playAgainTriggeredForCurrentEnd &&
                !_requeueTriggeredAfterPlayAgain &&
                (DateTime.UtcNow - _lobbyReturnedUtc).TotalSeconds >= 1.5)
            {
                await TryAutoRequeueInLobbyAsync(client, ct);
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

    private async Task TryAutoTransferOwnershipAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            if (AutoTransferOwnerOnlyAfterGame && !_returnedFromGameForTransfer)
                return;

            using HttpResponseMessage lobbyResp = await client.GetAsync("/lol-lobby/v2/lobby", ct);
            if (!lobbyResp.IsSuccessStatusCode) return;

            string json = await lobbyResp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            if (!root.TryGetProperty("localMember", out JsonElement lmEl))
                return;

            bool isLeader = lmEl.TryGetProperty("isLeader", out JsonElement ilEl) && ilEl.ValueKind == JsonValueKind.True;
            if (!isLeader)
            {
                _lobbyLeaderSeenUtc = DateTime.MinValue;
                return;
            }

            long localSummonerId = lmEl.TryGetProperty("summonerId", out JsonElement lsidEl) && lsidEl.TryGetInt64(out long lsid)
                ? lsid
                : 0;

            var otherMembers = new List<(long SummonerId, string DisplayName, string GameName, string TagLine, string SummonerName)>();
            if (root.TryGetProperty("members", out JsonElement membersEl) && membersEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement m in membersEl.EnumerateArray())
                {
                    long sid = m.TryGetProperty("summonerId", out JsonElement sidEl) && sidEl.TryGetInt64(out long sv) ? sv : 0;
                    if (sid <= 0 || sid == localSummonerId) continue;

                    string gName = m.TryGetProperty("gameName", out JsonElement gnEl) ? gnEl.GetString() ?? string.Empty : string.Empty;
                    string tLine = m.TryGetProperty("tagLine", out JsonElement tlEl) ? tlEl.GetString() ?? string.Empty : string.Empty;
                    string sName = m.TryGetProperty("summonerName", out JsonElement snEl) ? snEl.GetString() ?? string.Empty : string.Empty;
                    string display = !string.IsNullOrWhiteSpace(gName)
                        ? (!string.IsNullOrWhiteSpace(tLine) ? $"{gName}#{tLine}" : gName)
                        : (!string.IsNullOrWhiteSpace(sName) ? sName : $"#{sid}");

                    otherMembers.Add((sid, display, gName, tLine, sName));
                }
            }

            if (otherMembers.Count == 0)
            {
                _lobbyLeaderSeenUtc = DateTime.MinValue;
                return;
            }

            if (_lobbyLeaderSeenUtc == DateTime.MinValue)
            {
                _lobbyLeaderSeenUtc = DateTime.UtcNow;
            }

            int delaySec = Math.Clamp(AutoTransferOwnerDelaySeconds, 0, 15);
            if ((DateTime.UtcNow - _lobbyLeaderSeenUtc).TotalSeconds < delaySec)
                return;

            (long SummonerId, string DisplayName, string GameName, string TagLine, string SummonerName) chosen = default;
            bool found = false;

            string targetQuery = (AutoTransferOwnerTargetName ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(targetQuery))
            {
                foreach (var member in otherMembers)
                {
                    if (member.DisplayName.Equals(targetQuery, StringComparison.OrdinalIgnoreCase) ||
                        member.GameName.Equals(targetQuery, StringComparison.OrdinalIgnoreCase) ||
                        member.SummonerName.Equals(targetQuery, StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = member;
                        found = true;
                        break;
                    }
                }
            }

            if (!found && (string.IsNullOrEmpty(targetQuery) || AutoTransferOwnerFallbackFirst))
            {
                chosen = otherMembers[0];
                found = true;
            }

            if (!found || chosen.SummonerId <= 0)
                return;

            using HttpResponseMessage promoteResp = await client.PostAsync(
                $"/lol-lobby/v2/lobby/members/{chosen.SummonerId}/promote",
                null,
                ct);

            _ownershipTransferredThisLobby = true;
            _returnedFromGameForTransfer = false;

            if (promoteResp.IsSuccessStatusCode)
            {
                // Pause local auto-requeue so we don't conflict with the new lobby leader
                _requeueTriggeredAfterPlayAgain = true;
                EmitLog(LogCategory.Lcu, LocalizationService.Format("Log_AutoTransferOwnerSuccess", chosen.DisplayName));
            }
            else
            {
                EmitLog(LogCategory.Warn, LocalizationService.Format("Log_AutoTransferOwnerFailed", (int)promoteResp.StatusCode));
            }
        }
        catch
        {
            // Ignore transient lobby ownership transfer errors
        }
    }

    private async Task TryAutoRequeueInLobbyAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage lobbyResp = await client.GetAsync("/lol-lobby/v2/lobby", ct);
            if (!lobbyResp.IsSuccessStatusCode) return;

            string json = await lobbyResp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            bool canStart = root.TryGetProperty("canStartActivity", out JsonElement csEl) && csEl.ValueKind == JsonValueKind.True;
            bool isLeader = root.TryGetProperty("localMember", out JsonElement lmEl) &&
                            lmEl.TryGetProperty("isLeader", out JsonElement ilEl) &&
                            ilEl.ValueKind == JsonValueKind.True;

            if (!canStart || !isLeader) return;

            if (root.TryGetProperty("members", out JsonElement membersEl) && membersEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement m in membersEl.EnumerateArray())
                {
                    if (m.TryGetProperty("ready", out JsonElement rEl) && rEl.ValueKind == JsonValueKind.False)
                        return;
                }
            }

            using HttpResponseMessage searchResp = await client.PostAsync("/lol-lobby/v2/lobby/matchmaking/search", null, ct);
            if (searchResp.IsSuccessStatusCode)
            {
                _requeueTriggeredAfterPlayAgain = true;
                EmitLog(LogCategory.Lcu, LocalizationService.Get("Log_AutoRequeue"));
            }
        }
        catch
        {
            // Ignore transient lobby requeue errors
        }
    }

    public async Task<(bool Ok, string? Region, List<string> Summoners, string? ErrorKey)> FetchLobbyTeammatesAsync(CancellationToken ct = default)
    {
        HttpClient? client = _httpClient;
        if (client == null)
        {
            return (false, null, new List<string>(), "Log_MultiSearchLcuNotConnected");
        }

        try
        {
            using HttpResponseMessage sessionResp = await client.GetAsync("/lol-champ-select/v1/session", ct);
            if (!sessionResp.IsSuccessStatusCode)
            {
                return (false, null, new List<string>(), "Log_MultiSearchNotInChampSelect");
            }

            string sessionJson = await sessionResp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(sessionJson);
            if (!doc.RootElement.TryGetProperty("myTeam", out JsonElement teamEl) || teamEl.ValueKind != JsonValueKind.Array)
            {
                return (false, null, new List<string>(), "Log_MultiSearchNoPlayers");
            }

            var summoners = new List<string>();
            foreach (JsonElement member in teamEl.EnumerateArray())
            {
                string? puuid = member.TryGetProperty("puuid", out JsonElement pEl) ? pEl.GetString() : null;
                long summonerId = member.TryGetProperty("summonerId", out JsonElement sEl) && sEl.TryGetInt64(out long sid) ? sid : 0;

                string? resolved = await ResolveSummonerDisplayAsync(client, puuid, summonerId, ct);
                if (!string.IsNullOrWhiteSpace(resolved))
                {
                    summoners.Add(resolved);
                }
            }

            if (summoners.Count == 0)
            {
                return (false, null, summoners, "Log_MultiSearchNoPlayers");
            }

            string? region = await FetchRegionAsync(client, ct);
            return (true, region, summoners, null);
        }
        catch
        {
            return (false, null, new List<string>(), "Log_MultiSearchNotInChampSelect");
        }
    }

    private static async Task<string?> ResolveSummonerDisplayAsync(HttpClient client, string? puuid, long summonerId, CancellationToken ct)
    {
        string? endpoint = !string.IsNullOrWhiteSpace(puuid)
            ? $"/lol-summoner/v2/summoners/puuid/{Uri.EscapeDataString(puuid)}"
            : (summonerId > 0 ? $"/lol-summoner/v1/summoners/{summonerId}" : null);

        if (endpoint == null) return null;

        try
        {
            using HttpResponseMessage resp = await client.GetAsync(endpoint, ct);
            if (!resp.IsSuccessStatusCode) return null;

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            string gameName = root.TryGetProperty("gameName", out JsonElement gnEl) ? gnEl.GetString() ?? string.Empty : string.Empty;
            string tagLine = root.TryGetProperty("tagLine", out JsonElement tlEl) ? tlEl.GetString() ?? string.Empty : string.Empty;
            if (!string.IsNullOrWhiteSpace(gameName))
            {
                return string.IsNullOrWhiteSpace(tagLine) ? gameName.Trim() : $"{gameName.Trim()}#{tagLine.Trim()}";
            }

            string displayName = root.TryGetProperty("displayName", out JsonElement dnEl) ? dnEl.GetString() ?? string.Empty : string.Empty;
            return string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static async Task<string?> FetchRegionAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage resp = await client.GetAsync("/riotclient/region-locale", ct);
            if (!resp.IsSuccessStatusCode) return null;

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("webRegion", out JsonElement wrEl) && !string.IsNullOrWhiteSpace(wrEl.GetString()))
                return wrEl.GetString();
            if (doc.RootElement.TryGetProperty("region", out JsonElement rEl) && !string.IsNullOrWhiteSpace(rEl.GetString()))
                return rEl.GetString();
        }
        catch
        {
            // Ignore region lookup failures
        }
        return null;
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
