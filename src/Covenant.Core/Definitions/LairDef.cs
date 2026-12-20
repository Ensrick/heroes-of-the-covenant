namespace Covenant.Core.Definitions;

/// <summary>A squad as written in content and map files.</summary>
public sealed record SquadSpec(string Unit, int Level = 1);

/// <summary>A kind of guarded place that random maps can contain.</summary>
/// <param name="Tier">Danger, from 1 near a start to 4 far away.</param>
public sealed record LairDef(string Id, string Name, int Tier, int LootMinimum, int LootMaximum, IReadOnlyList<SquadSpec> Guards)
{
    public const int HighestTier = 4;
}
