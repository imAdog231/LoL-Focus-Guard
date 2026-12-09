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

    public static ConfigTransferSelection CreateFullSelection(AppSettings settings, ConfigModules modules = ConfigModules.All)
    {
        var sel = new ConfigTransferSelection();
        if (modules.HasFlag(ConfigModules.FocusQueue))
        {
            sel.FocusGuard = true;
            sel.FocusPopupPolicies = true;
            sel.AutoAccept = true;
            sel.PostGameAndPlayAgain = true;
            sel.FocusAutoTransferOwner = true;
        }
        if (modules.HasFlag(ConfigModules.AramWishlist))
        {
            sel.AramBenchEnabledFlag = true;
            sel.SelectedAramChampionIds = settings.AramWishlistChampionIds?
                .Where(id => id > 0)
                .Distinct()
                .ToList() ?? new List<int>();
            sel.AramAutoSummonerSpellsFlag = true;
            sel.AramDefaultSpellFlag = true;
            if (settings.AramChampionSpellRules != null)
            {
                foreach (ChampionSpellRule r in settings.AramChampionSpellRules)
                {
                    if (r.ChampionId > 0)
                        sel.SelectedAramSpellRuleChampionIds.Add(r.ChampionId);
                }
            }
        }
        if (modules.HasFlag(ConfigModules.SummonersRiftPickBan))
        {
            sel.AutoBanFlag = true;
            sel.AutoHoverAndLock = true;
            sel.SelectedAutoBanChampionIds = settings.AutoBanChampionIds?
                .Where(id => id > 0)
                .Distinct()
                .Take(3)
                .ToList() ?? new List<int>();
            sel.SelectedAutoHoverChampionIds = settings.AutoHoverChampionIds?
                .Where(id => id > 0)
                .Distinct()
                .Take(3)
                .ToList() ?? new List<int>();
            sel.AutoSummonerSpellsFlag = true;
            sel.MultiSearchSettings = true;
            if (settings.ChampionSpellRules != null)
            {
                foreach (ChampionSpellRule r in settings.ChampionSpellRules)
                {
                    sel.SelectedSpellRules.Add((r.ChampionId, r.Mode));
                }
            }
        }
        if (modules.HasFlag(ConfigModules.ImeToggle))
        {
            sel.ZhuyinToggleSettings = true;
        }
        if (modules.HasFlag(ConfigModules.QuickChat))
        {
            sel.QuickChatMainFlag = true;
            sel.ChampSelectAutoChatSettings = true;
            if (settings.QuickChatRules != null)
            {
                foreach (QuickChatRule r in settings.QuickChatRules)
                {
                    if (!string.IsNullOrWhiteSpace(r.KeyName))
                        sel.SelectedQuickChatRuleKeys.Add(r.KeyName);
                }
            }
            if (settings.QuickChatRandomQuotes != null)
            {
                foreach (string q in settings.QuickChatRandomQuotes)
                {
                    if (!string.IsNullOrWhiteSpace(q))
                        sel.SelectedRandomQuotes.Add(q.Trim());
                }
            }
        }
        if (modules.HasFlag(ConfigModules.HonorReport))
        {
            sel.AutoHonorSettings = true;
            sel.AutoReportSettings = true;
            sel.AutoReportBlacklist = true;
        }
        if (modules.HasFlag(ConfigModules.OtherFeatures))
        {
            sel.BathroomBreakSettings = true;
        }
        if (modules.HasFlag(ConfigModules.AppearanceSystem))
        {
            sel.Theme = true;
            sel.Language = true;
            sel.SystemBehavior = true;
        }
        return sel;
    }

    public static ConfigTransferSelection CreateFullSelection(ConfigTransferBundle bundle, ConfigModules modules = ConfigModules.All)
    {
        var sel = new ConfigTransferSelection();
        if (modules.HasFlag(ConfigModules.FocusQueue) && bundle.FocusQueue != null)
        {
            sel.FocusGuard = bundle.FocusQueue.FocusGuardEnabled.HasValue;
            sel.FocusPopupPolicies = bundle.FocusQueue.SrBlockReadyCheckPopup.HasValue ||
                                     bundle.FocusQueue.SrAllowChampSelectPopup.HasValue ||
                                     bundle.FocusQueue.SrAllowChampSelectIntentPopup.HasValue ||
                                     bundle.FocusQueue.SrAllowChampSelectBanPopup.HasValue ||
                                     bundle.FocusQueue.SrAllowChampSelectPickPopup.HasValue ||
                                     bundle.FocusQueue.SrBlockOtherBackgroundPopup.HasValue ||
                                     bundle.FocusQueue.AramBlockReadyCheckPopup.HasValue ||
                                     bundle.FocusQueue.AramAllowChampSelectPopup.HasValue ||
                                     bundle.FocusQueue.AramBlockOtherBackgroundPopup.HasValue ||
                                     bundle.FocusQueue.BlockGameLoadingScreenPopup.HasValue ||
                                     bundle.FocusQueue.BlockPostGamePopup.HasValue;
            sel.AutoAccept = bundle.FocusQueue.AutoAcceptEnabled.HasValue || bundle.FocusQueue.AutoAcceptDelaySeconds.HasValue;
            sel.PostGameAndPlayAgain = bundle.FocusQueue.PostGameExemptionEnabled.HasValue ||
                                       bundle.FocusQueue.PostGameExemptionDurationSeconds.HasValue ||
                                       bundle.FocusQueue.AutoPlayAgainEnabled.HasValue ||
                                       bundle.FocusQueue.AutoRequeueEnabled.HasValue;
            sel.FocusAutoTransferOwner = bundle.FocusQueue.AutoTransferOwnerEnabled.HasValue ||
                                         bundle.FocusQueue.AutoTransferOwnerTargetName != null ||
                                         bundle.FocusQueue.AutoTransferOwnerFallbackFirst.HasValue ||
                                         bundle.FocusQueue.AutoTransferOwnerOnlyAfterGame.HasValue ||
                                         bundle.FocusQueue.AutoTransferOwnerDelaySeconds.HasValue;
        }
        if (modules.HasFlag(ConfigModules.AramWishlist) && bundle.AramWishlist != null)
        {
            sel.AramBenchEnabledFlag = bundle.AramWishlist.AramBenchSniperEnabled.HasValue;
            sel.SelectedAramChampionIds = bundle.AramWishlist.AramWishlistChampionIds?
                .Where(id => id > 0)
                .Distinct()
                .ToList() ?? new List<int>();
            sel.AramAutoSummonerSpellsFlag = bundle.AramWishlist.AramAutoSummonerSpellsEnabled.HasValue ||
                                               bundle.AramWishlist.ChampSelectLocalChatNotifyEnabled.HasValue;
            sel.AramDefaultSpellFlag = bundle.AramWishlist.AramDefaultSpellEnabled.HasValue ||
                                       bundle.AramWishlist.AramDefaultSpell1Id.HasValue ||
                                       bundle.AramWishlist.AramDefaultSpell2Id.HasValue;
            if (bundle.AramWishlist.AramChampionSpellRules != null)
            {
                foreach (ChampionSpellRule r in bundle.AramWishlist.AramChampionSpellRules)
                {
                    if (r.ChampionId > 0)
                        sel.SelectedAramSpellRuleChampionIds.Add(r.ChampionId);
                }
            }
        }
        if (modules.HasFlag(ConfigModules.SummonersRiftPickBan) && bundle.SummonersRift != null)
        {
            sel.AutoBanFlag = bundle.SummonersRift.AutoBanEnabled.HasValue ||
                              bundle.SummonersRift.AutoBanConfirmEnabled.HasValue ||
                              bundle.SummonersRift.AutoBanConfirmRemainingSeconds.HasValue;
            sel.AutoHoverAndLock = bundle.SummonersRift.AutoHoverEnabled.HasValue ||
                                   bundle.SummonersRift.AutoHoverMode.HasValue ||
                                   bundle.SummonersRift.AutoLockInEnabled.HasValue ||
                                   bundle.SummonersRift.AutoLockInRemainingSeconds.HasValue;
            sel.SelectedAutoBanChampionIds = bundle.SummonersRift.AutoBanChampionIds?
                .Where(id => id > 0)
                .Distinct()
                .Take(3)
                .ToList() ?? new List<int>();
            sel.SelectedAutoHoverChampionIds = bundle.SummonersRift.AutoHoverChampionIds?
                .Where(id => id > 0)
                .Distinct()
                .Take(3)
                .ToList() ?? new List<int>();
            sel.AutoSummonerSpellsFlag = bundle.SummonersRift.AutoSummonerSpellsEnabled.HasValue;
            sel.MultiSearchSettings = !string.IsNullOrWhiteSpace(bundle.SummonersRift.MultiSearchProvider) ||
                                      !string.IsNullOrWhiteSpace(bundle.SummonersRift.MultiSearchRegion) ||
                                      !string.IsNullOrWhiteSpace(bundle.SummonersRift.MultiSearchHotkey);
            if (bundle.SummonersRift.ChampionSpellRules != null)
            {
                foreach (ChampionSpellRule r in bundle.SummonersRift.ChampionSpellRules)
                {
                    sel.SelectedSpellRules.Add((r.ChampionId, r.Mode));
                }
            }
        }
        if (modules.HasFlag(ConfigModules.ImeToggle) && bundle.ImeToggle != null)
        {
            sel.ZhuyinToggleSettings = bundle.ImeToggle.ZhuyinToggleEnabled.HasValue ||
                                       !string.IsNullOrWhiteSpace(bundle.ImeToggle.ZhuyinToggleHotkey) ||
                                       bundle.ImeToggle.ZhuyinToggleOnlyInLol.HasValue;
        }
        HonorReportSection? hrSection = bundle.HonorReport ?? ExtractHonorReportFromLegacyFocusQueue(bundle.FocusQueue);
        if (modules.HasFlag(ConfigModules.HonorReport) && hrSection != null)
        {
            sel.AutoHonorSettings = HasHonorData(hrSection);
            sel.AutoReportSettings = HasReportData(hrSection);
            sel.AutoReportBlacklist = hrSection.AutoReportBlacklist != null;
        }
        if (modules.HasFlag(ConfigModules.QuickChat) && bundle.QuickChat != null)
        {
            sel.QuickChatMainFlag = bundle.QuickChat.QuickChatEnabled.HasValue ||
                                    bundle.QuickChat.QuickChatRandomPoolEnabled.HasValue ||
                                    bundle.QuickChat.QuickChatAutoConvertSimplified.HasValue ||
                                    bundle.QuickChat.QuickChatConvertMode.HasValue;
            sel.ChampSelectAutoChatSettings = bundle.QuickChat.ChampSelectAutoChatEnabled.HasValue ||
                                              bundle.QuickChat.ChampSelectAutoChatMessage != null ||
                                              bundle.QuickChat.ChampSelectAutoChatDelayMs.HasValue;
            if (bundle.QuickChat.QuickChatRules != null)
            {
                foreach (QuickChatRule r in bundle.QuickChat.QuickChatRules)
                {
                    if (!string.IsNullOrWhiteSpace(r.KeyName))
                        sel.SelectedQuickChatRuleKeys.Add(r.KeyName);
                }
            }
            if (bundle.QuickChat.QuickChatRandomQuotes != null)
            {
                foreach (string q in bundle.QuickChat.QuickChatRandomQuotes)
                {
                    if (!string.IsNullOrWhiteSpace(q))
                        sel.SelectedRandomQuotes.Add(q.Trim());
                }
            }
        }
        if (modules.HasFlag(ConfigModules.OtherFeatures) && bundle.OtherFeatures != null)
        {
            sel.BathroomBreakSettings = bundle.OtherFeatures.BathroomBreakEnabled.HasValue ||
                                        bundle.OtherFeatures.BathroomBreakReconnectSeconds.HasValue ||
                                        bundle.OtherFeatures.BathroomBreakHotkey != null;
        }
        if (modules.HasFlag(ConfigModules.AppearanceSystem) && bundle.AppearanceSystem != null)
        {
            sel.Theme = !string.IsNullOrWhiteSpace(bundle.AppearanceSystem.Theme);
            sel.Language = !string.IsNullOrWhiteSpace(bundle.AppearanceSystem.Language);
            sel.SystemBehavior = bundle.AppearanceSystem.AutoLaunchWithLolEnabled.HasValue ||
                                 bundle.AppearanceSystem.MinimizeToTrayOnClose.HasValue ||
                                 bundle.AppearanceSystem.AutoApplyOnSettingChange.HasValue;
        }
        return sel;
    }

    public static ConfigTransferBundle BuildExportBundle(
        AppSettings settings,
        ConfigModules selectedModules,
        string appVersion)
    {
        if (settings == null) throw new ArgumentNullException(nameof(settings));
        return BuildExportBundle(settings, CreateFullSelection(settings, selectedModules), appVersion);
    }

    public static ConfigTransferBundle BuildExportBundle(
        AppSettings settings,
        ConfigTransferSelection selection,
        string appVersion)
    {
        if (settings == null) throw new ArgumentNullException(nameof(settings));
        if (selection == null) throw new ArgumentNullException(nameof(selection));

        var bundle = new ConfigTransferBundle
        {
            SchemaVersion = CurrentSchemaVersion,
            AppVersion = appVersion ?? string.Empty,
            ExportedAtUtc = DateTime.UtcNow
        };

        if (selection.FocusGuard || selection.FocusPopupPolicies || selection.AutoAccept || selection.PostGameAndPlayAgain || selection.FocusAutoTransferOwner)
        {
            var fq = new FocusQueueSection();
            if (selection.FocusGuard)
            {
                fq.FocusGuardEnabled = settings.FocusGuardEnabled;
            }
            if (selection.FocusPopupPolicies)
            {
                fq.SrBlockReadyCheckPopup = settings.SrBlockReadyCheckPopup;
                fq.SrAllowChampSelectPopup = settings.GetEffectiveSrAllowPickPopup();
                fq.SrAllowChampSelectIntentPopup = settings.GetEffectiveSrAllowIntentPopup();
                fq.SrAllowChampSelectBanPopup = settings.GetEffectiveSrAllowBanPopup();
                fq.SrAllowChampSelectPickPopup = settings.GetEffectiveSrAllowPickPopup();
                fq.SrBlockOtherBackgroundPopup = settings.SrBlockOtherBackgroundPopup;
                fq.AramBlockReadyCheckPopup = settings.AramBlockReadyCheckPopup;
                fq.AramAllowChampSelectPopup = settings.AramAllowChampSelectPopup;
                fq.AramBlockOtherBackgroundPopup = settings.AramBlockOtherBackgroundPopup;
                fq.BlockGameLoadingScreenPopup = settings.BlockGameLoadingScreenPopup;
                fq.BlockPostGamePopup = settings.BlockPostGamePopup;
            }
            if (selection.AutoAccept)
            {
                fq.AutoAcceptEnabled = settings.AutoAcceptEnabled;
                fq.AutoAcceptDelaySeconds = Math.Round(Math.Clamp(settings.AutoAcceptDelaySeconds, 0.0, 5.0) * 2.0, MidpointRounding.AwayFromZero) / 2.0;
            }
            if (selection.PostGameAndPlayAgain)
            {
                fq.PostGameExemptionEnabled = settings.PostGameExemptionEnabled;
                fq.PostGameExemptionDurationSeconds = Math.Clamp(settings.PostGameExemptionDurationSeconds, 5, 120);
                fq.AutoPlayAgainEnabled = settings.AutoPlayAgainEnabled;
                fq.AutoRequeueEnabled = settings.AutoRequeueEnabled;
            }
            if (selection.FocusAutoTransferOwner)
            {
                fq.AutoTransferOwnerEnabled = settings.AutoTransferOwnerEnabled;
                fq.AutoTransferOwnerTargetName = settings.AutoTransferOwnerTargetName;
                fq.AutoTransferOwnerFallbackFirst = settings.AutoTransferOwnerFallbackFirst;
                fq.AutoTransferOwnerFallbackStrategy = settings.AutoTransferOwnerFallbackStrategy;
                fq.AutoTransferOwnerOnlyAfterGame = settings.AutoTransferOwnerOnlyAfterGame;
                fq.AutoTransferOwnerDelaySeconds = Math.Clamp(settings.AutoTransferOwnerDelaySeconds, 0, 15);
            }
            bundle.FocusQueue = fq;
        }

        if (selection.AutoHonorSettings || selection.AutoReportSettings || selection.AutoReportBlacklist)
        {
            var hr = new HonorReportSection();
            if (selection.AutoHonorSettings)
            {
                hr.AutoHonorEnabled = settings.AutoHonorEnabled;
                hr.AutoHonorStrategy = settings.AutoHonorStrategy;
                hr.AutoHonorMaxCount = Math.Clamp(settings.AutoHonorMaxCount, 0, 4);
                hr.AutoHonorTargetNames = settings.AutoHonorTargetNames;
            }
            if (selection.AutoReportSettings)
            {
                hr.AutoReportEnabled = settings.AutoReportEnabled;
                hr.AutoReportIncludeAllies = settings.AutoReportIncludeAllies;
                hr.AutoReportIncludeEnemies = settings.AutoReportIncludeEnemies;
                hr.AutoReportTargetNames = settings.AutoReportTargetNames;
                hr.AutoReportChampionIds = settings.AutoReportChampionIds?.Where(id => id > 0).Distinct().ToList();
                hr.AutoReportAllEnemies = settings.AutoReportAllEnemies;
                hr.AutoReportSimplifiedIdEnabled = settings.AutoReportSimplifiedIdEnabled;
                hr.AutoReportSimplifiedIdCategory = NormalizeReportCategory(settings.AutoReportSimplifiedIdCategory, "RANDOM");
                hr.AutoReportSimplifiedIdComment = settings.AutoReportSimplifiedIdComment ?? string.Empty;
                AutoReportScopeMode scope = settings.GetEffectiveAutoReportScope();
                hr.AutoReportScope = scope;
                hr.AutoReportSingleMatchOnly = scope == AutoReportScopeMode.SingleMatchOnly;
                hr.AutoReportCategory = NormalizeReportCategory(settings.AutoReportCategory, "NEGATIVE_ATTITUDE");
                hr.AutoReportComment = settings.AutoReportComment;
            }
            if (selection.AutoReportBlacklist)
            {
                hr.AutoReportBlacklist = SanitizeBlacklistEntries(settings.AutoReportBlacklist);
            }
            bundle.HonorReport = hr;
        }

        if (selection.AramBenchEnabledFlag ||
            selection.SelectedAramChampionIds.Count > 0 ||
            selection.AramAutoSummonerSpellsFlag ||
            selection.AramDefaultSpellFlag ||
            selection.SelectedAramSpellRuleChampionIds.Count > 0)
        {
            var aram = new AramWishlistSection();
            if (selection.AramBenchEnabledFlag)
            {
                aram.AramBenchSniperEnabled = settings.AramBenchSniperEnabled;
            }
            if (selection.SelectedAramChampionIds.Count > 0)
            {
                var selectedSet = new HashSet<int>(selection.SelectedAramChampionIds.Where(id => id > 0));
                aram.AramWishlistChampionIds = (settings.AramWishlistChampionIds ?? new List<int>())
                    .Where(id => id > 0 && selectedSet.Contains(id))
                    .Distinct()
                    .ToList();
            }
            if (selection.AramAutoSummonerSpellsFlag)
            {
                aram.AramAutoSummonerSpellsEnabled = settings.AramAutoSummonerSpellsEnabled;
                aram.ChampSelectLocalChatNotifyEnabled = settings.ChampSelectLocalChatNotifyEnabled;
            }
            if (selection.AramDefaultSpellFlag)
            {
                aram.AramDefaultSpellEnabled = settings.AramDefaultSpellEnabled;
                aram.AramDefaultSpell1Id = settings.AramDefaultSpell1Id;
                aram.AramDefaultSpell2Id = settings.AramDefaultSpell2Id;
            }
            if (selection.SelectedAramSpellRuleChampionIds.Count > 0)
            {
                aram.AramChampionSpellRules = (settings.AramChampionSpellRules ?? new List<ChampionSpellRule>())
                    .Where(r => selection.SelectedAramSpellRuleChampionIds.Contains(r.ChampionId))
                    .Select(CloneSpellRule)
                    .ToList();
            }
            bundle.AramWishlist = aram;
        }

        if (selection.AutoBanFlag ||
            selection.SelectedAutoBanChampionIds.Count > 0 ||
            selection.AutoHoverAndLock ||
            selection.SelectedAutoHoverChampionIds.Count > 0 ||
            selection.AutoSummonerSpellsFlag ||
            selection.SelectedSpellRules.Count > 0 ||
            selection.MultiSearchSettings)
        {
            var sr = new SummonersRiftSection();
            if (selection.AutoBanFlag)
            {
                sr.AutoBanEnabled = settings.AutoBanEnabled;
                sr.AutoBanConfirmEnabled = settings.AutoBanConfirmEnabled;
                sr.AutoBanConfirmRemainingSeconds = Math.Clamp(settings.AutoBanConfirmRemainingSeconds, 1, 15);
            }
            if (selection.SelectedAutoBanChampionIds.Count > 0)
            {
                var selectedBanSet = new HashSet<int>(selection.SelectedAutoBanChampionIds.Where(id => id > 0));
                sr.AutoBanChampionIds = (settings.AutoBanChampionIds ?? new List<int>())
                    .Where(id => id > 0 && selectedBanSet.Contains(id))
                    .Distinct()
                    .Take(3)
                    .ToList();
            }
            if (selection.AutoHoverAndLock)
            {
                sr.AutoHoverEnabled = settings.AutoHoverEnabled;
                sr.AutoHoverMode = settings.AutoHoverMode;
                sr.AutoLockInEnabled = settings.AutoLockInEnabled;
                sr.AutoLockInRemainingSeconds = Math.Clamp(settings.AutoLockInRemainingSeconds, 1, 15);
            }
            if (selection.SelectedAutoHoverChampionIds.Count > 0)
            {
                var selectedHoverSet = new HashSet<int>(selection.SelectedAutoHoverChampionIds.Where(id => id > 0));
                sr.AutoHoverChampionIds = (settings.AutoHoverChampionIds ?? new List<int>())
                    .Where(id => id > 0 && selectedHoverSet.Contains(id))
                    .Distinct()
                    .Take(3)
                    .ToList();
            }
            if (selection.AutoSummonerSpellsFlag)
            {
                sr.AutoSummonerSpellsEnabled = settings.AutoSummonerSpellsEnabled;
            }
            if (selection.SelectedSpellRules.Count > 0)
            {
                sr.ChampionSpellRules = (settings.ChampionSpellRules ?? new List<ChampionSpellRule>())
                    .Where(r => selection.SelectedSpellRules.Contains((r.ChampionId, r.Mode)))
                    .Select(CloneSpellRule)
                    .ToList();
            }
            if (selection.MultiSearchSettings)
            {
                sr.MultiSearchProvider = settings.MultiSearchProvider;
                sr.MultiSearchRegion = settings.MultiSearchRegion;
                sr.MultiSearchHotkey = settings.MultiSearchHotkey;
            }
            bundle.SummonersRift = sr;
        }

        if (selection.ZhuyinToggleSettings)
        {
            bundle.ImeToggle = new ImeToggleSection
            {
                ZhuyinToggleEnabled = settings.ZhuyinToggleEnabled,
                ZhuyinToggleHotkey = settings.ZhuyinToggleHotkey,
                ZhuyinToggleOnlyInLol = settings.ZhuyinToggleOnlyInLol
            };
        }

        if (selection.QuickChatMainFlag ||
            selection.SelectedQuickChatRuleKeys.Count > 0 ||
            selection.SelectedRandomQuotes.Count > 0 ||
            selection.ChampSelectAutoChatSettings)
        {
            var qc = new QuickChatSection();
            if (selection.QuickChatMainFlag)
            {
                qc.QuickChatEnabled = settings.QuickChatEnabled;
                qc.QuickChatRandomPoolEnabled = settings.QuickChatRandomPoolEnabled;
                qc.QuickChatRandomPoolKey = settings.QuickChatRandomPoolKey;
                qc.QuickChatRandomPoolChannel = settings.QuickChatRandomPoolChannel;
                qc.QuickChatRandomAvoidRepeat = settings.QuickChatRandomAvoidRepeat;
                qc.QuickChatAutoConvertSimplified = settings.GetEffectiveQuickChatConvertMode() == QuickChatChineseConvertMode.ToSimplified;
                qc.QuickChatConvertMode = settings.GetEffectiveQuickChatConvertMode();
            }
            if (selection.SelectedQuickChatRuleKeys.Count > 0)
            {
                qc.QuickChatRules = (settings.QuickChatRules ?? new List<QuickChatRule>())
                    .Where(r => !string.IsNullOrWhiteSpace(r.KeyName) && selection.SelectedQuickChatRuleKeys.Contains(r.KeyName))
                    .Select(CloneQuickChatRule)
                    .ToList();
            }
            if (selection.SelectedRandomQuotes.Count > 0)
            {
                qc.QuickChatRandomQuotes = (settings.QuickChatRandomQuotes ?? new List<string>())
                    .Where(q => !string.IsNullOrWhiteSpace(q) && selection.SelectedRandomQuotes.Contains(q.Trim()))
                    .Select(q => q.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            if (selection.ChampSelectAutoChatSettings)
            {
                qc.ChampSelectAutoChatEnabled = settings.ChampSelectAutoChatEnabled;
                qc.ChampSelectAutoChatMessage = settings.ChampSelectAutoChatMessage;
                qc.ChampSelectAutoChatDelayMs = Math.Clamp(settings.ChampSelectAutoChatDelayMs, 300, 10000);
            }
            bundle.QuickChat = qc;
        }

        if (selection.BathroomBreakSettings)
        {
            bundle.OtherFeatures = new OtherFeaturesSection
            {
                BathroomBreakEnabled = settings.BathroomBreakEnabled,
                BathroomBreakReconnectSeconds = Math.Clamp(
                    settings.BathroomBreakReconnectSeconds,
                    BathroomBreakService.MinReconnectSeconds,
                    BathroomBreakService.MaxReconnectSeconds),
                BathroomBreakHotkey = string.IsNullOrWhiteSpace(settings.BathroomBreakHotkey)
                    ? "None"
                    : settings.BathroomBreakHotkey.Trim()
            };
        }

        if (selection.Theme || selection.Language || selection.SystemBehavior)
        {
            var sys = new AppearanceSystemSection();
            if (selection.Theme)
            {
                sys.Theme = ThemeService.NormalizeTheme(settings.Theme);
            }
            if (selection.Language)
            {
                sys.Language = LocalizationService.NormalizeLanguage(settings.Language);
            }
            if (selection.SystemBehavior)
            {
                sys.AutoLaunchWithLolEnabled = settings.AutoLaunchWithLolEnabled;
                sys.MinimizeToTrayOnClose = settings.MinimizeToTrayOnClose;
                sys.AutoApplyOnSettingChange = settings.AutoApplyOnSettingChange;
            }
            bundle.AppearanceSystem = sys;
        }

        return bundle;
    }

    public static void ExportToFile(
        string filePath,
        AppSettings settings,
        ConfigModules selectedModules,
        string appVersion)
    {
        ExportToFile(filePath, settings, CreateFullSelection(settings, selectedModules), appVersion);
    }

    public static void ExportToFile(
        string filePath,
        AppSettings settings,
        ConfigTransferSelection selection,
        string appVersion)
    {
        ConfigTransferBundle bundle = BuildExportBundle(settings, selection, appVersion);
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

            MigrateLegacyAramToSummonersRift(parsed);

            ConfigModules available = ConfigModules.None;
            if (parsed.FocusQueue != null) available |= ConfigModules.FocusQueue;
            if (parsed.AramWishlist != null &&
                (parsed.AramWishlist.AramBenchSniperEnabled.HasValue ||
                 parsed.AramWishlist.AramWishlistChampionIds != null ||
                 parsed.AramWishlist.AramAutoSummonerSpellsEnabled.HasValue ||
                 parsed.AramWishlist.AramDefaultSpellEnabled.HasValue ||
                 parsed.AramWishlist.AramDefaultSpell1Id.HasValue ||
                 parsed.AramWishlist.AramDefaultSpell2Id.HasValue ||
                 parsed.AramWishlist.AramChampionSpellRules != null))
            {
                available |= ConfigModules.AramWishlist;
            }
            if (parsed.SummonersRift != null) available |= ConfigModules.SummonersRiftPickBan;
            if (parsed.ImeToggle != null) available |= ConfigModules.ImeToggle;
            if (parsed.HonorReport != null &&
                (HasHonorData(parsed.HonorReport) ||
                 HasReportData(parsed.HonorReport) ||
                 parsed.HonorReport.AutoReportBlacklist != null))
            {
                available |= ConfigModules.HonorReport;
            }
            if (parsed.QuickChat != null) available |= ConfigModules.QuickChat;
            if (parsed.OtherFeatures != null &&
                (parsed.OtherFeatures.BathroomBreakEnabled.HasValue ||
                 parsed.OtherFeatures.BathroomBreakReconnectSeconds.HasValue ||
                 parsed.OtherFeatures.BathroomBreakHotkey != null))
            {
                available |= ConfigModules.OtherFeatures;
            }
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
        return ApplyImport(target, bundle, CreateFullSelection(bundle, selectedModules), strategy);
    }

    public static ConfigImportSummary ApplyImport(
        AppSettings target,
        ConfigTransferBundle bundle,
        ConfigTransferSelection selection,
        ListConflictStrategy strategy)
    {
        if (target == null) throw new ArgumentNullException(nameof(target));
        if (bundle == null) throw new ArgumentNullException(nameof(bundle));
        if (selection == null) throw new ArgumentNullException(nameof(selection));

        MigrateLegacyAramToSummonersRift(bundle);

        var summary = new ConfigImportSummary
        {
            Strategy = strategy
        };

        if (bundle.FocusQueue != null && (selection.FocusGuard || selection.FocusPopupPolicies || selection.AutoAccept || selection.PostGameAndPlayAgain || selection.FocusAutoTransferOwner))
        {
            if (selection.FocusGuard && bundle.FocusQueue.FocusGuardEnabled.HasValue)
            {
                target.FocusGuardEnabled = bundle.FocusQueue.FocusGuardEnabled.Value;
            }
            if (selection.FocusPopupPolicies)
            {
                if (bundle.FocusQueue.SrBlockReadyCheckPopup.HasValue)
                    target.SrBlockReadyCheckPopup = bundle.FocusQueue.SrBlockReadyCheckPopup.Value;
                if (bundle.FocusQueue.SrAllowChampSelectPopup.HasValue)
                    target.SrAllowChampSelectPopup = bundle.FocusQueue.SrAllowChampSelectPopup.Value;
                if (bundle.FocusQueue.SrAllowChampSelectIntentPopup.HasValue)
                    target.SrAllowChampSelectIntentPopup = bundle.FocusQueue.SrAllowChampSelectIntentPopup.Value;
                else if (bundle.FocusQueue.SrAllowChampSelectPopup.HasValue)
                    target.SrAllowChampSelectIntentPopup = bundle.FocusQueue.SrAllowChampSelectPopup.Value;
                if (bundle.FocusQueue.SrAllowChampSelectBanPopup.HasValue)
                    target.SrAllowChampSelectBanPopup = bundle.FocusQueue.SrAllowChampSelectBanPopup.Value;
                else if (bundle.FocusQueue.SrAllowChampSelectPopup.HasValue)
                    target.SrAllowChampSelectBanPopup = bundle.FocusQueue.SrAllowChampSelectPopup.Value;
                if (bundle.FocusQueue.SrAllowChampSelectPickPopup.HasValue)
                    target.SrAllowChampSelectPickPopup = bundle.FocusQueue.SrAllowChampSelectPickPopup.Value;
                else if (bundle.FocusQueue.SrAllowChampSelectPopup.HasValue)
                    target.SrAllowChampSelectPickPopup = bundle.FocusQueue.SrAllowChampSelectPopup.Value;
                if (bundle.FocusQueue.SrBlockOtherBackgroundPopup.HasValue)
                    target.SrBlockOtherBackgroundPopup = bundle.FocusQueue.SrBlockOtherBackgroundPopup.Value;
                if (bundle.FocusQueue.AramBlockReadyCheckPopup.HasValue)
                    target.AramBlockReadyCheckPopup = bundle.FocusQueue.AramBlockReadyCheckPopup.Value;
                if (bundle.FocusQueue.AramAllowChampSelectPopup.HasValue)
                    target.AramAllowChampSelectPopup = bundle.FocusQueue.AramAllowChampSelectPopup.Value;
                if (bundle.FocusQueue.AramBlockOtherBackgroundPopup.HasValue)
                    target.AramBlockOtherBackgroundPopup = bundle.FocusQueue.AramBlockOtherBackgroundPopup.Value;
                if (bundle.FocusQueue.BlockGameLoadingScreenPopup.HasValue)
                    target.BlockGameLoadingScreenPopup = bundle.FocusQueue.BlockGameLoadingScreenPopup.Value;
                if (bundle.FocusQueue.BlockPostGamePopup.HasValue)
                    target.BlockPostGamePopup = bundle.FocusQueue.BlockPostGamePopup.Value;
            }
            if (selection.AutoAccept)
            {
                if (bundle.FocusQueue.AutoAcceptEnabled.HasValue)
                    target.AutoAcceptEnabled = bundle.FocusQueue.AutoAcceptEnabled.Value;
                if (bundle.FocusQueue.AutoAcceptDelaySeconds.HasValue)
                {
                    target.AutoAcceptDelaySeconds = Math.Round(
                        Math.Clamp(bundle.FocusQueue.AutoAcceptDelaySeconds.Value, 0.0, 5.0) * 2.0,
                        MidpointRounding.AwayFromZero) / 2.0;
                }
            }
            if (selection.PostGameAndPlayAgain)
            {
                if (bundle.FocusQueue.PostGameExemptionEnabled.HasValue)
                    target.PostGameExemptionEnabled = bundle.FocusQueue.PostGameExemptionEnabled.Value;
                if (bundle.FocusQueue.PostGameExemptionDurationSeconds.HasValue)
                    target.PostGameExemptionDurationSeconds = Math.Clamp(bundle.FocusQueue.PostGameExemptionDurationSeconds.Value, 5, 120);
                if (bundle.FocusQueue.AutoPlayAgainEnabled.HasValue)
                    target.AutoPlayAgainEnabled = bundle.FocusQueue.AutoPlayAgainEnabled.Value;
                if (bundle.FocusQueue.AutoRequeueEnabled.HasValue)
                    target.AutoRequeueEnabled = bundle.FocusQueue.AutoRequeueEnabled.Value;
            }
            if (selection.FocusAutoTransferOwner)
            {
                if (bundle.FocusQueue.AutoTransferOwnerEnabled.HasValue)
                    target.AutoTransferOwnerEnabled = bundle.FocusQueue.AutoTransferOwnerEnabled.Value;
                if (bundle.FocusQueue.AutoTransferOwnerTargetName != null)
                    target.AutoTransferOwnerTargetName = bundle.FocusQueue.AutoTransferOwnerTargetName.Trim();
                if (bundle.FocusQueue.AutoTransferOwnerFallbackFirst.HasValue)
                    target.AutoTransferOwnerFallbackFirst = bundle.FocusQueue.AutoTransferOwnerFallbackFirst.Value;
                if (bundle.FocusQueue.AutoTransferOwnerFallbackStrategy.HasValue && Enum.IsDefined(typeof(AutoTransferFallbackStrategy), bundle.FocusQueue.AutoTransferOwnerFallbackStrategy.Value))
                    target.AutoTransferOwnerFallbackStrategy = bundle.FocusQueue.AutoTransferOwnerFallbackStrategy.Value;
                if (bundle.FocusQueue.AutoTransferOwnerOnlyAfterGame.HasValue)
                    target.AutoTransferOwnerOnlyAfterGame = bundle.FocusQueue.AutoTransferOwnerOnlyAfterGame.Value;
                if (bundle.FocusQueue.AutoTransferOwnerDelaySeconds.HasValue)
                    target.AutoTransferOwnerDelaySeconds = Math.Clamp(bundle.FocusQueue.AutoTransferOwnerDelaySeconds.Value, 0, 15);
            }
            summary.AppliedModules |= ConfigModules.FocusQueue;
        }

        if (bundle.HonorReport != null && (selection.AutoHonorSettings || selection.AutoReportSettings || selection.AutoReportBlacklist))
        {
            if (selection.AutoHonorSettings)
            {
                if (bundle.HonorReport.AutoHonorEnabled.HasValue)
                    target.AutoHonorEnabled = bundle.HonorReport.AutoHonorEnabled.Value;
                if (bundle.HonorReport.AutoHonorStrategy.HasValue && Enum.IsDefined(typeof(AutoHonorStrategy), bundle.HonorReport.AutoHonorStrategy.Value))
                    target.AutoHonorStrategy = bundle.HonorReport.AutoHonorStrategy.Value;
                if (bundle.HonorReport.AutoHonorMaxCount.HasValue)
                    target.AutoHonorMaxCount = Math.Clamp(bundle.HonorReport.AutoHonorMaxCount.Value, 0, 4);
                if (bundle.HonorReport.AutoHonorTargetNames != null)
                    target.AutoHonorTargetNames = bundle.HonorReport.AutoHonorTargetNames.Trim();
            }
            if (selection.AutoReportSettings)
            {
                if (bundle.HonorReport.AutoReportEnabled.HasValue)
                    target.AutoReportEnabled = bundle.HonorReport.AutoReportEnabled.Value;
                if (bundle.HonorReport.AutoReportIncludeAllies.HasValue)
                    target.AutoReportIncludeAllies = bundle.HonorReport.AutoReportIncludeAllies.Value;
                if (bundle.HonorReport.AutoReportIncludeEnemies.HasValue)
                    target.AutoReportIncludeEnemies = bundle.HonorReport.AutoReportIncludeEnemies.Value;
                if (bundle.HonorReport.AutoReportTargetNames != null)
                    target.AutoReportTargetNames = bundle.HonorReport.AutoReportTargetNames.Trim();
                if (bundle.HonorReport.AutoReportChampionIds != null)
                {
                    List<int> incomingChamps = bundle.HonorReport.AutoReportChampionIds.Where(id => id > 0).Distinct().ToList();
                    if (strategy == ListConflictStrategy.Overwrite)
                    {
                        target.AutoReportChampionIds = incomingChamps;
                    }
                    else
                    {
                        target.AutoReportChampionIds ??= new List<int>();
                        var existingChamps = new HashSet<int>(target.AutoReportChampionIds);
                        foreach (int cid in incomingChamps)
                        {
                            if (existingChamps.Add(cid))
                                target.AutoReportChampionIds.Add(cid);
                        }
                    }
                }
                if (bundle.HonorReport.AutoReportAllEnemies.HasValue)
                    target.AutoReportAllEnemies = bundle.HonorReport.AutoReportAllEnemies.Value;
                if (bundle.HonorReport.AutoReportSimplifiedIdEnabled.HasValue)
                    target.AutoReportSimplifiedIdEnabled = bundle.HonorReport.AutoReportSimplifiedIdEnabled.Value;
                if (!string.IsNullOrWhiteSpace(bundle.HonorReport.AutoReportSimplifiedIdCategory))
                    target.AutoReportSimplifiedIdCategory = NormalizeReportCategory(bundle.HonorReport.AutoReportSimplifiedIdCategory, "RANDOM");
                if (bundle.HonorReport.AutoReportSimplifiedIdComment != null)
                    target.AutoReportSimplifiedIdComment = bundle.HonorReport.AutoReportSimplifiedIdComment.Trim();
                if (bundle.HonorReport.AutoReportScope.HasValue)
                {
                    target.AutoReportScope = bundle.HonorReport.AutoReportScope.Value;
                    target.AutoReportSingleMatchOnly = bundle.HonorReport.AutoReportScope.Value == AutoReportScopeMode.SingleMatchOnly;
                }
                else if (bundle.HonorReport.AutoReportSingleMatchOnly.HasValue)
                {
                    target.AutoReportSingleMatchOnly = bundle.HonorReport.AutoReportSingleMatchOnly.Value;
                    target.AutoReportScope = bundle.HonorReport.AutoReportSingleMatchOnly.Value
                        ? AutoReportScopeMode.SingleMatchOnly
                        : AutoReportScopeMode.EveryMatch;
                }
                if (!string.IsNullOrWhiteSpace(bundle.HonorReport.AutoReportCategory))
                    target.AutoReportCategory = NormalizeReportCategory(bundle.HonorReport.AutoReportCategory, "NEGATIVE_ATTITUDE");
                if (bundle.HonorReport.AutoReportComment != null)
                    target.AutoReportComment = bundle.HonorReport.AutoReportComment.Trim();
            }
            if (selection.AutoReportBlacklist && bundle.HonorReport.AutoReportBlacklist != null)
            {
                List<BlacklistEntry> incomingBlacklist = SanitizeBlacklistEntries(bundle.HonorReport.AutoReportBlacklist);
                if (strategy == ListConflictStrategy.Overwrite)
                {
                    target.AutoReportBlacklist = incomingBlacklist;
                    summary.BlacklistAddedOrTotalCount = incomingBlacklist.Count;
                }
                else
                {
                    target.AutoReportBlacklist ??= new List<BlacklistEntry>();
                    int added = 0;
                    int skipped = 0;
                    foreach (BlacklistEntry inc in incomingBlacklist)
                    {
                        if (FindExistingBlacklistEntry(target.AutoReportBlacklist, inc.Puuid, inc.RiotId, inc.DisplayName) != null)
                        {
                            skipped++;
                        }
                        else
                        {
                            target.AutoReportBlacklist.Add(inc);
                            added++;
                        }
                    }
                    summary.BlacklistAddedOrTotalCount = added;
                    summary.BlacklistSkippedCount = skipped;
                }
            }

            summary.AppliedModules |= ConfigModules.HonorReport;
        }

        if (bundle.AramWishlist != null &&
            (selection.AramBenchEnabledFlag ||
             selection.SelectedAramChampionIds.Count > 0 ||
             selection.AramAutoSummonerSpellsFlag ||
             selection.AramDefaultSpellFlag ||
             selection.SelectedAramSpellRuleChampionIds.Count > 0))
        {
            if (selection.AramBenchEnabledFlag && bundle.AramWishlist.AramBenchSniperEnabled.HasValue)
            {
                target.AramBenchSniperEnabled = bundle.AramWishlist.AramBenchSniperEnabled.Value;
            }

            if (selection.SelectedAramChampionIds.Count > 0 && bundle.AramWishlist.AramWishlistChampionIds != null)
            {
                var selectedSet = new HashSet<int>(selection.SelectedAramChampionIds.Where(id => id > 0));
                List<int> incoming = bundle.AramWishlist.AramWishlistChampionIds
                    .Where(id => id > 0 && selectedSet.Contains(id))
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
            }

            if (selection.AramAutoSummonerSpellsFlag)
            {
                if (bundle.AramWishlist.AramAutoSummonerSpellsEnabled.HasValue)
                    target.AramAutoSummonerSpellsEnabled = bundle.AramWishlist.AramAutoSummonerSpellsEnabled.Value;
                if (bundle.AramWishlist.ChampSelectLocalChatNotifyEnabled.HasValue)
                    target.ChampSelectLocalChatNotifyEnabled = bundle.AramWishlist.ChampSelectLocalChatNotifyEnabled.Value;
            }

            if (selection.AramDefaultSpellFlag)
            {
                if (bundle.AramWishlist.AramDefaultSpellEnabled.HasValue)
                    target.AramDefaultSpellEnabled = bundle.AramWishlist.AramDefaultSpellEnabled.Value;
                if (bundle.AramWishlist.AramDefaultSpell1Id.HasValue && GameDataService.IsAramValidSpell(bundle.AramWishlist.AramDefaultSpell1Id.Value))
                    target.AramDefaultSpell1Id = bundle.AramWishlist.AramDefaultSpell1Id.Value;
                if (bundle.AramWishlist.AramDefaultSpell2Id.HasValue && GameDataService.IsAramValidSpell(bundle.AramWishlist.AramDefaultSpell2Id.Value))
                    target.AramDefaultSpell2Id = bundle.AramWishlist.AramDefaultSpell2Id.Value;
            }

            if (selection.SelectedAramSpellRuleChampionIds.Count > 0 && bundle.AramWishlist.AramChampionSpellRules != null)
            {
                List<ChampionSpellRule> incomingAramSpells = SanitizeSpellRules(bundle.AramWishlist.AramChampionSpellRules)
                    .Where(r => selection.SelectedAramSpellRuleChampionIds.Contains(r.ChampionId) &&
                                GameDataService.IsAramValidSpell(r.Spell1Id) &&
                                GameDataService.IsAramValidSpell(r.Spell2Id))
                    .Select(r => new ChampionSpellRule
                    {
                        ChampionId = r.ChampionId,
                        ChampionName = r.ChampionName,
                        Spell1Id = r.Spell1Id,
                        Spell2Id = r.Spell2Id,
                        Mode = SpellRuleMode.AramOnly
                    })
                    .ToList();

                if (strategy == ListConflictStrategy.Overwrite)
                {
                    target.AramChampionSpellRules = incomingAramSpells;
                    summary.SpellAddedOrTotalCount += incomingAramSpells.Count;
                }
                else
                {
                    target.AramChampionSpellRules ??= new List<ChampionSpellRule>();
                    var existingKeys = new HashSet<int>(target.AramChampionSpellRules.Select(r => r.ChampionId));
                    foreach (ChampionSpellRule rule in incomingAramSpells)
                    {
                        if (existingKeys.Add(rule.ChampionId))
                        {
                            target.AramChampionSpellRules.Add(rule);
                            summary.SpellAddedOrTotalCount++;
                        }
                        else
                        {
                            summary.SpellSkippedCount++;
                        }
                    }
                }
            }

            summary.AppliedModules |= ConfigModules.AramWishlist;
        }

        SummonersRiftSection? srSection = bundle.SummonersRift;
        if (srSection != null &&
            (selection.AutoBanFlag ||
             selection.SelectedAutoBanChampionIds.Count > 0 ||
             selection.AutoHoverAndLock ||
             selection.SelectedAutoHoverChampionIds.Count > 0 ||
             selection.AutoSummonerSpellsFlag ||
             selection.SelectedSpellRules.Count > 0 ||
             selection.MultiSearchSettings))
        {
            if (selection.AutoBanFlag)
            {
                if (srSection.AutoBanEnabled.HasValue)
                    target.AutoBanEnabled = srSection.AutoBanEnabled.Value;
                if (srSection.AutoBanConfirmEnabled.HasValue)
                    target.AutoBanConfirmEnabled = srSection.AutoBanConfirmEnabled.Value;
                if (srSection.AutoBanConfirmRemainingSeconds.HasValue)
                    target.AutoBanConfirmRemainingSeconds = Math.Clamp(srSection.AutoBanConfirmRemainingSeconds.Value, 1, 15);
            }

            if (selection.SelectedAutoBanChampionIds.Count > 0 && srSection.AutoBanChampionIds != null)
            {
                var selectedBanSet = new HashSet<int>(selection.SelectedAutoBanChampionIds.Where(id => id > 0));
                List<int> incomingBan = srSection.AutoBanChampionIds
                    .Where(id => id > 0 && selectedBanSet.Contains(id))
                    .Distinct()
                    .Take(3)
                    .ToList();

                if (strategy == ListConflictStrategy.Overwrite)
                {
                    target.AutoBanChampionIds = incomingBan;
                }
                else
                {
                    target.AutoBanChampionIds ??= new List<int>();
                    var existingBan = new HashSet<int>(target.AutoBanChampionIds);
                    foreach (int id in incomingBan)
                    {
                        if (target.AutoBanChampionIds.Count >= 3) break;
                        if (existingBan.Add(id))
                        {
                            target.AutoBanChampionIds.Add(id);
                        }
                    }
                }
            }

            if (selection.AutoHoverAndLock)
            {
                if (srSection.AutoHoverEnabled.HasValue)
                    target.AutoHoverEnabled = srSection.AutoHoverEnabled.Value;
                if (srSection.AutoHoverMode.HasValue && Enum.IsDefined(typeof(SpellRuleMode), srSection.AutoHoverMode.Value))
                    target.AutoHoverMode = srSection.AutoHoverMode.Value;
                if (srSection.AutoLockInEnabled.HasValue)
                    target.AutoLockInEnabled = srSection.AutoLockInEnabled.Value;
                if (srSection.AutoLockInRemainingSeconds.HasValue)
                    target.AutoLockInRemainingSeconds = Math.Clamp(srSection.AutoLockInRemainingSeconds.Value, 1, 15);
            }

            if (selection.SelectedAutoHoverChampionIds.Count > 0 && srSection.AutoHoverChampionIds != null)
            {
                var selectedHoverSet = new HashSet<int>(selection.SelectedAutoHoverChampionIds.Where(id => id > 0));
                List<int> incomingHover = srSection.AutoHoverChampionIds
                    .Where(id => id > 0 && selectedHoverSet.Contains(id))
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

            if (selection.AutoSummonerSpellsFlag && srSection.AutoSummonerSpellsEnabled.HasValue)
            {
                target.AutoSummonerSpellsEnabled = srSection.AutoSummonerSpellsEnabled.Value;
            }

            if (selection.SelectedSpellRules.Count > 0 && srSection.ChampionSpellRules != null)
            {
                List<ChampionSpellRule> incomingSrSpells = SanitizeSpellRules(srSection.ChampionSpellRules)
                    .Where(r => selection.SelectedSpellRules.Contains((r.ChampionId, r.Mode)))
                    .ToList();

                if (strategy == ListConflictStrategy.Overwrite)
                {
                    target.ChampionSpellRules = incomingSrSpells;
                    summary.SpellAddedOrTotalCount += incomingSrSpells.Count;
                }
                else
                {
                    target.ChampionSpellRules ??= new List<ChampionSpellRule>();
                    var existingKeys = new HashSet<(int ChampionId, SpellRuleMode Mode)>(
                        target.ChampionSpellRules.Select(r => (r.ChampionId, r.Mode)));

                    foreach (ChampionSpellRule rule in incomingSrSpells)
                    {
                        if (existingKeys.Add((rule.ChampionId, rule.Mode)))
                        {
                            target.ChampionSpellRules.Add(rule);
                            summary.SpellAddedOrTotalCount++;
                        }
                        else
                        {
                            summary.SpellSkippedCount++;
                        }
                    }
                }
            }

            if (selection.MultiSearchSettings)
            {
                if (!string.IsNullOrWhiteSpace(srSection.MultiSearchProvider))
                    target.MultiSearchProvider = srSection.MultiSearchProvider.Trim();
                if (!string.IsNullOrWhiteSpace(srSection.MultiSearchRegion))
                    target.MultiSearchRegion = srSection.MultiSearchRegion.Trim();
                if (!string.IsNullOrWhiteSpace(srSection.MultiSearchHotkey))
                    target.MultiSearchHotkey = srSection.MultiSearchHotkey.Trim();
            }

            summary.AppliedModules |= ConfigModules.SummonersRiftPickBan;
        }

        if (bundle.SpellRules != null && (selection.AutoSummonerSpellsFlag || selection.SelectedSpellRules.Count > 0))
        {
            if (selection.AutoSummonerSpellsFlag && bundle.SpellRules.AutoSummonerSpellsEnabled.HasValue)
            {
                target.AutoSummonerSpellsEnabled = bundle.SpellRules.AutoSummonerSpellsEnabled.Value;
            }

            if (selection.SelectedSpellRules.Count > 0 && bundle.SpellRules.ChampionSpellRules != null)
            {
                List<ChampionSpellRule> incoming = SanitizeSpellRules(bundle.SpellRules.ChampionSpellRules)
                    .Where(r => selection.SelectedSpellRules.Contains((r.ChampionId, r.Mode)))
                    .ToList();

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
            }

            summary.AppliedModules |= ConfigModules.SpellRules;
        }

        if (selection.ZhuyinToggleSettings && (bundle.ImeToggle != null || bundle.QuickChat != null))
        {
            bool? enabled = bundle.ImeToggle?.ZhuyinToggleEnabled ?? bundle.QuickChat?.ZhuyinToggleEnabled;
            string? hotkey = !string.IsNullOrWhiteSpace(bundle.ImeToggle?.ZhuyinToggleHotkey)
                ? bundle.ImeToggle!.ZhuyinToggleHotkey
                : bundle.QuickChat?.ZhuyinToggleHotkey;
            bool? onlyInLol = bundle.ImeToggle?.ZhuyinToggleOnlyInLol ?? bundle.QuickChat?.ZhuyinToggleOnlyInLol;

            if (enabled.HasValue)
                target.ZhuyinToggleEnabled = enabled.Value;
            if (!string.IsNullOrWhiteSpace(hotkey))
                target.ZhuyinToggleHotkey = ZhuyinTraditionalSimplifiedService.NormalizeHotkey(hotkey);
            if (onlyInLol.HasValue)
                target.ZhuyinToggleOnlyInLol = onlyInLol.Value;

            summary.AppliedModules |= ConfigModules.ImeToggle;
        }

        if (bundle.QuickChat != null &&
            (selection.QuickChatMainFlag ||
             selection.SelectedQuickChatRuleKeys.Count > 0 ||
             selection.SelectedRandomQuotes.Count > 0 ||
             selection.ChampSelectAutoChatSettings))
        {
            if (selection.QuickChatMainFlag)
            {
                if (bundle.QuickChat.QuickChatEnabled.HasValue)
                    target.QuickChatEnabled = bundle.QuickChat.QuickChatEnabled.Value;
                if (bundle.QuickChat.QuickChatRandomPoolEnabled.HasValue)
                    target.QuickChatRandomPoolEnabled = bundle.QuickChat.QuickChatRandomPoolEnabled.Value;
                if (!string.IsNullOrWhiteSpace(bundle.QuickChat.QuickChatRandomPoolKey) &&
                    HotkeyHelper.TryParse(bundle.QuickChat.QuickChatRandomPoolKey, out _, out _, out string canonicalPoolKey))
                {
                    target.QuickChatRandomPoolKey = canonicalPoolKey;
                }
                if (bundle.QuickChat.QuickChatRandomPoolChannel.HasValue && Enum.IsDefined(typeof(QuickChatChannel), bundle.QuickChat.QuickChatRandomPoolChannel.Value))
                    target.QuickChatRandomPoolChannel = bundle.QuickChat.QuickChatRandomPoolChannel.Value;
                if (bundle.QuickChat.QuickChatRandomAvoidRepeat.HasValue)
                    target.QuickChatRandomAvoidRepeat = bundle.QuickChat.QuickChatRandomAvoidRepeat.Value;
                if (bundle.QuickChat.QuickChatConvertMode.HasValue && Enum.IsDefined(typeof(QuickChatChineseConvertMode), bundle.QuickChat.QuickChatConvertMode.Value))
                {
                    target.QuickChatConvertMode = bundle.QuickChat.QuickChatConvertMode.Value;
                    target.QuickChatAutoConvertSimplified = bundle.QuickChat.QuickChatConvertMode.Value == QuickChatChineseConvertMode.ToSimplified;
                }
                else if (bundle.QuickChat.QuickChatAutoConvertSimplified.HasValue)
                {
                    target.QuickChatAutoConvertSimplified = bundle.QuickChat.QuickChatAutoConvertSimplified.Value;
                    target.QuickChatConvertMode = bundle.QuickChat.QuickChatAutoConvertSimplified.Value
                        ? QuickChatChineseConvertMode.ToSimplified
                        : QuickChatChineseConvertMode.Off;
                }
            }

            if (selection.SelectedQuickChatRuleKeys.Count > 0 && bundle.QuickChat.QuickChatRules != null)
            {
                List<QuickChatRule> incoming = SanitizeQuickChatRules(bundle.QuickChat.QuickChatRules)
                    .Where(r => selection.SelectedQuickChatRuleKeys.Contains(r.KeyName))
                    .ToList();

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
            }

            if (selection.SelectedRandomQuotes.Count > 0 && bundle.QuickChat.QuickChatRandomQuotes != null)
            {
                List<string> incomingQuotes = bundle.QuickChat.QuickChatRandomQuotes
                    .Where(q => !string.IsNullOrWhiteSpace(q) && selection.SelectedRandomQuotes.Contains(q.Trim()))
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

            if (selection.ChampSelectAutoChatSettings)
            {
                if (bundle.QuickChat.ChampSelectAutoChatEnabled.HasValue)
                    target.ChampSelectAutoChatEnabled = bundle.QuickChat.ChampSelectAutoChatEnabled.Value;
                if (bundle.QuickChat.ChampSelectAutoChatMessage != null)
                    target.ChampSelectAutoChatMessage = bundle.QuickChat.ChampSelectAutoChatMessage;
                if (bundle.QuickChat.ChampSelectAutoChatDelayMs.HasValue)
                    target.ChampSelectAutoChatDelayMs = Math.Clamp(bundle.QuickChat.ChampSelectAutoChatDelayMs.Value, 300, 10000);
            }

            summary.AppliedModules |= ConfigModules.QuickChat;
        }

        if (bundle.OtherFeatures != null && selection.BathroomBreakSettings)
        {
            if (bundle.OtherFeatures.BathroomBreakEnabled.HasValue)
                target.BathroomBreakEnabled = bundle.OtherFeatures.BathroomBreakEnabled.Value;
            if (bundle.OtherFeatures.BathroomBreakReconnectSeconds.HasValue)
            {
                target.BathroomBreakReconnectSeconds = Math.Clamp(
                    bundle.OtherFeatures.BathroomBreakReconnectSeconds.Value,
                    BathroomBreakService.MinReconnectSeconds,
                    BathroomBreakService.MaxReconnectSeconds);
            }
            if (bundle.OtherFeatures.BathroomBreakHotkey != null)
            {
                string rawKey = bundle.OtherFeatures.BathroomBreakHotkey.Trim();
                if (string.IsNullOrEmpty(rawKey) || rawKey.Equals("None", StringComparison.OrdinalIgnoreCase))
                {
                    target.BathroomBreakHotkey = "None";
                }
                else if (HotkeyHelper.TryParse(rawKey, out _, out _, out string canonicalBbKey))
                {
                    target.BathroomBreakHotkey = canonicalBbKey;
                }
            }

            summary.AppliedModules |= ConfigModules.OtherFeatures;
        }

        if (bundle.AppearanceSystem != null && (selection.Theme || selection.Language || selection.SystemBehavior))
        {
            if (selection.Theme && !string.IsNullOrWhiteSpace(bundle.AppearanceSystem.Theme))
            {
                string normalizedTheme = ThemeService.ResolveThemeForCurrentChannel(bundle.AppearanceSystem.Theme);
                summary.ThemeChanged = !string.Equals(target.Theme, normalizedTheme, StringComparison.OrdinalIgnoreCase);
                target.Theme = normalizedTheme;
            }
            if (selection.Language && !string.IsNullOrWhiteSpace(bundle.AppearanceSystem.Language))
            {
                string normalizedLang = LocalizationService.NormalizeLanguage(bundle.AppearanceSystem.Language);
                summary.LanguageChanged = !string.Equals(target.Language, normalizedLang, StringComparison.OrdinalIgnoreCase);
                target.Language = normalizedLang;
            }
            if (selection.SystemBehavior)
            {
                if (bundle.AppearanceSystem.AutoLaunchWithLolEnabled.HasValue)
                {
                    summary.AutoLaunchWithLolImported = target.AutoLaunchWithLolEnabled != bundle.AppearanceSystem.AutoLaunchWithLolEnabled.Value;
                    target.AutoLaunchWithLolEnabled = bundle.AppearanceSystem.AutoLaunchWithLolEnabled.Value;
                }
                if (bundle.AppearanceSystem.MinimizeToTrayOnClose.HasValue)
                {
                    target.MinimizeToTrayOnClose = bundle.AppearanceSystem.MinimizeToTrayOnClose.Value;
                }
                if (bundle.AppearanceSystem.AutoApplyOnSettingChange.HasValue)
                {
                    target.AutoApplyOnSettingChange = bundle.AppearanceSystem.AutoApplyOnSettingChange.Value;
                }
            }
            // StartWithWindowsEnabled is intentionally never modified on import.

            summary.AppliedModules |= ConfigModules.AppearanceSystem;
        }

        return summary;
    }

    public static bool HasHonorData(HonorReportSection? hr) =>
        hr != null &&
        (hr.AutoHonorEnabled.HasValue ||
         hr.AutoHonorStrategy.HasValue ||
         hr.AutoHonorMaxCount.HasValue ||
         hr.AutoHonorTargetNames != null);

    public static bool HasReportData(HonorReportSection? hr) =>
        hr != null &&
        (hr.AutoReportEnabled.HasValue ||
         hr.AutoReportIncludeAllies.HasValue ||
         hr.AutoReportIncludeEnemies.HasValue ||
         hr.AutoReportTargetNames != null ||
         hr.AutoReportChampionIds != null ||
         hr.AutoReportAllEnemies.HasValue ||
         hr.AutoReportSimplifiedIdEnabled.HasValue ||
         hr.AutoReportSimplifiedIdCategory != null ||
         hr.AutoReportSimplifiedIdComment != null ||
         hr.AutoReportSingleMatchOnly.HasValue ||
         hr.AutoReportScope.HasValue ||
         hr.AutoReportCategory != null ||
         hr.AutoReportComment != null);

    private static HonorReportSection? ExtractHonorReportFromLegacyFocusQueue(FocusQueueSection? fq)
    {
        if (fq == null) return null;
        bool hasAny = fq.AutoHonorEnabled.HasValue ||
                      fq.AutoHonorStrategy.HasValue ||
                      fq.AutoHonorMaxCount.HasValue ||
                      fq.AutoHonorTargetNames != null ||
                      fq.AutoReportEnabled.HasValue ||
                      fq.AutoReportIncludeAllies.HasValue ||
                      fq.AutoReportIncludeEnemies.HasValue ||
                      fq.AutoReportTargetNames != null ||
                      fq.AutoReportChampionIds != null ||
                      fq.AutoReportAllEnemies.HasValue ||
                      fq.AutoReportSimplifiedIdEnabled.HasValue ||
                      fq.AutoReportSimplifiedIdCategory != null ||
                      fq.AutoReportSimplifiedIdComment != null ||
                      fq.AutoReportBlacklist != null ||
                      fq.AutoReportSingleMatchOnly.HasValue ||
                      fq.AutoReportScope.HasValue ||
                      fq.AutoReportCategory != null ||
                      fq.AutoReportComment != null;
        if (!hasAny) return null;

        return new HonorReportSection
        {
            AutoHonorEnabled = fq.AutoHonorEnabled,
            AutoHonorStrategy = fq.AutoHonorStrategy,
            AutoHonorMaxCount = fq.AutoHonorMaxCount,
            AutoHonorTargetNames = fq.AutoHonorTargetNames,
            AutoReportEnabled = fq.AutoReportEnabled,
            AutoReportIncludeAllies = fq.AutoReportIncludeAllies,
            AutoReportIncludeEnemies = fq.AutoReportIncludeEnemies,
            AutoReportTargetNames = fq.AutoReportTargetNames,
            AutoReportChampionIds = fq.AutoReportChampionIds,
            AutoReportAllEnemies = fq.AutoReportAllEnemies,
            AutoReportSimplifiedIdEnabled = fq.AutoReportSimplifiedIdEnabled,
            AutoReportSimplifiedIdCategory = fq.AutoReportSimplifiedIdCategory,
            AutoReportSimplifiedIdComment = fq.AutoReportSimplifiedIdComment,
            AutoReportBlacklist = fq.AutoReportBlacklist,
            AutoReportSingleMatchOnly = fq.AutoReportSingleMatchOnly,
            AutoReportScope = fq.AutoReportScope,
            AutoReportCategory = fq.AutoReportCategory,
            AutoReportComment = fq.AutoReportComment
        };
    }

    private static void MigrateLegacyAramToSummonersRift(ConfigTransferBundle bundle)
    {
        if (bundle.HonorReport == null && bundle.FocusQueue != null)
        {
            HonorReportSection? legacyHr = ExtractHonorReportFromLegacyFocusQueue(bundle.FocusQueue);
            if (legacyHr != null)
            {
                bundle.HonorReport = legacyHr;
                FocusQueueSection fq = bundle.FocusQueue;
                fq.AutoHonorEnabled = null;
                fq.AutoHonorStrategy = null;
                fq.AutoHonorMaxCount = null;
                fq.AutoHonorTargetNames = null;
                fq.AutoReportEnabled = null;
                fq.AutoReportIncludeAllies = null;
                fq.AutoReportIncludeEnemies = null;
                fq.AutoReportTargetNames = null;
                fq.AutoReportChampionIds = null;
                fq.AutoReportAllEnemies = null;
                fq.AutoReportSimplifiedIdEnabled = null;
                fq.AutoReportSimplifiedIdCategory = null;
                fq.AutoReportSimplifiedIdComment = null;
                fq.AutoReportBlacklist = null;
                fq.AutoReportSingleMatchOnly = null;
                fq.AutoReportScope = null;
                fq.AutoReportCategory = null;
                fq.AutoReportComment = null;

                bool hasRemainingFq = fq.FocusGuardEnabled.HasValue ||
                                      fq.SrBlockReadyCheckPopup.HasValue ||
                                      fq.SrAllowChampSelectPopup.HasValue ||
                                      fq.SrAllowChampSelectIntentPopup.HasValue ||
                                      fq.SrAllowChampSelectBanPopup.HasValue ||
                                      fq.SrAllowChampSelectPickPopup.HasValue ||
                                      fq.SrBlockOtherBackgroundPopup.HasValue ||
                                      fq.AramBlockReadyCheckPopup.HasValue ||
                                      fq.AramAllowChampSelectPopup.HasValue ||
                                      fq.AramBlockOtherBackgroundPopup.HasValue ||
                                      fq.BlockGameLoadingScreenPopup.HasValue ||
                                      fq.BlockPostGamePopup.HasValue ||
                                      fq.AutoAcceptEnabled.HasValue ||
                                      fq.AutoAcceptDelaySeconds.HasValue ||
                                      fq.PostGameExemptionEnabled.HasValue ||
                                      fq.PostGameExemptionDurationSeconds.HasValue ||
                                      fq.AutoPlayAgainEnabled.HasValue ||
                                      fq.AutoRequeueEnabled.HasValue ||
                                      fq.AutoTransferOwnerEnabled.HasValue ||
                                      fq.AutoTransferOwnerTargetName != null ||
                                      fq.AutoTransferOwnerFallbackFirst.HasValue ||
                                      fq.AutoTransferOwnerFallbackStrategy.HasValue ||
                                      fq.AutoTransferOwnerOnlyAfterGame.HasValue ||
                                      fq.AutoTransferOwnerDelaySeconds.HasValue;
                if (!hasRemainingFq)
                {
                    bundle.FocusQueue = null;
                }
            }
        }
        if (bundle.SummonersRift == null && bundle.AramWishlist != null)
        {
            AramWishlistSection legacy = bundle.AramWishlist;
            bool hasLegacySr = legacy.AutoBanEnabled.HasValue ||
                               legacy.AutoBanChampionIds != null ||
                               legacy.AutoBanConfirmEnabled.HasValue ||
                               legacy.AutoBanConfirmRemainingSeconds.HasValue ||
                               legacy.AutoHoverEnabled.HasValue ||
                               legacy.AutoHoverChampionIds != null ||
                               legacy.AutoHoverMode.HasValue ||
                               legacy.AutoLockInEnabled.HasValue ||
                               legacy.AutoLockInRemainingSeconds.HasValue;

            if (hasLegacySr)
            {
                bundle.SummonersRift = new SummonersRiftSection
                {
                    AutoBanEnabled = legacy.AutoBanEnabled,
                    AutoBanChampionIds = legacy.AutoBanChampionIds,
                    AutoBanConfirmEnabled = legacy.AutoBanConfirmEnabled,
                    AutoBanConfirmRemainingSeconds = legacy.AutoBanConfirmRemainingSeconds,
                    AutoHoverEnabled = legacy.AutoHoverEnabled,
                    AutoHoverChampionIds = legacy.AutoHoverChampionIds,
                    AutoHoverMode = legacy.AutoHoverMode,
                    AutoLockInEnabled = legacy.AutoLockInEnabled,
                    AutoLockInRemainingSeconds = legacy.AutoLockInRemainingSeconds
                };
            }
        }

        if (bundle.SpellRules != null)
        {
            SpellRulesSection legacySpells = bundle.SpellRules;
            var aramRules = new List<ChampionSpellRule>();
            var srRules = new List<ChampionSpellRule>();

            if (legacySpells.ChampionSpellRules != null)
            {
                foreach (ChampionSpellRule r in SanitizeSpellRules(legacySpells.ChampionSpellRules))
                {
                    if (r.Mode == SpellRuleMode.AramOnly)
                    {
                        if (GameDataService.IsAramValidSpell(r.Spell1Id) && GameDataService.IsAramValidSpell(r.Spell2Id))
                            aramRules.Add(r);
                    }
                    else if (r.Mode == SpellRuleMode.SummonersRiftOnly)
                    {
                        srRules.Add(r);
                    }
                    else
                    {
                        srRules.Add(new ChampionSpellRule
                        {
                            ChampionId = r.ChampionId,
                            ChampionName = r.ChampionName,
                            Spell1Id = r.Spell1Id,
                            Spell2Id = r.Spell2Id,
                            Mode = SpellRuleMode.SummonersRiftOnly
                        });

                        if (GameDataService.IsAramValidSpell(r.Spell1Id) && GameDataService.IsAramValidSpell(r.Spell2Id))
                        {
                            aramRules.Add(new ChampionSpellRule
                            {
                                ChampionId = r.ChampionId,
                                ChampionName = r.ChampionName,
                                Spell1Id = r.Spell1Id,
                                Spell2Id = r.Spell2Id,
                                Mode = SpellRuleMode.AramOnly
                            });
                        }
                    }
                }
            }

            if (aramRules.Count > 0 || legacySpells.AutoSummonerSpellsEnabled.HasValue)
            {
                bundle.AramWishlist ??= new AramWishlistSection();
                bundle.AramWishlist.AramChampionSpellRules ??= aramRules;
                if (!bundle.AramWishlist.AramAutoSummonerSpellsEnabled.HasValue && aramRules.Count > 0)
                    bundle.AramWishlist.AramAutoSummonerSpellsEnabled = legacySpells.AutoSummonerSpellsEnabled;
            }

            if (srRules.Count > 0 || legacySpells.AutoSummonerSpellsEnabled.HasValue)
            {
                bundle.SummonersRift ??= new SummonersRiftSection();
                bundle.SummonersRift.ChampionSpellRules ??= srRules;
                bundle.SummonersRift.AutoSummonerSpellsEnabled ??= legacySpells.AutoSummonerSpellsEnabled;
            }

            bundle.SpellRules = null;
        }

        if (bundle.ImeToggle == null && bundle.QuickChat != null)
        {
            QuickChatSection legacyQc = bundle.QuickChat;
            if (legacyQc.ZhuyinToggleEnabled.HasValue ||
                !string.IsNullOrWhiteSpace(legacyQc.ZhuyinToggleHotkey) ||
                legacyQc.ZhuyinToggleOnlyInLol.HasValue)
            {
                bundle.ImeToggle = new ImeToggleSection
                {
                    ZhuyinToggleEnabled = legacyQc.ZhuyinToggleEnabled,
                    ZhuyinToggleHotkey = legacyQc.ZhuyinToggleHotkey,
                    ZhuyinToggleOnlyInLol = legacyQc.ZhuyinToggleOnlyInLol
                };
                legacyQc.ZhuyinToggleEnabled = null;
                legacyQc.ZhuyinToggleHotkey = null;
                legacyQc.ZhuyinToggleOnlyInLol = null;

                if (!legacyQc.QuickChatEnabled.HasValue &&
                    legacyQc.QuickChatRules == null &&
                    !legacyQc.QuickChatRandomPoolEnabled.HasValue &&
                    string.IsNullOrWhiteSpace(legacyQc.QuickChatRandomPoolKey) &&
                    !legacyQc.QuickChatRandomPoolChannel.HasValue &&
                    !legacyQc.QuickChatRandomAvoidRepeat.HasValue &&
                    legacyQc.QuickChatRandomQuotes == null &&
                    !legacyQc.QuickChatAutoConvertSimplified.HasValue &&
                    !legacyQc.ChampSelectAutoChatEnabled.HasValue &&
                    legacyQc.ChampSelectAutoChatMessage == null &&
                    !legacyQc.ChampSelectAutoChatDelayMs.HasValue)
                {
                    bundle.QuickChat = null;
                }
            }
        }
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

            if (!HotkeyHelper.TryResolveRule(r, out HotkeyModifiers mods, out uint vk, out string canonicalKey))
                continue;

            if (!seenKeys.Add(canonicalKey))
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
                Modifiers = mods,
                VirtualKey = (int)vk,
                Channel = channel,
                SendMode = sendMode,
                RepeatIntervalMs = interval,
                Message = msg
            });
        }

        return result;
    }

    private static string NormalizeReportCategory(string? raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        string trimmed = raw.Trim();
        if (trimmed.Equals("RANDOM", StringComparison.OrdinalIgnoreCase)) return "RANDOM";
        if (trimmed.Equals("NEGATIVE_ATTITUDE", StringComparison.OrdinalIgnoreCase)) return "NEGATIVE_ATTITUDE";
        if (trimmed.Equals("VERBAL_ABUSE", StringComparison.OrdinalIgnoreCase)) return "VERBAL_ABUSE";
        if (trimmed.Equals("LEAVING_AFK", StringComparison.OrdinalIgnoreCase)) return "LEAVING_AFK";
        if (trimmed.Equals("INTENTIONAL_FEEDING", StringComparison.OrdinalIgnoreCase)) return "INTENTIONAL_FEEDING";
        if (trimmed.Equals("HATE_SPEECH", StringComparison.OrdinalIgnoreCase)) return "HATE_SPEECH";
        return fallback;
    }

    private static List<BlacklistEntry> SanitizeBlacklistEntries(IEnumerable<BlacklistEntry>? entries)
    {
        var result = new List<BlacklistEntry>();
        if (entries == null) return result;

        foreach (BlacklistEntry? e in entries)
        {
            if (e == null) continue;
            string riotId = e.RiotId?.Trim() ?? string.Empty;
            string puuid = e.Puuid?.Trim() ?? string.Empty;
            string displayName = e.DisplayName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(riotId) && string.IsNullOrWhiteSpace(puuid) && string.IsNullOrWhiteSpace(displayName))
                continue;

            if (FindExistingBlacklistEntry(result, puuid, riotId, displayName) != null)
                continue;

            result.Add(new BlacklistEntry
            {
                RiotId = riotId,
                Puuid = puuid,
                DisplayName = displayName,
                Reason = NormalizeReportCategory(e.Reason, "RANDOM"),
                Note = e.Note?.Trim() ?? string.Empty,
                AddedAt = e.AddedAt == default ? DateTime.UtcNow : e.AddedAt
            });
        }

        return result;
    }

    private static BlacklistEntry? FindExistingBlacklistEntry(
        IEnumerable<BlacklistEntry> entries,
        string? puuid,
        string? riotId,
        string? displayName)
    {
        if (!string.IsNullOrWhiteSpace(puuid))
        {
            string trimmedPuuid = puuid.Trim();
            BlacklistEntry? byPuuid = entries.FirstOrDefault(x =>
                !string.IsNullOrWhiteSpace(x.Puuid) &&
                x.Puuid.Trim().Equals(trimmedPuuid, StringComparison.OrdinalIgnoreCase));
            if (byPuuid != null) return byPuuid;
        }

        string normRiot = LcuService.NormalizeRiotIdKey(riotId);
        if (!string.IsNullOrEmpty(normRiot))
        {
            BlacklistEntry? byRiot = entries.FirstOrDefault(x =>
                LcuService.NormalizeRiotIdKey(x.RiotId) == normRiot ||
                LcuService.NormalizeRiotIdKey(x.DisplayName) == normRiot);
            if (byRiot != null) return byRiot;
        }

        string normDisplay = LcuService.NormalizeRiotIdKey(displayName);
        if (!string.IsNullOrEmpty(normDisplay))
        {
            BlacklistEntry? byDisplay = entries.FirstOrDefault(x =>
                LcuService.NormalizeRiotIdKey(x.RiotId) == normDisplay ||
                LcuService.NormalizeRiotIdKey(x.DisplayName) == normDisplay);
            if (byDisplay != null) return byDisplay;
        }

        return null;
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
        Modifiers = r.Modifiers,
        VirtualKey = r.VirtualKey,
        Channel = r.Channel,
        SendMode = r.SendMode,
        RepeatIntervalMs = r.RepeatIntervalMs,
        Message = r.Message
    };
}
