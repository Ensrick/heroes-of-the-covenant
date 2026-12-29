using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

public enum UnitRole
{
    Infantry,
    Cavalry,
    Missile,
    Creature,
    Champion,
}

/// <summary>What the force of a hit does to a figure, from nothing to the worst.</summary>
public enum Stagger
{
    None,

    /// <summary>A part of the body gives way. The figure goes on with what it does.</summary>
    Light,

    /// <summary>The whole body. From here on the figure is interrupted.</summary>
    Heavy,
    ThrownBack,
    KnockedDown,

    /// <summary>Thrown through the air, and onto the ground.</summary>
    Flung,
}

/// <param name="Attack">Damage of one hit before armour.</param>
/// <param name="IntervalMs">Time between two attacks of one figure.</param>
/// <param name="Reach">Gap in milli-tiles at which a figure can hit, measured edge to edge.</param>
/// <param name="Force">Share of the mass of the figure that a blow carries, in basis points. Null for the usual one in the rules.</param>
/// <param name="Accuracy">Chance of each blow to land, in basis points. Without one every blow lands.</param>
/// <param name="Offence">
/// How much defence the blows go through. Only the defence above it counts. A charge and a spear against a charge strike with it
/// too.
/// </param>
/// <param name="Sweep">Null for everybody whose blows hit only the one that they aim at.</param>
/// <param name="Blows">What a figure strikes with in turn, from the first one on. Null for everybody whose blows are all the same.</param>
public sealed record MeleeDef(
    int Attack, int IntervalMs, int Reach, int? Force = null, int Accuracy = 10_000, int Offence = 0, SweepDef? Sweep = null, IReadOnlyList<BlowDef>? Blows = null);

/// <param name="Shots">Shots each figure carries into a battle.</param>
/// <param name="ProjectileSpeed">Milli-tiles per second.</param>
/// <param name="Accuracy">Chance of each shot to hit, in basis points.</param>
/// <param name="Force">Share of the mass of the figure that a shot carries, in basis points. Null for the usual one in the rules.</param>
/// <param name="Offence">How much defence the shots go through. Only the defence above it counts.</param>
/// <param name="Element">
/// Id of the <see cref="ElementDef"/> whose damage the shots do. Only resistance against it helps then, and neither armour nor defence.
/// Null for steel.
/// </param>
/// <param name="Burst">Null for everybody whose shots hit only the one that they are meant for.</param>
public sealed record RangedDef(
    int Attack, int IntervalMs, int Range, int Shots, int ProjectileSpeed, int Accuracy, int? Force = null, int Offence = 0, string? Element = null, BurstDef? Burst = null);

/// <summary>
/// A shot that hits everybody of the enemy around the place where it comes down, also when it misses. The one that it was meant for
/// gets all of it if it hits. Nothing of it carries over to anybody whom it did not touch.
/// </summary>
/// <param name="Radius">How far around that place, in milli-tiles, measured to the edge of a body.</param>
/// <param name="Share">What the others get of its damage and its force, in basis points.</param>
public sealed record BurstDef(int Radius, int Share);

/// <summary>What a rider does to everyone it runs into.</summary>
/// <param name="RunUp">Straight run in milli-tiles that gives full momentum.</param>
/// <param name="Impact">Damage of a collision at full momentum, before armour.</param>
public sealed record ChargeDef(int RunUp, int Impact);

/// <summary>
/// Whom a creature or an outsider follows. Faith and culture decide it together: both have to match, and what is left
/// out does not matter.
/// </summary>
public sealed record AllegianceDef(string? Faith = null, string? Culture = null)
{
    public bool Fits(FactionDef faction) => (Faith ?? faction.Faith) == faction.Faith && (Culture ?? faction.Culture) == faction.Culture;
}

/// <summary>One kind of unit at level 1. Nothing in the code refers to a particular unit.</summary>
/// <param name="Price">Gold for a full squad.</param>
/// <param name="Figures">Squad size at full strength.</param>
/// <param name="Health">Health of one figure.</param>
/// <param name="Armour">Each point adds 1% effective health.</param>
/// <param name="Speed">Battle speed in milli-tiles per second.</param>
/// <param name="Radius">Body radius in milli-tiles.</param>
/// <param name="March">Movement points per turn on the world map.</param>
/// <param name="StrongAgainst">Roles this unit has an advantage over.</param>
/// <param name="Glyph">One or two letters that stand for the unit in reports.</param>
/// <param name="Charge">Null for everyone who cannot ride others down.</param>
/// <param name="Braces">Whether it stops a charge with spears when it stands ready.</param>
/// <param name="Conventional">Whether every faction has it, in the version of each of its races.</param>
/// <param name="Follows">Which factions have it otherwise. Null for those who follow nobody.</param>
/// <param name="Building">Id of the <see cref="BuildingDef"/> that has to stand before anyone can recruit it. Null if there is none.</param>
/// <param name="Mana">Strength for spells. Whoever has any knows those of their faith.</param>
/// <param name="Stealthy">Whether others do not notice the squad in an army. An army of nobody else is only seen from two tiles away.</param>
/// <param name="Needs">Goods that a squad needs every turn, whatever its level.</param>
/// <param name="District">For heroes only: any building of this district lets them join, the way a guild unlocks its hero.</param>
/// <param name="Avoidance">Chance to parry or dodge a blow or a shot that would land, in basis points.</param>
/// <param name="Mass">
/// Weight of one figure with all that it carries, in kilograms, and that of its mount for a rider. Every unit in a content
/// file has one. Without any, a figure has no force and little poise.
/// </param>
/// <param name="WorstStagger">The worst that the force of a hit can do to it. Whoever is immune to more is spared it.</param>
/// <param name="TakesFollower">Whether recruiting a squad takes one follower from the place, however many figures it has. Creatures that come by magic take none.</param>
/// <param name="Defence">
/// What makes a figure take less damage from weapons because of what it is, above all a large creature. Each point that the
/// offence of a weapon does not go through adds 1% effective health against it. Spells do not care.
/// </param>
/// <param name="Mercenary">Whether it travels the world in bands of mercenaries, whom every player can hire, whatever faction they follow.</param>
/// <param name="Crash">Null for everybody who cannot crash through a crowd.</param>
/// <param name="Look">How it is drawn until it has art. Null for something that fits its role.</param>
/// <param name="Arms">What it can do with weapons. Null for everybody who only has what belongs to them.</param>
/// <param name="CriticalChance">Chance that a blow or a shot that lands does several times its damage, in basis points. Null for the usual one in the rules.</param>
/// <param name="Breath">Null for everybody who breathes nothing but air.</param>
/// <param name="Elite">
/// Whether it is one of the few and dear squads that come on top of the ordinary troops. What troops are usually like is a question about the
/// others, and nobody is sent out as a guard like that.
/// </param>
/// <param name="Replaces">
/// Id of the unit whose place it takes for everybody whom it follows. They cannot recruit that one then. Null for everybody who comes on top.
/// See <see cref="GameContent.RecruitsOf"/>.
/// </param>
/// <param name="Guild">
/// For a champion who comes without a guild, like those who lead a side from the start: id of the <see cref="DistrictDef"/> of the guild
/// whose school teaches them, see <see cref="SchoolDistrict"/>. Null if none does.
/// </param>
public sealed record UnitDef(
    string Id,
    string Name,
    UnitRole Role,
    int Price,
    int Figures,
    int Health,
    int Armour,
    MeleeDef Melee,
    RangedDef? Ranged,
    int Speed,
    int Radius,
    int March,
    IReadOnlyList<UnitRole> StrongAgainst,
    string Glyph,
    ChargeDef? Charge = null,
    bool Braces = false,
    bool Conventional = false,
    IReadOnlyList<AllegianceDef>? Follows = null,
    string? Building = null,
    int Mana = 0,
    bool Stealthy = false,
    Goods Needs = default,
    string? District = null,
    int Avoidance = 0,
    int Mass = 0,
    Stagger WorstStagger = Stagger.Flung,
    bool TakesFollower = true,
    int Defence = 0,
    bool Mercenary = false,
    CrashDef? Crash = null,
    LookDef? Look = null,
    ArmsDef? Arms = null,
    int? CriticalChance = null,
    BreathDef? Breath = null,
    bool Elite = false,
    string? Replaces = null,
    string? Guild = null)
{
    public const int MaximumFigures = 8;

    /// <summary>Id of the district in whose school a champion studies: that of the guild that they come with, or else of the one that takes them in.</summary>
    public string? SchoolDistrict => District ?? Guild;

    /// <summary>The race whose version of a conventional type it is. Null for everyone else.</summary>
    public string? Race { get; internal init; }

    /// <summary>The id of the conventional type whose version it is, which can be its own. Null together with <see cref="Race"/>.</summary>
    public string? Type { get; internal init; }

    /// <summary>Which form of its race it is, see <see cref="RaceTypeDef.Form"/>. Null for the usual version and for everyone else.</summary>
    public string? Form { get; internal init; }

    /// <summary>What its people are called if they have another name than their race, see <see cref="RaceTypeDef.People"/>.</summary>
    public string? People { get; internal init; }

    /// <summary>
    /// How much of its armour the version of a race has by nature, see <see cref="RaceTraits.NaturalArmour"/>. It is a part of
    /// <see cref="Armour"/> already and only there to tell about it, so no rule asks for it.
    /// </summary>
    public int NaturalArmour { get; internal init; }

    /// <summary>
    /// What the people of its race resist by nature, see <see cref="RaceDef.Resistance"/>. Null for everybody else. What a squad resists
    /// in the end is told by <see cref="GameContent.ResistanceOf(FactionDef?, UnitDef, Kit?)"/>.
    /// </summary>
    public IReadOnlyDictionary<string, int>? Resistance { get; internal init; }

    /// <summary>
    /// What its race carries in it of the faith that it fights for, see <see cref="RaceDef.Gift"/>. Null for everybody else. What the
    /// weapons of a squad do in the end is told by <see cref="GameContent.MagicOf"/>.
    /// </summary>
    public GiftDef? Gift { get; internal init; }

    /// <summary>
    /// How much of the experience that others would keep a squad keeps because of its race, in basis points, see <see cref="RaceDef.Learning"/>.
    /// Everybody without a race keeps all of it.
    /// </summary>
    public int Learning { get; internal init; } = FixedMath.Whole;

    /// <summary>How a squad of it holds its weapons: as its faction has chosen, or behind shields if it fights for nobody.</summary>
    /// <param name="owner">Null for nobody.</param>
    /// <param name="kit">What the squad carries instead of the usual things, or null.</param>
    /// <returns>Null for everybody who has no choice.</returns>
    public Grip? GripFor(FactionDef? owner, Kit? kit = null) => Arms is { Hands: true } ? kit?.Grip ?? owner?.Grip ?? Grip.Shield : null;

    /// <summary>Whether it follows a faction. The troops of a race follow nobody: <see cref="GameContent.RecruitsOf"/> knows who has them.</summary>
    public bool IsFor(FactionDef faction) => Follows?.Any(allegiance => allegiance.Fits(faction)) == true;

    /// <summary>
    /// Whether they are the same in every fight, so that only names, looks and how fast they learn tell the two apart. Two entries of a
    /// pack can each write the same resistance or the same blows, and nothing written down is the same as nothing at all.
    /// </summary>
    public bool FightsLike(UnitDef other)
    {
        UnitDef same = this with
        {
            Id = other.Id,
            Name = other.Name,
            Type = other.Type,
            Form = other.Form,
            People = other.People,
            Look = other.Look,
            Learning = other.Learning,
            Resistance = other.Resistance,
            Gift = other.Gift,
            Melee = Melee with { Blows = other.Melee.Blows },
        };
        return same == other && (Melee.Blows ?? []).SequenceEqual(other.Melee.Blows ?? []) && (Gift ?? GiftDef.None) == (other.Gift ?? GiftDef.None)
            && (Resistance?.Keys ?? []).Union(other.Resistance?.Keys ?? []).All(element => ResistanceTo(element) == other.ResistanceTo(element));
    }

    private int ResistanceTo(string element) => Resistance?.GetValueOrDefault(element) ?? 0;
}
