namespace Covenant.Core.Definitions;

/// <summary>
/// Whether somebody who goes down in a battle is dead or only injured. Whoever is injured lives if their side wins, and dies if it
/// does not.
/// </summary>
public sealed record InjuryRules
{
    public InjuryChance Champions { get; init; } = new(First: 2500, PerLevel: 100, Most: 7500);

    /// <summary>For a whole squad, when the last of its figures falls. Its other figures come back with rest as long as one of them stands.</summary>
    public InjuryChance Squads { get; init; } = new(First: 3000, PerLevel: 200, Most: 7500);

    /// <summary>The chance to be only injured, in basis points. The level alone counts.</summary>
    public int ChanceOf(UnitDef unit, int level) => (unit.Role == UnitRole.Champion ? Champions : Squads).At(level);
}

/// <summary>A chance that grows with the level, in basis points. With nothing but 0, whoever goes down is dead.</summary>
/// <param name="First">The chance on level 1.</param>
/// <param name="PerLevel">What every level above the first adds.</param>
/// <param name="Most">No level brings more than this.</param>
public sealed record InjuryChance(int First, int PerLevel, int Most)
{
    public int At(int level) => (int)Math.Min(Most, First + ((long)PerLevel * (level - 1)));
}
