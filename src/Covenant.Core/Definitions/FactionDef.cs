using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <summary>
/// A force behind the faiths. Elements come in opposed pairs. Like everything that makes up a faction they
/// are data: no code may list them or assume how many there are.
/// </summary>
/// <param name="Look">How its spells look in battle.</param>
public sealed record ElementDef(string Id, string Name, string Opposes, string Color, SpellLook Look = SpellLook.Light);

/// <summary>How the game draws the spells of an element in battle, in the colour of that element. No rule reads this.</summary>
public enum SpellLook
{
    /// <summary>Wide light from the sky, and stars.</summary>
    Light,

    /// <summary>Jagged light that leaps from one to the next.</summary>
    Flashes,

    /// <summary>Lightning from the sky, and gusts of wind.</summary>
    Storm,

    /// <summary>Tongues of fire.</summary>
    Flames,

    /// <summary>Falling rocks, and dust.</summary>
    Stones,

    /// <summary>Spikes of ice, and snow.</summary>
    Ice,

    /// <summary>Dark smoke with a pale rim.</summary>
    Shadows,

    /// <summary>Thorns out of the ground, and leaves.</summary>
    Thorns,
}

/// <summary>What two elements mean together, in either order. The same element twice is a pure faith.</summary>
/// <param name="Text">What it is about, in a few words for whoever chooses it.</param>
/// <param name="Color">Colour of its factions as RRGGBB. Null for one that lies between those of its elements.</param>
/// <param name="StartingArmy">Null for a faith that starts like most others, see <see cref="GameRules.StartingArmy"/>.</param>
public sealed record FaithDef(string Id, string Name, IReadOnlyList<string> Elements, IReadOnlyList<SquadSpec>? StartingArmy = null, string Text = "", string? Color = null)
{
    public bool Joins(string one, string other) =>
        (Elements[0] == one && Elements[1] == other) || (Elements[0] == other && Elements[1] == one);
}

/// <summary>What the people of a captured town make of the faith of their ruler. It decides what recruits ask for, and nothing else.</summary>
public enum Attitude
{
    /// <summary>They have something in common and nothing against each other.</summary>
    Loyal,

    /// <summary>They have something in common, but also something against each other.</summary>
    Wary,

    /// <summary>They have nothing in common.</summary>
    Distant,

    /// <summary>Too much stands between them. Nobody joins.</summary>
    Hostile,
}

/// <param name="Races">Races that fit this culture.</param>
/// <param name="Houses">What its villages and towns look like.</param>
/// <param name="Customs">What it changes in battle, or null. More kinds of things that a culture changes can stand beside them.</param>
/// <param name="Shield">What the shields of its people look like. Null for those that the units have.</param>
public sealed record CultureDef(
    string Id, string Name, IReadOnlyList<string> Races, HouseShape Houses = HouseShape.Gabled, IReadOnlyList<CustomDef>? Customs = null, ShieldShape? Shield = null);

/// <summary>Something that a culture changes in battle about its conventional troops. See <see cref="GameContent.ChangesOf"/>.</summary>
/// <param name="Role">Whom it concerns: infantry, riders or those who shoot on foot. Null for all of them.</param>
public sealed record CustomDef(SquadChange Change, UnitRole? Role = null);

/// <param name="Traits">What sets its troops apart from those in the unit files. Null for the one race that has exactly those.</param>
/// <param name="Deeper">
/// What a faction that has picked it twice changes in battle about its troops of this race, and then, instead of that, what one
/// changes that has picked it three times. Null if further picks change nothing.
/// </param>
/// <param name="Weapons">Null if its people can use all that the units have.</param>
public sealed record RaceDef(string Id, string Name, RaceTraits? Traits = null, IReadOnlyList<SquadChange>? Deeper = null, RaceWeapons? Weapons = null)
{
    public string Adjective => Traits?.Adjective ?? Name;

    /// <summary>The version of a conventional type that this race has.</summary>
    public UnitDef VersionOf(UnitDef type) => Traits is not { } traits ? type with { Race = Id, Look = LookOf(type) } : type with
    {
        Id = VersionOf(type.Id),
        Name = $"{Adjective} {type.Name}",
        Race = Id,
        Health = FixedMath.ApplyBasisPoints(type.Health, traits.Health),
        Melee = type.Melee with
        {
            Attack = FixedMath.ApplyBasisPoints(type.Melee.Attack, traits.Blow),
            IntervalMs = FixedMath.ApplyBasisPoints(type.Melee.IntervalMs, traits.Interval),
        },
        Ranged = type.Ranged is not { } ranged ? null : ranged with
        {
            Attack = FixedMath.ApplyBasisPoints(ranged.Attack, traits.Shot),
            Range = FixedMath.ApplyBasisPoints(ranged.Range, traits.Range),
            Accuracy = Math.Min(FixedMath.Whole, FixedMath.ApplyBasisPoints(ranged.Accuracy, traits.Accuracy)),
        },
        Look = LookOf(type),
    };

    /// <summary>The id of that version.</summary>
    public string VersionOf(string type) => Traits is null ? type : $"{Id}-{type[(type.IndexOf(':') + 1)..]}";

    /// <summary>
    /// What somebody of this race looks like. It holds for those as well who are no better or worse in it, like the lord of
    /// its people.
    /// </summary>
    public LookDef LookOf(UnitDef unit)
    {
        LookDef look = unit.Look ?? LookDef.Of(unit.Role);
        look = Weapons?.Arm(look, unit.Arms) ?? look;
        return Traits is not { } traits ? look : look with
        {
            Size = FixedMath.ApplyBasisPoints(look.Size, traits.Size),
            Girth = FixedMath.ApplyBasisPoints(look.Girth, traits.Girth),
            Mane = look.Mane || traits.Beard,
            Hair = look.Hair == LookDef.UsualHair ? traits.Hair ?? look.Hair : look.Hair,
            Ears = look.Ears || traits.Ears,
            LongHair = look.LongHair || traits.LongHair,
        };
    }
}

/// <summary>
/// How the conventional troops of a race differ, in basis points of the usual numbers. At the same price they are about as
/// strong as those of every other race. Nothing here changes armour, defence or offence: they are the same for all.
/// </summary>
/// <param name="Adjective">Goes in front of the name of a unit.</param>
/// <param name="Blow">Damage of one hit in melee.</param>
/// <param name="Interval">Time between two hits in melee.</param>
/// <param name="Shot">Damage of one shot.</param>
/// <param name="Size">Height of its placeholder figures. Like everything that follows it changes only how they are drawn.</param>
/// <param name="Hair">As RRGGBB, for everybody without a colour of their own. Null if it is the usual one.</param>
/// <param name="Ears">See <see cref="LookDef.Ears"/>, like the last one.</param>
public sealed record RaceTraits(
    string Adjective, int Health, int Blow, int Interval, int Shot, int Range, int Accuracy, int Size = FixedMath.Whole, int Girth = FixedMath.Whole, bool Beard = false,
    string? Hair = null, bool Ears = false, bool LongHair = false);

/// <summary>Who a player is: a faith, a culture and three picks of a race. It never changes during a campaign.</summary>
/// <param name="Color">Colour on the map and in battles as RRGGBB.</param>
/// <param name="Races">
/// The picks in the order they were made, repeats included. Never sort them: the first one leads. It sets
/// the theme of the faction, even when the other two outnumber it.
/// </param>
/// <param name="Grip">How its infantry fights.</param>
public sealed record FactionDef(string Id, string Name, string Color, string Faith, string Culture, IReadOnlyList<string> Races, Grip Grip = Grip.Shield)
{
    public const int RacePicks = 3;

    public string LeadingRace => Races[0];

    /// <summary>How many different races there are among the picks.</summary>
    public int RaceCount => Races.Distinct(StringComparer.Ordinal).Count();

    public int PicksOf(string race) => Races.Count(pick => pick == race);

    /// <summary>
    /// Compares who somebody is. Name and colour do not count, and neither does the order of the second and third race. What they
    /// carry can be chosen anew for the same people.
    /// </summary>
    public bool IsSamePeopleAs(FactionDef other) =>
        Faith == other.Faith && Culture == other.Culture && LeadingRace == other.LeadingRace
            && Races.All(race => PicksOf(race) == other.PicksOf(race));
}
