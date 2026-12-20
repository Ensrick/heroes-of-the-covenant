using System.Collections.Frozen;

namespace Covenant.Core.Definitions;

/// <summary>Everything loaded from content folders, checked and ready to use.</summary>
public sealed class GameContent
{
    public GameContent(
        GameRules rules,
        IEnumerable<FaithDef> faiths,
        IEnumerable<TerrainDef> terrains,
        IEnumerable<UnitDef> units,
        IEnumerable<LairDef> lairs)
    {
        Rules = rules;
        Faiths = faiths.ToFrozenDictionary(faith => faith.Id, StringComparer.Ordinal);
        Terrains = terrains.ToFrozenDictionary(terrain => terrain.Id, StringComparer.Ordinal);
        Units = units.ToFrozenDictionary(unit => unit.Id, StringComparer.Ordinal);
        Lairs = lairs.ToFrozenDictionary(lair => lair.Id, StringComparer.Ordinal);
    }

    public GameRules Rules { get; }

    /// <summary>Look up by id. Dictionary order is not fixed: sort by id before iterating in a rule.</summary>
    public FrozenDictionary<string, FaithDef> Faiths { get; }

    public FrozenDictionary<string, TerrainDef> Terrains { get; }

    public FrozenDictionary<string, UnitDef> Units { get; }

    public FrozenDictionary<string, LairDef> Lairs { get; }
}
