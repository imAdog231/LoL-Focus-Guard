using System.Collections.Generic;

namespace LoLFocusGuard.Models;

public sealed class AppSettings
{
    public string? Language { get; set; }
    public string Theme { get; set; } = "Dark";
    public string? SkippedUpdateVersion { get; set; }
    public string? LastSeenWhatsNewVersion { get; set; }
    public bool FocusGuardEnabled { get; set; } = true;
    public bool AutoAcceptEnabled { get; set; } = false;
    public double AutoAcceptDelaySeconds { get; set; } = 1.0;
    public bool PostGameExemptionEnabled { get; set; } = true;
    public int PostGameExemptionDurationSeconds { get; set; } = 8;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool StartWithWindowsEnabled { get; set; } = false;
    public bool AutoLaunchWithLolEnabled { get; set; } = false;

    // ARAM Bench Sniper (disabled by default)
    public bool AramBenchSniperEnabled { get; set; } = false;
    public List<int> AramWishlistChampionIds { get; set; } = new();

    // Champion -> Summoner Spells Auto-Switch (disabled by default)
    public bool AutoSummonerSpellsEnabled { get; set; } = false;
    public List<ChampionSpellRule> ChampionSpellRules { get; set; } = new();

    // In-Game Quick Chat (experimental, disabled by default)
    public bool QuickChatEnabled { get; set; } = false;
    public List<QuickChatRule> QuickChatRules { get; set; } = new();

    // Cached remote channel feature flags
    public List<string> CachedRemoteEnabledFeatures { get; set; } = new();

    // Persisted update channel ("stable" / "friend") & friend startup auto-update
    public string UpdateChannel { get; set; } = "stable";
    public bool AutoUpdateOnStartupForFriend { get; set; } = false;
}
