using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public sealed class GameDataService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly HashSet<int> StandardSpellIds = new() { 1, 3, 4, 6, 7, 11, 12, 13, 14, 21, 32 };
    private static readonly HashSet<int> AramSpellIds = new() { 1, 3, 4, 6, 7, 13, 14, 21, 32 };
    private static readonly HashSet<int> SummonersRiftSpellIds = new() { 1, 3, 4, 6, 7, 11, 12, 14, 21 };
    private static readonly string[] ExcludedAliasPrefixes = { "Strawberry", "Ruby", "DoomBot", "Practice", "TFT" };

    private readonly string _cachePath;
    private readonly string _iconsDir;
    private readonly object _lock = new();
    private readonly ConcurrentDictionary<int, ImageSource?> _champIconCache = new();
    private readonly ConcurrentDictionary<int, ImageSource?> _spellIconCache = new();
    private GameDataCache _cache = new();

    public event Action? GameDataUpdated;
    public event Action? IconsUpdated;
    public event Action<LogEntry>? LogEmitted;

    public GameDataService()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(appData, "LoL-Focus-Guard");
        _iconsDir = Path.Combine(dir, "cache", "icons");
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(_iconsDir);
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

    public IReadOnlyList<SummonerSpellInfo> GetAramSpells()
    {
        lock (_lock)
        {
            return _cache.Spells
                .Where(s => s.Id != 11 && s.Id != 12 &&
                            (AramSpellIds.Contains(s.Id) ||
                             s.GameModes.Any(m => m.Equals("ARAM", StringComparison.OrdinalIgnoreCase))))
                .ToList();
        }
    }

    public IReadOnlyList<SummonerSpellInfo> GetSummonersRiftSpells()
    {
        lock (_lock)
        {
            return _cache.Spells
                .Where(s => s.Id != 13 && s.Id != 32 &&
                            (SummonersRiftSpellIds.Contains(s.Id) ||
                             s.GameModes.Any(m => m.Equals("CLASSIC", StringComparison.OrdinalIgnoreCase))))
                .ToList();
        }
    }

    public static bool IsAramValidSpell(int spellId) => AramSpellIds.Contains(spellId);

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

    public ImageSource? GetChampionIcon(int championId)
    {
        if (championId <= 0) return null;
        return _champIconCache.GetOrAdd(championId, id =>
            LoadFrozenBitmap(Path.Combine(_iconsDir, $"champ_{id}.png")));
    }

    public ImageSource? GetSpellIcon(int spellId)
    {
        if (spellId <= 0) return null;
        return _spellIconCache.GetOrAdd(spellId, id =>
            LoadFrozenBitmap(Path.Combine(_iconsDir, $"spell_{id}.png")));
    }

    private static ImageSource? LoadFrozenBitmap(string filePath)
    {
        try
        {
            if (!File.Exists(filePath)) return null;
            byte[] bytes = File.ReadAllBytes(filePath);
            if (bytes.Length == 0) return null;

            using MemoryStream ms = new(bytes);
            BitmapImage bmp = new();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 64;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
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
                    loaded.Champions = DeduplicateAndFilterChampions(loaded.Champions);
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
            LogEmitted?.Invoke(new LogEntry(LogCategory.Lcu, LocalizationService.Format("Log_GameDataCached", updated.Champions.Count, updated.Spells.Count)));
            GameDataUpdated?.Invoke();

            _ = Task.Run(() => DownloadMissingIconsAsync(client, updated.Champions, updated.Spells, ct), ct);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task DownloadMissingIconsAsync(
        HttpClient client,
        List<ChampionInfo> champions,
        List<SummonerSpellInfo> spells,
        CancellationToken ct)
    {
        bool anyDownloaded = false;
        using SemaphoreSlim gate = new(6);
        List<Task> tasks = new();

        foreach (ChampionInfo champ in champions)
        {
            string target = Path.Combine(_iconsDir, $"champ_{champ.Id}.png");
            if (File.Exists(target)) continue;

            tasks.Add(Task.Run(async () =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    using HttpResponseMessage resp = await client.GetAsync($"/lol-game-data/assets/v1/champion-icons/{champ.Id}.png", ct);
                    if (resp.IsSuccessStatusCode)
                    {
                        byte[] data = await resp.Content.ReadAsByteArrayAsync(ct);
                        if (data.Length > 0)
                        {
                            await File.WriteAllBytesAsync(target, data, ct);
                            _champIconCache.TryRemove(champ.Id, out _);
                            anyDownloaded = true;
                        }
                    }
                }
                catch
                {
                    // Ignore individual icon fetch errors
                }
                finally
                {
                    gate.Release();
                }
            }, ct));
        }

        foreach (SummonerSpellInfo spell in spells)
        {
            if (string.IsNullOrWhiteSpace(spell.IconPath)) continue;
            string target = Path.Combine(_iconsDir, $"spell_{spell.Id}.png");
            if (File.Exists(target)) continue;

            tasks.Add(Task.Run(async () =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    string path = spell.IconPath.StartsWith('/') ? spell.IconPath : "/" + spell.IconPath;
                    using HttpResponseMessage resp = await client.GetAsync(path, ct);
                    if (resp.IsSuccessStatusCode)
                    {
                        byte[] data = await resp.Content.ReadAsByteArrayAsync(ct);
                        if (data.Length > 0)
                        {
                            await File.WriteAllBytesAsync(target, data, ct);
                            _spellIconCache.TryRemove(spell.Id, out _);
                            anyDownloaded = true;
                        }
                    }
                }
                catch
                {
                    // Ignore individual icon fetch errors
                }
                finally
                {
                    gate.Release();
                }
            }, ct));
        }

        try
        {
            await Task.WhenAll(tasks);
        }
        catch
        {
            // Ignore cancellation
        }

        if (anyDownloaded)
        {
            IconsUpdated?.Invoke();
        }
    }

    private static List<ChampionInfo> ParseChampions(string json)
    {
        List<ChampionInfo> raw = new();
        using JsonDocument doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return raw;

        foreach (JsonElement item in doc.RootElement.EnumerateArray())
        {
            int id = item.TryGetProperty("id", out JsonElement idEl) && idEl.TryGetInt32(out int v) ? v : -1;
            if (id <= 0 || id >= 1000) continue;

            string name = item.TryGetProperty("name", out JsonElement nameEl) ? nameEl.GetString() ?? string.Empty : string.Empty;
            string alias = item.TryGetProperty("alias", out JsonElement aliasEl) ? aliasEl.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(name)) continue;

            List<string> roles = new();
            if (item.TryGetProperty("roles", out JsonElement rolesEl) && rolesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement r in rolesEl.EnumerateArray())
                {
                    string? roleStr = r.GetString();
                    if (!string.IsNullOrWhiteSpace(roleStr))
                    {
                        roles.Add(roleStr.Trim().ToLowerInvariant());
                    }
                }
            }

            raw.Add(new ChampionInfo
            {
                Id = id,
                Name = name.Trim(),
                Alias = alias.Trim(),
                Roles = roles
            });
        }

        return DeduplicateAndFilterChampions(raw);
    }

    private static List<ChampionInfo> DeduplicateAndFilterChampions(IEnumerable<ChampionInfo> source)
    {
        return source
            .Where(c => c.Id > 0 && c.Id < 1000)
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .Where(c => !ExcludedAliasPrefixes.Any(prefix =>
                c.Alias.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                c.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(c => c.Id)
            .GroupBy(c => c.Id)
            .Select(g => g.First())
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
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

            string iconPath = item.TryGetProperty("iconPath", out JsonElement iconEl) ? iconEl.GetString() ?? string.Empty : string.Empty;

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

            list.Add(new SummonerSpellInfo
            {
                Id = id,
                Name = name,
                GameModes = modes,
                IconPath = iconPath
            });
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
