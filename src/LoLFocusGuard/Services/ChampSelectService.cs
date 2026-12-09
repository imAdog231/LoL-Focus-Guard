using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public enum ChampSelectSubPhase
{
    Unknown,
    Planning,
    Banning,
    Picking,
    Finalization
}

public sealed class ChampSelectService
{
    private sealed class PendingLocalChatNotice
    {
        public string? ChatRoomId { get; init; }
        public string Body { get; init; } = string.Empty;
        public int Attempts { get; set; }
    }

    private readonly GameDataService _gameData;
    private readonly object _settingsLock = new();
    private readonly object _localChatQueueLock = new();
    private readonly List<PendingLocalChatNotice> _pendingLocalChatNotices = new();
    private Task? _localChatDrainTask;
    private CancellationTokenSource? _sessionChatCts;
    private DateTime _chatConversationFirstReadyUtc = DateTime.MinValue;

    private bool _aramSniperEnabled;
    private List<int> _aramWishlist = new();
    private bool _aramAutoSpellsEnabled;
    private bool _aramDefaultSpellEnabled = true;
    private int _aramDefaultSpell1Id = 4;
    private int _aramDefaultSpell2Id = 32;
    private List<ChampionSpellRule> _aramSpellRules = new();
    private bool _autoSpellsEnabled;
    private List<ChampionSpellRule> _spellRules = new();
    private bool _autoHoverEnabled;
    private List<int> _autoHoverChampionIds = new();
    private SpellRuleMode _autoHoverMode = SpellRuleMode.All;
    private bool _autoLockInEnabled;
    private int _autoLockInRemainingSeconds = 5;
    private bool _autoBanEnabled;
    private List<int> _autoBanChampionIds = new();
    private bool _autoBanConfirmEnabled = true;
    private int _autoBanConfirmRemainingSeconds = 5;
    private bool _autoChatEnabled;
    private string _autoChatMessage = string.Empty;
    private int _autoChatDelayMs = 1500;
    private bool _localChatNotifyEnabled = true;

    private string? _sessionGameMode;
    private int _sessionMapId;
    private int _sessionQueueId;
    private bool _sessionIsCustom;
    private string? _lastAramBenchLogSignature;
    private DateTime _champSelectEnteredUtc = DateTime.MinValue;
    private bool _autoChatSent;
    private int _autoChatAttempts;
    private string? _cachedChampSelectConvId;
    private DateTime _lastSwapAttemptUtc = DateTime.MinValue;
    private readonly Dictionary<int, DateTime> _perChampSwapCooldown = new();

    private DateTime _lastSpellPatchUtc = DateTime.MinValue;
    private int _lastPatchedChampId;
    private int _lastTargetSpell1;
    private int _lastTargetSpell2;
    private volatile bool _forceSpellReapply;
    private volatile bool _forceReevaluate;
    private int _spellPatchRetryCount;

    public ChampSelectSubPhase CurrentSubPhase { get; private set; } = ChampSelectSubPhase.Unknown;
    public string CurrentTimerPhase { get; private set; } = string.Empty;
    public bool IsCriticalPopupWindow { get; private set; }
    public bool IsInEntryGuardWindow => DateTime.UtcNow < _enteredChampSelectGuardUntilUtc;

    private readonly object _timerSnapshotLock = new();
    private string _timerSnapshotKey = string.Empty;
    private long _timerSnapshotRemainingMs = -1;
    private DateTime _timerSnapshotUtc = DateTime.MinValue;
    private DateTime _enteredChampSelectGuardUntilUtc = DateTime.MinValue;
    private DateTime _transitionGuardUntilUtc = DateTime.MinValue;

    public double CurrentPhaseTimeLeftSeconds
    {
        get
        {
            long snapMs;
            DateTime snapUtc;
            lock (_timerSnapshotLock)
            {
                snapMs = _timerSnapshotRemainingMs;
                snapUtc = _timerSnapshotUtc;
            }
            if (snapMs < 0 || snapUtc == DateTime.MinValue)
                return -1.0;

            double elapsedMs = Math.Max(0.0, (DateTime.UtcNow - snapUtc).TotalMilliseconds);
            return Math.Max(0.0, (snapMs - elapsedMs) / 1000.0);
        }
    }

    private string _lastTimerPhase = string.Empty;
    private DateTime _lastCriticalPulseUtc = DateTime.MinValue;

    private int _autoHoveredActionId = -1;
    private int _autoLockedActionId = -1;
    private DateTime _lastHoverPatchUtc = DateTime.MinValue;
    private int _autoBanHoveredActionId = -1;
    private int _autoBanConfirmedActionId = -1;
    private DateTime _lastBanPatchUtc = DateTime.MinValue;

    public event Action<LogEntry>? LogEmitted;
    public event Action<ChampSelectSubPhase>? SubPhaseChanged;
    public event Action<string, int>? CriticalGuardWindowTriggered;

    public ChampSelectService(GameDataService gameData)
    {
        _gameData = gameData;
    }

    public void UpdateSettings(AppSettings settings)
    {
        lock (_settingsLock)
        {
            _aramSniperEnabled = settings.AramBenchSniperEnabled;
            _aramWishlist = settings.AramWishlistChampionIds.ToList();
            _aramAutoSpellsEnabled = settings.AramAutoSummonerSpellsEnabled;
            _aramDefaultSpellEnabled = settings.AramDefaultSpellEnabled;
            _aramDefaultSpell1Id = settings.AramDefaultSpell1Id;
            _aramDefaultSpell2Id = settings.AramDefaultSpell2Id;
            _aramSpellRules = settings.AramChampionSpellRules
                .Select(r => new ChampionSpellRule
                {
                    ChampionId = r.ChampionId,
                    ChampionName = r.ChampionName,
                    Spell1Id = r.Spell1Id,
                    Spell2Id = r.Spell2Id,
                    Mode = SpellRuleMode.AramOnly
                })
                .ToList();
            _autoSpellsEnabled = settings.AutoSummonerSpellsEnabled;
            _spellRules = settings.ChampionSpellRules
                .Select(r => new ChampionSpellRule
                {
                    ChampionId = r.ChampionId,
                    ChampionName = r.ChampionName,
                    Spell1Id = r.Spell1Id,
                    Spell2Id = r.Spell2Id,
                    Mode = r.Mode
                })
                .ToList();
            _autoHoverEnabled = settings.AutoHoverEnabled;
            _autoHoverChampionIds = settings.AutoHoverChampionIds
                .Where(id => id > 0)
                .Distinct()
                .Take(3)
                .ToList();
            _autoHoverMode = settings.AutoHoverMode;
            _autoLockInEnabled = settings.AutoLockInEnabled;
            _autoLockInRemainingSeconds = Math.Clamp(settings.AutoLockInRemainingSeconds, 1, 15);
            _autoBanEnabled = settings.AutoBanEnabled;
            _autoBanChampionIds = settings.AutoBanChampionIds
                .Where(id => id > 0)
                .Distinct()
                .Take(3)
                .ToList();
            _autoBanConfirmEnabled = settings.AutoBanConfirmEnabled;
            _autoBanConfirmRemainingSeconds = Math.Clamp(settings.AutoBanConfirmRemainingSeconds, 1, 15);
            _autoChatEnabled = settings.ChampSelectAutoChatEnabled && FeatureFlags.IsEnabled(FeatureFlagKeys.ChampSelectAutoChat);
            _autoChatMessage = (settings.ChampSelectAutoChatMessage ?? string.Empty).Trim();
            _autoChatDelayMs = Math.Clamp(settings.ChampSelectAutoChatDelayMs, 300, 10000);
            _localChatNotifyEnabled = settings.ChampSelectLocalChatNotifyEnabled;
        }
    }

    public void ForceReapplySpells()
    {
        _forceSpellReapply = true;
    }

    public void ForceReevaluateNow()
    {
        _forceReevaluate = true;
        _forceSpellReapply = true;
    }

    public void ResetSessionState()
    {
        _sessionGameMode = null;
        _sessionMapId = 0;
        _sessionQueueId = 0;
        _sessionIsCustom = false;
        _lastAramBenchLogSignature = null;
        _champSelectEnteredUtc = DateTime.MinValue;
        _autoChatSent = false;
        _autoChatAttempts = 0;
        _cachedChampSelectConvId = null;
        _chatConversationFirstReadyUtc = DateTime.MinValue;
        lock (_localChatQueueLock)
        {
            _pendingLocalChatNotices.Clear();
            try
            {
                _sessionChatCts?.Cancel();
                _sessionChatCts?.Dispose();
            }
            catch
            {
                // Ignore CTS cleanup errors
            }
            _sessionChatCts = null;
            _localChatDrainTask = null;
        }
        if (CurrentSubPhase != ChampSelectSubPhase.Unknown)
        {
            CurrentSubPhase = ChampSelectSubPhase.Unknown;
        }
        CurrentTimerPhase = string.Empty;
        lock (_timerSnapshotLock)
        {
            _timerSnapshotKey = string.Empty;
            _timerSnapshotRemainingMs = -1;
            _timerSnapshotUtc = DateTime.MinValue;
        }
        _enteredChampSelectGuardUntilUtc = DateTime.MinValue;
        _transitionGuardUntilUtc = DateTime.MinValue;
        IsCriticalPopupWindow = false;
        _lastTimerPhase = string.Empty;
        _lastCriticalPulseUtc = DateTime.MinValue;
        _lastSwapAttemptUtc = DateTime.MinValue;
        _perChampSwapCooldown.Clear();
        _lastSpellPatchUtc = DateTime.MinValue;
        _lastPatchedChampId = 0;
        _lastTargetSpell1 = 0;
        _lastTargetSpell2 = 0;
        _forceSpellReapply = false;
        _spellPatchRetryCount = 0;
        _autoHoveredActionId = -1;
        _autoLockedActionId = -1;
        _lastHoverPatchUtc = DateTime.MinValue;
        _autoBanHoveredActionId = -1;
        _autoBanConfirmedActionId = -1;
        _lastBanPatchUtc = DateTime.MinValue;
    }

    public async Task PollChampSelectAsync(HttpClient client, CancellationToken ct)
    {
        if (_forceReevaluate)
        {
            _forceReevaluate = false;
            _lastSwapAttemptUtc = DateTime.MinValue;
            _perChampSwapCooldown.Clear();
            _lastSpellPatchUtc = DateTime.MinValue;
            _lastPatchedChampId = 0;
            _lastTargetSpell1 = 0;
            _lastTargetSpell2 = 0;
            _spellPatchRetryCount = 0;
            _lastHoverPatchUtc = DateTime.MinValue;
            _lastBanPatchUtc = DateTime.MinValue;
            _autoHoveredActionId = -1;
            _autoBanHoveredActionId = -1;
            _lastAramBenchLogSignature = null;
        }

        bool aramEnabled;
        List<int> wishlist;
        bool aramSpellsEnabled;
        bool aramDefaultEnabled;
        int aramDefaultSpell1;
        int aramDefaultSpell2;
        List<ChampionSpellRule> aramRules;
        bool spellsEnabled;
        List<ChampionSpellRule> rules;
        bool autoHoverEnabled;
        List<int> hoverChamps;
        SpellRuleMode hoverMode;
        bool autoLockEnabled;
        int lockRemainingSec;
        bool autoBanEnabled;
        List<int> banChamps;
        bool autoBanConfirmEnabled;
        int banConfirmSec;
        bool autoChatEnabled;
        string autoChatMsg;
        int autoChatDelayMs;

        lock (_settingsLock)
        {
            aramEnabled = _aramSniperEnabled;
            wishlist = _aramWishlist;
            aramSpellsEnabled = _aramAutoSpellsEnabled;
            aramDefaultEnabled = _aramDefaultSpellEnabled;
            aramDefaultSpell1 = _aramDefaultSpell1Id;
            aramDefaultSpell2 = _aramDefaultSpell2Id;
            aramRules = _aramSpellRules;
            spellsEnabled = _autoSpellsEnabled;
            rules = _spellRules;
            autoHoverEnabled = _autoHoverEnabled;
            hoverChamps = _autoHoverChampionIds;
            hoverMode = _autoHoverMode;
            autoLockEnabled = _autoLockInEnabled;
            lockRemainingSec = _autoLockInRemainingSeconds;
            autoBanEnabled = _autoBanEnabled;
            banChamps = _autoBanChampionIds;
            autoBanConfirmEnabled = _autoBanConfirmEnabled;
            banConfirmSec = _autoBanConfirmRemainingSeconds;
            autoChatEnabled = _autoChatEnabled;
            autoChatMsg = _autoChatMessage;
            autoChatDelayMs = _autoChatDelayMs;
        }

        if (_champSelectEnteredUtc == DateTime.MinValue)
        {
            _champSelectEnteredUtc = DateTime.UtcNow;
            _enteredChampSelectGuardUntilUtc = _champSelectEnteredUtc.AddSeconds(2.5);
            CriticalGuardWindowTriggered?.Invoke("ChampSelect:Enter", 2500);
        }

        if (string.IsNullOrEmpty(_sessionGameMode))
        {
            (_sessionGameMode, _sessionMapId, _sessionQueueId, _sessionIsCustom) = await FetchGameModeAsync(client, ct);
        }

        using HttpResponseMessage resp = await client.GetAsync("/lol-champ-select/v1/session", ct);
        if (!resp.IsSuccessStatusCode) return;

        string json = await resp.Content.ReadAsStringAsync(ct);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        if (!root.TryGetProperty("localPlayerCellId", out JsonElement cellEl) || !cellEl.TryGetInt32(out int localCellId))
            return;

        ChampSelectSubPhase newSubPhase = DetectSubPhase(root, localCellId);
        string timerPhase = string.Empty;
        long rawRemainingMs = -1;
        long internalEpochMs = 0;
        if (root.TryGetProperty("timer", out JsonElement timerInfoEl) && timerInfoEl.ValueKind == JsonValueKind.Object)
        {
            if (timerInfoEl.TryGetProperty("phase", out JsonElement tPhaseEl))
                timerPhase = (tPhaseEl.GetString() ?? string.Empty).Trim();

            if (timerInfoEl.TryGetProperty("adjustedTimeLeftInPhase", out JsonElement adjMsEl) &&
                adjMsEl.TryGetInt64(out long adjMs) && adjMs >= 0)
            {
                rawRemainingMs = adjMs;
            }
            else if (timerInfoEl.TryGetProperty("internalPhaseTimeLeft", out JsonElement intMsEl) &&
                     intMsEl.TryGetInt64(out long intMs) && intMs >= 0)
            {
                rawRemainingMs = intMs;
            }

            if (timerInfoEl.TryGetProperty("internalNowInEpochMs", out JsonElement epochEl) &&
                epochEl.TryGetInt64(out long ep) && ep > 0)
            {
                internalEpochMs = ep;
            }
        }

        CurrentTimerPhase = timerPhase;

        if (rawRemainingMs >= 0)
        {
            string snapshotKey = $"{timerPhase}|{newSubPhase}|{rawRemainingMs}|{internalEpochMs}";
            lock (_timerSnapshotLock)
            {
                if (!string.Equals(snapshotKey, _timerSnapshotKey, StringComparison.Ordinal))
                {
                    long effectiveRemainingMs = rawRemainingMs;
                    if (internalEpochMs > 0)
                    {
                        long skewMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - internalEpochMs;
                        if (skewMs > 0 && skewMs <= rawRemainingMs)
                        {
                            effectiveRemainingMs = rawRemainingMs - skewMs;
                        }
                    }

                    _timerSnapshotKey = snapshotKey;
                    _timerSnapshotRemainingMs = effectiveRemainingMs;
                    _timerSnapshotUtc = DateTime.UtcNow;
                }
            }
        }

        double secLeft = CurrentPhaseTimeLeftSeconds;

        bool subPhaseChanged = newSubPhase != CurrentSubPhase;
        bool timerPhaseChanged = !string.IsNullOrEmpty(timerPhase) &&
                                 !string.Equals(timerPhase, _lastTimerPhase, StringComparison.OrdinalIgnoreCase);

        if (subPhaseChanged)
        {
            ChampSelectSubPhase prevSubPhase = CurrentSubPhase;
            CurrentSubPhase = newSubPhase;
            SubPhaseChanged?.Invoke(newSubPhase);
            if (prevSubPhase == ChampSelectSubPhase.Banning ||
                newSubPhase == ChampSelectSubPhase.Finalization ||
                timerPhaseChanged)
            {
                _transitionGuardUntilUtc = DateTime.UtcNow.AddSeconds(2.0);
                CriticalGuardWindowTriggered?.Invoke($"Transition:{prevSubPhase}->{newSubPhase}", 2000);
            }
        }
        else if (timerPhaseChanged)
        {
            _transitionGuardUntilUtc = DateTime.UtcNow.AddSeconds(2.0);
            CriticalGuardWindowTriggered?.Invoke($"TimerPhase:{timerPhase}", 2000);
        }

        _lastTimerPhase = timerPhase;

        DateTime utcNow = DateTime.UtcNow;
        bool inFinalTwelveSeconds = secLeft >= 0.0 && secLeft <= 12.0;
        bool inEntryGuard = utcNow < _enteredChampSelectGuardUntilUtc;
        bool inTransitionGuard = utcNow < _transitionGuardUntilUtc;
        IsCriticalPopupWindow = inFinalTwelveSeconds || inEntryGuard || inTransitionGuard;
        if (inFinalTwelveSeconds && (utcNow - _lastCriticalPulseUtc).TotalMilliseconds >= 1000)
        {
            _lastCriticalPulseUtc = utcNow;
            CriticalGuardWindowTriggered?.Invoke($"Countdown:{CurrentSubPhase}:{Math.Max(0, (int)Math.Ceiling(secLeft))}s", 1600);
        }

        if (!aramEnabled &&
            !aramSpellsEnabled &&
            !spellsEnabled &&
            !(autoChatEnabled && !string.IsNullOrWhiteSpace(autoChatMsg)) &&
            !(autoHoverEnabled && hoverChamps.Count > 0) &&
            !(autoBanEnabled && banChamps.Count > 0))
        {
            return;
        }

        string? chatRoomId = null;
        if (root.TryGetProperty("chatDetails", out JsonElement chatDetailsEl) &&
            chatDetailsEl.ValueKind == JsonValueKind.Object &&
            chatDetailsEl.TryGetProperty("multiUserChatId", out JsonElement mucEl))
        {
            chatRoomId = mucEl.GetString();
        }

        int myChampId = 0;
        int mySpell1 = 0;
        int mySpell2 = 0;

        if (root.TryGetProperty("myTeam", out JsonElement teamEl) && teamEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement member in teamEl.EnumerateArray())
            {
                int cellId = member.TryGetProperty("cellId", out JsonElement mc) && mc.TryGetInt32(out int cVal) ? cVal : -1;
                if (cellId != localCellId) continue;

                myChampId = member.TryGetProperty("championId", out JsonElement chEl) && chEl.TryGetInt32(out int chVal) ? chVal : 0;
                mySpell1 = member.TryGetProperty("spell1Id", out JsonElement s1El) && s1El.TryGetInt32(out int s1Val) ? s1Val : 0;
                mySpell2 = member.TryGetProperty("spell2Id", out JsonElement s2El) && s2El.TryGetInt32(out int s2Val) ? s2Val : 0;
                break;
            }
        }

        bool benchEnabled = root.TryGetProperty("benchEnabled", out JsonElement beEl) && beEl.ValueKind == JsonValueKind.True;
        bool isAramMode = benchEnabled ||
                          _sessionMapId == 12 ||
                          (_sessionGameMode ?? string.Empty).Equals("ARAM", StringComparison.OrdinalIgnoreCase);
        if (isAramMode && !(_sessionGameMode ?? string.Empty).Equals("ARAM", StringComparison.OrdinalIgnoreCase))
        {
            _sessionGameMode = "ARAM";
        }

        // 1. ARAM Bench Sniper & Candidate Card Auto-Select
        if (isAramMode && aramEnabled)
        {
            string aramModeLabel = _sessionIsCustom ? "Custom-ARAM" : "ARAM";
            await EvaluateAramBenchAsync(client, aramModeLabel, localCellId, myChampId, wishlist, benchEnabled, root, chatRoomId, ct);
        }

        // 2. Champion -> Summoner Spells Auto-Switch (ARAM vs. Summoner's Rift)
        if (isAramMode)
        {
            if (aramSpellsEnabled && (myChampId > 0 || aramDefaultEnabled))
            {
                await TryApplyAramSummonerSpellsAsync(
                    client,
                    myChampId,
                    mySpell1,
                    mySpell2,
                    aramRules,
                    aramDefaultEnabled,
                    aramDefaultSpell1,
                    aramDefaultSpell2,
                    chatRoomId,
                    ct);
            }
        }
        else if (spellsEnabled && myChampId > 0 && rules.Count > 0)
        {
            await TryApplySummonerSpellsAsync(client, myChampId, mySpell1, mySpell2, rules, chatRoomId, ct);
        }

        // 3. Auto Ban (Summoner's Rift)
        if (autoBanEnabled && banChamps.Count > 0)
        {
            await TryAutoBanAsync(
                client,
                root,
                localCellId,
                banChamps,
                autoBanConfirmEnabled,
                banConfirmSec,
                ct);
        }

        // 4. Auto Hover & Lock-in
        if (autoHoverEnabled && hoverChamps.Count > 0)
        {
            await TryAutoHoverAndLockInAsync(
                client,
                root,
                localCellId,
                hoverChamps,
                hoverMode,
                autoLockEnabled,
                lockRemainingSec,
                chatRoomId,
                ct);
        }

        // 5. Champ Select Auto Chat (Beta/Dev)
        if (autoChatEnabled &&
            !_autoChatSent &&
            _autoChatAttempts < 3 &&
            !string.IsNullOrWhiteSpace(autoChatMsg) &&
            (DateTime.UtcNow - _champSelectEnteredUtc).TotalMilliseconds >= autoChatDelayMs)
        {
            await TrySendChampSelectAutoChatAsync(client, autoChatMsg, ct);
        }
    }

    private async Task TrySendChampSelectAutoChatAsync(HttpClient client, string message, CancellationToken ct)
    {
        _autoChatAttempts++;
        try
        {
            using HttpResponseMessage convResp = await client.GetAsync("/lol-chat/v1/conversations", ct);
            if (!convResp.IsSuccessStatusCode) return;

            string json = await convResp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return;

            string? convId = null;
            foreach (JsonElement conv in doc.RootElement.EnumerateArray())
            {
                string type = conv.TryGetProperty("type", out JsonElement tEl) ? tEl.GetString() ?? string.Empty : string.Empty;
                string id = conv.TryGetProperty("id", out JsonElement iEl) ? iEl.GetString() ?? string.Empty : string.Empty;
                if (type.Equals("championSelect", StringComparison.OrdinalIgnoreCase) ||
                    id.Contains("champ-select", StringComparison.OrdinalIgnoreCase))
                {
                    convId = id;
                    break;
                }
            }

            if (string.IsNullOrWhiteSpace(convId)) return;

            string payload = JsonSerializer.Serialize(new { body = message });
            using StringContent content = new(payload, Encoding.UTF8, "application/json");
            using HttpResponseMessage sendResp = await client.PostAsync(
                $"/lol-chat/v1/conversations/{Uri.EscapeDataString(convId)}/messages",
                content,
                ct);

            if (sendResp.IsSuccessStatusCode)
            {
                _autoChatSent = true;
                LogEmitted?.Invoke(new LogEntry(LogCategory.Lcu, LocalizationService.Format("Log_ChampSelectAutoChatSent", message)));
            }
            else if (_autoChatAttempts >= 3)
            {
                LogEmitted?.Invoke(new LogEntry(LogCategory.Warn, LocalizationService.Format("Log_ChampSelectAutoChatFailed", (int)sendResp.StatusCode)));
            }
        }
        catch
        {
            // Ignore transient chat errors
        }
    }

    private async Task TryAutoBanAsync(
        HttpClient client,
        JsonElement root,
        int localCellId,
        List<int> banChamps,
        bool confirmEnabled,
        int confirmRemainingSec,
        CancellationToken ct)
    {
        if ((_sessionGameMode ?? string.Empty).Equals("ARAM", StringComparison.OrdinalIgnoreCase))
            return;

        if (!root.TryGetProperty("actions", out JsonElement actionsEl) || actionsEl.ValueKind != JsonValueKind.Array)
            return;

        var unavailable = new HashSet<int>();
        var teammateIntents = new HashSet<int>();

        if (root.TryGetProperty("bans", out JsonElement bansEl) && bansEl.ValueKind == JsonValueKind.Object)
        {
            CollectIntArray(bansEl, "myTeamBans", unavailable);
            CollectIntArray(bansEl, "theirTeamBans", unavailable);
        }

        if (root.TryGetProperty("myTeam", out JsonElement myTeamEl) && myTeamEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement member in myTeamEl.EnumerateArray())
            {
                int cellId = member.TryGetProperty("cellId", out JsonElement cEl) && cEl.TryGetInt32(out int cVal) ? cVal : -1;
                if (cellId != localCellId &&
                    member.TryGetProperty("championPickIntent", out JsonElement intentEl) &&
                    intentEl.TryGetInt32(out int intentVal) && intentVal > 0)
                {
                    teammateIntents.Add(intentVal);
                }
                if (member.TryGetProperty("championId", out JsonElement chEl) && chEl.TryGetInt32(out int chVal) && chVal > 0)
                {
                    unavailable.Add(chVal);
                }
            }
        }

        int activeBanActionId = -1;
        int currentActionChampId = 0;

        foreach (JsonElement group in actionsEl.EnumerateArray())
        {
            if (group.ValueKind != JsonValueKind.Array) continue;
            foreach (JsonElement action in group.EnumerateArray())
            {
                string type = action.TryGetProperty("type", out JsonElement tEl) ? tEl.GetString() ?? string.Empty : string.Empty;
                int actorCellId = action.TryGetProperty("actorCellId", out JsonElement acEl) && acEl.TryGetInt32(out int ac) ? ac : -1;
                int champId = action.TryGetProperty("championId", out JsonElement chEl) && chEl.TryGetInt32(out int ch) ? ch : 0;
                bool completed = action.TryGetProperty("completed", out JsonElement coEl) && coEl.ValueKind == JsonValueKind.True;
                bool inProgress = action.TryGetProperty("isInProgress", out JsonElement ipEl) && ipEl.ValueKind == JsonValueKind.True;

                if (type.Equals("ban", StringComparison.OrdinalIgnoreCase) && completed && champId > 0)
                {
                    unavailable.Add(champId);
                }

                if (type.Equals("ban", StringComparison.OrdinalIgnoreCase) &&
                    actorCellId == localCellId &&
                    !completed &&
                    inProgress &&
                    action.TryGetProperty("id", out JsonElement idEl) &&
                    idEl.TryGetInt32(out int actionId))
                {
                    activeBanActionId = actionId;
                    currentActionChampId = champId;
                }
            }
        }

        if (activeBanActionId < 0) return;

        int effectiveChampId = currentActionChampId;
        bool needHover = (_autoBanHoveredActionId != activeBanActionId && currentActionChampId == 0) ||
                         (currentActionChampId > 0 && (unavailable.Contains(currentActionChampId) || teammateIntents.Contains(currentActionChampId)));

        if (needHover && (DateTime.UtcNow - _lastBanPatchUtc).TotalMilliseconds >= 1200)
        {
            int targetChampId = banChamps.FirstOrDefault(id => !unavailable.Contains(id) && !teammateIntents.Contains(id));
            if (targetChampId > 0 && targetChampId != currentActionChampId)
            {
                _lastBanPatchUtc = DateTime.UtcNow;
                string hoverPayload = JsonSerializer.Serialize(new { championId = targetChampId, completed = false });
                using StringContent hoverContent = new(hoverPayload, Encoding.UTF8, "application/json");
                using HttpResponseMessage hoverResp = await client.PatchAsync(
                    $"/lol-champ-select/v1/session/actions/{activeBanActionId}",
                    hoverContent,
                    ct);

                if (hoverResp.IsSuccessStatusCode)
                {
                    _autoBanHoveredActionId = activeBanActionId;
                    effectiveChampId = targetChampId;
                    LogEmitted?.Invoke(new LogEntry(
                        LogCategory.Lcu,
                        LocalizationService.Format("Log_AutoBanHovered", _gameData.GetChampionName(targetChampId))));
                }
            }
        }

        if (!confirmEnabled || _autoBanConfirmedActionId == activeBanActionId || effectiveChampId <= 0)
            return;

        if (!root.TryGetProperty("timer", out JsonElement timerEl) ||
            !timerEl.TryGetProperty("adjustedTimeLeftInPhase", out JsonElement msEl) ||
            !msEl.TryGetInt64(out long msLeft))
        {
            return;
        }

        double secLeft = msLeft / 1000.0;
        if (secLeft > 0.0 && secLeft <= confirmRemainingSec)
        {
            string confirmPayload = JsonSerializer.Serialize(new { championId = effectiveChampId, completed = true });
            using StringContent confirmContent = new(confirmPayload, Encoding.UTF8, "application/json");
            using HttpResponseMessage confirmResp = await client.PatchAsync(
                $"/lol-champ-select/v1/session/actions/{activeBanActionId}",
                confirmContent,
                ct);

            if (confirmResp.IsSuccessStatusCode)
            {
                _autoBanConfirmedActionId = activeBanActionId;
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Lcu,
                    LocalizationService.Format("Log_AutoBanConfirmed", _gameData.GetChampionName(effectiveChampId), Math.Max(1, (int)Math.Ceiling(secLeft)))));
            }
        }
    }

    private async Task TryAutoHoverAndLockInAsync(
        HttpClient client,
        JsonElement root,
        int localCellId,
        List<int> hoverChamps,
        SpellRuleMode hoverMode,
        bool autoLockEnabled,
        int lockRemainingSec,
        string? chatRoomId,
        CancellationToken ct)
    {
        if (!DoesModeMatch(_sessionGameMode ?? string.Empty, hoverMode))
            return;

        if (!root.TryGetProperty("actions", out JsonElement actionsEl) || actionsEl.ValueKind != JsonValueKind.Array)
            return;

        var unavailable = new HashSet<int>();
        if (root.TryGetProperty("bans", out JsonElement bansEl) && bansEl.ValueKind == JsonValueKind.Object)
        {
            CollectIntArray(bansEl, "myTeamBans", unavailable);
            CollectIntArray(bansEl, "theirTeamBans", unavailable);
        }

        CollectTeamPickedChampions(root, "myTeam", localCellId, unavailable);
        CollectTeamPickedChampions(root, "theirTeam", -1, unavailable);

        int activePickActionId = -1;
        int currentActionChampId = 0;

        foreach (JsonElement group in actionsEl.EnumerateArray())
        {
            if (group.ValueKind != JsonValueKind.Array) continue;
            foreach (JsonElement action in group.EnumerateArray())
            {
                string type = action.TryGetProperty("type", out JsonElement tEl) ? tEl.GetString() ?? string.Empty : string.Empty;
                int actorCellId = action.TryGetProperty("actorCellId", out JsonElement acEl) && acEl.TryGetInt32(out int ac) ? ac : -1;
                int champId = action.TryGetProperty("championId", out JsonElement chEl) && chEl.TryGetInt32(out int ch) ? ch : 0;
                bool completed = action.TryGetProperty("completed", out JsonElement coEl) && coEl.ValueKind == JsonValueKind.True;
                bool inProgress = action.TryGetProperty("isInProgress", out JsonElement ipEl) && ipEl.ValueKind == JsonValueKind.True;

                if (type.Equals("ban", StringComparison.OrdinalIgnoreCase) && completed && champId > 0)
                {
                    unavailable.Add(champId);
                }
                else if (type.Equals("pick", StringComparison.OrdinalIgnoreCase) && actorCellId != localCellId && champId > 0)
                {
                    unavailable.Add(champId);
                }

                if (type.Equals("pick", StringComparison.OrdinalIgnoreCase) &&
                    actorCellId == localCellId &&
                    !completed &&
                    inProgress &&
                    action.TryGetProperty("id", out JsonElement idEl) &&
                    idEl.TryGetInt32(out int actionId))
                {
                    activePickActionId = actionId;
                    currentActionChampId = champId;
                }
            }
        }

        if (activePickActionId < 0) return;

        int effectiveChampId = currentActionChampId;
        bool needHover = (_autoHoveredActionId != activePickActionId && currentActionChampId == 0) ||
                         (currentActionChampId > 0 && unavailable.Contains(currentActionChampId));

        if (needHover && (DateTime.UtcNow - _lastHoverPatchUtc).TotalMilliseconds >= 1200)
        {
            int targetChampId = hoverChamps.FirstOrDefault(id => !unavailable.Contains(id));
            if (targetChampId > 0 && targetChampId != currentActionChampId)
            {
                _lastHoverPatchUtc = DateTime.UtcNow;
                string hoverPayload = JsonSerializer.Serialize(new { championId = targetChampId, completed = false });
                using StringContent hoverContent = new(hoverPayload, Encoding.UTF8, "application/json");
                using HttpResponseMessage hoverResp = await client.PatchAsync(
                    $"/lol-champ-select/v1/session/actions/{activePickActionId}",
                    hoverContent,
                    ct);

                if (hoverResp.IsSuccessStatusCode)
                {
                    _autoHoveredActionId = activePickActionId;
                    effectiveChampId = targetChampId;
                    string hoverChampName = _gameData.GetChampionName(targetChampId);
                    LogEmitted?.Invoke(new LogEntry(
                        LogCategory.Lcu,
                        LocalizationService.Format("Log_AutoHoverApplied", hoverChampName)));
                    if (_localChatNotifyEnabled)
                    {
                        await SendLocalChampSelectSystemMessageAsync(
                            client,
                            chatRoomId,
                            $"[LoL AFK2Ready] {LocalizationService.Format("ChatNotify_ChampSelected", hoverChampName)}",
                            ct);
                    }
                }
            }
        }

        if (!autoLockEnabled || _autoLockedActionId == activePickActionId || effectiveChampId <= 0)
            return;

        if (!root.TryGetProperty("timer", out JsonElement timerEl) ||
            !timerEl.TryGetProperty("adjustedTimeLeftInPhase", out JsonElement msEl) ||
            !msEl.TryGetInt64(out long msLeft))
        {
            return;
        }

        double secLeft = msLeft / 1000.0;
        if (secLeft > 0.0 && secLeft <= lockRemainingSec)
        {
            string lockPayload = JsonSerializer.Serialize(new { championId = effectiveChampId, completed = true });
            using StringContent lockContent = new(lockPayload, Encoding.UTF8, "application/json");
            using HttpResponseMessage lockResp = await client.PatchAsync(
                $"/lol-champ-select/v1/session/actions/{activePickActionId}",
                lockContent,
                ct);

            if (lockResp.IsSuccessStatusCode)
            {
                _autoLockedActionId = activePickActionId;
                string lockChampName = _gameData.GetChampionName(effectiveChampId);
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Lcu,
                    LocalizationService.Format("Log_AutoLockApplied", lockChampName, Math.Max(1, (int)Math.Ceiling(secLeft)))));
                if (_localChatNotifyEnabled)
                {
                    await SendLocalChampSelectSystemMessageAsync(
                        client,
                        chatRoomId,
                        $"[LoL AFK2Ready] {LocalizationService.Format("ChatNotify_ChampSelected", lockChampName)}",
                        ct);
                }
            }
        }
    }

    private static bool DoesModeMatch(string gameMode, SpellRuleMode ruleMode)
    {
        return ruleMode switch
        {
            SpellRuleMode.AramOnly => gameMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase),
            SpellRuleMode.SummonersRiftOnly => gameMode.Equals("CLASSIC", StringComparison.OrdinalIgnoreCase),
            _ => true
        };
    }

    private static void CollectIntArray(JsonElement parent, string propName, HashSet<int> target)
    {
        if (!parent.TryGetProperty(propName, out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
            return;
        foreach (JsonElement item in arr.EnumerateArray())
        {
            if (item.TryGetInt32(out int val) && val > 0)
                target.Add(val);
        }
    }

    private static void CollectTeamPickedChampions(JsonElement root, string teamProp, int excludeCellId, HashSet<int> target)
    {
        if (!root.TryGetProperty(teamProp, out JsonElement teamEl) || teamEl.ValueKind != JsonValueKind.Array)
            return;

        foreach (JsonElement member in teamEl.EnumerateArray())
        {
            int cellId = member.TryGetProperty("cellId", out JsonElement cEl) && cEl.TryGetInt32(out int cVal) ? cVal : -1;
            if (cellId == excludeCellId) continue;

            if (member.TryGetProperty("championId", out JsonElement chEl) && chEl.TryGetInt32(out int chVal) && chVal > 0)
            {
                target.Add(chVal);
            }
        }
    }

    private static ChampSelectSubPhase DetectSubPhase(JsonElement root, int localCellId)
    {
        if (root.TryGetProperty("timer", out JsonElement timerEl) &&
            timerEl.TryGetProperty("phase", out JsonElement phaseEl))
        {
            string timerPhase = (phaseEl.GetString() ?? string.Empty).Trim();
            if (timerPhase.Equals("PLANNING", StringComparison.OrdinalIgnoreCase))
                return ChampSelectSubPhase.Planning;
            if (timerPhase.Equals("FINALIZATION", StringComparison.OrdinalIgnoreCase))
                return ChampSelectSubPhase.Finalization;
        }

        if (root.TryGetProperty("actions", out JsonElement actionsEl) && actionsEl.ValueKind == JsonValueKind.Array)
        {
            bool anyBanInProgress = false;
            bool anyPickInProgress = false;

            foreach (JsonElement group in actionsEl.EnumerateArray())
            {
                if (group.ValueKind != JsonValueKind.Array) continue;
                foreach (JsonElement action in group.EnumerateArray())
                {
                    bool completed = action.TryGetProperty("completed", out JsonElement coEl) && coEl.ValueKind == JsonValueKind.True;
                    bool inProgress = action.TryGetProperty("isInProgress", out JsonElement ipEl) && ipEl.ValueKind == JsonValueKind.True;
                    if (completed || !inProgress) continue;

                    string type = action.TryGetProperty("type", out JsonElement tEl) ? tEl.GetString() ?? string.Empty : string.Empty;
                    int actorCellId = action.TryGetProperty("actorCellId", out JsonElement acEl) && acEl.TryGetInt32(out int ac) ? ac : -1;

                    if (type.Equals("ban", StringComparison.OrdinalIgnoreCase))
                    {
                        if (actorCellId == localCellId) return ChampSelectSubPhase.Banning;
                        anyBanInProgress = true;
                    }
                    else if (type.Equals("pick", StringComparison.OrdinalIgnoreCase))
                    {
                        if (actorCellId == localCellId) return ChampSelectSubPhase.Picking;
                        anyPickInProgress = true;
                    }
                }
            }

            if (anyBanInProgress) return ChampSelectSubPhase.Banning;
            if (anyPickInProgress) return ChampSelectSubPhase.Picking;
        }

        return ChampSelectSubPhase.Unknown;
    }

    private Task SendLocalChampSelectSystemMessageAsync(
        HttpClient client,
        string? chatRoomId,
        string body,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(body))
            return Task.CompletedTask;

        lock (_localChatQueueLock)
        {
            if (!_pendingLocalChatNotices.Any(n => string.Equals(n.Body, body, StringComparison.Ordinal)))
            {
                _pendingLocalChatNotices.Add(new PendingLocalChatNotice
                {
                    ChatRoomId = chatRoomId,
                    Body = body,
                    Attempts = 0
                });
            }

            if (_sessionChatCts == null || _sessionChatCts.IsCancellationRequested)
            {
                _sessionChatCts?.Dispose();
                _sessionChatCts = new CancellationTokenSource();
            }

            if (_localChatDrainTask == null || _localChatDrainTask.IsCompleted)
            {
                CancellationToken sessionCt = _sessionChatCts.Token;
                _localChatDrainTask = Task.Run(() => DrainPendingLocalChatNoticesAsync(client, sessionCt));
            }
        }

        return Task.CompletedTask;
    }

    private async Task DrainPendingLocalChatNoticesAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                PendingLocalChatNotice? notice;
                lock (_localChatQueueLock)
                {
                    if (_pendingLocalChatNotices.Count == 0)
                    {
                        _localChatDrainTask = null;
                        return;
                    }
                    notice = _pendingLocalChatNotices[0];
                }

                if (notice.Attempts >= 10)
                {
                    lock (_localChatQueueLock)
                    {
                        if (_pendingLocalChatNotices.Count > 0 && ReferenceEquals(_pendingLocalChatNotices[0], notice))
                            _pendingLocalChatNotices.RemoveAt(0);
                    }
                    LogEmitted?.Invoke(new LogEntry(
                        LogCategory.Warn,
                        LocalizationService.Format("Log_LocalChatNoticeFailed", "No active championSelect conversation found after retries")));
                    continue;
                }

                string? convId = await ResolveChampSelectConversationIdAsync(client, notice.ChatRoomId, ct);
                if (string.IsNullOrWhiteSpace(convId))
                {
                    notice.Attempts++;
                    await Task.Delay(300, ct);
                    continue;
                }

                if (_chatConversationFirstReadyUtc == DateTime.MinValue)
                {
                    _chatConversationFirstReadyUtc = DateTime.UtcNow;
                    await Task.Delay(200, ct);
                }

                string payload = JsonSerializer.Serialize(new
                {
                    body = notice.Body,
                    type = "system"
                });
                using StringContent content = new(payload, Encoding.UTF8, "application/json");
                using HttpResponseMessage resp = await client.PostAsync(
                    $"/lol-chat/v1/conversations/{Uri.EscapeDataString(convId)}/messages",
                    content,
                    ct);

                if (resp.IsSuccessStatusCode)
                {
                    _cachedChampSelectConvId = convId;
                    lock (_localChatQueueLock)
                    {
                        if (_pendingLocalChatNotices.Count > 0 && ReferenceEquals(_pendingLocalChatNotices[0], notice))
                            _pendingLocalChatNotices.RemoveAt(0);
                    }
                    LogEmitted?.Invoke(new LogEntry(
                        LogCategory.Lcu,
                        LocalizationService.Format("Log_LocalChatNoticeSent", (int)resp.StatusCode)));
                    continue;
                }

                string errBody = string.Empty;
                try
                {
                    errBody = (await resp.Content.ReadAsStringAsync(ct)).Trim();
                    if (errBody.Length > 120) errBody = errBody[..120] + "...";
                }
                catch
                {
                    // Ignore error body read failures
                }

                if ((int)resp.StatusCode == 404)
                {
                    _cachedChampSelectConvId = null;
                    _chatConversationFirstReadyUtc = DateTime.MinValue;
                }

                notice.Attempts++;
                if (notice.Attempts >= 10)
                {
                    lock (_localChatQueueLock)
                    {
                        if (_pendingLocalChatNotices.Count > 0 && ReferenceEquals(_pendingLocalChatNotices[0], notice))
                            _pendingLocalChatNotices.RemoveAt(0);
                    }
                    LogEmitted?.Invoke(new LogEntry(
                        LogCategory.Warn,
                        LocalizationService.Format("Log_LocalChatNoticeFailed", $"HTTP {(int)resp.StatusCode} ({convId}): {errBody}")));
                }
                else
                {
                    await Task.Delay(300, ct);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Session exited or reset
        }
        catch (Exception ex)
        {
            LogEmitted?.Invoke(new LogEntry(
                LogCategory.Warn,
                LocalizationService.Format("Log_LocalChatNoticeFailed", ex.Message)));
        }
        finally
        {
            lock (_localChatQueueLock)
            {
                _localChatDrainTask = null;
            }
        }
    }

    private async Task<string?> ResolveChampSelectConversationIdAsync(
        HttpClient client,
        string? chatRoomId,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(_cachedChampSelectConvId))
            return _cachedChampSelectConvId;

        string? roomPrefix = null;
        if (!string.IsNullOrWhiteSpace(chatRoomId))
        {
            int atIdx = chatRoomId.IndexOf('@');
            roomPrefix = atIdx > 0 ? chatRoomId[..atIdx] : chatRoomId;
        }

        using HttpResponseMessage convResp = await client.GetAsync("/lol-chat/v1/conversations", ct);
        if (convResp.IsSuccessStatusCode)
        {
            string convJson = await convResp.Content.ReadAsStringAsync(ct);
            using JsonDocument convDoc = JsonDocument.Parse(convJson);
            if (convDoc.RootElement.ValueKind == JsonValueKind.Array)
            {
                string? roomMatchId = null;
                foreach (JsonElement conv in convDoc.RootElement.EnumerateArray())
                {
                    string cId = conv.TryGetProperty("id", out JsonElement idEl) ? idEl.GetString() ?? string.Empty : string.Empty;
                    string cType = conv.TryGetProperty("type", out JsonElement tEl) ? tEl.GetString() ?? string.Empty : string.Empty;
                    if (string.IsNullOrWhiteSpace(cId)) continue;

                    if (cType.Equals("championSelect", StringComparison.OrdinalIgnoreCase))
                    {
                        _cachedChampSelectConvId = cId;
                        return cId;
                    }

                    if (roomMatchId == null &&
                        ((!string.IsNullOrWhiteSpace(chatRoomId) && cId.Equals(chatRoomId, StringComparison.OrdinalIgnoreCase)) ||
                         (!string.IsNullOrWhiteSpace(roomPrefix) &&
                          (cId.StartsWith(roomPrefix + "@", StringComparison.OrdinalIgnoreCase) ||
                           (cId.Contains("@champ-select", StringComparison.OrdinalIgnoreCase) &&
                            cId.Contains(roomPrefix, StringComparison.OrdinalIgnoreCase))))))
                    {
                        roomMatchId = cId;
                    }
                }

                if (!string.IsNullOrWhiteSpace(roomMatchId))
                {
                    _cachedChampSelectConvId = roomMatchId;
                    return roomMatchId;
                }
            }
        }

        return null;
    }

    private static async Task<(string Mode, int MapId, int QueueId, bool IsCustom)> FetchGameModeAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage gfResp = await client.GetAsync("/lol-gameflow/v1/session", ct);
            if (!gfResp.IsSuccessStatusCode) return (string.Empty, 0, 0, false);

            string gfJson = await gfResp.Content.ReadAsStringAsync(ct);
            using JsonDocument gfDoc = JsonDocument.Parse(gfJson);
            JsonElement gfRoot = gfDoc.RootElement;

            int mapId = 0;
            string mapMode = string.Empty;
            if (gfRoot.TryGetProperty("map", out JsonElement m) && m.ValueKind == JsonValueKind.Object)
            {
                if (m.TryGetProperty("id", out JsonElement mIdEl))
                    mIdEl.TryGetInt32(out mapId);
                if (m.TryGetProperty("gameMode", out JsonElement mGmEl))
                    mapMode = mGmEl.GetString() ?? string.Empty;
            }

            int queueId = 0;
            string queueMode = string.Empty;
            string queueGameType = string.Empty;
            string queueType = string.Empty;
            string gameDataMode = string.Empty;
            bool isCustom = false;

            if (gfRoot.TryGetProperty("gameData", out JsonElement gd) && gd.ValueKind == JsonValueKind.Object)
            {
                isCustom = gd.TryGetProperty("isCustomGame", out JsonElement icEl) && icEl.ValueKind == JsonValueKind.True;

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
                {
                    isCustom = true;
                }

                if (mapId == 0 && gd.TryGetProperty("mapId", out JsonElement gdMapEl))
                    gdMapEl.TryGetInt32(out mapId);

                if (gd.TryGetProperty("gameMode", out JsonElement gdGmEl))
                    gameDataMode = gdGmEl.GetString() ?? string.Empty;
            }

            if (queueId == 450 ||
                mapId == 12 ||
                queueMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase) ||
                mapMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase) ||
                gameDataMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase))
            {
                return ("ARAM", mapId, queueId, isCustom);
            }

            if (mapId == 11)
                return ("CLASSIC", mapId, queueId, isCustom);

            if (!string.IsNullOrWhiteSpace(queueMode)) return (queueMode, mapId, queueId, isCustom);
            if (!string.IsNullOrWhiteSpace(mapMode)) return (mapMode, mapId, queueId, isCustom);
            if (!string.IsNullOrWhiteSpace(gameDataMode)) return (gameDataMode, mapId, queueId, isCustom);
            if (isCustom) return ("CLASSIC", mapId, queueId, true);
        }
        catch
        {
            // Ignore transient gameflow query failures
        }
        return (string.Empty, 0, 0, false);
    }

    private void EmitAramBenchLogOnce(string signature, string message)
    {
        if (string.Equals(_lastAramBenchLogSignature, signature, StringComparison.Ordinal))
            return;
        _lastAramBenchLogSignature = signature;
        LogEmitted?.Invoke(new LogEntry(LogCategory.Aram, message));
    }

    private static void CollectChampionIdsFromArray(JsonElement arr, List<int> target)
    {
        if (arr.ValueKind != JsonValueKind.Array) return;
        foreach (JsonElement item in arr.EnumerateArray())
        {
            int cid = 0;
            if (item.ValueKind == JsonValueKind.Number)
            {
                item.TryGetInt32(out cid);
            }
            else if (item.ValueKind == JsonValueKind.Object)
            {
                if (item.TryGetProperty("championId", out JsonElement cidEl))
                    cidEl.TryGetInt32(out cid);
                else if (item.TryGetProperty("id", out JsonElement idEl))
                    idEl.TryGetInt32(out cid);
            }

            if (cid > 0 && !target.Contains(cid))
            {
                target.Add(cid);
            }
        }
    }

    private static async Task<List<int>> FetchAramCandidateCardIdsAsync(
        HttpClient client,
        bool hasActivePickAction,
        CancellationToken ct)
    {
        var result = new List<int>();
        try
        {
            using HttpResponseMessage subsetResp = await client.GetAsync("/lol-lobby-team-builder/champ-select/v1/subset-champion-list", ct);
            if (subsetResp.IsSuccessStatusCode)
            {
                string subsetJson = await subsetResp.Content.ReadAsStringAsync(ct);
                using JsonDocument subsetDoc = JsonDocument.Parse(subsetJson);
                CollectChampionIdsFromArray(subsetDoc.RootElement, result);
            }
        }
        catch
        {
            // Ignore transient subset-champion-list errors
        }

        if (result.Count > 0)
            return result;

        try
        {
            using HttpResponseMessage pickableResp = await client.GetAsync("/lol-champ-select/v1/pickable-champion-ids", ct);
            if (pickableResp.IsSuccessStatusCode)
            {
                string pickableJson = await pickableResp.Content.ReadAsStringAsync(ct);
                using JsonDocument pickableDoc = JsonDocument.Parse(pickableJson);
                var pickableIds = new List<int>();
                CollectChampionIdsFromArray(pickableDoc.RootElement, pickableIds);
                if (hasActivePickAction || (pickableIds.Count > 0 && pickableIds.Count <= 12))
                {
                    result.AddRange(pickableIds);
                }
            }
        }
        catch
        {
            // Ignore transient pickable-champion-ids errors
        }

        return result;
    }

    private async Task EvaluateAramBenchAsync(
        HttpClient client,
        string modeLabel,
        int localCellId,
        int myChampId,
        List<int> wishlist,
        bool benchEnabled,
        JsonElement root,
        string? chatRoomId,
        CancellationToken ct)
    {
        string myChampName = myChampId > 0 ? _gameData.GetChampionName(myChampId) : "-";

        if (wishlist.Count == 0)
        {
            EmitAramBenchLogOnce(
                $"empty-wishlist|{modeLabel}|{myChampId}",
                LocalizationService.Format("Log_AramWishlistEmpty", modeLabel, myChampName));
            return;
        }

        int activePickActionId = -1;
        var unavailable = new HashSet<int>();
        if (root.TryGetProperty("bans", out JsonElement bansEl) && bansEl.ValueKind == JsonValueKind.Object)
        {
            CollectIntArray(bansEl, "myTeamBans", unavailable);
            CollectIntArray(bansEl, "theirTeamBans", unavailable);
        }
        CollectTeamPickedChampions(root, "myTeam", localCellId, unavailable);
        CollectTeamPickedChampions(root, "theirTeam", -1, unavailable);

        if (root.TryGetProperty("actions", out JsonElement actionsEl) && actionsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement group in actionsEl.EnumerateArray())
            {
                if (group.ValueKind != JsonValueKind.Array) continue;
                foreach (JsonElement action in group.EnumerateArray())
                {
                    string type = action.TryGetProperty("type", out JsonElement tEl) ? tEl.GetString() ?? string.Empty : string.Empty;
                    int actorCellId = action.TryGetProperty("actorCellId", out JsonElement acEl) && acEl.TryGetInt32(out int ac) ? ac : -1;
                    int champId = action.TryGetProperty("championId", out JsonElement chEl) && chEl.TryGetInt32(out int ch) ? ch : 0;
                    bool completed = action.TryGetProperty("completed", out JsonElement coEl) && coEl.ValueKind == JsonValueKind.True;
                    bool inProgress = action.TryGetProperty("isInProgress", out JsonElement ipEl) && ipEl.ValueKind == JsonValueKind.True;

                    if (type.Equals("ban", StringComparison.OrdinalIgnoreCase) && completed && champId > 0)
                    {
                        unavailable.Add(champId);
                    }
                    else if (type.Equals("pick", StringComparison.OrdinalIgnoreCase) && actorCellId != localCellId && champId > 0)
                    {
                        unavailable.Add(champId);
                    }

                    if (type.Equals("pick", StringComparison.OrdinalIgnoreCase) &&
                        actorCellId == localCellId &&
                        !completed &&
                        inProgress &&
                        action.TryGetProperty("id", out JsonElement idEl) &&
                        idEl.TryGetInt32(out int actionId))
                    {
                        activePickActionId = actionId;
                    }
                }
            }
        }

        var benchChampIds = new List<int>();
        if (root.TryGetProperty("benchChampions", out JsonElement benchEl))
            CollectChampionIdsFromArray(benchEl, benchChampIds);
        if (root.TryGetProperty("benchChampionIds", out JsonElement benchIdsEl))
            CollectChampionIdsFromArray(benchIdsEl, benchChampIds);

        var cardChampIds = new List<int>();
        if (root.TryGetProperty("championCards", out JsonElement cardsEl))
            CollectChampionIdsFromArray(cardsEl, cardChampIds);
        if (root.TryGetProperty("cardChampionIds", out JsonElement cardIdsEl))
            CollectChampionIdsFromArray(cardIdsEl, cardChampIds);
        if (root.TryGetProperty("selectableChampionIds", out JsonElement selIdsEl))
            CollectChampionIdsFromArray(selIdsEl, cardChampIds);

        if (root.TryGetProperty("myTeam", out JsonElement myTeamEl) && myTeamEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement member in myTeamEl.EnumerateArray())
            {
                int cellId = member.TryGetProperty("cellId", out JsonElement mc) && mc.TryGetInt32(out int cVal) ? cVal : -1;
                if (cellId != localCellId) continue;

                if (member.TryGetProperty("championCards", out JsonElement mCardsEl))
                    CollectChampionIdsFromArray(mCardsEl, cardChampIds);
                if (member.TryGetProperty("cardChampionIds", out JsonElement mCardIdsEl))
                    CollectChampionIdsFromArray(mCardIdsEl, cardChampIds);
                if (member.TryGetProperty("selectableChampionIds", out JsonElement mSelIdsEl))
                    CollectChampionIdsFromArray(mSelIdsEl, cardChampIds);
                break;
            }
        }

        if (cardChampIds.Count == 0)
        {
            List<int> fetchedCards = await FetchAramCandidateCardIdsAsync(client, activePickActionId >= 0, ct);
            foreach (int cid in fetchedCards)
            {
                if (activePickActionId >= 0 && unavailable.Contains(cid))
                    continue;
                if (!cardChampIds.Contains(cid))
                    cardChampIds.Add(cid);
            }
        }

        var benchSet = new HashSet<int>(benchChampIds);
        var cardSet = new HashSet<int>(cardChampIds);
        var candidateIds = new List<int>();
        foreach (int cid in benchChampIds)
        {
            if (!candidateIds.Contains(cid)) candidateIds.Add(cid);
        }
        foreach (int cid in cardChampIds)
        {
            if (!candidateIds.Contains(cid)) candidateIds.Add(cid);
        }

        if (!benchEnabled && activePickActionId < 0 && cardChampIds.Count == 0)
        {
            EmitAramBenchLogOnce(
                $"bench-disabled|{modeLabel}|{myChampId}",
                LocalizationService.Format("Log_AramBenchDisabled", modeLabel, myChampName));
            return;
        }

        if (candidateIds.Count == 0 && activePickActionId < 0)
        {
            EmitAramBenchLogOnce(
                $"bench-empty|{modeLabel}|{myChampId}",
                LocalizationService.Format("Log_AramBenchEmpty", modeLabel, myChampName));
            return;
        }

        DateTime now = DateTime.UtcNow;
        int myPriority = wishlist.IndexOf(myChampId);

        // 1A. ARAM active pick action (e.g., 2-pick / 3-pick Champion Cards or pick action)
        if (activePickActionId >= 0)
        {
            var pickPool = new List<int>(candidateIds);
            if (myChampId > 0 && !pickPool.Contains(myChampId))
                pickPool.Add(myChampId);

            int pickOverallChampId = 0;
            int pickOverallPriority = int.MaxValue;
            int pickReadyChampId = 0;
            int pickReadyPriority = int.MaxValue;

            foreach (int cid in pickPool)
            {
                int idx = wishlist.IndexOf(cid);
                if (idx < 0) continue;

                if (idx < pickOverallPriority)
                {
                    pickOverallPriority = idx;
                    pickOverallChampId = cid;
                }

                if (_perChampSwapCooldown.TryGetValue(cid, out DateTime cdUntil) && now < cdUntil)
                    continue;

                if (idx < pickReadyPriority)
                {
                    pickReadyPriority = idx;
                    pickReadyChampId = cid;
                }
            }

            if (pickOverallChampId == 0)
            {
                if (pickPool.Count > 0)
                {
                    string poolNames = string.Join(", ", pickPool.Select(id => _gameData.GetChampionName(id)));
                    EmitAramBenchLogOnce(
                        $"no-match-pick|{modeLabel}|{myChampId}|{string.Join(",", pickPool)}",
                        LocalizationService.Format("Log_AramBenchNoMatch", modeLabel, myChampName, poolNames));
                }
                return;
            }

            bool shouldPickOrLock = myChampId == 0 ||
                                    myPriority < 0 ||
                                    pickOverallPriority < myPriority ||
                                    pickOverallChampId == myChampId;
            if (!shouldPickOrLock)
                return;

            if (pickReadyChampId == 0 || (now - _lastSwapAttemptUtc).TotalMilliseconds < 1500)
                return;

            _lastSwapAttemptUtc = now;
            _perChampSwapCooldown[pickReadyChampId] = now.AddMilliseconds(2500);
            _lastAramBenchLogSignature = null;

            string pickPayload = JsonSerializer.Serialize(new { championId = pickReadyChampId, completed = true });
            using StringContent pickContent = new(pickPayload, Encoding.UTF8, "application/json");
            using HttpResponseMessage pickResp = await client.PatchAsync(
                $"/lol-champ-select/v1/session/actions/{activePickActionId}",
                pickContent,
                ct);

            string targetPickName = _gameData.GetChampionName(pickReadyChampId);
            if (pickResp.IsSuccessStatusCode)
            {
                ForceReapplySpells();
                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Aram,
                    LocalizationService.Format("Log_AramCardPicked", modeLabel, targetPickName, pickReadyPriority + 1)));
                if (_localChatNotifyEnabled)
                {
                    await SendLocalChampSelectSystemMessageAsync(
                        client,
                        chatRoomId,
                        $"[LoL AFK2Ready] {LocalizationService.Format("ChatNotify_ChampSelected", targetPickName)}",
                        ct);
                }
            }
            else
            {
                string respBody = string.Empty;
                try
                {
                    respBody = (await pickResp.Content.ReadAsStringAsync(ct)).Trim();
                    if (respBody.Length > 160) respBody = respBody[..160] + "...";
                }
                catch
                {
                    // Ignore body read failures
                }

                LogEmitted?.Invoke(new LogEntry(
                    LogCategory.Warn,
                    LocalizationService.Format("Log_AramCardPickFailed", modeLabel, targetPickName, (int)pickResp.StatusCode, respBody)));
            }
            return;
        }

        // 1B. Standard ARAM Bench / Candidate Cards Swap
        var swapCandidates = candidateIds.Where(cid => cid != myChampId).ToList();
        if (swapCandidates.Count == 0)
        {
            EmitAramBenchLogOnce(
                $"bench-empty|{modeLabel}|{myChampId}",
                LocalizationService.Format("Log_AramBenchEmpty", modeLabel, myChampName));
            return;
        }

        int bestOverallChampId = 0;
        int bestOverallPriority = int.MaxValue;
        int bestReadyChampId = 0;
        int bestReadyPriority = int.MaxValue;

        foreach (int cid in swapCandidates)
        {
            int idx = wishlist.IndexOf(cid);
            if (idx < 0) continue;

            if (idx < bestOverallPriority)
            {
                bestOverallPriority = idx;
                bestOverallChampId = cid;
            }

            if (_perChampSwapCooldown.TryGetValue(cid, out DateTime cdUntil) && now < cdUntil)
                continue;

            if (idx < bestReadyPriority)
            {
                bestReadyPriority = idx;
                bestReadyChampId = cid;
            }
        }

        string candidateKey = string.Join(",", swapCandidates);
        if (bestOverallChampId == 0)
        {
            string candidateNames = string.Join(", ", swapCandidates.Select(id => _gameData.GetChampionName(id)));
            EmitAramBenchLogOnce(
                $"no-match|{modeLabel}|{myChampId}|{candidateKey}",
                LocalizationService.Format("Log_AramBenchNoMatch", modeLabel, myChampName, candidateNames));
            return;
        }

        if (myPriority >= 0 && bestOverallPriority >= myPriority)
        {
            string bestBenchName = _gameData.GetChampionName(bestOverallChampId);
            EmitAramBenchLogOnce(
                $"keep-current|{modeLabel}|{myChampId}|{myPriority}|{bestOverallChampId}|{bestOverallPriority}",
                LocalizationService.Format(
                    "Log_AramBenchKeepCurrent",
                    modeLabel,
                    myChampName,
                    myPriority + 1,
                    bestBenchName,
                    bestOverallPriority + 1));
            return;
        }

        if (bestReadyChampId == 0 || (now - _lastSwapAttemptUtc).TotalMilliseconds < 1500)
            return;

        _lastSwapAttemptUtc = now;
        _perChampSwapCooldown[bestReadyChampId] = now.AddMilliseconds(2500);
        _lastAramBenchLogSignature = null;

        using HttpResponseMessage swapResp = await client.PostAsync(
            $"/lol-champ-select/v1/session/bench/swap/{bestReadyChampId}",
            null,
            ct);

        string targetName = _gameData.GetChampionName(bestReadyChampId);
        if (swapResp.IsSuccessStatusCode)
        {
            ForceReapplySpells();
            bool isCardOnly = cardSet.Contains(bestReadyChampId) && !benchSet.Contains(bestReadyChampId);
            string logMsg = isCardOnly
                ? LocalizationService.Format("Log_AramCardPicked", modeLabel, targetName, bestReadyPriority + 1)
                : LocalizationService.Format("Log_AramSwappedMode", modeLabel, myChampName, targetName, bestReadyPriority + 1);
            LogEmitted?.Invoke(new LogEntry(LogCategory.Aram, logMsg));
            if (_localChatNotifyEnabled)
            {
                await SendLocalChampSelectSystemMessageAsync(
                    client,
                    chatRoomId,
                    $"[LoL AFK2Ready] {LocalizationService.Format("ChatNotify_ChampSelected", targetName)}",
                    ct);
            }
        }
        else
        {
            string respBody = string.Empty;
            try
            {
                respBody = (await swapResp.Content.ReadAsStringAsync(ct)).Trim();
                if (respBody.Length > 160) respBody = respBody[..160] + "...";
            }
            catch
            {
                // Ignore body read failures
            }

            string errMsg = string.IsNullOrWhiteSpace(respBody)
                ? LocalizationService.Format("Log_AramSwapHttp", targetName, (int)swapResp.StatusCode)
                : LocalizationService.Format("Log_AramSwapHttpDetail", modeLabel, targetName, (int)swapResp.StatusCode, respBody);
            LogEmitted?.Invoke(new LogEntry(LogCategory.Warn, errMsg));
        }
    }

    private async Task TryApplyAramSummonerSpellsAsync(
        HttpClient client,
        int myChampId,
        int currentSpell1,
        int currentSpell2,
        List<ChampionSpellRule> aramRules,
        bool defaultEnabled,
        int defaultSpell1,
        int defaultSpell2,
        string? chatRoomId,
        CancellationToken ct)
    {
        ChampionSpellRule? matched = aramRules.FirstOrDefault(r => r.ChampionId == myChampId);
        int targetSpell1 = 0;
        int targetSpell2 = 0;

        if (matched != null)
        {
            targetSpell1 = matched.Spell1Id;
            targetSpell2 = matched.Spell2Id;
        }
        else if (defaultEnabled && defaultSpell1 > 0 && defaultSpell2 > 0 && defaultSpell1 != defaultSpell2)
        {
            targetSpell1 = defaultSpell1;
            targetSpell2 = defaultSpell2;
        }

        if (targetSpell1 <= 0 || targetSpell2 <= 0) return;

        await PatchSummonerSpellsIfNeededAsync(client, myChampId, currentSpell1, currentSpell2, targetSpell1, targetSpell2, chatRoomId, ct);
    }

    private async Task TryApplySummonerSpellsAsync(
        HttpClient client,
        int myChampId,
        int currentSpell1,
        int currentSpell2,
        List<ChampionSpellRule> rules,
        string? chatRoomId,
        CancellationToken ct)
    {
        ChampionSpellRule? matched = FindMatchingRule(myChampId, _sessionGameMode ?? string.Empty, rules);
        if (matched == null) return;

        await PatchSummonerSpellsIfNeededAsync(client, myChampId, currentSpell1, currentSpell2, matched.Spell1Id, matched.Spell2Id, chatRoomId, ct);
    }

    private async Task PatchSummonerSpellsIfNeededAsync(
        HttpClient client,
        int myChampId,
        int currentSpell1,
        int currentSpell2,
        int targetSpell1,
        int targetSpell2,
        string? chatRoomId,
        CancellationToken ct)
    {
        if (_forceSpellReapply ||
            myChampId != _lastPatchedChampId ||
            targetSpell1 != _lastTargetSpell1 ||
            targetSpell2 != _lastTargetSpell2)
        {
            _forceSpellReapply = false;
            _lastPatchedChampId = myChampId;
            _lastTargetSpell1 = targetSpell1;
            _lastTargetSpell2 = targetSpell2;
            _spellPatchRetryCount = 0;
            _lastSpellPatchUtc = DateTime.MinValue;
        }

        if (currentSpell1 == targetSpell1 && currentSpell2 == targetSpell2)
            return;

        if (_spellPatchRetryCount >= 3) return;

        DateTime now = DateTime.UtcNow;
        if ((now - _lastSpellPatchUtc).TotalMilliseconds < 800) return;

        _lastSpellPatchUtc = now;
        _spellPatchRetryCount++;

        string payload = JsonSerializer.Serialize(new
        {
            spell1Id = targetSpell1,
            spell2Id = targetSpell2
        });

        using StringContent content = new(payload, Encoding.UTF8, "application/json");
        using HttpResponseMessage patchResp = await client.PatchAsync("/lol-champ-select/v1/session/my-selection", content, ct);

        string champName = myChampId > 0 ? _gameData.GetChampionName(myChampId) : "ARAM Default";
        string dName = _gameData.GetSpellName(targetSpell1);
        string fName = _gameData.GetSpellName(targetSpell2);

        if (patchResp.IsSuccessStatusCode)
        {
            LogEmitted?.Invoke(new LogEntry(LogCategory.Spell, LocalizationService.Format("Log_SpellApplied", champName, dName, fName)));
            if (_localChatNotifyEnabled)
            {
                await SendLocalChampSelectSystemMessageAsync(
                    client,
                    chatRoomId,
                    $"[LoL AFK2Ready] {LocalizationService.Format("ChatNotify_SpellUpdated", champName, dName, fName)}",
                    ct);
            }
        }
        else
        {
            string respBody = string.Empty;
            try
            {
                respBody = (await patchResp.Content.ReadAsStringAsync(ct)).Trim();
                if (respBody.Length > 160) respBody = respBody[..160] + "...";
            }
            catch
            {
                // Ignore body read failures
            }

            string msg = string.IsNullOrWhiteSpace(respBody)
                ? LocalizationService.Format("Log_SpellFailed", champName, (int)patchResp.StatusCode)
                : LocalizationService.Format("Log_SpellFailedDetail", champName, (int)patchResp.StatusCode, respBody);
            LogEmitted?.Invoke(new LogEntry(LogCategory.Warn, msg));
        }
    }

    private static ChampionSpellRule? FindMatchingRule(int championId, string gameMode, List<ChampionSpellRule> rules)
    {
        if (gameMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase))
            return null;

        ChampionSpellRule? specific = rules.FirstOrDefault(r =>
            r.ChampionId == championId && r.Mode == SpellRuleMode.SummonersRiftOnly);

        if (specific != null) return specific;

        return rules.FirstOrDefault(r => r.ChampionId == championId && r.Mode == SpellRuleMode.All);
    }
}
