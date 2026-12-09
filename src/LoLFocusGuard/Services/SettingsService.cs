using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _settingsDir;
    private readonly string _settingsPath;

    public string SettingsFilePath => _settingsPath;

    public SettingsService()
    {
        string roamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _settingsDir = Path.Combine(roamingAppData, "LoL-AFK2Ready");
        Directory.CreateDirectory(_settingsDir);

        string settingsFileName = AppChannelService.GetSettingsFileName();
        _settingsPath = Path.Combine(_settingsDir, settingsFileName);
        MigrateLegacySettingsIfNeeded(settingsFileName);
    }

    private void MigrateLegacySettingsIfNeeded(string targetFileName)
    {
        try
        {
            if (File.Exists(_settingsPath))
                return;

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string legacyLocalDir = Path.Combine(localAppData, "LoL-Focus-Guard");
            string baseDir = AppContext.BaseDirectory;

            var candidates = new List<string>();
            if (!targetFileName.Equals("settings.json", StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(Path.Combine(_settingsDir, "settings.json"));
            }

            if (!string.IsNullOrWhiteSpace(baseDir))
            {
                candidates.Add(Path.Combine(baseDir, targetFileName));
                if (!targetFileName.Equals("settings.json", StringComparison.OrdinalIgnoreCase))
                {
                    candidates.Add(Path.Combine(baseDir, "settings.json"));
                }
            }

            candidates.Add(Path.Combine(legacyLocalDir, targetFileName));
            if (!targetFileName.Equals("settings.json", StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(Path.Combine(legacyLocalDir, "settings.json"));
            }
            else
            {
                candidates.Add(Path.Combine(_settingsDir, "settings.dev.json"));
                candidates.Add(Path.Combine(_settingsDir, "settings.beta.json"));
                candidates.Add(Path.Combine(legacyLocalDir, "settings.dev.json"));
                candidates.Add(Path.Combine(legacyLocalDir, "settings.beta.json"));
            }

            foreach (string candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate) || !File.Exists(candidate))
                    continue;

                var info = new FileInfo(candidate);
                if (info.Length <= 2)
                    continue;

                File.Copy(candidate, _settingsPath, overwrite: false);
                return;
            }
        }
        catch
        {
            // Ignore migration errors and fall back cleanly
        }
    }

    public AppSettings Load()
    {
        var merged = new AppSettings();
        try
        {
            if (File.Exists(_settingsPath))
            {
                string json = File.ReadAllText(_settingsPath, Encoding.UTF8);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    MergeJsonIntoSettings(json, merged);
                    MigrateLegacySpellRules(merged);
                }
            }
        }
        catch
        {
            // Preserve defaults if config is unreadable or malformed
        }

        return merged;
    }

    private static void MergeJsonIntoSettings(string json, AppSettings target)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
            return;

        PropertyInfo[] props = typeof(AppSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var propMap = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (PropertyInfo p in props)
        {
            if (p.CanRead && p.CanWrite)
            {
                propMap[p.Name] = p;
            }
        }

        foreach (JsonProperty jsonProp in doc.RootElement.EnumerateObject())
        {
            if (!propMap.TryGetValue(jsonProp.Name, out PropertyInfo? propInfo))
                continue;

            try
            {
                if (jsonProp.Value.ValueKind == JsonValueKind.Null)
                {
                    bool isGenericList = propInfo.PropertyType.IsGenericType &&
                                         propInfo.PropertyType.GetGenericTypeDefinition() == typeof(List<>);
                    if (isGenericList)
                        continue;
                }

                object? deserialized = JsonSerializer.Deserialize(
                    jsonProp.Value.GetRawText(),
                    propInfo.PropertyType,
                    JsonOptions);

                if (deserialized == null && propInfo.PropertyType == typeof(string) && propInfo.GetValue(target) != null)
                    continue;

                propInfo.SetValue(target, deserialized);
            }
            catch
            {
                // Keep default value for this single incompatible property without resetting other settings
            }
        }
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

    private static readonly System.Collections.Generic.HashSet<string> GlobalSettingsPropertyNames = new(StringComparer.Ordinal)
    {
        nameof(AppSettings.ActiveProfileId),
        nameof(AppSettings.Profiles),
        nameof(AppSettings.UpdateChannel),
        nameof(AppSettings.UnlockedChannelTier),
        nameof(AppSettings.UnlockedChannelToken),
        nameof(AppSettings.SkippedUpdateVersion),
        nameof(AppSettings.LastAppliedUpdateVersion),
        nameof(AppSettings.LastSeenWhatsNewVersion),
        nameof(AppSettings.CachedRemoteEnabledFeatures)
    };

    public static string CaptureProfileSnapshotJson(AppSettings settings)
    {
        string raw = JsonSerializer.Serialize(settings, JsonOptions);
        AppSettings? clone = JsonSerializer.Deserialize<AppSettings>(raw, JsonOptions);
        if (clone == null)
            return "{}";

        clone.ActiveProfileId = string.Empty;
        clone.Profiles = new();
        clone.UpdateChannel = "stable";
        clone.UnlockedChannelTier = "stable";
        clone.UnlockedChannelToken = null;
        clone.SkippedUpdateVersion = null;
        clone.LastAppliedUpdateVersion = string.Empty;
        clone.LastSeenWhatsNewVersion = null;
        clone.CachedRemoteEnabledFeatures = new();
        return JsonSerializer.Serialize(clone, JsonOptions);
    }

    public static void ApplyProfileSnapshotJson(AppSettings target, string snapshotJson)
    {
        if (string.IsNullOrWhiteSpace(snapshotJson)) return;
        var source = new AppSettings();
        try
        {
            MergeJsonIntoSettings(snapshotJson, source);
        }
        catch
        {
            return;
        }

        foreach (System.Reflection.PropertyInfo prop in typeof(AppSettings).GetProperties(
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (!prop.CanRead || !prop.CanWrite) continue;
            if (GlobalSettingsPropertyNames.Contains(prop.Name)) continue;
            prop.SetValue(target, prop.GetValue(source));
        }
    }

    public static void EnsureDefaultProfile(AppSettings settings, string defaultName)
    {
        settings.Profiles ??= new();
        settings.Profiles.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Id));

        if (settings.Profiles.Count == 0)
        {
            string id = Guid.NewGuid().ToString("N");
            settings.Profiles.Add(new NamedProfile
            {
                Id = id,
                Name = string.IsNullOrWhiteSpace(defaultName) ? "Default" : defaultName.Trim(),
                UpdatedAtUtc = DateTime.UtcNow,
                SettingsSnapshotJson = CaptureProfileSnapshotJson(settings)
            });
            settings.ActiveProfileId = id;
            return;
        }

        NamedProfile? active = settings.Profiles.Find(p => string.Equals(p.Id, settings.ActiveProfileId, StringComparison.Ordinal));
        if (active == null)
        {
            active = settings.Profiles[0];
            settings.ActiveProfileId = active.Id;
        }

        if (string.IsNullOrWhiteSpace(active.SettingsSnapshotJson))
        {
            active.SettingsSnapshotJson = CaptureProfileSnapshotJson(settings);
        }
    }

    public static void SyncActiveProfileSnapshot(AppSettings settings)
    {
        if (settings.Profiles == null || settings.Profiles.Count == 0) return;
        NamedProfile? active = settings.Profiles.Find(p => string.Equals(p.Id, settings.ActiveProfileId, StringComparison.Ordinal));
        if (active == null) return;

        active.SettingsSnapshotJson = CaptureProfileSnapshotJson(settings);
        active.UpdatedAtUtc = DateTime.UtcNow;
    }

    public static bool SwitchActiveProfile(AppSettings settings, string targetProfileId)
    {
        if (settings.Profiles == null || string.IsNullOrWhiteSpace(targetProfileId))
            return false;
        if (string.Equals(settings.ActiveProfileId, targetProfileId, StringComparison.Ordinal))
            return false;

        NamedProfile? target = settings.Profiles.Find(p => string.Equals(p.Id, targetProfileId, StringComparison.Ordinal));
        if (target == null) return false;

        SyncActiveProfileSnapshot(settings);
        settings.ActiveProfileId = target.Id;
        ApplyProfileSnapshotJson(settings, target.SettingsSnapshotJson);
        return true;
    }

    public static string MakeUniqueProfileName(AppSettings settings, string desiredName, string? excludeId = null)
    {
        string baseName = string.IsNullOrWhiteSpace(desiredName) ? "Profile" : desiredName.Trim();
        bool Exists(string candidate) => settings.Profiles.Exists(p =>
            !string.Equals(p.Id, excludeId, StringComparison.Ordinal) &&
            string.Equals(p.Name.Trim(), candidate, StringComparison.OrdinalIgnoreCase));

        if (!Exists(baseName)) return baseName;

        for (int i = 2; i < 1000; i++)
        {
            string candidate = $"{baseName} ({i})";
            if (!Exists(candidate)) return candidate;
        }

        return $"{baseName} ({Guid.NewGuid().ToString("N")[..4]})";
    }

    public static NamedProfile CreateProfile(AppSettings settings, string name, bool copyCurrentSettings)
    {
        SyncActiveProfileSnapshot(settings);
        string uniqueName = MakeUniqueProfileName(settings, name);
        string snapshot = copyCurrentSettings
            ? CaptureProfileSnapshotJson(settings)
            : CaptureProfileSnapshotJson(new AppSettings
            {
                Language = settings.Language,
                Theme = settings.Theme
            });

        var profile = new NamedProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = uniqueName,
            UpdatedAtUtc = DateTime.UtcNow,
            SettingsSnapshotJson = snapshot
        };
        settings.Profiles.Add(profile);
        settings.ActiveProfileId = profile.Id;
        ApplyProfileSnapshotJson(settings, profile.SettingsSnapshotJson);
        return profile;
    }

    public static NamedProfile? DuplicateProfile(AppSettings settings, string sourceProfileId, string newName)
    {
        SyncActiveProfileSnapshot(settings);
        NamedProfile? src = settings.Profiles.Find(p => string.Equals(p.Id, sourceProfileId, StringComparison.Ordinal));
        if (src == null) return null;

        var copy = new NamedProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = MakeUniqueProfileName(settings, newName),
            UpdatedAtUtc = DateTime.UtcNow,
            SettingsSnapshotJson = string.IsNullOrWhiteSpace(src.SettingsSnapshotJson)
                ? CaptureProfileSnapshotJson(settings)
                : src.SettingsSnapshotJson
        };
        settings.Profiles.Add(copy);
        settings.ActiveProfileId = copy.Id;
        ApplyProfileSnapshotJson(settings, copy.SettingsSnapshotJson);
        return copy;
    }

    public static bool RenameProfile(AppSettings settings, string profileId, string newName)
    {
        NamedProfile? profile = settings.Profiles.Find(p => string.Equals(p.Id, profileId, StringComparison.Ordinal));
        if (profile == null || string.IsNullOrWhiteSpace(newName)) return false;

        profile.Name = MakeUniqueProfileName(settings, newName, profile.Id);
        profile.UpdatedAtUtc = DateTime.UtcNow;
        return true;
    }

    public static bool DeleteProfile(AppSettings settings, string profileId)
    {
        if (settings.Profiles == null || settings.Profiles.Count <= 1)
            return false;

        int idx = settings.Profiles.FindIndex(p => string.Equals(p.Id, profileId, StringComparison.Ordinal));
        if (idx < 0) return false;

        bool wasActive = string.Equals(settings.ActiveProfileId, profileId, StringComparison.Ordinal);
        settings.Profiles.RemoveAt(idx);

        if (wasActive && settings.Profiles.Count > 0)
        {
            NamedProfile next = settings.Profiles[Math.Min(idx, settings.Profiles.Count - 1)];
            settings.ActiveProfileId = next.Id;
            ApplyProfileSnapshotJson(settings, next.SettingsSnapshotJson);
        }

        return true;
    }

    public static void SaveMultiProfileBundle(string filePath, System.Collections.Generic.IEnumerable<NamedProfile> selectedProfiles)
    {
        var bundle = new MultiProfileTransferBundle
        {
            ExportedAtUtc = DateTime.UtcNow
        };
        foreach (NamedProfile p in selectedProfiles)
        {
            bundle.Profiles.Add(new ExportedNamedProfile
            {
                Name = p.Name,
                UpdatedAtUtc = p.UpdatedAtUtc,
                SettingsSnapshotJson = p.SettingsSnapshotJson
            });
        }

        string json = JsonSerializer.Serialize(bundle, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    public static bool TryLoadMultiProfileBundle(string filePath, out MultiProfileTransferBundle? bundle)
    {
        bundle = null;
        try
        {
            if (!File.Exists(filePath)) return false;
            string json = File.ReadAllText(filePath);
            MultiProfileTransferBundle? parsed = JsonSerializer.Deserialize<MultiProfileTransferBundle>(json, JsonOptions);
            if (parsed == null ||
                !string.Equals(parsed.Format, "LoL-AFK2Ready-MultiProfile", StringComparison.Ordinal) ||
                parsed.Profiles == null ||
                parsed.Profiles.Count == 0)
            {
                return false;
            }

            parsed.Profiles.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Name));
            if (parsed.Profiles.Count == 0) return false;

            bundle = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            SyncActiveProfileSnapshot(settings);
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_settingsPath, json, Encoding.UTF8);
        }
        catch
        {
            // Ignore write errors
        }
    }
}
