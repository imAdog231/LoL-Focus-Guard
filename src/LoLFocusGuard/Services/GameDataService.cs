using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public sealed class GameDataService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly HashSet<int> StandardSpellIds = new() { 1, 3, 4, 6, 7, 11, 12, 13, 14, 21, 32 };

    private readonly string _cachePath;
    private readonly object _lock = new();
    private GameDataCache _cache = new();

    public event Action? GameDataUpdated;
    public event Action<LogEntry>? LogEmitted;

    public GameDataService()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(appData, "LoL-Focus-Guard");
        Directory.CreateDirectory(dir);
        _cachePath = Path.Combine(dir, "gamedata-cache.json");

        LoadFromDisk();
    }

    public IReadOnlyList<ChampionInfo> GetChampions()
    {
        lock (_lock)
        {
            return _cache.Champions.ToList();
        }
    }

    public IReadOnlyList<SummonerSpellInfo> GetSpells()
    {
        lock (_lock)
        {
            return _cache.Spells.ToList();
        }
    }

    public string GetChampionName(int championId)
    {
        lock (_lock)
        {
            return _cache.Champions.FirstOrDefault(c => c.Id == championId)?.Name ?? $"Champion #{championId}";
        }
    }

    public string GetSpellName(int spellId)
    {
        lock (_lock)
        {
            return _cache.Spells.FirstOrDefault(s => s.Id == spellId)?.Name ?? $"Spell #{spellId}";
        }
    }

    private void LoadFromDisk()
    {
        try
        {
            if (File.Exists(_cachePath))
            {
                string json = File.ReadAllText(_cachePath);
                GameDataCache? loaded = JsonSerializer.Deserialize<GameDataCache>(json, JsonOptions);
                if (loaded != null)
                {
                    lock (_lock)
                    {
                        _cache = loaded;
                    }
                }
            }
        }
        catch
        {
            // Fallback to default spells below
        }

        lock (_lock)
        {
            if (_cache.Spells.Count == 0)
            {
                _cache.Spells = GetDefaultFallbackSpells();
            }
        }
    }

    private void SaveToDisk(GameDataCache cache)
    {
        try
        {
            string json = JsonSerializer.Serialize(cache, JsonOptions);
            File.WriteAllText(_cachePath, json);
        }
        catch
        {
            // Ignore disk cache write errors
        }
    }

    public async Task<bool> RefreshFromLcuAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage champResp = await client.GetAsync("/lol-game-data/assets/v1/champion-summary.json", ct);
            using HttpResponseMessage spellResp = await client.GetAsync("/lol-game-data/assets/v1/summoner-spells.json", ct);

            if (!champResp.IsSuccessStatusCode || !spellResp.IsSuccessStatusCode)
            {
                return false;
            }

            string champJson = await champResp.Content.ReadAsStringAsync(ct);
            string spellJson = await spellResp.Content.ReadAsStringAsync(ct);

            List<ChampionInfo> champions = ParseChampions(champJson);
            List<SummonerSpellInfo> spells = ParseSpells(spellJson);

            if (champions.Count == 0 && spells.Count == 0)
            {
                return false;
            }

            GameDataCache updated = new()
            {
                UpdatedAtUtc = DateTime.UtcNow,
                Champions = champions,
                Spells = spells.Count > 0 ? spells : GetDefaultFallbackSpells()
            };

            lock (_lock)
            {
                _cache = updated;
            }

            SaveToDisk(updated);
            LogEmitted?.Invoke(new LogEntry(LogCategory.Lcu, $"Cached {updated.Champions.Count} champions and {updated.Spells.Count} summoner spells from LCU."));
            GameDataUpdated?.Invoke();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static List<ChampionInfo> ParseChampions(string json)
    {
        List<ChampionInfo> list = new();
        using JsonDocument doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;

        foreach (JsonElement item in doc.RootElement.EnumerateArray())
        {
            int id = item.TryGetProperty("id", out JsonElement idEl) && idEl.TryGetInt32(out int v) ? v : -1;
            if (id <= 0) continue;

            string name = item.TryGetProperty("name", out JsonElement nameEl) ? nameEl.GetString() ?? string.Empty : string.Empty;
            string alias = item.TryGetProperty("alias", out JsonElement aliasEl) ? aliasEl.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(name)) continue;

            list.Add(new ChampionInfo { Id = id, Name = name, Alias = alias });
        }

        return list.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<SummonerSpellInfo> ParseSpells(string json)
    {
        List<SummonerSpellInfo> list = new();
        using JsonDocument doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;

        foreach (JsonElement item in doc.RootElement.EnumerateArray())
        {
            int id = item.TryGetProperty("id", out JsonElement idEl) && idEl.TryGetInt32(out int v) ? v : -1;
            if (id <= 0) continue;

            string name = item.TryGetProperty("name", out JsonElement nameEl) ? nameEl.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(name)) continue;

            List<string> modes = new();
            if (item.TryGetProperty("gameModes", out JsonElement modesEl) && modesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement m in modesEl.EnumerateArray())
                {
                    string? modeStr = m.GetString();
                    if (!string.IsNullOrEmpty(modeStr)) modes.Add(modeStr);
                }
            }

            bool isPlayable = StandardSpellIds.Contains(id) ||
                              modes.Any(m => m.Equals("CLASSIC", StringComparison.OrdinalIgnoreCase) ||
                                             m.Equals("ARAM", StringComparison.OrdinalIgnoreCase));
            if (!isPlayable) continue;

            list.Add(new SummonerSpellInfo { Id = id, Name = name, GameModes = modes });
        }

        return list
            .GroupBy(s => s.Id)
            .Select(g => g.First())
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<SummonerSpellInfo> GetDefaultFallbackSpells()
    {
        return new List<SummonerSpellInfo>
        {
            new() { Id = 21, Name = "Barrier", GameModes = new() { "CLASSIC", "ARAM" } },
            new() { Id = 13, Name = "Clarity", GameModes = new() { "ARAM" } },
            new() { Id = 1, Name = "Cleanse", GameModes = new() { "CLASSIC", "ARAM" } },
            new() { Id = 3, Name = "Exhaust", GameModes = new() { "CLASSIC", "ARAM" } },
            new() { Id = 4, Name = "Flash", GameModes = new() { "CLASSIC", "ARAM" } },
            new() { Id = 6, Name = "Ghost", GameModes = new() { "CLASSIC", "ARAM" } },
            new() { Id = 7, Name = "Heal", GameModes = new() { "CLASSIC", "ARAM" } },
            new() { Id = 14, Name = "Ignite", GameModes = new() { "CLASSIC", "ARAM" } },
            new() { Id = 32, Name = "Mark", GameModes = new() { "ARAM" } },
            new() { Id = 11, Name = "Smite", GameModes = new() { "CLASSIC" } },
            new() { Id = 12, Name = "Teleport", GameModes = new() { "CLASSIC" } }
        };
    }
}
