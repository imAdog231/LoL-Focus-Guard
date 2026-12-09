using System;
using System.Collections.Generic;

namespace LoLFocusGuard.Models;

[Flags]
public enum ConfigModules
{
    None = 0,
    FocusQueue = 1 << 0,
    AramWishlist = 1 << 1,
    SpellRules = 1 << 2,
    QuickChat = 1 << 3,
    AppearanceSystem = 1 << 4,
    SummonersRiftPickBan = 1 << 5,
    ImeToggle = 1 << 6,
    OtherFeatures = 1 << 7,
    HonorReport = 1 << 8,
    All = FocusQueue | AramWishlist | SummonersRiftPickBan | ImeToggle | HonorReport | QuickChat | OtherFeatures | AppearanceSystem
}

public enum ListConflictStrategy
{
    Overwrite,
    Merge
}

public enum ProfileImportConflictMode
{
    Overwrite,
    RenameNew
}

public sealed class MultiProfileTransferBundle
{
    public string Format { get; set; } = "LoL-AFK2Ready-MultiProfile";
    public int SchemaVersion { get; set; } = 1;
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public List<ExportedNamedProfile> Profiles { get; set; } = new();
}

public sealed class ExportedNamedProfile
{
    public string Name { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public string SettingsSnapshotJson { get; set; } = string.Empty;
}

public sealed class ConfigTransferSelection
{
    // 1. Focus & Queue
    public bool FocusGuard { get; set; }
    public bool FocusPopupPolicies { get; set; }
    public bool AutoAccept { get; set; }
    public bool PostGameAndPlayAgain { get; set; }
    public bool FocusAutoTransferOwner { get; set; }

    // 3c. Honor & Report
    public bool AutoHonorSettings { get; set; }
    public bool AutoReportSettings { get; set; }
    public bool AutoReportBlacklist { get; set; }

    // 2. ARAM Selection & Spells
    public bool AramBenchEnabledFlag { get; set; }
    public List<int> SelectedAramChampionIds { get; set; } = new();
    public bool AramAutoSummonerSpellsFlag { get; set; }
    public bool AramDefaultSpellFlag { get; set; }
    public HashSet<int> SelectedAramSpellRuleChampionIds { get; set; } = new();

    // 2b. Summoner's Rift Pick, Ban & Spells
    public bool AutoBanFlag { get; set; }
    public List<int> SelectedAutoBanChampionIds { get; set; } = new();
    public bool AutoHoverAndLock { get; set; }
    public List<int> SelectedAutoHoverChampionIds { get; set; } = new();
    public bool AutoSummonerSpellsFlag { get; set; }
    public HashSet<(int ChampionId, SpellRuleMode Mode)> SelectedSpellRules { get; set; } = new();
    public bool MultiSearchSettings { get; set; }

    // 4. Quick Chat & Experimental
    public bool QuickChatMainFlag { get; set; }
    public HashSet<string> SelectedQuickChatRuleKeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> SelectedRandomQuotes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool ZhuyinToggleSettings { get; set; }
    public bool ChampSelectAutoChatSettings { get; set; }

    // 4b. Other Features
    public bool BathroomBreakSettings { get; set; }

    // 5. Appearance & System
    public bool Theme { get; set; }
    public bool Language { get; set; }
    public bool SystemBehavior { get; set; }

    public ConfigModules ToModulesMask()
    {
        ConfigModules mask = ConfigModules.None;
        if (FocusGuard || FocusPopupPolicies || AutoAccept || PostGameAndPlayAgain || FocusAutoTransferOwner)
            mask |= ConfigModules.FocusQueue;
        if (AramBenchEnabledFlag ||
            SelectedAramChampionIds.Count > 0 ||
            AramAutoSummonerSpellsFlag ||
            AramDefaultSpellFlag ||
            SelectedAramSpellRuleChampionIds.Count > 0)
            mask |= ConfigModules.AramWishlist;
        if (AutoBanFlag ||
            SelectedAutoBanChampionIds.Count > 0 ||
            AutoHoverAndLock ||
            SelectedAutoHoverChampionIds.Count > 0 ||
            AutoSummonerSpellsFlag ||
            SelectedSpellRules.Count > 0 ||
            MultiSearchSettings)
            mask |= ConfigModules.SummonersRiftPickBan;
        if (AutoHonorSettings || AutoReportSettings || AutoReportBlacklist)
            mask |= ConfigModules.HonorReport;
        if (QuickChatMainFlag || SelectedQuickChatRuleKeys.Count > 0 || SelectedRandomQuotes.Count > 0 || ChampSelectAutoChatSettings)
            mask |= ConfigModules.QuickChat;
        if (ZhuyinToggleSettings)
            mask |= ConfigModules.ImeToggle;
        if (BathroomBreakSettings)
            mask |= ConfigModules.OtherFeatures;
        if (Theme || Language || SystemBehavior)
            mask |= ConfigModules.AppearanceSystem;
        return mask;
    }
}

public sealed class ConfigTransferBundle
{
    public int SchemaVersion { get; set; } = 1;
    public string AppVersion { get; set; } = string.Empty;
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public FocusQueueSection? FocusQueue { get; set; }
    public AramWishlistSection? AramWishlist { get; set; }
    public SummonersRiftSection? SummonersRift { get; set; }
    public SpellRulesSection? SpellRules { get; set; }
    public ImeToggleSection? ImeToggle { get; set; }
    public HonorReportSection? HonorReport { get; set; }
    public QuickChatSection? QuickChat { get; set; }
    public OtherFeaturesSection? OtherFeatures { get; set; }
    public AppearanceSystemSection? AppearanceSystem { get; set; }
}

public sealed class FocusQueueSection
{
    public bool? FocusGuardEnabled { get; set; }
    public bool? SrBlockReadyCheckPopup { get; set; }
    public bool? SrAllowChampSelectPopup { get; set; }
    public bool? SrAllowChampSelectIntentPopup { get; set; }
    public bool? SrAllowChampSelectBanPopup { get; set; }
    public bool? SrAllowChampSelectPickPopup { get; set; }
    public bool? SrBlockOtherBackgroundPopup { get; set; }
    public bool? AramBlockReadyCheckPopup { get; set; }
    public bool? AramAllowChampSelectPopup { get; set; }
    public bool? AramBlockOtherBackgroundPopup { get; set; }
    public bool? BlockGameLoadingScreenPopup { get; set; }
    public bool? BlockPostGamePopup { get; set; }
    public bool? AutoAcceptEnabled { get; set; }
    public double? AutoAcceptDelaySeconds { get; set; }
    public bool? PostGameExemptionEnabled { get; set; }
    public int? PostGameExemptionDurationSeconds { get; set; }
    public bool? AutoPlayAgainEnabled { get; set; }
    public bool? AutoRequeueEnabled { get; set; }
    public bool? AutoTransferOwnerEnabled { get; set; }
    public string? AutoTransferOwnerTargetName { get; set; }
    public bool? AutoTransferOwnerFallbackFirst { get; set; }
    public AutoTransferFallbackStrategy? AutoTransferOwnerFallbackStrategy { get; set; }
    public bool? AutoTransferOwnerOnlyAfterGame { get; set; }
    public int? AutoTransferOwnerDelaySeconds { get; set; }
    public bool? AutoHonorEnabled { get; set; }
    public AutoHonorStrategy? AutoHonorStrategy { get; set; }
    public int? AutoHonorMaxCount { get; set; }
    public string? AutoHonorTargetNames { get; set; }
    public bool? AutoReportEnabled { get; set; }
    public bool? AutoReportIncludeAllies { get; set; }
    public bool? AutoReportIncludeEnemies { get; set; }
    public string? AutoReportTargetNames { get; set; }
    public List<int>? AutoReportChampionIds { get; set; }
    public bool? AutoReportAllEnemies { get; set; }
    public bool? AutoReportSimplifiedIdEnabled { get; set; }
    public string? AutoReportSimplifiedIdCategory { get; set; }
    public string? AutoReportSimplifiedIdComment { get; set; }
    public List<BlacklistEntry>? AutoReportBlacklist { get; set; }
    public bool? AutoReportSingleMatchOnly { get; set; }
    public AutoReportScopeMode? AutoReportScope { get; set; }
    public string? AutoReportCategory { get; set; }
    public string? AutoReportComment { get; set; }
}

public sealed class AramWishlistSection
{
    public bool? AramBenchSniperEnabled { get; set; }
    public List<int>? AramWishlistChampionIds { get; set; }
    public bool? AramAutoSummonerSpellsEnabled { get; set; }
    public bool? AramDefaultSpellEnabled { get; set; }
    public int? AramDefaultSpell1Id { get; set; }
    public int? AramDefaultSpell2Id { get; set; }
    public List<ChampionSpellRule>? AramChampionSpellRules { get; set; }
    public bool? ChampSelectLocalChatNotifyEnabled { get; set; }
    public bool? AutoHoverEnabled { get; set; }
    public List<int>? AutoHoverChampionIds { get; set; }
    public SpellRuleMode? AutoHoverMode { get; set; }
    public bool? AutoLockInEnabled { get; set; }
    public int? AutoLockInRemainingSeconds { get; set; }
    public bool? AutoBanEnabled { get; set; }
    public List<int>? AutoBanChampionIds { get; set; }
    public bool? AutoBanConfirmEnabled { get; set; }
    public int? AutoBanConfirmRemainingSeconds { get; set; }
}

public sealed class SummonersRiftSection
{
    public bool? AutoBanEnabled { get; set; }
    public List<int>? AutoBanChampionIds { get; set; }
    public bool? AutoBanConfirmEnabled { get; set; }
    public int? AutoBanConfirmRemainingSeconds { get; set; }
    public bool? AutoHoverEnabled { get; set; }
    public List<int>? AutoHoverChampionIds { get; set; }
    public SpellRuleMode? AutoHoverMode { get; set; }
    public bool? AutoLockInEnabled { get; set; }
    public int? AutoLockInRemainingSeconds { get; set; }
    public bool? AutoSummonerSpellsEnabled { get; set; }
    public List<ChampionSpellRule>? ChampionSpellRules { get; set; }
    public string? MultiSearchProvider { get; set; }
    public string? MultiSearchRegion { get; set; }
    public string? MultiSearchHotkey { get; set; }
}

public sealed class SpellRulesSection
{
    public bool? AutoSummonerSpellsEnabled { get; set; }
    public List<ChampionSpellRule>? ChampionSpellRules { get; set; }
}

public sealed class ImeToggleSection
{
    public bool? ZhuyinToggleEnabled { get; set; }
    public string? ZhuyinToggleHotkey { get; set; }
    public bool? ZhuyinToggleOnlyInLol { get; set; }
}

public sealed class HonorReportSection
{
    public bool? AutoHonorEnabled { get; set; }
    public AutoHonorStrategy? AutoHonorStrategy { get; set; }
    public int? AutoHonorMaxCount { get; set; }
    public string? AutoHonorTargetNames { get; set; }
    public bool? AutoReportEnabled { get; set; }
    public bool? AutoReportIncludeAllies { get; set; }
    public bool? AutoReportIncludeEnemies { get; set; }
    public string? AutoReportTargetNames { get; set; }
    public List<int>? AutoReportChampionIds { get; set; }
    public bool? AutoReportAllEnemies { get; set; }
    public bool? AutoReportSimplifiedIdEnabled { get; set; }
    public string? AutoReportSimplifiedIdCategory { get; set; }
    public string? AutoReportSimplifiedIdComment { get; set; }
    public List<BlacklistEntry>? AutoReportBlacklist { get; set; }
    public bool? AutoReportSingleMatchOnly { get; set; }
    public AutoReportScopeMode? AutoReportScope { get; set; }
    public string? AutoReportCategory { get; set; }
    public string? AutoReportComment { get; set; }
}

public sealed class QuickChatSection
{
    public bool? QuickChatEnabled { get; set; }
    public List<QuickChatRule>? QuickChatRules { get; set; }
    public bool? QuickChatRandomPoolEnabled { get; set; }
    public string? QuickChatRandomPoolKey { get; set; }
    public QuickChatChannel? QuickChatRandomPoolChannel { get; set; }
    public bool? QuickChatRandomAvoidRepeat { get; set; }
    public List<string>? QuickChatRandomQuotes { get; set; }
    public bool? QuickChatAutoConvertSimplified { get; set; }
    public QuickChatChineseConvertMode? QuickChatConvertMode { get; set; }
    public bool? ZhuyinToggleEnabled { get; set; }
    public string? ZhuyinToggleHotkey { get; set; }
    public bool? ZhuyinToggleOnlyInLol { get; set; }
    public bool? ChampSelectAutoChatEnabled { get; set; }
    public string? ChampSelectAutoChatMessage { get; set; }
    public int? ChampSelectAutoChatDelayMs { get; set; }
}

public sealed class OtherFeaturesSection
{
    public bool? BathroomBreakEnabled { get; set; }
    public int? BathroomBreakReconnectSeconds { get; set; }
    public string? BathroomBreakHotkey { get; set; }
}

public sealed class AppearanceSystemSection
{
    public string? Theme { get; set; }
    public string? Language { get; set; }
    public bool? AutoLaunchWithLolEnabled { get; set; }
    public bool? MinimizeToTrayOnClose { get; set; }
    public bool? AutoApplyOnSettingChange { get; set; }
}

public sealed class ConfigImportSummary
{
    public ConfigModules AppliedModules { get; set; }
    public ListConflictStrategy Strategy { get; set; }
    public int AramAddedOrTotalCount { get; set; }
    public int AramSkippedCount { get; set; }
    public int SpellAddedOrTotalCount { get; set; }
    public int SpellSkippedCount { get; set; }
    public int QuickChatAddedOrTotalCount { get; set; }
    public int QuickChatSkippedCount { get; set; }
    public int BlacklistAddedOrTotalCount { get; set; }
    public int BlacklistSkippedCount { get; set; }
    public bool ThemeChanged { get; set; }
    public bool LanguageChanged { get; set; }
    public bool AutoLaunchWithLolImported { get; set; }
}
