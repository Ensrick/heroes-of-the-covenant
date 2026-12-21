using Covenant.Core.Numerics;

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

    public required LevelRules Levels { get; init; }

    /// <summary>Share of their experience that ordinary squads keep, for factions of one, two and three races. Champions keep all of it.</summary>
    public required IReadOnlyList<int> ExperienceByRaces { get; init; }

    /// <summary>Share of lost health regained per turn on the world map.</summary>
    public required int HealingPerTurn { get; init; }

    /// <summary>Nobody parries or dodges more often than this, in basis points.</summary>
    public required int MostAvoidance { get; init; }

    public required int ArmyMaximumSquads { get; init; }

    /// <summary>Levels that a hero who stays in a town, in an army that stands there, gives to the recruits of their guild.</summary>
    public required int HeroTraining { get; init; }

    public required LordRules Lord { get; init; }

    /// <summary>Whom everyone starts with whose faith has no army of its own. The first champion is the lord.</summary>
    public required IReadOnlyList<SquadSpec> StartingArmy { get; init; }

    public required int StartingGold { get; init; }

    public required TradeRules Trade { get; init; }

    public required SurchargeRules Surcharges { get; init; }

    public required ChargeRules Charge { get; init; }

    public required PricingRules Pricing { get; init; }

    public required OpponentRules Opponent { get; init; }

    public required WildRules Wild { get; init; }

    public required SightRules Sight { get; init; }

    public required ResistanceRules Resistance { get; init; }

    public required FollowerRules Followers { get; init; }

    /// <summary>How hard the computer players can be, the easiest first. On one of these levels the game is fair.</summary>
    public required IReadOnlyList<DifficultyDef> Difficulties { get; init; }
}

/// <summary>How much experience a level takes. There is always a next one, but it takes longer and longer.</summary>
/// <param name="First">Experience for level 2.</param>
/// <param name="Step">Every further level takes this much more than the one before it.</param>
public sealed record LevelRules(int First, int Step);

/// <summary>What it means to be a lord, in basis points. They also need nothing for themselves.</summary>
/// <param name="Experience">How much more they learn than other champions.</param>
/// <param name="Relief">The share that the squads in their army do without.</param>
public sealed record LordRules(int Experience, int Relief);

/// <summary>What goods are worth. The first units trade one for one. Shares are in basis points of a gold piece.</summary>
/// <param name="SurplusStep">After each of these many units that are left over, the next ones bring less.</param>
/// <param name="Discount">How much less.</param>
/// <param name="ShortageStep">After each of these many units that are missing, the next ones cost more.</param>
/// <param name="Surcharge">How much more.</param>
public sealed record TradeRules(int SurplusStep, int Discount, int ShortageStep, int Surcharge);

/// <summary>What recruits of a captured town ask for on top of the usual, at once and every turn, in basis points.</summary>
public sealed record SurchargeRules(int Wary, int Distant)
{
    /// <summary>Null when nobody joins.</summary>
    public int? For(Attitude attitude) => attitude switch
    {
        Attitude.Loyal => 0,
        Attitude.Wary => Wary,
        Attitude.Distant => Distant,
        _ => null,
    };
}

/// <summary>What the momentum of riders does. Momentum is a share of a full charge, in basis points.</summary>
/// <param name="Speed">Extra speed at full momentum.</param>
/// <param name="Least">With less momentum than this a rider stops for a fight.</param>
/// <param name="Drain">Momentum lost to a victim as tough as the rider. A tougher one takes more.</param>
/// <param name="Shove">How far a full charge throws a victim as tough as the rider, in milli-tiles.</param>
/// <param name="Knockdown">Momentum that knocks a victim off its feet.</param>
/// <param name="KnockdownRadius">Largest body that can be knocked down, in milli-tiles.</param>
/// <param name="DownMs">Time until the victim is back on its feet.</param>
/// <param name="SteadyMs">Time after that in which it cannot be knocked down again.</param>
/// <param name="BraceMs">How long a spearman has to stand still to be ready.</param>
/// <param name="BraceDamage">Blow of a ready spear against a full charge, compared to a normal one.</param>
public sealed record ChargeRules(
    int Speed, int Least, int Drain, int Shove, int Knockdown, int KnockdownRadius, int DownMs, int SteadyMs, int BraceMs, int BraceDamage);

/// <summary>The battle that the price formula has in mind.</summary>
/// <param name="Squads">Squads on each side.</param>
/// <param name="Seconds">How long a figure fights.</param>
/// <param name="ClosingSpeed">How fast the enemy of a shooter comes closer, in milli-tiles per second.</param>
/// <param name="Collisions">Collisions at full momentum that one rider has.</param>
public sealed record PricingRules(int Squads, int Seconds, int ClosingSpeed, int Collisions);

/// <summary>How hard a computer player is to beat. On every level it follows the same rules and knows no more than it should.</summary>
/// <param name="Income">What its places pay, as a share of what they pay a human.</param>
public sealed record DifficultyDef(string Id, string Name, int Income)
{
    public bool IsFair => Income == FixedMath.Whole;
}

/// <summary>How a computer player weighs a fight on the world map.</summary>
/// <param name="SiteOdds">How strong it wants to be, as a share of the strength of creatures and of the guards of a place that nobody owns.</param>
/// <param name="RivalOdds">The same against the armies and places of other players.</param>
/// <param name="PlannedTurns">It spends gold only when the rest lasts for this many turns.</param>
/// <param name="Payback">A building that pays comes first when it earns its price within this many turns. Otherwise it is never built.</param>
/// <param name="BuildingOdds">Chance that the next thing it draws is another building instead of a squad, in basis points.</param>
/// <param name="Patience">After this many turns it goes for its rivals first, even if its army could still grow.</param>
/// <param name="DangerOdds">It stays out of the reach of enemies who are this strong, as a share of its own strength.</param>
/// <param name="FocusOdds">Chance that a player buys buildings for troops in only one branch, chosen at random, for the whole campaign.</param>
public sealed record OpponentRules(int SiteOdds, int RivalOdds, int PlannedTurns, int Payback, int BuildingOdds, int Patience, int DangerOdds, int FocusOdds);

/// <summary>What the creatures of the world do by themselves. The land around a start is all that is closer to it than to any other.</summary>
/// <param name="RefillTurns">The longest time until creatures move into an empty lair. The shortest is one turn.</param>
/// <param name="BandOdds">Chance per turn that a band sets out from one of the guarded lairs around a start, in basis points.</param>
/// <param name="BandsPerStart">No more bands set out around a start while there are this many, nor anywhere while there are as many for every start.</param>
/// <param name="TurnsPerTier">A lair sends out bands only after this many turns for each tier of danger it has.</param>
/// <param name="TurnsPerLevel">After each of these, new creatures have one more level.</param>
/// <param name="Levels">What levels new creatures have at first, by how far their lair is from the closest start. The closest come first.</param>
/// <param name="FightOdds">How strong a band wants to be, as a share of the strength of its prey.</param>
/// <param name="Range">The longest way to a prey, in movement points.</param>
/// <param name="Roam">How far a band without prey wanders in a turn, in tiles.</param>
/// <param name="ArtifactTier">Lairs of this tier of danger and above hold the artifacts.</param>
public sealed record WildRules(
    int RefillTurns, int BandOdds, int BandsPerStart, int TurnsPerTier, int TurnsPerLevel, IReadOnlyList<LevelRange> Levels, int FightOdds, int Range, int Roam,
    int ArtifactTier);

/// <param name="Distance">Where it begins, in movement points over open ground.</param>
public sealed record LevelRange(int Distance, int Lowest, int Highest);

/// <summary>How far everyone sees on the world map, in movement points over open ground.</summary>
/// <param name="Army">What an army sees. Places have their own sight.</param>
/// <param name="Homeland">The land around their start that every player knows when the game begins.</param>
/// <param name="PerSquad">How much farther away an army is seen for every squad in it, but never from beyond the sight of whoever looks.</param>
/// <param name="Smallest">From where an army would be seen that has no squads.</param>
public sealed record SightRules(int Army, int Homeland, int Smallest, int PerSquad);

/// <summary>How much of what is harmful about a spell somebody is spared, in basis points.</summary>
/// <param name="PerElement">Each element of a faith gives its people this much against itself, and takes as much away against its opposite.</param>
/// <param name="Most">No sum is higher.</param>
public sealed record ResistanceRules(int PerElement, int Most);

/// <summary>Where new followers come from, and how they travel.</summary>
/// <param name="Fame">Fame that brings one new follower every turn. Whatever is left over counts in the next turn.</param>
/// <param name="VillageKeeps">Followers whom a village keeps. All others set out for the closest town of its owner.</param>
/// <param name="March">How far followers travel in a turn, in movement points.</param>
/// <param name="FleeLeast">The share of its followers that flees from a conquered place, at least, in basis points. Chance decides how many.</param>
/// <param name="FleeMost">The same, at most.</param>
public sealed record FollowerRules(int Fame, int VillageKeeps, int March, int FleeLeast, int FleeMost);
