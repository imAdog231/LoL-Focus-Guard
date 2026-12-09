using System.Collections.Generic;

namespace LoLFocusGuard.Models;

public enum AutoHonorStrategy
{
    Off,
    RandomTeammate,
    PremadeOrTargetFirst,
    PremadeOrTargetOnly,
    AllTeammates
}

public enum AutoTransferFallbackStrategy
{
    FirstOtherMember,
    RandomOtherMember
}

public enum QuickChatChineseConvertMode
{
    Off = 0,
    ToSimplified = 1,
    ToTraditional = 2
}

public sealed class AppSettings
{
    public string? Language { get; set; } = "en-US";
    public string Theme { get; set; } = "Dark";
    public string? SkippedUpdateVersion { get; set; }
    public string LastAppliedUpdateVersion { get; set; } = string.Empty;
    public string? LastSeenWhatsNewVersion { get; set; }
    public bool FocusGuardEnabled { get; set; } = true;
    public bool SrBlockReadyCheckPopup { get; set; } = true;
    public bool SrAllowChampSelectPopup { get; set; } = true;
    public bool? SrAllowChampSelectIntentPopup { get; set; }
    public bool? SrAllowChampSelectBanPopup { get; set; }
    public bool? SrAllowChampSelectPickPopup { get; set; }
    public bool SrBlockOtherBackgroundPopup { get; set; } = true;
    public bool AramBlockReadyCheckPopup { get; set; } = true;
    public bool AramAllowChampSelectPopup { get; set; } = true;
    public bool AramBlockOtherBackgroundPopup { get; set; } = true;
    public bool BlockGameLoadingScreenPopup { get; set; } = false;
    public bool BlockPostGamePopup { get; set; } = false;
    public bool ChampSelectLocalChatNotifyEnabled { get; set; } = true;

    public bool GetEffectiveSrAllowIntentPopup() => SrAllowChampSelectIntentPopup ?? SrAllowChampSelectPopup;
    public bool GetEffectiveSrAllowBanPopup() => SrAllowChampSelectBanPopup ?? SrAllowChampSelectPopup;
    public bool GetEffectiveSrAllowPickPopup() => SrAllowChampSelectPickPopup ?? SrAllowChampSelectPopup;
    public bool AutoAcceptEnabled { get; set; } = false;
    public double AutoAcceptDelaySeconds { get; set; } = 1.0;
    public bool PostGameExemptionEnabled { get; set; } = true;
    public int PostGameExemptionDurationSeconds { get; set; } = 7;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool AutoApplyOnSettingChange { get; set; } = false;
    public bool StartWithWindowsEnabled { get; set; } = false;
    public bool AutoLaunchWithLolEnabled { get; set; } = false;

    // ARAM Bench Sniper (disabled by default)
    public bool AramBenchSniperEnabled { get; set; } = false;
    public List<int> AramWishlistChampionIds { get; set; } = new();

    // ARAM Champion -> Summoner Spells Auto-Switch (disabled by default)
    public bool AramAutoSummonerSpellsEnabled { get; set; } = false;
    public bool AramDefaultSpellEnabled { get; set; } = true;
    public int AramDefaultSpell1Id { get; set; } = 4; // Flash
    public int AramDefaultSpell2Id { get; set; } = 32; // Mark (Snowball)
    public List<ChampionSpellRule> AramChampionSpellRules { get; set; } = new();
    public bool AramSpellRulesMigrated { get; set; } = false;

    // Summoner's Rift Champion -> Summoner Spells Auto-Switch (disabled by default)
    public bool AutoSummonerSpellsEnabled { get; set; } = false;
    public List<ChampionSpellRule> ChampionSpellRules { get; set; } = new();

    // In-Game Quick Chat (experimental, disabled by default)
    public bool QuickChatEnabled { get; set; } = false;
    public List<QuickChatRule> QuickChatRules { get; set; } = new();
    public bool BetaDefaultF12LoopSeeded { get; set; } = false;

    // Cached remote channel feature flags
    public List<string> CachedRemoteEnabledFeatures { get; set; } = new();

    // Persisted update channel ("stable" / "beta" / "dev"), highest unlocked tier, DPAPI token, & pre-release startup auto-update
    public string UpdateChannel { get; set; } = "stable";
    public string UnlockedChannelTier { get; set; } = "stable";
    public string? UnlockedChannelToken { get; set; }
    public bool AutoUpdateOnStartupForPreRelease { get; set; } = false;

    // Auto Hover & Lock-in (all channels)
    public bool AutoHoverEnabled { get; set; } = false;
    public List<int> AutoHoverChampionIds { get; set; } = new();
    public SpellRuleMode AutoHoverMode { get; set; } = SpellRuleMode.All;
    public bool AutoLockInEnabled { get; set; } = false;
    public int AutoLockInRemainingSeconds { get; set; } = 5;

    // Summoner's Rift Auto Ban (all channels)
    public bool AutoBanEnabled { get; set; } = false;
    public List<int> AutoBanChampionIds { get; set; } = new();
    public bool AutoBanConfirmEnabled { get; set; } = true;
    public int AutoBanConfirmRemainingSeconds { get; set; } = 5;

    // Post-game Play Again & Requeue (all channels)
    public bool AutoPlayAgainEnabled { get; set; } = false;
    public bool AutoRequeueEnabled { get; set; } = false;

    // Quick Chat Random Quote Pool (friend channel FeatureFlag)
    public bool QuickChatRandomPoolEnabled { get; set; } = false;
    public string QuickChatRandomPoolKey { get; set; } = "F8";
    public QuickChatChannel QuickChatRandomPoolChannel { get; set; } = QuickChatChannel.Team;
    public bool QuickChatRandomAvoidRepeat { get; set; } = true;
    public List<string> QuickChatRandomQuotes { get; set; } = new();

    // Lobby Multi-Search OP.GG / U.GG (friend channel FeatureFlag)
    public string MultiSearchProvider { get; set; } = "OPGG";
    public string MultiSearchRegion { get; set; } = "auto";
    public string MultiSearchHotkey { get; set; } = "None";

    // Dev-only Chinese features (Zhuyin Trad/Simp toggle & Quick Chat auto-convert to Simplified)
    public bool ZhuyinToggleEnabled { get; set; } = false;
    public string ZhuyinToggleHotkey { get; set; } = "F8";
    public bool ZhuyinToggleOnlyInLol { get; set; } = true;
    public bool QuickChatAutoConvertSimplified { get; set; } = false;
    public QuickChatChineseConvertMode? QuickChatConvertMode { get; set; }

    public QuickChatChineseConvertMode GetEffectiveQuickChatConvertMode() =>
        QuickChatConvertMode ?? (QuickChatAutoConvertSimplified ? QuickChatChineseConvertMode.ToSimplified : QuickChatChineseConvertMode.Off);

    // Dev-only: Auto Transfer Lobby Ownership
    public bool AutoTransferOwnerEnabled { get; set; } = false;
    public string AutoTransferOwnerTargetName { get; set; } = string.Empty;
    public bool AutoTransferOwnerFallbackFirst { get; set; } = true;
    public AutoTransferFallbackStrategy AutoTransferOwnerFallbackStrategy { get; set; } = AutoTransferFallbackStrategy.FirstOtherMember;
    public bool AutoTransferOwnerOnlyAfterGame { get; set; } = false;
    public int AutoTransferOwnerDelaySeconds { get; set; } = 3;

    // Beta/Dev: Champ Select Auto Chat
    public bool ChampSelectAutoChatEnabled { get; set; } = false;
    public string ChampSelectAutoChatMessage { get; set; } = string.Empty;
    public int ChampSelectAutoChatDelayMs { get; set; } = 1500;

    // Beta/Dev: Post-Game Auto Honor & Auto Report
    public bool AutoHonorEnabled { get; set; } = false;
    public AutoHonorStrategy AutoHonorStrategy { get; set; } = AutoHonorStrategy.RandomTeammate;
    public int AutoHonorMaxCount { get; set; } = 0;
    public string AutoHonorTargetNames { get; set; } = string.Empty;
    public bool AutoReportEnabled { get; set; } = false;
    public bool AutoReportIncludeAllies { get; set; } = false;
    public bool AutoReportIncludeEnemies { get; set; } = true;
    public string AutoReportTargetNames { get; set; } = string.Empty;
    public List<int> AutoReportChampionIds { get; set; } = new();
    public bool AutoReportAllEnemies { get; set; } = false;
    public bool AutoReportSimplifiedIdEnabled { get; set; } = false;
    public string AutoReportSimplifiedIdCategory { get; set; } = "RANDOM";
    public string AutoReportSimplifiedIdComment { get; set; } = "中國人";
    public List<BlacklistEntry> AutoReportBlacklist { get; set; } = new();
    public bool AutoReportSingleMatchOnly { get; set; } = true;
    public AutoReportScopeMode? AutoReportScope { get; set; }
    public string AutoReportCategory { get; set; } = "NEGATIVE_ATTITUDE";
    public string AutoReportComment { get; set; } = string.Empty;

    public AutoReportScopeMode GetEffectiveAutoReportScope() =>
        AutoReportScope ?? (AutoReportSingleMatchOnly ? AutoReportScopeMode.SingleMatchOnly : AutoReportScopeMode.EveryMatch);

    // Other Features: Bathroom Break (Auto-leave & timed reconnect)
    public bool BathroomBreakEnabled { get; set; } = false;
    public int BathroomBreakReconnectSeconds { get; set; } = 45;
    public string BathroomBreakHotkey { get; set; } = "F6";

    // Multi-profile management
    public string ActiveProfileId { get; set; } = string.Empty;
    public List<NamedProfile> Profiles { get; set; } = new();
}

public sealed class BlacklistEntry
{
    public string RiotId { get; set; } = string.Empty;
    public string Puuid { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Reason { get; set; } = "RANDOM";
    public string Note { get; set; } = string.Empty;
    public System.DateTime AddedAt { get; set; } = System.DateTime.UtcNow;
}

public sealed class NamedProfile
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public System.DateTime UpdatedAtUtc { get; set; } = System.DateTime.UtcNow;
    public string SettingsSnapshotJson { get; set; } = string.Empty;
}

public enum AutoReportScopeMode
{
    SingleMatchOnly = 0,
    EveryMatch = 1
}
