using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LoLFocusGuard.Models;

namespace LoLFocusGuard.Services;

public static class ConfigTransferService
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string GetDefaultExportFileName() =>
        $"LoLFocusGuard-Profile-{DateTime.Now:yyyyMMdd}.json";

    public static ConfigTransferBundle BuildExportBundle(
        AppSettings settings,
        ConfigModules selectedModules,
        string appVersion)
    {
        if (settings == null) throw new ArgumentNullException(nameof(settings));

        var bundle = new ConfigTransferBundle
        {
            SchemaVersion = CurrentSchemaVersion,
            AppVersion = appVersion ?? string.Empty,
            ExportedAtUtc = DateTime.UtcNow
        };

        if (selectedModules.HasFlag(ConfigModules.FocusQueue))
        {
            bundle.FocusQueue = new FocusQueueSection
            {
                FocusGuardEnabled = settings.FocusGuardEnabled,
                AutoAcceptEnabled = settings.AutoAcceptEnabled,
                AutoAcceptDelaySeconds = Math.Round(Math.Clamp(settings.AutoAcceptDelaySeconds, 0.0, 5.0) * 2.0, MidpointRounding.AwayFromZero) / 2.0,
                PostGameExemptionEnabled = settings.PostGameExemptionEnabled,
                PostGameExemptionDurationSeconds = Math.Clamp(settings.PostGameExemptionDurationSeconds, 5, 120),
                AutoPlayAgainEnabled = settings.AutoPlayAgainEnabled,
                AutoRequeueEnabled = settings.AutoRequeueEnabled
            };
        }

        if (selectedModules.HasFlag(ConfigModules.AramWishlist))
        {
            bundle.AramWishlist = new AramWishlistSection
            {
                AramBenchSniperEnabled = settings.AramBenchSniperEnabled,
                AramWishlistChampionIds = settings.AramWishlistChampionIds?
                    .Where(id => id > 0)
                    .Distinct()
                    .ToList() ?? new List<int>(),
                AutoHoverEnabled = settings.AutoHoverEnabled,
                AutoHoverChampionIds = settings.AutoHoverChampionIds?
                    .Where(id => id > 0)
                    .Distinct()
                    .Take(3)
                    .ToList() ?? new List<int>(),
                AutoHoverMode = settings.AutoHoverMode,
                AutoLockInEnabled = settings.AutoLockInEnabled,
                AutoLockInRemainingSeconds = Math.Clamp(settings.AutoLockInRemainingSeconds, 1, 15)
            };
        }

        if (selectedModules.HasFlag(ConfigModules.SpellRules))
        {
            bundle.SpellRules = new SpellRulesSection
            {
                AutoSummonerSpellsEnabled = settings.AutoSummonerSpellsEnabled,
                ChampionSpellRules = settings.ChampionSpellRules?
                    .Select(CloneSpellRule)
                    .ToList() ?? new List<ChampionSpellRule>()
            };
        }

        if (selectedModules.HasFlag(ConfigModules.QuickChat))
        {
            bundle.QuickChat = new QuickChatSection
            {
                QuickChatEnabled = settings.QuickChatEnabled,
                QuickChatRules = settings.QuickChatRules?
                    .Select(CloneQuickChatRule)
                    .ToList() ?? new List<QuickChatRule>(),
                QuickChatRandomPoolEnabled = settings.QuickChatRandomPoolEnabled,
                QuickChatRandomPoolKey = settings.QuickChatRandomPoolKey,
                QuickChatRandomPoolChannel = settings.QuickChatRandomPoolChannel,
                QuickChatRandomAvoidRepeat = settings.QuickChatRandomAvoidRepeat,
                QuickChatRandomQuotes = settings.QuickChatRandomQuotes?
                    .Where(q => !string.IsNullOrWhiteSpace(q))
                    .Select(q => q.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList() ?? new List<string>(),
                QuickChatAutoConvertSimplified = settings.QuickChatAutoConvertSimplified,
                ZhuyinToggleEnabled = settings.ZhuyinToggleEnabled,
                ZhuyinToggleHotkey = settings.ZhuyinToggleHotkey,
                ZhuyinToggleOnlyInLol = settings.ZhuyinToggleOnlyInLol
            };
        }

        if (selectedModules.HasFlag(ConfigModules.AppearanceSystem))
        {
            bundle.AppearanceSystem = new AppearanceSystemSection
            {
                Theme = ThemeService.NormalizeTheme(settings.Theme),
                Language = LocalizationService.NormalizeLanguage(settings.Language),
                AutoLaunchWithLolEnabled = settings.AutoLaunchWithLolEnabled,
                MinimizeToTrayOnClose = settings.MinimizeToTrayOnClose
            };
        }

        return bundle;
    }

    public static void ExportToFile(
        string filePath,
        AppSettings settings,
        ConfigModules selectedModules,
        string appVersion)
    {
        ConfigTransferBundle bundle = BuildExportBundle(settings, selectedModules, appVersion);
        string json = JsonSerializer.Serialize(bundle, JsonOptions);
        File.WriteAllText(filePath, json, new UTF8Encoding(false));
    }

    public static bool TryLoadFromFile(
        string filePath,
        out ConfigTransferBundle? bundle,
        out ConfigModules availableModules,
        out string? error)
    {
        bundle = null;
        availableModules = ConfigModules.None;
        error = null;

        try
        {
            if (!File.Exists(filePath))
            {
                error = "File not found.";
                return false;
            }

            string json = File.ReadAllText(filePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "File is empty.";
                return false;
            }

            ConfigTransferBundle? parsed = JsonSerializer.Deserialize<ConfigTransferBundle>(json, JsonOptions);
            if (parsed == null)
            {
                error = "Invalid profile JSON.";
                return false;
            }

            if (parsed.SchemaVersion < 1 || parsed.SchemaVersion > CurrentSchemaVersion)
            {
                error = $"Unsupported schemaVersion: {parsed.SchemaVersion}.";
                return false;
            }

            ConfigModules available = ConfigModules.None;
            if (parsed.FocusQueue != null) available |= ConfigModules.FocusQueue;
            if (parsed.AramWishlist != null) available |= ConfigModules.AramWishlist;
            if (parsed.SpellRules != null) available |= ConfigModules.SpellRules;
            if (parsed.QuickChat != null) available |= ConfigModules.QuickChat;
            if (parsed.AppearanceSystem != null) available |= ConfigModules.AppearanceSystem;

            if (available == ConfigModules.None)
            {
                error = "No importable modules found in file.";
                return false;
            }

            bundle = parsed;
            availableModules = available;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static ConfigImportSummary ApplyImport(
        AppSettings target,
        ConfigTransferBundle bundle,
        ConfigModules selectedModules,
        ListConflictStrategy strategy)
    {
        if (target == null) throw new ArgumentNullException(nameof(target));
        if (bundle == null) throw new ArgumentNullException(nameof(bundle));

        var summary = new ConfigImportSummary
        {
            Strategy = strategy
        };

        if (selectedModules.HasFlag(ConfigModules.FocusQueue) && bundle.FocusQueue != null)
        {
            target.FocusGuardEnabled = bundle.FocusQueue.FocusGuardEnabled;
            target.AutoAcceptEnabled = bundle.FocusQueue.AutoAcceptEnabled;
            target.AutoAcceptDelaySeconds = Math.Round(
                Math.Clamp(bundle.FocusQueue.AutoAcceptDelaySeconds, 0.0, 5.0) * 2.0,
                MidpointRounding.AwayFromZero) / 2.0;
            target.PostGameExemptionEnabled = bundle.FocusQueue.PostGameExemptionEnabled;
            target.PostGameExemptionDurationSeconds = Math.Clamp(
                bundle.FocusQueue.PostGameExemptionDurationSeconds, 5, 120);
            if (bundle.FocusQueue.AutoPlayAgainEnabled.HasValue)
            {
                target.AutoPlayAgainEnabled = bundle.FocusQueue.AutoPlayAgainEnabled.Value;
            }
            if (bundle.FocusQueue.AutoRequeueEnabled.HasValue)
            {
                target.AutoRequeueEnabled = bundle.FocusQueue.AutoRequeueEnabled.Value;
            }

            summary.AppliedModules |= ConfigModules.FocusQueue;
        }

        if (selectedModules.HasFlag(ConfigModules.AramWishlist) && bundle.AramWishlist != null)
        {
            target.AramBenchSniperEnabled = bundle.AramWishlist.AramBenchSniperEnabled;

            List<int> incoming = (bundle.AramWishlist.AramWishlistChampionIds ?? new List<int>())
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (strategy == ListConflictStrategy.Overwrite)
            {
                target.AramWishlistChampionIds = incoming;
                summary.AramAddedOrTotalCount = incoming.Count;
            }
            else
            {
                target.AramWishlistChampionIds ??= new List<int>();
                var existing = new HashSet<int>(target.AramWishlistChampionIds);
                int added = 0;
                int skipped = 0;

                foreach (int id in incoming)
                {
                    if (existing.Add(id))
                    {
                        target.AramWishlistChampionIds.Add(id);
                        added++;
                    }
                    else
                    {
                        skipped++;
                    }
                }

                summary.AramAddedOrTotalCount = added;
                summary.AramSkippedCount = skipped;
            }

            if (bundle.AramWishlist.AutoHoverEnabled.HasValue)
                target.AutoHoverEnabled = bundle.AramWishlist.AutoHoverEnabled.Value;
            if (bundle.AramWishlist.AutoHoverMode.HasValue && Enum.IsDefined(typeof(SpellRuleMode), bundle.AramWishlist.AutoHoverMode.Value))
                target.AutoHoverMode = bundle.AramWishlist.AutoHoverMode.Value;
            if (bundle.AramWishlist.AutoLockInEnabled.HasValue)
                target.AutoLockInEnabled = bundle.AramWishlist.AutoLockInEnabled.Value;
            if (bundle.AramWishlist.AutoLockInRemainingSeconds.HasValue)
                target.AutoLockInRemainingSeconds = Math.Clamp(bundle.AramWishlist.AutoLockInRemainingSeconds.Value, 1, 15);

            if (bundle.AramWishlist.AutoHoverChampionIds != null)
            {
                List<int> incomingHover = bundle.AramWishlist.AutoHoverChampionIds
                    .Where(id => id > 0)
                    .Distinct()
                    .Take(3)
                    .ToList();

                if (strategy == ListConflictStrategy.Overwrite)
                {
                    target.AutoHoverChampionIds = incomingHover;
                }
                else
                {
                    target.AutoHoverChampionIds ??= new List<int>();
                    var existingHover = new HashSet<int>(target.AutoHoverChampionIds);
                    foreach (int id in incomingHover)
                    {
                        if (target.AutoHoverChampionIds.Count >= 3) break;
                        if (existingHover.Add(id))
                        {
                            target.AutoHoverChampionIds.Add(id);
                        }
                    }
                }
            }

            summary.AppliedModules |= ConfigModules.AramWishlist;
        }

        if (selectedModules.HasFlag(ConfigModules.SpellRules) && bundle.SpellRules != null)
        {
            target.AutoSummonerSpellsEnabled = bundle.SpellRules.AutoSummonerSpellsEnabled;

            List<ChampionSpellRule> incoming = SanitizeSpellRules(bundle.SpellRules.ChampionSpellRules);

            if (strategy == ListConflictStrategy.Overwrite)
            {
                target.ChampionSpellRules = incoming;
                summary.SpellAddedOrTotalCount = incoming.Count;
            }
            else
            {
                target.ChampionSpellRules ??= new List<ChampionSpellRule>();
                var existingKeys = new HashSet<(int ChampionId, SpellRuleMode Mode)>(
                    target.ChampionSpellRules.Select(r => (r.ChampionId, r.Mode)));
                int added = 0;
                int skipped = 0;

                foreach (ChampionSpellRule rule in incoming)
                {
                    if (existingKeys.Add((rule.ChampionId, rule.Mode)))
                    {
                        target.ChampionSpellRules.Add(rule);
                        added++;
                    }
                    else
                    {
                        skipped++;
                    }
                }

                summary.SpellAddedOrTotalCount = added;
                summary.SpellSkippedCount = skipped;
            }

            summary.AppliedModules |= ConfigModules.SpellRules;
        }

        if (selectedModules.HasFlag(ConfigModules.QuickChat) && bundle.QuickChat != null)
        {
            target.QuickChatEnabled = bundle.QuickChat.QuickChatEnabled;

            List<QuickChatRule> incoming = SanitizeQuickChatRules(bundle.QuickChat.QuickChatRules);

            if (strategy == ListConflictStrategy.Overwrite)
            {
                target.QuickChatRules = incoming;
                summary.QuickChatAddedOrTotalCount = incoming.Count;
            }
            else
            {
                target.QuickChatRules ??= new List<QuickChatRule>();
                var existingKeys = new HashSet<string>(
                    target.QuickChatRules.Select(r => r.KeyName),
                    StringComparer.OrdinalIgnoreCase);
                int added = 0;
                int skipped = 0;

                foreach (QuickChatRule rule in incoming)
                {
                    if (existingKeys.Add(rule.KeyName))
                    {
                        target.QuickChatRules.Add(rule);
                        added++;
                    }
                    else
                    {
                        skipped++;
                    }
                }

                summary.QuickChatAddedOrTotalCount = added;
                summary.QuickChatSkippedCount = skipped;
            }

            if (bundle.QuickChat.QuickChatRandomPoolEnabled.HasValue)
                target.QuickChatRandomPoolEnabled = bundle.QuickChat.QuickChatRandomPoolEnabled.Value;
            if (!string.IsNullOrWhiteSpace(bundle.QuickChat.QuickChatRandomPoolKey))
            {
                string? canonicalPoolKey = QuickChatService.SupportedKeys
                    .FirstOrDefault(k => string.Equals(k, bundle.QuickChat.QuickChatRandomPoolKey.Trim(), StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrEmpty(canonicalPoolKey))
                    target.QuickChatRandomPoolKey = canonicalPoolKey;
            }
            if (bundle.QuickChat.QuickChatRandomPoolChannel.HasValue && Enum.IsDefined(typeof(QuickChatChannel), bundle.QuickChat.QuickChatRandomPoolChannel.Value))
                target.QuickChatRandomPoolChannel = bundle.QuickChat.QuickChatRandomPoolChannel.Value;
            if (bundle.QuickChat.QuickChatRandomAvoidRepeat.HasValue)
                target.QuickChatRandomAvoidRepeat = bundle.QuickChat.QuickChatRandomAvoidRepeat.Value;

            if (bundle.QuickChat.QuickChatRandomQuotes != null)
            {
                List<string> incomingQuotes = bundle.QuickChat.QuickChatRandomQuotes
                    .Where(q => !string.IsNullOrWhiteSpace(q))
                    .Select(q => q.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (strategy == ListConflictStrategy.Overwrite)
                {
                    target.QuickChatRandomQuotes = incomingQuotes;
                }
                else
                {
                    target.QuickChatRandomQuotes ??= new List<string>();
                    var existingQuotes = new HashSet<string>(target.QuickChatRandomQuotes, StringComparer.OrdinalIgnoreCase);
                    foreach (string quote in incomingQuotes)
                    {
                        if (existingQuotes.Add(quote))
                        {
                            target.QuickChatRandomQuotes.Add(quote);
                        }
                    }
                }
            }

            if (bundle.QuickChat.QuickChatAutoConvertSimplified.HasValue)
                target.QuickChatAutoConvertSimplified = bundle.QuickChat.QuickChatAutoConvertSimplified.Value;
            if (bundle.QuickChat.ZhuyinToggleEnabled.HasValue)
                target.ZhuyinToggleEnabled = bundle.QuickChat.ZhuyinToggleEnabled.Value;
            if (!string.IsNullOrWhiteSpace(bundle.QuickChat.ZhuyinToggleHotkey))
                target.ZhuyinToggleHotkey = ZhuyinTraditionalSimplifiedService.NormalizeHotkey(bundle.QuickChat.ZhuyinToggleHotkey);
            if (bundle.QuickChat.ZhuyinToggleOnlyInLol.HasValue)
                target.ZhuyinToggleOnlyInLol = bundle.QuickChat.ZhuyinToggleOnlyInLol.Value;

            summary.AppliedModules |= ConfigModules.QuickChat;
        }

        if (selectedModules.HasFlag(ConfigModules.AppearanceSystem) && bundle.AppearanceSystem != null)
        {
            string normalizedTheme = ThemeService.NormalizeTheme(bundle.AppearanceSystem.Theme);
            string normalizedLang = LocalizationService.NormalizeLanguage(bundle.AppearanceSystem.Language);

            summary.ThemeChanged = !string.Equals(target.Theme, normalizedTheme, StringComparison.OrdinalIgnoreCase);
            summary.LanguageChanged = !string.Equals(target.Language, normalizedLang, StringComparison.OrdinalIgnoreCase);
            summary.AutoLaunchWithLolImported = target.AutoLaunchWithLolEnabled != bundle.AppearanceSystem.AutoLaunchWithLolEnabled;

            target.Theme = normalizedTheme;
            target.Language = normalizedLang;
            target.AutoLaunchWithLolEnabled = bundle.AppearanceSystem.AutoLaunchWithLolEnabled;
            target.MinimizeToTrayOnClose = bundle.AppearanceSystem.MinimizeToTrayOnClose;
            // StartWithWindowsEnabled is intentionally never modified on import.

            summary.AppliedModules |= ConfigModules.AppearanceSystem;
        }

        return summary;
    }

    private static List<ChampionSpellRule> SanitizeSpellRules(IEnumerable<ChampionSpellRule>? rules)
    {
        var result = new List<ChampionSpellRule>();
        if (rules == null) return result;

        var seen = new HashSet<(int ChampionId, SpellRuleMode Mode)>();
        foreach (ChampionSpellRule? r in rules)
        {
            if (r == null || r.ChampionId <= 0 || r.Spell1Id <= 0 || r.Spell2Id <= 0)
                continue;

            SpellRuleMode mode = Enum.IsDefined(typeof(SpellRuleMode), r.Mode) ? r.Mode : SpellRuleMode.All;
            if (!seen.Add((r.ChampionId, mode)))
                continue;

            result.Add(new ChampionSpellRule
            {
                ChampionId = r.ChampionId,
                ChampionName = r.ChampionName?.Trim() ?? string.Empty,
                Spell1Id = r.Spell1Id,
                Spell2Id = r.Spell2Id,
                Mode = mode
            });
        }

        return result;
    }

    private static List<QuickChatRule> SanitizeQuickChatRules(IEnumerable<QuickChatRule>? rules)
    {
        var result = new List<QuickChatRule>();
        if (rules == null) return result;

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (QuickChatRule? r in rules)
        {
            if (r == null) continue;
            string msg = (r.Message ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(msg)) continue;

            string? canonicalKey = QuickChatService.SupportedKeys
                .FirstOrDefault(k => string.Equals(k, r.KeyName?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrEmpty(canonicalKey) || !seenKeys.Add(canonicalKey))
                continue;

            QuickChatChannel channel = Enum.IsDefined(typeof(QuickChatChannel), r.Channel)
                ? r.Channel
                : QuickChatChannel.Team;
            QuickChatSendMode sendMode = Enum.IsDefined(typeof(QuickChatSendMode), r.SendMode)
                ? r.SendMode
                : QuickChatSendMode.Single;
            int interval = Math.Clamp(
                r.RepeatIntervalMs,
                QuickChatService.MinRepeatIntervalMs,
                QuickChatService.MaxRepeatIntervalMs);

            result.Add(new QuickChatRule
            {
                KeyName = canonicalKey,
                Channel = channel,
                SendMode = sendMode,
                RepeatIntervalMs = interval,
                Message = msg
            });
        }

        return result;
    }

    private static ChampionSpellRule CloneSpellRule(ChampionSpellRule r) => new()
    {
        ChampionId = r.ChampionId,
        ChampionName = r.ChampionName,
        Spell1Id = r.Spell1Id,
        Spell2Id = r.Spell2Id,
        Mode = r.Mode
    };

    private static QuickChatRule CloneQuickChatRule(QuickChatRule r) => new()
    {
        KeyName = r.KeyName,
        Channel = r.Channel,
        SendMode = r.SendMode,
        RepeatIntervalMs = r.RepeatIntervalMs,
        Message = r.Message
    };
}
