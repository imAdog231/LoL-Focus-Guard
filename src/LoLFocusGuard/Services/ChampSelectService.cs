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

public sealed class ChampSelectService
{
    private readonly GameDataService _gameData;
    private readonly object _settingsLock = new();

    private bool _aramSniperEnabled;
    private List<int> _aramWishlist = new();
    private bool _autoSpellsEnabled;
    private List<ChampionSpellRule> _spellRules = new();

    private string? _sessionGameMode;
    private DateTime _lastSwapAttemptUtc = DateTime.MinValue;
    private readonly Dictionary<int, DateTime> _perChampSwapCooldown = new();

    private DateTime _lastSpellPatchUtc = DateTime.MinValue;
    private int _lastPatchedChampId;
    private int _spellPatchRetryCount;

    public event Action<LogEntry>? LogEmitted;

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
        }
    }

    public void ResetSessionState()
    {
        _sessionGameMode = null;
        _lastSwapAttemptUtc = DateTime.MinValue;
        _perChampSwapCooldown.Clear();
        _lastSpellPatchUtc = DateTime.MinValue;
        _lastPatchedChampId = 0;
        _spellPatchRetryCount = 0;
    }

    public async Task PollChampSelectAsync(HttpClient client, CancellationToken ct)
    {
        bool aramEnabled;
        List<int> wishlist;
        bool spellsEnabled;
        List<ChampionSpellRule> rules;

        lock (_settingsLock)
        {
            aramEnabled = _aramSniperEnabled;
            wishlist = _aramWishlist;
            spellsEnabled = _autoSpellsEnabled;
            rules = _spellRules;
        }

        if (!aramEnabled && !spellsEnabled) return;

        if (_sessionGameMode == null)
        {
            _sessionGameMode = await FetchGameModeAsync(client, ct);
        }

        using HttpResponseMessage resp = await client.GetAsync("/lol-champ-select/v1/session", ct);
        if (!resp.IsSuccessStatusCode) return;

        string json = await resp.Content.ReadAsStringAsync(ct);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        if (!root.TryGetProperty("localPlayerCellId", out JsonElement cellEl) || !cellEl.TryGetInt32(out int localCellId))
            return;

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

        // 1. ARAM Bench Sniper
        if (aramEnabled && wishlist.Count > 0)
        {
            bool benchEnabled = root.TryGetProperty("benchEnabled", out JsonElement beEl) && beEl.ValueKind == JsonValueKind.True;
            if (benchEnabled && root.TryGetProperty("benchChampions", out JsonElement benchEl) && benchEl.ValueKind == JsonValueKind.Array)
            {
                await TrySnipeBenchAsync(client, myChampId, wishlist, benchEl, ct);
            }
        }

        // 2. Champion -> Summoner Spells Auto-Switch
        if (spellsEnabled && myChampId > 0 && rules.Count > 0)
        {
            await TryApplySummonerSpellsAsync(client, myChampId, mySpell1, mySpell2, rules, ct);
        }
    }

    private static async Task<string> FetchGameModeAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage gfResp = await client.GetAsync("/lol-gameflow/v1/session", ct);
            if (!gfResp.IsSuccessStatusCode) return string.Empty;

            string gfJson = await gfResp.Content.ReadAsStringAsync(ct);
            using JsonDocument gfDoc = JsonDocument.Parse(gfJson);
            if (gfDoc.RootElement.TryGetProperty("gameData", out JsonElement gd) &&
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

    private async Task TrySnipeBenchAsync(
        HttpClient client,
        int myChampId,
        List<int> wishlist,
        JsonElement benchEl,
        CancellationToken ct)
    {
        DateTime now = DateTime.UtcNow;
        if ((now - _lastSwapAttemptUtc).TotalMilliseconds < 1500) return;

        int myPriority = wishlist.IndexOf(myChampId);
        int bestBenchChampId = 0;
        int bestBenchPriority = int.MaxValue;

        foreach (JsonElement benchItem in benchEl.EnumerateArray())
        {
            int cid = benchItem.TryGetProperty("championId", out JsonElement cidEl) && cidEl.TryGetInt32(out int v) ? v : 0;
            if (cid <= 0) continue;

            int idx = wishlist.IndexOf(cid);
            if (idx < 0) continue;

            if (_perChampSwapCooldown.TryGetValue(cid, out DateTime cdUntil) && now < cdUntil)
                continue;

            if (idx < bestBenchPriority)
            {
                bestBenchPriority = idx;
                bestBenchChampId = cid;
            }
        }

        if (bestBenchChampId == 0) return;

        bool shouldSwap = myPriority < 0 || bestBenchPriority < myPriority;
        if (!shouldSwap) return;

        _lastSwapAttemptUtc = now;
        _perChampSwapCooldown[bestBenchChampId] = now.AddMilliseconds(2500);

        using HttpResponseMessage swapResp = await client.PostAsync(
            $"/lol-champ-select/v1/session/bench/swap/{bestBenchChampId}",
            null,
            ct);

        string targetName = _gameData.GetChampionName(bestBenchChampId);
        if (swapResp.IsSuccessStatusCode)
        {
            LogEmitted?.Invoke(new LogEntry(LogCategory.Aram, LocalizationService.Format("Log_AramSwapped", targetName, bestBenchPriority + 1)));
        }
        else
        {
            LogEmitted?.Invoke(new LogEntry(LogCategory.Warn, LocalizationService.Format("Log_AramSwapHttp", targetName, (int)swapResp.StatusCode)));
        }
    }

    private async Task TryApplySummonerSpellsAsync(
        HttpClient client,
        int myChampId,
        int currentSpell1,
        int currentSpell2,
        List<ChampionSpellRule> rules,
        CancellationToken ct)
    {
        if (myChampId != _lastPatchedChampId)
        {
            _lastPatchedChampId = myChampId;
            _spellPatchRetryCount = 0;
        }

        ChampionSpellRule? matched = FindMatchingRule(myChampId, _sessionGameMode ?? string.Empty, rules);
        if (matched == null) return;

        if (currentSpell1 == matched.Spell1Id && currentSpell2 == matched.Spell2Id)
            return;

        if (_spellPatchRetryCount >= 2) return;

        DateTime now = DateTime.UtcNow;
        if ((now - _lastSpellPatchUtc).TotalMilliseconds < 3000) return;

        _lastSpellPatchUtc = now;
        _spellPatchRetryCount++;

        string payload = JsonSerializer.Serialize(new
        {
            spell1Id = matched.Spell1Id,
            spell2Id = matched.Spell2Id
        });

        using StringContent content = new(payload, Encoding.UTF8, "application/json");
        using HttpResponseMessage patchResp = await client.PatchAsync("/lol-champ-select/v1/session/my-selection", content, ct);

        string champName = _gameData.GetChampionName(myChampId);
        string dName = _gameData.GetSpellName(matched.Spell1Id);
        string fName = _gameData.GetSpellName(matched.Spell2Id);

        if (patchResp.IsSuccessStatusCode)
        {
            LogEmitted?.Invoke(new LogEntry(LogCategory.Spell, LocalizationService.Format("Log_SpellApplied", champName, dName, fName)));
        }
        else
        {
            LogEmitted?.Invoke(new LogEntry(LogCategory.Warn, LocalizationService.Format("Log_SpellFailed", champName, (int)patchResp.StatusCode)));
        }
    }

    private static ChampionSpellRule? FindMatchingRule(int championId, string gameMode, List<ChampionSpellRule> rules)
    {
        bool isAram = gameMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase);
        bool isClassic = gameMode.Equals("CLASSIC", StringComparison.OrdinalIgnoreCase);

        // Prefer mode-specific rule first
        ChampionSpellRule? specific = rules.FirstOrDefault(r =>
            r.ChampionId == championId &&
            ((r.Mode == SpellRuleMode.AramOnly && isAram) ||
             (r.Mode == SpellRuleMode.SummonersRiftOnly && isClassic)));

        if (specific != null) return specific;

        return rules.FirstOrDefault(r => r.ChampionId == championId && r.Mode == SpellRuleMode.All);
    }
}
