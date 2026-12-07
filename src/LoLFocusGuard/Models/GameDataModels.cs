using System;
using System.Collections.Generic;

namespace LoLFocusGuard.Models;

public sealed class ChampionInfo
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Alias { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();

    public override string ToString() => Name;
}

public sealed class SummonerSpellInfo
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<string> GameModes { get; set; } = new();
    public string IconPath { get; set; } = string.Empty;

    public override string ToString() => Name;
}

public sealed class GameDataCache
{
    public DateTime UpdatedAtUtc { get; set; } = DateTime.MinValue;
    public List<ChampionInfo> Champions { get; set; } = new();
    public List<SummonerSpellInfo> Spells { get; set; } = new();
}
