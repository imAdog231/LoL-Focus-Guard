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
    All = FocusQueue | AramWishlist | SpellRules | QuickChat | AppearanceSystem
}

public enum ListConflictStrategy
{
    Overwrite,
    Merge
}

public sealed class ConfigTransferBundle
{
    public int SchemaVersion { get; set; } = 1;
    public string AppVersion { get; set; } = string.Empty;
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public FocusQueueSection? FocusQueue { get; set; }
    public AramWishlistSection? AramWishlist { get; set; }
    public SpellRulesSection? SpellRules { get; set; }
    public QuickChatSection? QuickChat { get; set; }
    public AppearanceSystemSection? AppearanceSystem { get; set; }
}

public sealed class FocusQueueSection
{
    public bool FocusGuardEnabled { get; set; } = true;
    public bool AutoAcceptEnabled { get; set; }
    public double AutoAcceptDelaySeconds { get; set; } = 1.0;
    public bool PostGameExemptionEnabled { get; set; } = true;
    public int PostGameExemptionDurationSeconds { get; set; } = 8;
    public bool? AutoPlayAgainEnabled { get; set; }
    public bool? AutoRequeueEnabled { get; set; }
}

public sealed class AramWishlistSection
{
    public bool AramBenchSniperEnabled { get; set; }
    public List<int> AramWishlistChampionIds { get; set; } = new();
    public bool? AutoHoverEnabled { get; set; }
    public List<int>? AutoHoverChampionIds { get; set; }
    public SpellRuleMode? AutoHoverMode { get; set; }
    public bool? AutoLockInEnabled { get; set; }
    public int? AutoLockInRemainingSeconds { get; set; }
}

public sealed class SpellRulesSection
{
    public bool AutoSummonerSpellsEnabled { get; set; }
    public List<ChampionSpellRule> ChampionSpellRules { get; set; } = new();
}

public sealed class QuickChatSection
{
    public bool QuickChatEnabled { get; set; }
    public List<QuickChatRule> QuickChatRules { get; set; } = new();
    public bool? QuickChatRandomPoolEnabled { get; set; }
    public string? QuickChatRandomPoolKey { get; set; }
    public QuickChatChannel? QuickChatRandomPoolChannel { get; set; }
    public bool? QuickChatRandomAvoidRepeat { get; set; }
    public List<string>? QuickChatRandomQuotes { get; set; }
    public bool? QuickChatAutoConvertSimplified { get; set; }
    public bool? ZhuyinToggleEnabled { get; set; }
    public string? ZhuyinToggleHotkey { get; set; }
    public bool? ZhuyinToggleOnlyInLol { get; set; }
}

public sealed class AppearanceSystemSection
{
    public string Theme { get; set; } = "Dark";
    public string? Language { get; set; }
    public bool AutoLaunchWithLolEnabled { get; set; }
    public bool MinimizeToTrayOnClose { get; set; } = true;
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
    public bool ThemeChanged { get; set; }
    public bool LanguageChanged { get; set; }
    public bool AutoLaunchWithLolImported { get; set; }
}
