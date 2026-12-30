using Covenant.Core.Numerics;
using Covenant.Core.World;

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
/// <param name="Build">The parts of its houses. Null for the usual ones of their kind.</param>
/// <param name="Dress">What its people wear. Null for what everybody wears.</param>
/// <param name="Sides">What is different under some faiths, see <see cref="GameContent.StyleOf(string, string?)"/>. Null for nothing.</param>
/// <param name="Pictures">Whether its conventional troops and captains show the pictures that were made for everybody when there are none for this culture.</param>
/// <param name="Land">Colours as RRGGBB, by the ids of terrains, that the land around its homes has instead of the usual ones. Null for none. See <see cref="Homelands"/>.</param>
/// <param name="Later">Whether nobody can begin with it yet, see <see cref="GameContent.OpenCultures"/>. Games that run with it go on as before.</param>
/// <param name="StartingRaces">Families offered in new games, in order. Null opens every family in Races. Saved games keep the full roster.</param>
public sealed record CultureDef(
    string Id, string Name, IReadOnlyList<string> Races, HouseShape Houses = HouseShape.Gabled, IReadOnlyList<CustomDef>? Customs = null, ShieldShape? Shield = null,
    BuildDef? Build = null, DressDef? Dress = null, IReadOnlyList<SideDef>? Sides = null, PictureUse Pictures = PictureUse.Any,
    IReadOnlyDictionary<string, string>? Land = null, bool Later = false, IReadOnlyList<string>? StartingRaces = null);

/// <summary>Something that a culture changes in battle about its conventional troops. See <see cref="GameContent.ChangesOf"/>.</summary>
/// <param name="Role">Whom it concerns: infantry, riders or those who shoot on foot. Null for all of them.</param>
public sealed record CustomDef(SquadChange Change, UnitRole? Role = null);

/// <summary>
/// People who carry the elements of their faith in them, so that whatever they strike or shoot with does a little damage of these
/// elements as well, without any enchantment. It is the faith of the faction that they fight for, so whoever serves nobody has
/// nothing of it.
/// </summary>
/// <param name="Attack">
/// The share of extra damage of each element of the faith, in basis points. A pure faith has its element twice, so it counts twice.
/// See <see cref="GameContent.MagicOf"/>.
/// </param>
/// <param name="Worth">How much stronger it makes a squad on the map, in basis points of its worth. Prices do not contain it.</param>
public sealed record GiftDef(int Attack, int Worth)
{
    public const int MostAttack = FixedMath.Whole / 5;
    public const int MostWorth = FixedMath.Whole / 2;

    /// <summary>What it comes to if somebody has none.</summary>
    internal static GiftDef None { get; } = new(0, 0);
}

/// <param name="Traits">What sets its troops apart from those in the unit files. Null for the one race that has exactly those.</param>
/// <param name="Deeper">
/// What a faction that has picked it twice changes in battle about its troops of this race, and then, instead of that, what one
/// changes that has picked it three times. Null if further picks change nothing.
/// </param>
/// <param name="Weapons">Null if its people can use all that the units have.</param>
/// <param name="Branch">Null for a race of its own, like most. The others stand in for one of those under some faiths or in some cultures.</param>
/// <param name="Types">What single types of its troops have instead of the general traits. Null if there are none.</param>
/// <param name="Kinds">What its people are like under single faiths. Null if they are the same everywhere.</param>
/// <param name="Resistance">
/// What its people resist whatever their faith is, element by element, in basis points. It comes from their body, so they have it
/// also where they serve nobody. Null for nothing. See <see cref="GameContent.ResistanceOf(FactionDef?, UnitDef, Kit?)"/>.
/// </param>
/// <param name="Gift">Null for a race whose weapons do no damage of an element by nature, like most.</param>
/// <param name="Learning">
/// How much of the experience that others would keep its squads keep, in basis points. What they miss goes to nobody. Lords and
/// other champions learn at their own pace, whoever leads them.
/// </param>
/// <param name="Joined">
/// The race that this one has joined. Then it is no longer there, and this record only says whom everybody belongs to now who has it in a
/// saved game, on a map or in a choice from before. See <see cref="GameContent.JoinedRaces"/>. Null for every race that there is.
/// </param>
/// <param name="Pictures">Whether its versions of a type, and the captains of those whom it leads, borrow pictures when they have none, see <see cref="GameContent.PicturesOf"/>.</param>
public sealed record RaceDef(
    string Id, string Name, RaceTraits? Traits = null, IReadOnlyList<SquadChange>? Deeper = null, RaceWeapons? Weapons = null, BranchDef? Branch = null,
    IReadOnlyList<RaceTypeDef>? Types = null, IReadOnlyList<KindDef>? Kinds = null, IReadOnlyDictionary<string, int>? Resistance = null,
    GiftDef? Gift = null, int Learning = FixedMath.Whole, string? Joined = null, PictureUse Pictures = PictureUse.Any)
{
    /// <summary>More than this nobody resists of a single element by nature.</summary>
    public const int MostResistance = FixedMath.Whole / 2;

    /// <summary>However slowly somebody learns, they keep at least half of what others would.</summary>
    public const int LeastLearning = FixedMath.Whole / 2;

    public string Adjective => Traits?.Adjective ?? Name;

    /// <summary>The usual version of a conventional type that this race has. Factions can have a form of it instead.</summary>
    public UnitDef VersionOf(UnitDef type) => VersionOf(type, form: null);

    /// <param name="form">One of <see cref="FormsOf"/>, or null for the usual version.</param>
    public UnitDef VersionOf(UnitDef type, RaceTypeDef? form) => (TraitsFor(type, form) is not { } traits ? type with { Race = Id, Type = type.Id, Look = LookOf(type) } : type with
    {
        Id = VersionOf(type.Id, form?.Form),
        Name = $"{traits.Adjective} {type.Name}",
        Race = Id,
        Type = type.Id,
        Form = form?.Form,
        People = form?.People ?? OwnOf(type)?.People,
        Figures = form?.Figures ?? OwnOf(type)?.Figures ?? type.Figures,
        Health = FixedMath.ApplyBasisPoints(type.Health, traits.Health),
        Armour = FixedMath.ApplyBasisPoints(type.Armour, traits.Armour) + traits.NaturalArmour,
        NaturalArmour = traits.NaturalArmour,
        Melee = type.Melee with
        {
            Attack = FixedMath.ApplyBasisPoints(type.Melee.Attack, traits.Blow),
            IntervalMs = FixedMath.ApplyBasisPoints(type.Melee.IntervalMs, traits.Interval),
            Reach = FixedMath.ApplyBasisPoints(type.Melee.Reach, traits.Reach),
        },
        Ranged = type.Ranged is not { } ranged ? null : ranged with
        {
            Attack = FixedMath.ApplyBasisPoints(ranged.Attack, traits.Shot),
            Range = FixedMath.ApplyBasisPoints(ranged.Range, traits.Range),
            Accuracy = Math.Min(FixedMath.Whole, FixedMath.ApplyBasisPoints(ranged.Accuracy, traits.Accuracy)),
        },
        Speed = FixedMath.ApplyBasisPoints(type.Speed, traits.Speed),
        Radius = FixedMath.ApplyBasisPoints(type.Radius, traits.Radius),
        Mass = FixedMath.ApplyBasisPoints(type.Mass, traits.Mass),
        March = FixedMath.ApplyBasisPoints(type.March, traits.March),
        Charge = type.Charge is not { } charge ? null : charge with { Impact = FixedMath.ApplyBasisPoints(charge.Impact, traits.Impact) },
        Look = MountOf(LookOf(type, traits, kind: null), form?.MountFalls ?? OwnOf(type)?.MountFalls),
    }) with
    {
        Resistance = form?.Resistance ?? OwnOf(type)?.Resistance ?? Resistance,
        Gift = form?.Gift ?? OwnOf(type)?.Gift ?? Gift,
        Learning = form?.Learning ?? OwnOf(type)?.Learning ?? Learning,
    };

    /// <summary>The same look, but for what becomes of the mount of a dead rider if somebody says that.</summary>
    private static LookDef MountOf(LookDef look, bool? falls) => falls is { } own ? look with { MountFalls = own } : look;

    /// <summary>
    /// The id of the usual version of a type. Whoever wants to know whom a faction has asks
    /// <see cref="GameContent.VersionOf(string, string, FactionDef)"/>.
    /// </summary>
    public string VersionOf(string type) => VersionOf(type, form: null);

    /// <param name="form">The name of a form, or null for the usual version.</param>
    public string VersionOf(string type, string? form) => Traits is null ? type : $"{Id}-{type[(type.IndexOf(':') + 1)..]}{(form is null ? string.Empty : $"-{form}")}";

    /// <summary>The forms that this race has of a type beside its usual version. The first one that fits a faction counts.</summary>
    public IEnumerable<RaceTypeDef> FormsOf(string type) => (Types ?? []).Where(own => own.Form is not null && own.IsAbout(type));

    /// <summary>
    /// What somebody of this race looks like. It holds for those as well who are no better or worse in it, like the lord of
    /// its people.
    /// </summary>
    /// <param name="kind">Which of its people they are. Null for no particular ones.</param>
    public LookDef LookOf(UnitDef unit, KindDef? kind = null) => LookOf(unit, TraitsFor(unit), kind);

    private LookDef LookOf(UnitDef unit, RaceTraits? own, KindDef? kind)
    {
        LookDef look = unit.Look ?? LookDef.Of(unit.Role);
        look = Weapons?.Arm(look, unit.Arms) ?? look;
        if (own is not { } traits)
        {
            return Colored(own, look, kind);
        }

        FeaturesDef? features = traits.Features;
        look = look with
        {
            Size = FixedMath.ApplyBasisPoints(look.Size, traits.Size),
            Girth = FixedMath.ApplyBasisPoints(look.Girth, traits.Girth),
            Mane = look.Mane || (features?.Beard ?? traits.Beard),
            Skin = look.Skin == LookDef.UsualSkin ? SkinOf(own) : look.Skin,
            Hair = look.Hair == LookDef.UsualHair ? HairOf(own) : look.Hair,
            Ears = look.Ears || (features?.Ears ?? traits.Ears),
            LongHair = look.LongHair || (features?.LongHair ?? traits.LongHair),
        };
        return Colored(own, features?.On(look) ?? look, kind);
    }

    /// <summary>The same look in the colours of one kind of its people. Whoever has a colour of their own keeps it.</summary>
    /// <param name="unit">One of its versions of a type, or somebody else of this race.</param>
    /// <param name="look">What they usually look like.</param>
    public LookDef Colored(UnitDef unit, LookDef look, KindDef? kind) => Colored(OwnTraitsOf(unit), look, kind);

    private static LookDef Colored(RaceTraits? own, LookDef look, KindDef? kind) => kind is null ? look : look with
    {
        Skin = look.Skin == SkinOf(own) ? kind.Skin ?? look.Skin : look.Skin,
        Hair = look.Hair == HairOf(own) ? kind.Hair ?? look.Hair : look.Hair,
    };

    private static string SkinOf(RaceTraits? own) => own?.Features?.Skin ?? own?.Skin ?? LookDef.UsualSkin;

    private static string HairOf(RaceTraits? own) => own?.Features?.Hair ?? own?.Hair ?? LookDef.UsualHair;

    /// <summary>The traits that somebody was made from: those of the usual version of their type or of a form, or the general ones.</summary>
    private RaceTraits? OwnTraitsOf(UnitDef unit)
    {
        if (Types is null || unit.Type is not { } type)
        {
            return Traits;
        }

        RaceTraits? usual = With(Traits, Types.FirstOrDefault(own => own.Form is null && own.IsAbout(type)));
        return unit.Form is not { } form ? usual : With(usual, Types.FirstOrDefault(own => own.Form == form && own.IsAbout(type)));
    }

    private RaceTypeDef? OwnOf(UnitDef type) => Types?.FirstOrDefault(own => own.Form is null && own.IsAbout(type.Id));

    /// <summary>The general traits, but for whatever this type has of its own. Null for the race that has none.</summary>
    /// <param name="type">As it is in the unit files.</param>
    public RaceTraits? TraitsFor(UnitDef type) => TraitsFor(type, form: null);

    /// <param name="form">One of <see cref="FormsOf"/>, which has all that it does not say from the usual version. Null for that one.</param>
    public RaceTraits? TraitsFor(UnitDef type, RaceTypeDef? form) => With(With(Traits, OwnOf(type)), form);

    private static RaceTraits? With(RaceTraits? general, RaceTypeDef? type) => general is not { } traits || type is not { } own ? general : traits with
    {
        Adjective = own.Adjective ?? traits.Adjective,
        Health = own.Health ?? traits.Health,
        Blow = own.Blow ?? traits.Blow,
        Interval = own.Interval ?? traits.Interval,
        Shot = own.Shot ?? traits.Shot,
        Range = own.Range ?? traits.Range,
        Accuracy = own.Accuracy ?? traits.Accuracy,
        Mass = own.Mass ?? traits.Mass,
        Speed = own.Speed ?? traits.Speed,
        Radius = own.Radius ?? traits.Radius,
        Reach = own.Reach ?? traits.Reach,
        Size = own.Size ?? traits.Size,
        Girth = own.Girth ?? traits.Girth,
        March = own.March ?? traits.March,
        Armour = own.Armour ?? traits.Armour,
        Impact = own.Impact ?? traits.Impact,
        NaturalArmour = own.NaturalArmour ?? traits.NaturalArmour,
        Features = own.Features?.Over(traits.Features) ?? traits.Features,
    };
}

/// <summary>
/// How the conventional troops of a race differ, in basis points of the usual numbers. At the same price they are about as
/// strong as those of every other race. Nothing here changes defence or offence: they are the same for all. In the open set armour
/// is, too.
/// </summary>
/// <param name="Adjective">Goes in front of the name of a unit.</param>
/// <param name="Blow">Damage of one hit in melee.</param>
/// <param name="Interval">Time between two hits in melee.</param>
/// <param name="Shot">Damage of one shot.</param>
/// <param name="Size">Height of its placeholder figures. Like everything that follows it up to the skin it changes only how they are drawn.</param>
/// <param name="Hair">As RRGGBB, for everybody without a colour of their own. Null if it is the usual one.</param>
/// <param name="Ears">See <see cref="LookDef.Ears"/>, like the next one.</param>
/// <param name="Skin">In the same way as the hair.</param>
/// <param name="Mass">Weight of a figure, and so the force of its blows and how firmly it stands.</param>
/// <param name="Radius">How much room a figure takes.</param>
/// <param name="Reach">How far its blows reach. Shots have their own range.</param>
/// <param name="March">How far a squad goes in a turn on the world map.</param>
/// <param name="Armour">What they wear. A type without any still has none.</param>
/// <param name="Impact">Damage of a charge. It says nothing about those who do not ride others down.</param>
/// <param name="NaturalArmour">
/// The only number here that is no share: points of armour that everybody has by nature, on top of what they wear. In battle both
/// are one armour.
/// </param>
/// <param name="Features">What sets their bodies apart. It comes before the beard, the hair, the ears and the skin that stand here.</param>
public sealed record RaceTraits(
    string Adjective, int Health, int Blow, int Interval, int Shot, int Range, int Accuracy, int Size = FixedMath.Whole, int Girth = FixedMath.Whole, bool Beard = false,
    string? Hair = null, bool Ears = false, bool LongHair = false, string? Skin = null, int Mass = FixedMath.Whole, int Speed = FixedMath.Whole, int Radius = FixedMath.Whole,
    int Reach = FixedMath.Whole, int March = FixedMath.Whole, int Armour = FixedMath.Whole, int Impact = FixedMath.Whole, int NaturalArmour = 0,
    FeaturesDef? Features = null)
{
    /// <summary>More than this nobody has by nature. The rest up to <see cref="Balance.Combat.MostArmour"/> is for what they wear and find.</summary>
    public const int MostNaturalArmour = 50;
}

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
