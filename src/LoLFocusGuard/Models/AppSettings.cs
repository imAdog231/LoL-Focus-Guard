using System.Collections.Generic;

namespace LoLFocusGuard.Models;

public sealed class AppSettings
{
    public string? Language { get; set; }
    public string Theme { get; set; } = "StrataDark";
    public string? SkippedUpdateVersion { get; set; }
    public string? LastSeenWhatsNewVersion { get; set; }
    public bool FocusGuardEnabled { get; set; } = true;
    public bool AutoAcceptEnabled { get; set; } = false;
    public double AutoAcceptDelaySeconds { get; set; } = 1.0;
    public bool PostGameExemptionEnabled { get; set; } = true;
    public int PostGameExemptionDurationSeconds { get; set; } = 15;
    public bool MinimizeToTrayOnClose { get; set; } = true;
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
}
