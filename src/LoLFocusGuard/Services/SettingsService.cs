using System;
using System.IO;
using System.Text.Json;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;

    public string SettingsFilePath => _settingsPath;

    public SettingsService()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(appData, "LoL-Focus-Guard");
        Directory.CreateDirectory(dir);
        _settingsPath = Path.Combine(dir, AppChannelService.GetSettingsFileName());
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                string json = File.ReadAllText(_settingsPath);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    MigrateLegacySpellRules(loaded);
                    return loaded;
                }
            }
        }
        catch
        {
            // Return defaults if config is unreadable or malformed
        }

        return new AppSettings();
    }

    public static void MigrateLegacySpellRules(AppSettings settings)
    {
        if (settings.AramSpellRulesMigrated) return;

        settings.AramChampionSpellRules ??= new();
        settings.ChampionSpellRules ??= new();

        bool migratedAnyAram = false;
        var remainingSrRules = new System.Collections.Generic.List<ChampionSpellRule>();

        foreach (ChampionSpellRule rule in settings.ChampionSpellRules)
        {
            if (rule.ChampionId <= 0) continue;

            if (rule.Mode == SpellRuleMode.AramOnly)
            {
                if (!settings.AramChampionSpellRules.Exists(r => r.ChampionId == rule.ChampionId))
                {
                    settings.AramChampionSpellRules.Add(new ChampionSpellRule
                    {
                        ChampionId = rule.ChampionId,
                        ChampionName = rule.ChampionName,
                        Spell1Id = rule.Spell1Id,
                        Spell2Id = rule.Spell2Id,
                        Mode = SpellRuleMode.AramOnly
                    });
                }
                migratedAnyAram = true;
            }
            else if (rule.Mode == SpellRuleMode.All)
            {
                if (GameDataService.IsAramValidSpell(rule.Spell1Id) &&
                    GameDataService.IsAramValidSpell(rule.Spell2Id) &&
                    !settings.AramChampionSpellRules.Exists(r => r.ChampionId == rule.ChampionId))
                {
                    settings.AramChampionSpellRules.Add(new ChampionSpellRule
                    {
                        ChampionId = rule.ChampionId,
                        ChampionName = rule.ChampionName,
                        Spell1Id = rule.Spell1Id,
                        Spell2Id = rule.Spell2Id,
                        Mode = SpellRuleMode.AramOnly
                    });
                    migratedAnyAram = true;
                }

                rule.Mode = SpellRuleMode.SummonersRiftOnly;
                remainingSrRules.Add(rule);
            }
            else
            {
                remainingSrRules.Add(rule);
            }
        }

        settings.ChampionSpellRules = remainingSrRules;
        if (migratedAnyAram && settings.AutoSummonerSpellsEnabled)
        {
            settings.AramAutoSummonerSpellsEnabled = true;
        }

        settings.AramSpellRulesMigrated = true;
    }

    public void Save(AppSettings settings)
    {
        try
        {
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_settingsPath, json);
        }
        catch
        {
            // Ignore write errors
        }
    }
}
