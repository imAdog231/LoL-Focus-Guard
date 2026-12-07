namespace LoLFocusGuard.Models;

public enum SpellRuleMode
{
    All,
    AramOnly,
    SummonersRiftOnly
}

public sealed class ChampionSpellRule
{
    public int ChampionId { get; set; }
    public string ChampionName { get; set; } = string.Empty;
    public int Spell1Id { get; set; }
    public int Spell2Id { get; set; }
    public SpellRuleMode Mode { get; set; } = SpellRuleMode.All;
}
