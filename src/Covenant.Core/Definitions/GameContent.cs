using System.Collections.Frozen;

namespace Covenant.Core.Definitions;

/// <summary>
/// Everything loaded from content folders, checked and ready to use. Look records up by id. The order of
/// the dictionaries is not fixed: sort by id before iterating in a rule.
/// </summary>
public sealed record GameContent
{
    public required GameRules Rules { get; init; }

    public required FrozenDictionary<string, ElementDef> Elements { get; init; }

    public required FrozenDictionary<string, FaithDef> Faiths { get; init; }

    public required FrozenDictionary<string, CultureDef> Cultures { get; init; }

    public required FrozenDictionary<string, RaceDef> Races { get; init; }

    /// <summary>Ready-made factions. Maps and saves carry their own copy, so a faction does not have to be listed here.</summary>
    public required FrozenDictionary<string, FactionDef> Factions { get; init; }

    public required FrozenDictionary<string, TerrainDef> Terrains { get; init; }

    public required FrozenDictionary<string, UnitDef> Units { get; init; }

    public required FrozenDictionary<string, PlaceDef> Places { get; init; }

    public required FrozenDictionary<string, BuildingDef> Buildings { get; init; }

    public required FrozenDictionary<string, SpellDef> Spells { get; init; }

    public required FrozenDictionary<string, ArtifactDef> Artifacts { get; init; }

    /// <summary>The version of a conventional type that the leading race of a faction has. Everyone else stays who they are.</summary>
    public string VersionFor(FactionDef faction, string unit) => Units[unit].Conventional ? Races[faction.LeadingRace].VersionOf(unit) : unit;

    /// <summary>The faith that joins these two elements, in any order. Null if there is none.</summary>
    public FaithDef? FaithOf(string one, string other) => Faiths.Values.FirstOrDefault(faith => faith.Joins(one, other));

    /// <summary>Whom a faction starts with, before its leading race takes the places of the conventional troops.</summary>
    public IReadOnlyList<SquadSpec> StartingArmyOf(FactionDef faction) => Faiths[faction.Faith].StartingArmy ?? Rules.StartingArmy;

    /// <summary>Sorted by id.</summary>
    public IReadOnlyList<FactionDef> ReadyMadeFactions() => [.. Factions.Values.OrderBy(faction => faction.Id, StringComparer.Ordinal)];
}
