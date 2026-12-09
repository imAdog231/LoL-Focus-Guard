using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
    private int _currentMapId;
    private bool _isCustomGame;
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
    private string _lastAutoTransferDiagKey = string.Empty;
    private long _honoredGameId;
    private long _reportedGameId;
    private List<MatchPlayerCandidate> _lastMatchPlayers = new();
    private readonly Random _rng = new();
    private bool _disposed;

    public bool AutoAcceptEnabled { get; set; }
    public double AutoAcceptDelaySeconds { get; set; } = 1.0;
    public bool AutoPlayAgainEnabled { get; set; }
    public bool AutoRequeueEnabled { get; set; }
    public bool AutoTransferOwnerEnabled { get; set; }
    public string AutoTransferOwnerTargetName { get; set; } = string.Empty;
    public bool AutoTransferOwnerFallbackFirst { get; set; } = true;
    public AutoTransferFallbackStrategy AutoTransferOwnerFallbackStrategy { get; set; } = AutoTransferFallbackStrategy.FirstOtherMember;
    public bool AutoTransferOwnerOnlyAfterGame { get; set; }
    public int AutoTransferOwnerDelaySeconds { get; set; } = 3;
    public bool AutoHonorEnabled { get; set; }
    public AutoHonorStrategy AutoHonorStrategy { get; set; } = AutoHonorStrategy.RandomTeammate;
    public int AutoHonorMaxCount { get; set; } = 0;
    public string AutoHonorTargetNames { get; set; } = string.Empty;
    public bool AutoReportEnabled { get; set; }
    public bool AutoReportIncludeAllies { get; set; }
    public bool AutoReportIncludeEnemies { get; set; } = true;
    public string AutoReportTargetNames { get; set; } = string.Empty;
    public List<int> AutoReportChampionIds { get; set; } = new();
    private static readonly string[] FixedReportCategories =
    {
        "NEGATIVE_ATTITUDE",
        "VERBAL_ABUSE",
        "LEAVING_AFK",
        "INTENTIONAL_FEEDING",
        "HATE_SPEECH"
    };

    public bool AutoReportAllEnemies { get; set; }
    public bool AutoReportSimplifiedIdEnabled { get; set; }
    public string AutoReportSimplifiedIdCategory { get; set; } = "RANDOM";
    public string AutoReportSimplifiedIdComment { get; set; } = "中國人";
    public List<BlacklistEntry> AutoReportBlacklist { get; set; } = new();
    public bool AutoReportSingleMatchOnly { get; set; } = true;
    public string AutoReportCategory { get; set; } = "NEGATIVE_ATTITUDE";
    public string AutoReportComment { get; set; } = string.Empty;

    public event Action? AutoReportSingleMatchConsumed;
    public event Action<string>? GameflowPhasePolled;
    public event Action<string, string>? SystemNotificationRequested;

    public bool IsConnected => _httpClient != null && _port > 0;
    public string CurrentPhase => _currentPhase;
    public string CurrentGameMode => _currentGameMode;
    public int CurrentMapId => _currentMapId;
    public bool IsCustomGame => _isCustomGame;
    public string CurrentModeLabel
    {
        get
        {
            bool isAram = _currentGameMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase) || _currentMapId == 12;
            if (_isCustomGame)
                return isAram ? "Custom-ARAM" : "Custom-SR";
            return isAram ? "ARAM" : "SR";
        }
    }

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

    public async Task<bool> TriggerImmediateChampSelectPollAsync()
    {
        HttpClient? client = _httpClient;
        if (client == null || !_currentPhase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase))
            return false;

        _champSelectService.ForceReevaluateNow();
        try
        {
            await _champSelectService.PollChampSelectAsync(client, CancellationToken.None);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> RefreshGameDataNowAsync()
    {
        HttpClient? client = _httpClient;
        if (client == null) return false;
        return await _gameDataService.RefreshFromLcuAsync(client, _cts.Token);
    }

    public async Task<bool> RestartClientUxAsync()
    {
        HttpClient? client = _httpClient;
        if (client == null)
        {
            EmitLog(LogCategory.Warn, LocalizationService.Get("Log_LcuNotConnected"));
            return false;
        }

        try
        {
            using HttpResponseMessage resp = await client.PostAsync("/riotclient/kill-and-restart-ux", null, _cts.Token);
            if (resp.IsSuccessStatusCode)
            {
                EmitLog(LogCategory.Lcu, LocalizationService.Get("Log_RestartUxSuccess"));
                return true;
            }

            EmitLog(LogCategory.Warn, LocalizationService.Format("Log_RestartUxFailed", (int)resp.StatusCode));
            return false;
        }
        catch (Exception ex)
        {
            EmitLog(LogCategory.Warn, LocalizationService.Format("Log_RestartUxFailed", ex.Message));
            return false;
        }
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
        _currentMapId = 0;
        _isCustomGame = false;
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
        _lastAutoTransferDiagKey = string.Empty;

        if (!string.IsNullOrEmpty(reason))
        {
            EmitLog(LogCategory.Lcu, reason);
        }
        ConnectionStateChanged?.Invoke(false, 0, _currentPhase);
    }

    private static async Task<(string GameMode, int MapId, bool IsCustom)> FetchCurrentGameModeAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage resp = await client.GetAsync("/lol-gameflow/v1/session", ct);
            if (!resp.IsSuccessStatusCode) return (string.Empty, 0, false);

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            int mapId = 0;
            string mapMode = string.Empty;
            if (doc.RootElement.TryGetProperty("map", out JsonElement m) && m.ValueKind == JsonValueKind.Object)
            {
                if (m.TryGetProperty("id", out JsonElement mIdEl))
                    mIdEl.TryGetInt32(out mapId);
                if (m.TryGetProperty("gameMode", out JsonElement mGmEl))
                    mapMode = mGmEl.GetString() ?? string.Empty;
            }

            if (doc.RootElement.TryGetProperty("gameData", out JsonElement gd) && gd.ValueKind == JsonValueKind.Object)
            {
                bool isCustom = gd.TryGetProperty("isCustomGame", out JsonElement icEl) && icEl.ValueKind == JsonValueKind.True;
                int queueId = 0;
                string queueMode = string.Empty;
                string queueGameType = string.Empty;
                string queueType = string.Empty;
                if (gd.TryGetProperty("queue", out JsonElement q) && q.ValueKind == JsonValueKind.Object)
                {
                    if (q.TryGetProperty("id", out JsonElement qIdEl))
                        qIdEl.TryGetInt32(out queueId);
                    if (q.TryGetProperty("gameMode", out JsonElement qGmEl))
                        queueMode = qGmEl.GetString() ?? string.Empty;
                    if (q.TryGetProperty("gameType", out JsonElement qGtEl))
                        queueGameType = qGtEl.GetString() ?? string.Empty;
                    if (q.TryGetProperty("type", out JsonElement qTypeEl))
                        queueType = qTypeEl.GetString() ?? string.Empty;
                    if (mapId == 0 && q.TryGetProperty("mapId", out JsonElement qMapEl))
                        qMapEl.TryGetInt32(out mapId);
                }

                if (queueId == 0 ||
                    queueGameType.Equals("CUSTOM_GAME", StringComparison.OrdinalIgnoreCase) ||
                    queueType.Equals("CUSTOM_GAME", StringComparison.OrdinalIgnoreCase))
                    isCustom = true;

                if (mapId == 0 && gd.TryGetProperty("mapId", out JsonElement gdMapEl))
                    gdMapEl.TryGetInt32(out mapId);

                string gameDataMode = gd.TryGetProperty("gameMode", out JsonElement gdGmEl)
                    ? gdGmEl.GetString() ?? string.Empty
                    : string.Empty;

                if (queueId == 450 ||
                    mapId == 12 ||
                    queueMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase) ||
                    mapMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase) ||
                    gameDataMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase))
                {
                    return ("ARAM", mapId, isCustom);
                }

                if (mapId == 11)
                    return ("CLASSIC", mapId, isCustom);

                if (!string.IsNullOrWhiteSpace(queueMode)) return (queueMode, mapId, isCustom);
                if (!string.IsNullOrWhiteSpace(mapMode)) return (mapMode, mapId, isCustom);
                if (!string.IsNullOrWhiteSpace(gameDataMode)) return (gameDataMode, mapId, isCustom);
                if (isCustom) return ("CLASSIC", mapId, true);
            }

            if (mapId == 12 || mapMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase))
                return ("ARAM", mapId, false);
            if (mapId == 11)
                return ("CLASSIC", mapId, false);
            if (!string.IsNullOrWhiteSpace(mapMode))
                return (mapMode, mapId, false);
        }
        catch
        {
            // Ignore transient gameflow query failures
        }
        return (string.Empty, 0, false);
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
        bool phaseChanged = !string.Equals(rawPhase, _currentPhase, StringComparison.Ordinal);
        if (phaseChanged)
        {
            _currentPhase = rawPhase;
            if (_currentPhase.Equals("None", StringComparison.OrdinalIgnoreCase))
            {
                _currentGameMode = string.Empty;
                _currentMapId = 0;
                _isCustomGame = false;
            }
            ConnectionStateChanged?.Invoke(true, _port, _currentPhase);
            if (_currentPhase.Equals("Lobby", StringComparison.OrdinalIgnoreCase) &&
                (FeatureFlags.IsEnabled(FeatureFlagKeys.AutoTransferLobbyOwner) || AutoTransferOwnerEnabled))
            {
                EmitLog(
                    LogCategory.Info,
                    $"[AutoTransfer] Entered Lobby (enabled={AutoTransferOwnerEnabled}, onlyAfterGame={AutoTransferOwnerOnlyAfterGame}, returnedFromGame={_returnedFromGameForTransfer}, transferred={_ownershipTransferredThisLobby}, delay={AutoTransferOwnerDelaySeconds}s)");
            }
        }

        GameflowPhasePolled?.Invoke(_currentPhase);

        if ((_currentPhase.Equals("Lobby", StringComparison.OrdinalIgnoreCase) ||
             _currentPhase.Equals("Matchmaking", StringComparison.OrdinalIgnoreCase) ||
             _currentPhase.Equals("ReadyCheck", StringComparison.OrdinalIgnoreCase) ||
             _currentPhase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase)) &&
            (phaseChanged || string.IsNullOrEmpty(_currentGameMode) || (DateTime.UtcNow - _lastModeFetchUtc).TotalSeconds >= 2.5))
        {
            _lastModeFetchUtc = DateTime.UtcNow;
            (_currentGameMode, _currentMapId, _isCustomGame) = await FetchCurrentGameModeAsync(client, ct);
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
            _lastAutoTransferDiagKey = string.Empty;
        }

        if (_currentPhase.Equals("PreEndOfGame", StringComparison.OrdinalIgnoreCase))
        {
            if (AutoHonorEnabled)
            {
                await TryAutoHonorAsync(client, ct);
            }
        }

        if (_currentPhase.Equals("EndOfGame", StringComparison.OrdinalIgnoreCase))
        {
            _returnedFromGameForTransfer = true;
            if (_endOfGameEnteredUtc == DateTime.MinValue)
            {
                _endOfGameEnteredUtc = DateTime.UtcNow;
            }

            if (AutoHonorEnabled)
            {
                await TryAutoHonorAsync(client, ct);
            }

            bool autoReportActive = AutoReportEnabled &&
                                    (!string.IsNullOrWhiteSpace(AutoReportTargetNames) || AutoReportChampionIds.Count > 0 || AutoReportAllEnemies || AutoReportBlacklist.Count > 0) &&
                                    FeatureFlags.IsEnabled(FeatureFlagKeys.PostGameHonorReport);
            bool simplifiedIdActive = AutoReportSimplifiedIdEnabled &&
                                      FeatureFlags.IsEnabled(FeatureFlagKeys.AutoReportSimplifiedId);
            if (autoReportActive || simplifiedIdActive)
            {
                await TryAutoReportAsync(client, ct);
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

    public async Task<(bool Success, int StatusCode, string Error)> PostReconnectAsync(CancellationToken ct)
    {
        HttpClient? client = _httpClient;
        if (client == null)
            return (false, 0, "LCU not connected");

        try
        {
            using HttpResponseMessage resp = await client.PostAsync("/lol-gameflow/v1/reconnect", null, ct);
            if (resp.IsSuccessStatusCode)
                return (true, (int)resp.StatusCode, string.Empty);

            string body = await resp.Content.ReadAsStringAsync(ct);
            return (false, (int)resp.StatusCode, body);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (false, 0, ex.Message);
        }
    }

    public void ResetAutoTransferStateForLobby()
    {
        _ownershipTransferredThisLobby = false;
        _lastAutoTransferDiagKey = string.Empty;
        _lobbyLeaderSeenUtc = DateTime.MinValue;
    }

    private void EmitAutoTransferDiag(string diagKey, LogCategory category, string message)
    {
        if (string.Equals(_lastAutoTransferDiagKey, diagKey, StringComparison.Ordinal))
            return;

        _lastAutoTransferDiagKey = diagKey;
        EmitLog(category, message);
    }

    private async Task TryAutoTransferOwnershipAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            if (AutoTransferOwnerOnlyAfterGame && !_returnedFromGameForTransfer)
            {
                EmitAutoTransferDiag(
                    "skip:onlyAfterGame",
                    LogCategory.Info,
                    "[AutoTransfer] Lobby check skipped: OnlyAfterGame=true and not returned from a completed game yet.");
                return;
            }

            using HttpResponseMessage lobbyResp = await client.GetAsync("/lol-lobby/v2/lobby", ct);
            if (!lobbyResp.IsSuccessStatusCode)
            {
                string errBody = await lobbyResp.Content.ReadAsStringAsync(ct);
                EmitAutoTransferDiag(
                    $"skip:lobbyHttp:{(int)lobbyResp.StatusCode}",
                    LogCategory.Warn,
                    $"[AutoTransfer] GET /lol-lobby/v2/lobby failed: HTTP {(int)lobbyResp.StatusCode} {errBody}".Trim());
                return;
            }

            string json = await lobbyResp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            if (!root.TryGetProperty("localMember", out JsonElement lmEl))
            {
                EmitAutoTransferDiag(
                    "skip:noLocalMember",
                    LogCategory.Warn,
                    "[AutoTransfer] Lobby payload missing localMember.");
                return;
            }

            bool isLeader = lmEl.TryGetProperty("isLeader", out JsonElement ilEl) && ilEl.ValueKind == JsonValueKind.True;
            if (!isLeader)
            {
                _lobbyLeaderSeenUtc = DateTime.MinValue;
                EmitAutoTransferDiag(
                    "skip:notLeader",
                    LogCategory.Info,
                    "[AutoTransfer] Lobby check: isLeader=false, skipping.");
                return;
            }

            long localSummonerId = lmEl.TryGetProperty("summonerId", out JsonElement lsidEl) && lsidEl.TryGetInt64(out long lsid)
                ? lsid
                : 0;

            int totalMembers = 0;
            var otherMembers = new List<(long SummonerId, string DisplayName, string GameName, string TagLine, string SummonerName)>();
            if (root.TryGetProperty("members", out JsonElement membersEl) && membersEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement m in membersEl.EnumerateArray())
                {
                    totalMembers++;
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
                EmitAutoTransferDiag(
                    $"skip:noOtherMembers:{totalMembers}",
                    LogCategory.Info,
                    $"[AutoTransfer] Lobby check: isLeader=true, members={totalMembers}, otherMembers=0 (localSummonerId={localSummonerId}), waiting.");
                return;
            }

            if (_lobbyLeaderSeenUtc == DateTime.MinValue)
            {
                _lobbyLeaderSeenUtc = DateTime.UtcNow;
            }

            int delaySec = Math.Clamp(AutoTransferOwnerDelaySeconds, 0, 15);
            if ((DateTime.UtcNow - _lobbyLeaderSeenUtc).TotalSeconds < delaySec)
            {
                EmitAutoTransferDiag(
                    $"wait:{otherMembers.Count}:{delaySec}",
                    LogCategory.Info,
                    $"[AutoTransfer] Lobby check: isLeader=true, members={totalMembers}, otherMembers={otherMembers.Count}, waiting {delaySec}s before promote.");
                return;
            }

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
                chosen = AutoTransferOwnerFallbackStrategy == AutoTransferFallbackStrategy.RandomOtherMember
                    ? otherMembers[_rng.Next(otherMembers.Count)]
                    : otherMembers[0];
                found = true;
            }

            if (!found || chosen.SummonerId <= 0)
            {
                EmitAutoTransferDiag(
                    $"skip:noTarget:{targetQuery}:{AutoTransferOwnerFallbackFirst}",
                    LogCategory.Warn,
                    $"[AutoTransfer] Lobby check: isLeader=true, otherMembers={otherMembers.Count}, target='{targetQuery}' not found and fallback={AutoTransferOwnerFallbackFirst}, skipping.");
                return;
            }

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
                _lastAutoTransferDiagKey = "done:success";
                string successText = LocalizationService.Format("Log_AutoTransferOwnerSuccess", chosen.DisplayName);
                EmitLog(
                    LogCategory.Lcu,
                    $"{successText} (summonerId={chosen.SummonerId}, HTTP {(int)promoteResp.StatusCode})");

                SystemNotificationRequested?.Invoke(
                    LocalizationService.Get("Str_AppTitle"),
                    successText);

                await TrySendLobbySystemNoticeAsync(client, root, $"[LoL AFK2Ready] {successText}", ct);
            }
            else
            {
                string promoteErr = await promoteResp.Content.ReadAsStringAsync(ct);
                _lastAutoTransferDiagKey = $"done:failed:{(int)promoteResp.StatusCode}";
                EmitLog(
                    LogCategory.Warn,
                    $"{LocalizationService.Format("Log_AutoTransferOwnerFailed", (int)promoteResp.StatusCode)} (summonerId={chosen.SummonerId}) {promoteErr}".Trim());
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            EmitAutoTransferDiag(
                $"err:{ex.GetType().Name}:{ex.Message}",
                LogCategory.Warn,
                $"[AutoTransfer] Exception during lobby transfer check: {ex.Message}");
        }
    }

    private async Task TrySendLobbySystemNoticeAsync(HttpClient client, JsonElement lobbyRoot, string body, CancellationToken ct)
    {
        try
        {
            string? chatRoomId = lobbyRoot.TryGetProperty("chatRoomId", out JsonElement crEl)
                ? crEl.GetString()
                : null;
            string? channelClaim = null;
            if (lobbyRoot.TryGetProperty("mucJwtDto", out JsonElement mucEl) &&
                mucEl.ValueKind == JsonValueKind.Object &&
                mucEl.TryGetProperty("channelClaim", out JsonElement ccEl))
            {
                channelClaim = ccEl.GetString();
            }

            string? convId = null;
            using HttpResponseMessage convResp = await client.GetAsync("/lol-chat/v1/conversations", ct);
            if (convResp.IsSuccessStatusCode)
            {
                string convJson = await convResp.Content.ReadAsStringAsync(ct);
                using JsonDocument convDoc = JsonDocument.Parse(convJson);
                if (convDoc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement conv in convDoc.RootElement.EnumerateArray())
                    {
                        string cId = conv.TryGetProperty("id", out JsonElement idEl) ? idEl.GetString() ?? string.Empty : string.Empty;
                        string cType = conv.TryGetProperty("type", out JsonElement tEl) ? tEl.GetString() ?? string.Empty : string.Empty;
                        if (string.IsNullOrWhiteSpace(cId)) continue;

                        if ((!string.IsNullOrWhiteSpace(chatRoomId) && cId.Equals(chatRoomId, StringComparison.OrdinalIgnoreCase)) ||
                            (!string.IsNullOrWhiteSpace(channelClaim) && cId.Contains(channelClaim, StringComparison.OrdinalIgnoreCase)))
                        {
                            convId = cId;
                            break;
                        }

                        if (convId == null &&
                            (cType.Equals("lobby", StringComparison.OrdinalIgnoreCase) ||
                             cType.Equals("customGame", StringComparison.OrdinalIgnoreCase)))
                        {
                            convId = cId;
                        }
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(convId))
            {
                EmitLog(LogCategory.Info, "[AutoTransfer] Lobby yellow system chat skipped: no matching lobby conversation found.");
                return;
            }

            string payload = JsonSerializer.Serialize(new
            {
                body,
                type = "system"
            });
            using StringContent content = new(payload, Encoding.UTF8, "application/json");
            using HttpResponseMessage msgResp = await client.PostAsync(
                $"/lol-chat/v1/conversations/{Uri.EscapeDataString(convId)}/messages",
                content,
                ct);

            if (msgResp.IsSuccessStatusCode)
            {
                EmitLog(LogCategory.Lcu, $"[AutoTransfer] Lobby yellow system notice sent (HTTP {(int)msgResp.StatusCode}).");
            }
            else
            {
                EmitLog(LogCategory.Warn, $"[AutoTransfer] Lobby yellow system notice failed (HTTP {(int)msgResp.StatusCode}).");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            EmitLog(LogCategory.Warn, $"[AutoTransfer] Lobby yellow system notice error: {ex.Message}");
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

    private async Task TryAutoHonorAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage ballotResp = await client.GetAsync("/lol-honor-v2/v1/ballot", ct);
            if (!ballotResp.IsSuccessStatusCode) return;

            string json = await ballotResp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            long gameId = root.TryGetProperty("gameId", out JsonElement gidEl) && gidEl.TryGetInt64(out long gid) ? gid : 0;
            if (gameId <= 0 || gameId == _honoredGameId) return;

            if (AutoHonorStrategy == AutoHonorStrategy.Off)
            {
                _honoredGameId = gameId;
                EmitLog(LogCategory.Lcu, LocalizationService.Get("Log_AutoHonorSkipped"));
                return;
            }

            if (!root.TryGetProperty("eligiblePlayers", out JsonElement playersEl) || playersEl.ValueKind != JsonValueKind.Array)
                return;

            var candidates = new List<(long SummonerId, string Name, bool IsPremade)>();
            foreach (JsonElement p in playersEl.EnumerateArray())
            {
                long sid = p.TryGetProperty("summonerId", out JsonElement sidEl) && sidEl.TryGetInt64(out long sVal) ? sVal : 0;
                if (sid <= 0) continue;
                string name = p.TryGetProperty("summonerName", out JsonElement snEl) ? snEl.GetString() ?? $"#{sid}" : $"#{sid}";
                bool premade = p.TryGetProperty("isPremade", out JsonElement pmEl) && pmEl.ValueKind == JsonValueKind.True;
                candidates.Add((sid, name, premade));
            }

            if (candidates.Count == 0) return;

            string[] targets = ParseNameList(AutoHonorTargetNames);
            bool IsTargetMatch((long SummonerId, string Name, bool IsPremade) c) =>
                targets.Length > 0 && Array.Exists(targets, t =>
                    c.Name.Equals(t, StringComparison.OrdinalIgnoreCase) ||
                    c.Name.Contains(t, StringComparison.OrdinalIgnoreCase));

            List<(long SummonerId, string Name, bool IsPremade)> ordered;
            switch (AutoHonorStrategy)
            {
                case AutoHonorStrategy.PremadeOrTargetFirst:
                    ordered = candidates
                        .OrderByDescending(IsTargetMatch)
                        .ThenByDescending(c => c.IsPremade)
                        .ToList();
                    break;
                case AutoHonorStrategy.PremadeOrTargetOnly:
                    ordered = candidates
                        .Where(c => IsTargetMatch(c) || c.IsPremade)
                        .OrderByDescending(IsTargetMatch)
                        .ThenByDescending(c => c.IsPremade)
                        .ToList();
                    break;
                case AutoHonorStrategy.AllTeammates:
                    ordered = candidates.ToList();
                    break;
                case AutoHonorStrategy.RandomTeammate:
                default:
                    ordered = candidates.ToList();
                    for (int i = ordered.Count - 1; i > 0; i--)
                    {
                        int j = _rng.Next(i + 1);
                        (ordered[i], ordered[j]) = (ordered[j], ordered[i]);
                    }
                    break;
            }

            if (ordered.Count == 0)
            {
                _honoredGameId = gameId;
                EmitLog(LogCategory.Lcu, LocalizationService.Get("Log_AutoHonorNoMatchSkipped"));
                return;
            }

            int maxCount = AutoHonorMaxCount <= 0 ? 4 : Math.Clamp(AutoHonorMaxCount, 1, 4);
            List<(long SummonerId, string Name, bool IsPremade)> toHonor = ordered.Take(maxCount).ToList();

            var honoredNames = new List<string>();
            int lastFailStatus = 0;

            for (int i = 0; i < toHonor.Count; i++)
            {
                var chosen = toHonor[i];
                string payload = JsonSerializer.Serialize(new
                {
                    gameId,
                    honorCategory = "HEART",
                    summonerId = chosen.SummonerId
                });
                using StringContent content = new(payload, Encoding.UTF8, "application/json");
                using HttpResponseMessage honorResp = await client.PostAsync("/lol-honor-v2/v1/honor-player", content, ct);

                if (honorResp.IsSuccessStatusCode)
                {
                    honoredNames.Add(chosen.Name);
                }
                else
                {
                    lastFailStatus = (int)honorResp.StatusCode;
                }

                if (i + 1 < toHonor.Count)
                {
                    await Task.Delay(180, ct);
                }
            }

            _honoredGameId = gameId;
            if (honoredNames.Count > 0)
            {
                EmitLog(LogCategory.Lcu, LocalizationService.Format("Log_AutoHonorBatchSuccess", honoredNames.Count, string.Join(", ", honoredNames)));
            }
            else if (lastFailStatus > 0)
            {
                EmitLog(LogCategory.Warn, LocalizationService.Format("Log_AutoHonorFailed", lastFailStatus));
            }
        }
        catch
        {
            // Ignore transient honor errors
        }
    }

    public async Task<List<int>> FetchCurrentGameEnemyChampionsAsync(CancellationToken ct = default)
    {
        var result = new List<int>();
        HttpClient? client = _httpClient;
        if (client == null) return result;

        try
        {
            long localSummonerId = 0;
            using (HttpResponseMessage sumResp = await client.GetAsync("/lol-summoner/v1/current-summoner", ct))
            {
                if (sumResp.IsSuccessStatusCode)
                {
                    string sumJson = await sumResp.Content.ReadAsStringAsync(ct);
                    using JsonDocument sumDoc = JsonDocument.Parse(sumJson);
                    if (sumDoc.RootElement.TryGetProperty("summonerId", out JsonElement sidEl) && sidEl.TryGetInt64(out long sid))
                        localSummonerId = sid;
                }
            }

            using HttpResponseMessage sessResp = await client.GetAsync("/lol-gameflow/v1/session", ct);
            if (!sessResp.IsSuccessStatusCode) return result;

            string json = await sessResp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("gameData", out JsonElement gdEl)) return result;

            var team1 = new List<(long SummonerId, int ChampionId)>();
            var team2 = new List<(long SummonerId, int ChampionId)>();

            if (gdEl.TryGetProperty("teamOne", out JsonElement t1El) && t1El.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement p in t1El.EnumerateArray())
                {
                    long sid = p.TryGetProperty("summonerId", out JsonElement sEl) && sEl.TryGetInt64(out long sv) ? sv : 0;
                    int cid = p.TryGetProperty("championId", out JsonElement cEl) && cEl.TryGetInt32(out int cv) ? cv : 0;
                    team1.Add((sid, cid));
                }
            }

            if (gdEl.TryGetProperty("teamTwo", out JsonElement t2El) && t2El.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement p in t2El.EnumerateArray())
                {
                    long sid = p.TryGetProperty("summonerId", out JsonElement sEl) && sEl.TryGetInt64(out long sv) ? sv : 0;
                    int cid = p.TryGetProperty("championId", out JsonElement cEl) && cEl.TryGetInt32(out int cv) ? cv : 0;
                    team2.Add((sid, cid));
                }
            }

            bool localInTeam1 = localSummonerId > 0 && team1.Exists(x => x.SummonerId == localSummonerId);
            bool localInTeam2 = localSummonerId > 0 && team2.Exists(x => x.SummonerId == localSummonerId);
            var enemies = localInTeam1 ? team2 : (localInTeam2 ? team1 : new List<(long SummonerId, int ChampionId)>());

            foreach (var e in enemies)
            {
                if (e.ChampionId > 0 && !result.Contains(e.ChampionId))
                    result.Add(e.ChampionId);
            }
        }
        catch
        {
            // Ignore transient gameflow session errors
        }

        return result;
    }

    public sealed record MatchPlayerCandidate(
        string RiotId,
        string Puuid,
        string DisplayName,
        int ChampionId,
        string ChampionName,
        bool IsAlly,
        bool IsLocal);

    public static string NormalizeRiotIdKey(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        string trimmed = raw.Trim();
        int hashIdx = trimmed.IndexOf('#');
        if (hashIdx > 0)
        {
            string left = trimmed[..hashIdx].Trim();
            string right = trimmed[(hashIdx + 1)..].Trim();
            return $"{left}#{right}".ToLowerInvariant();
        }
        return trimmed.ToLowerInvariant();
    }

    private BlacklistEntry? FindBlacklistMatch(string puuid, string riotId, string gameName, string summonerName, string display)
    {
        if (AutoReportBlacklist == null || AutoReportBlacklist.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(puuid))
        {
            foreach (BlacklistEntry entry in AutoReportBlacklist)
            {
                if (!string.IsNullOrWhiteSpace(entry.Puuid) &&
                    entry.Puuid.Trim().Equals(puuid.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }
        }

        string normRiot = NormalizeRiotIdKey(riotId);
        string normGame = NormalizeRiotIdKey(gameName);
        string normSum = NormalizeRiotIdKey(summonerName);
        string normDisp = NormalizeRiotIdKey(display);

        foreach (BlacklistEntry entry in AutoReportBlacklist)
        {
            string entryRiot = NormalizeRiotIdKey(entry.RiotId);
            if (!string.IsNullOrEmpty(entryRiot) &&
                (entryRiot == normRiot || entryRiot == normGame || entryRiot == normSum || entryRiot == normDisp))
            {
                return entry;
            }

            string entryDisp = NormalizeRiotIdKey(entry.DisplayName);
            if (!string.IsNullOrEmpty(entryDisp) &&
                (entryDisp == normRiot || entryDisp == normDisp || entryDisp == normSum))
            {
                return entry;
            }
        }

        return null;
    }

    public async Task<List<MatchPlayerCandidate>> FetchMatchPlayersForBlacklistAsync(CancellationToken ct = default)
    {
        HttpClient? client = _httpClient;
        if (client == null)
            return _lastMatchPlayers.ToList();

        // 1. Try EOG stats block first (most recent / current post-game match)
        try
        {
            using HttpResponseMessage eogResp = await client.GetAsync("/lol-end-of-game/v1/eog-stats-block", ct);
            if (eogResp.IsSuccessStatusCode)
            {
                string json = await eogResp.Content.ReadAsStringAsync(ct);
                using JsonDocument doc = JsonDocument.Parse(json);
                List<MatchPlayerCandidate> parsed = ParsePlayersFromEogRoot(doc.RootElement);
                if (parsed.Count > 0)
                {
                    _lastMatchPlayers = parsed;
                    return parsed;
                }
            }
        }
        catch
        {
            // Fall through to live session
        }

        // 2. Try live gameflow session (InProgress / ChampSelect)
        try
        {
            using HttpResponseMessage sessResp = await client.GetAsync("/lol-gameflow/v1/session", ct);
            if (sessResp.IsSuccessStatusCode)
            {
                string json = await sessResp.Content.ReadAsStringAsync(ct);
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("gameData", out JsonElement gdEl) && gdEl.ValueKind == JsonValueKind.Object)
                {
                    var list = new List<MatchPlayerCandidate>();
                    long localSid = await FetchLocalSummonerIdAsync(client, ct);
                    ExtractSessionTeam(gdEl, "teamOne", true, localSid, list);
                    ExtractSessionTeam(gdEl, "teamTwo", false, localSid, list);
                    if (list.Count > 0)
                    {
                        _lastMatchPlayers = list;
                        return list;
                    }
                }
            }
        }
        catch
        {
            // Fall back to cached match players
        }

        return _lastMatchPlayers.ToList();
    }

    private async Task<long> FetchLocalSummonerIdAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage resp = await client.GetAsync("/lol-summoner/v1/current-summoner", ct);
            if (!resp.IsSuccessStatusCode) return 0;
            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("summonerId", out JsonElement sEl) && sEl.TryGetInt64(out long sid) ? sid : 0;
        }
        catch
        {
            return 0;
        }
    }

    private void ExtractSessionTeam(JsonElement gdEl, string propName, bool isAllyDefault, long localSid, List<MatchPlayerCandidate> output)
    {
        if (!gdEl.TryGetProperty(propName, out JsonElement teamEl) || teamEl.ValueKind != JsonValueKind.Array)
            return;

        foreach (JsonElement p in teamEl.EnumerateArray())
        {
            long sid = p.TryGetProperty("summonerId", out JsonElement sidEl) && sidEl.TryGetInt64(out long sv) ? sv : 0;
            string puuid = p.TryGetProperty("puuid", out JsonElement pEl) ? pEl.GetString() ?? string.Empty : string.Empty;
            int champId = p.TryGetProperty("championId", out JsonElement cEl) && cEl.TryGetInt32(out int cv) ? cv : 0;
            string gName = p.TryGetProperty("gameName", out JsonElement gnEl) ? gnEl.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(gName))
                gName = p.TryGetProperty("riotIdGameName", out JsonElement rgnEl) ? rgnEl.GetString() ?? string.Empty : string.Empty;
            string tLine = p.TryGetProperty("tagLine", out JsonElement tlEl) ? tlEl.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(tLine))
                tLine = p.TryGetProperty("riotIdTagLine", out JsonElement rtlEl) ? rtlEl.GetString() ?? string.Empty : string.Empty;
            string sName = p.TryGetProperty("summonerName", out JsonElement snEl) ? snEl.GetString() ?? string.Empty : string.Empty;
            string riotId = !string.IsNullOrWhiteSpace(gName) && !string.IsNullOrWhiteSpace(tLine) ? $"{gName}#{tLine}" : gName;
            string display = !string.IsNullOrWhiteSpace(riotId) ? riotId : sName;
            if (string.IsNullOrWhiteSpace(display) && champId <= 0) continue;

            output.Add(new MatchPlayerCandidate(
                RiotId: !string.IsNullOrWhiteSpace(riotId) ? riotId : display,
                Puuid: puuid,
                DisplayName: display,
                ChampionId: champId,
                ChampionName: champId > 0 ? _gameDataService.GetChampionName(champId) : "-",
                IsAlly: isAllyDefault,
                IsLocal: localSid > 0 && sid == localSid));
        }
    }

    private List<MatchPlayerCandidate> ParsePlayersFromEogRoot(JsonElement root)
    {
        var list = new List<MatchPlayerCandidate>();
        long localSummonerId = root.TryGetProperty("localPlayer", out JsonElement lpEl) &&
                               lpEl.TryGetProperty("summonerId", out JsonElement lsidEl) &&
                               lsidEl.TryGetInt64(out long lsid)
            ? lsid
            : 0;
        int localTeamId = lpEl.ValueKind == JsonValueKind.Object &&
                          lpEl.TryGetProperty("teamId", out JsonElement ltidEl) &&
                          ltidEl.TryGetInt32(out int ltid)
            ? ltid
            : 0;

        if (!root.TryGetProperty("teams", out JsonElement teamsEl) || teamsEl.ValueKind != JsonValueKind.Array)
            return list;

        if (localTeamId <= 0 && localSummonerId > 0)
        {
            foreach (JsonElement team in teamsEl.EnumerateArray())
            {
                int tid = team.TryGetProperty("teamId", out JsonElement tEl) && tEl.TryGetInt32(out int tv) ? tv : 0;
                if (team.TryGetProperty("players", out JsonElement playersEl) && playersEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement p in playersEl.EnumerateArray())
                    {
                        long sid = p.TryGetProperty("summonerId", out JsonElement sidEl) && sidEl.TryGetInt64(out long sVal) ? sVal : 0;
                        if (sid == localSummonerId && tid > 0)
                        {
                            localTeamId = tid;
                            break;
                        }
                    }
                }
                if (localTeamId > 0) break;
            }
        }

        foreach (JsonElement team in teamsEl.EnumerateArray())
        {
            int teamId = team.TryGetProperty("teamId", out JsonElement tidEl) && tidEl.TryGetInt32(out int tv) ? tv : 0;
            bool isAlly = localTeamId > 0 && teamId == localTeamId;
            if (!team.TryGetProperty("players", out JsonElement playersEl) || playersEl.ValueKind != JsonValueKind.Array)
                continue;

            foreach (JsonElement p in playersEl.EnumerateArray())
            {
                long sid = p.TryGetProperty("summonerId", out JsonElement sidEl) && sidEl.TryGetInt64(out long sVal) ? sVal : 0;
                int champId = p.TryGetProperty("championId", out JsonElement cEl) && cEl.TryGetInt32(out int cv) ? cv : 0;
                string puuid = p.TryGetProperty("puuid", out JsonElement puuidEl) ? puuidEl.GetString() ?? string.Empty : string.Empty;
                string sName = p.TryGetProperty("summonerName", out JsonElement snEl) ? snEl.GetString() ?? string.Empty : string.Empty;
                string gameName = p.TryGetProperty("riotIdGameName", out JsonElement gnEl) ? gnEl.GetString() ?? string.Empty : string.Empty;
                string tagLine = p.TryGetProperty("riotIdTagLine", out JsonElement tlEl) ? tlEl.GetString() ?? string.Empty : string.Empty;
                string riotId = !string.IsNullOrEmpty(gameName) && !string.IsNullOrEmpty(tagLine) ? $"{gameName}#{tagLine}" : gameName;
                string display = !string.IsNullOrEmpty(riotId) ? riotId : sName;

                list.Add(new MatchPlayerCandidate(
                    RiotId: !string.IsNullOrEmpty(riotId) ? riotId : display,
                    Puuid: puuid,
                    DisplayName: display,
                    ChampionId: champId,
                    ChampionName: champId > 0 ? _gameDataService.GetChampionName(champId) : "-",
                    IsAlly: isAlly,
                    IsLocal: localSummonerId > 0 && sid == localSummonerId));
            }
        }

        return list;
    }

    private string ResolveReportCategory(string? rawCategory)
    {
        string cat = string.IsNullOrWhiteSpace(rawCategory) ? "NEGATIVE_ATTITUDE" : rawCategory.Trim();
        if (cat.Equals("RANDOM", StringComparison.OrdinalIgnoreCase))
        {
            return FixedReportCategories[_rng.Next(FixedReportCategories.Length)];
        }
        return cat;
    }

    private async Task TryAutoReportAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            bool autoReportActive = AutoReportEnabled && FeatureFlags.IsEnabled(FeatureFlagKeys.PostGameHonorReport);
            string[] targets = autoReportActive ? ParseNameList(AutoReportTargetNames) : Array.Empty<string>();
            List<int> champTargets = autoReportActive
                ? (AutoReportChampionIds?.Where(id => id > 0).Distinct().ToList() ?? new List<int>())
                : new List<int>();
            bool reportAllEnemies = autoReportActive && AutoReportAllEnemies;
            bool reportSimplifiedId = AutoReportSimplifiedIdEnabled && FeatureFlags.IsEnabled(FeatureFlagKeys.AutoReportSimplifiedId);
            bool hasBlacklist = autoReportActive && AutoReportBlacklist != null && AutoReportBlacklist.Count > 0;

            if (targets.Length == 0 && champTargets.Count == 0 && !reportAllEnemies && !reportSimplifiedId && !hasBlacklist)
                return;

            using HttpResponseMessage eogResp = await client.GetAsync("/lol-end-of-game/v1/eog-stats-block", ct);
            if (!eogResp.IsSuccessStatusCode) return;

            string json = await eogResp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            long gameId = root.TryGetProperty("gameId", out JsonElement gidEl) && gidEl.TryGetInt64(out long gid) ? gid : 0;
            if (gameId <= 0 || gameId == _reportedGameId) return;

            List<MatchPlayerCandidate> eogPlayers = ParsePlayersFromEogRoot(root);
            if (eogPlayers.Count > 0)
            {
                _lastMatchPlayers = eogPlayers;
            }

            if (!AutoReportIncludeAllies && !AutoReportIncludeEnemies && !hasBlacklist)
            {
                _reportedGameId = gameId;
                EmitLog(LogCategory.Info, LocalizationService.Get("Log_AutoReportSkippedNoTeamSelected"));
                return;
            }

            long localSummonerId = root.TryGetProperty("localPlayer", out JsonElement lpEl) &&
                                   lpEl.TryGetProperty("summonerId", out JsonElement lsidEl) &&
                                   lsidEl.TryGetInt64(out long lsid)
                ? lsid
                : 0;
            int localTeamId = lpEl.ValueKind == JsonValueKind.Object &&
                              lpEl.TryGetProperty("teamId", out JsonElement ltidEl) &&
                              ltidEl.TryGetInt32(out int ltid)
                ? ltid
                : 0;

            if (!root.TryGetProperty("teams", out JsonElement teamsEl) || teamsEl.ValueKind != JsonValueKind.Array)
                return;

            if (localTeamId <= 0 && localSummonerId > 0)
            {
                foreach (JsonElement team in teamsEl.EnumerateArray())
                {
                    int tid = team.TryGetProperty("teamId", out JsonElement tEl) && tEl.TryGetInt32(out int tv) ? tv : 0;
                    if (team.TryGetProperty("players", out JsonElement playersEl) && playersEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement p in playersEl.EnumerateArray())
                        {
                            long sid = p.TryGetProperty("summonerId", out JsonElement sidEl) && sidEl.TryGetInt64(out long sVal) ? sVal : 0;
                            if (sid == localSummonerId && tid > 0)
                            {
                                localTeamId = tid;
                                break;
                            }
                        }
                    }
                    if (localTeamId > 0) break;
                }
            }

            _reportedGameId = gameId;
            var reportedSids = new HashSet<long>();

            foreach (JsonElement team in teamsEl.EnumerateArray())
            {
                int teamId = team.TryGetProperty("teamId", out JsonElement tidEl) && tidEl.TryGetInt32(out int tv) ? tv : 0;
                bool isAllyTeam = localTeamId > 0 && teamId > 0 && teamId == localTeamId;
                bool isEnemyTeam = localTeamId > 0 && teamId > 0 && teamId != localTeamId;
                bool teamAllowed = localTeamId <= 0 || teamId <= 0 ||
                                   (isAllyTeam && AutoReportIncludeAllies) ||
                                   (isEnemyTeam && AutoReportIncludeEnemies);
                if (!teamAllowed && !hasBlacklist) continue;

                if (!team.TryGetProperty("players", out JsonElement playersEl) || playersEl.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (JsonElement p in playersEl.EnumerateArray())
                {
                    long sid = p.TryGetProperty("summonerId", out JsonElement sidEl) && sidEl.TryGetInt64(out long sVal) ? sVal : 0;
                    if (sid <= 0 || sid == localSummonerId || !reportedSids.Add(sid)) continue;

                    int champId = p.TryGetProperty("championId", out JsonElement cEl) && cEl.TryGetInt32(out int cv) ? cv : 0;
                    string puuid = p.TryGetProperty("puuid", out JsonElement puuidEl) ? puuidEl.GetString() ?? string.Empty : string.Empty;
                    string sName = p.TryGetProperty("summonerName", out JsonElement snEl) ? snEl.GetString() ?? string.Empty : string.Empty;
                    string gameName = p.TryGetProperty("riotIdGameName", out JsonElement gnEl) ? gnEl.GetString() ?? string.Empty : string.Empty;
                    string tagLine = p.TryGetProperty("riotIdTagLine", out JsonElement tlEl) ? tlEl.GetString() ?? string.Empty : string.Empty;
                    string riotId = !string.IsNullOrEmpty(gameName) && !string.IsNullOrEmpty(tagLine) ? $"{gameName}#{tagLine}" : gameName;
                    string display = !string.IsNullOrEmpty(riotId) ? riotId : sName;

                    BlacklistEntry? blacklistHit = FindBlacklistMatch(puuid, riotId, gameName, sName, display);

                    bool matchedName = teamAllowed && targets.Length > 0 && Array.Exists(targets, t =>
                        (!string.IsNullOrEmpty(sName) && sName.Equals(t, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrEmpty(gameName) && gameName.Equals(t, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrEmpty(riotId) && riotId.Equals(t, StringComparison.OrdinalIgnoreCase)));

                    bool matchedChamp = teamAllowed && champId > 0 && champTargets.Contains(champId);
                    bool matchedAllEnemy = teamAllowed && reportAllEnemies && isEnemyTeam;
                    bool matchedSimplifiedId = teamAllowed && reportSimplifiedId &&
                        (ChineseConverter.ContainsSimplifiedChinese(gameName) ||
                         ChineseConverter.ContainsSimplifiedChinese(sName));

                    if (blacklistHit == null && !matchedName && !matchedChamp && !matchedAllEnemy && !matchedSimplifiedId) continue;

                    string category;
                    string comment;
                    string reasonTag;
                    if (blacklistHit != null)
                    {
                        category = ResolveReportCategory(blacklistHit.Reason);
                        comment = (blacklistHit.Note ?? string.Empty).Trim();
                        reasonTag = $"小黑屋/{category}";
                    }
                    else
                    {
                        bool useSimpRuleOnly = matchedSimplifiedId && !matchedName && !matchedChamp && !matchedAllEnemy;
                        category = useSimpRuleOnly
                            ? ResolveReportCategory(AutoReportSimplifiedIdCategory)
                            : ResolveReportCategory(AutoReportCategory);
                        comment = useSimpRuleOnly
                            ? (AutoReportSimplifiedIdComment ?? string.Empty).Trim()
                            : (AutoReportComment ?? string.Empty).Trim();
                        reasonTag = matchedSimplifiedId ? $"簡體ID/{category}" : category;
                    }

                    string payload = JsonSerializer.Serialize(new
                    {
                        gameId,
                        offenderPuuid = puuid,
                        offenderSummonerId = sid,
                        categories = new[] { category },
                        comment
                    });
                    using StringContent content = new(payload, Encoding.UTF8, "application/json");
                    using HttpResponseMessage repResp = await client.PostAsync("/lol-player-report-sender/v1/end-of-game-reports", content, ct);

                    string displayWithReason = $"{display} [{reasonTag}]";

                    if (repResp.IsSuccessStatusCode)
                    {
                        EmitLog(LogCategory.Lcu, LocalizationService.Format("Log_AutoReportSuccess", displayWithReason));
                    }
                    else
                    {
                        EmitLog(LogCategory.Warn, LocalizationService.Format("Log_AutoReportFailed", displayWithReason, (int)repResp.StatusCode));
                    }
                }
            }

            if (AutoReportSingleMatchOnly && (champTargets.Count > 0 || reportAllEnemies))
            {
                AutoReportSingleMatchConsumed?.Invoke();
            }
        }
        catch
        {
            // Ignore transient report errors
        }
    }

    private static string[] ParseNameList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<string>();
        return raw.Split(new[] { ',', '\n', '\r', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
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
