namespace Covenant.Core.Definitions;

/// <summary>Balance constants shared by every unit. Percentages are in basis points.</summary>
public sealed record GameRules
{
    public required int RollMinimum { get; init; }

    public required int RollMaximum { get; init; }

    public required int CriticalChance { get; init; }

    public required int CriticalDamage { get; init; }

    /// <summary>Damage against a role the attacker is strong against.</summary>
    public required int AdvantageDamage { get; init; }

    /// <summary>Health and attack gained per level above 1.</summary>
    public required int TroopGrowth { get; init; }

    public required int ChampionGrowth { get; init; }

    /// <summary>Total experience needed for level 2, 3 and so on.</summary>
    public required IReadOnlyList<int> LevelThresholds { get; init; }

    /// <summary>Share of their experience that ordinary squads keep, for factions of one, two and three races. Champions keep all of it.</summary>
    public required IReadOnlyList<int> ExperienceByRaces { get; init; }

    public required int TroopMaximumLevel { get; init; }

    public required int ChampionMaximumLevel { get; init; }

    /// <summary>Share of lost health regained per turn on the world map.</summary>
    public required int HealingPerTurn { get; init; }

    public required int ArmyMaximumSquads { get; init; }

    /// <summary>Squads per side assumed when pricing a unit.</summary>
    public required int PricingSquads { get; init; }
}
