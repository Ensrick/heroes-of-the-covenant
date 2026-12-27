using System.Text.Json.Serialization;
using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

public enum BodyShape
{
    /// <summary>On two legs, with two hands.</summary>
    Person,
    Horse,

    /// <summary>A dog or a wolf.</summary>
    Hound,

    /// <summary>A large cat.</summary>
    Cat,

    /// <summary>On two legs, with wings and a beak.</summary>
    Bird,

    /// <summary>On four legs, with a long neck and a long tail.</summary>
    Dragon,

    /// <summary>Long and in waves, with four small legs. It hangs in the air without wings.</summary>
    Serpent,
}

public enum WingShape
{
    None,
    Feathers,

    /// <summary>Of skin between long bones.</summary>
    Skin,
}

public enum SnoutShape
{
    None,
    Muzzle,
    Beak,
}

/// <summary>What somebody stands on instead of the legs of a person.</summary>
public enum LegShape
{
    None,

    /// <summary>Thick, in the colour of the hair, and ending in hooves.</summary>
    Hooves,

    /// <summary>No legs at all: the body tapers to a point and hangs above the ground.</summary>
    Smoke,
}

public enum WeaponShape
{
    None,
    Sword,
    Spear,

    /// <summary>A long spear for riders, lowered when they charge.</summary>
    Lance,
    Axe,
    Club,
    Dagger,
    Staff,
    Bow,
    Javelin,

    /// <summary>A heavy head of metal, with ribs.</summary>
    Mace,
    Hammer,
    Crossbow,

    /// <summary>A small axe for throwing.</summary>
    ThrowingAxe,
}

public enum ShieldShape
{
    None,
    Round,

    /// <summary>Straight above and pointed below.</summary>
    Tall,

    /// <summary>From the shoulder down to the knee, and round at both ends.</summary>
    Oval,

    /// <summary>As the tall one, with a stripe from top to bottom.</summary>
    Pointed,

    /// <summary>Round above, long and pointed below.</summary>
    Kite,

    /// <summary>Large and round, with a broad rim of metal.</summary>
    Rimmed,

    /// <summary>Small and round.</summary>
    Small,

    /// <summary>A tall rectangle of wood.</summary>
    Square,

    /// <summary>Round, with a fringe that hangs below.</summary>
    Fringed,
}

/// <summary>
/// How the placeholder figure of a unit is drawn until it has art. No rule ever asks for it, except for whether a rider's mount can be
/// seen to go on alone, which changes no number. Colours are RRGGBB.
/// </summary>
/// <param name="Weapon">What it fights with hand to hand.</param>
/// <param name="Shot">What it holds instead for as long as it shoots.</param>
/// <param name="Mount">What it rides.</param>
/// <param name="Size">Height, in basis points of a grown human or of an ordinary animal of its shape.</param>
/// <param name="Girth">Width, in the same way.</param>
/// <param name="Skin">Also the hide of an animal.</param>
/// <param name="Cloth">Null for the colour of its side.</param>
/// <param name="Hide">Colour of the mount.</param>
/// <param name="Hair">Also the beard.</param>
/// <param name="Helmet">Whether it wears one. Everyone else shows their hair.</param>
/// <param name="Armoured">Whether metal covers its shoulders, arms and legs, and the head of its mount.</param>
/// <param name="Horn">One on the forehead of an animal, two on the head or helmet of a person.</param>
/// <param name="Mane">Around the head of an animal. For a person it is a beard.</param>
/// <param name="Great">Whether its weapon is one of the large ones for both hands. Then it cannot have a shield.</param>
/// <param name="Ears">Whether a person has long pointed ears.</param>
/// <param name="LongHair">Whether the hair of a person falls over the shoulders, also from under a helmet.</param>
/// <param name="Wings">They are half raised at rest, and beat on the way.</param>
/// <param name="Tail">Of a person. Animals have one in any case.</param>
/// <param name="Legs">Of a person on foot.</param>
/// <param name="Joined">Whether a rider grows from the shoulders of the horse, which has no head of its own.</param>
/// <param name="MountFalls">
/// Whether the mount always falls together with its rider. It is not the same as <paramref name="Joined"/>, which is about how somebody
/// is drawn: pictures can show a rider who is one with a mount that this record does not draw like that, and some mounts live only
/// for as long as their rider does.
/// </param>
/// <param name="Shines">Whether its weapons always shine in the colour of the faith of whoever leads it, like those that an Enchanter has blessed.</param>
/// <param name="Plume">Whether a plume in the colour of its side sweeps backwards from the head or helmet of a person, on top of whatever its culture puts there.</param>
public sealed record LookDef(
    BodyShape Body = BodyShape.Person,
    WeaponShape Weapon = WeaponShape.None,
    WeaponShape Shot = WeaponShape.None,
    ShieldShape Shield = ShieldShape.None,
    BodyShape? Mount = null,
    int Size = FixedMath.Whole,
    int Girth = FixedMath.Whole,
    string Skin = LookDef.UsualSkin,
    string? Cloth = null,
    string Hide = "7a5a3c",
    string Hair = LookDef.UsualHair,
    bool Helmet = false,
    bool Armoured = false,
    bool Cape = false,
    bool Horn = false,
    bool Mane = false,
    bool Great = false,
    bool Ears = false,
    bool LongHair = false,
    WingShape Wings = WingShape.None,
    SnoutShape Snout = SnoutShape.None,
    bool Tail = false,
    LegShape Legs = LegShape.None,
    bool Joined = false,
    bool MountFalls = false,
    bool Shines = false,
    bool Plume = false)
{
    public const string UsualSkin = "d8a47f";
    public const string UsualHair = "4a3526";

    /// <summary>How well the best of its things are made, see <see cref="GameContent.BestOf"/>. No unit is born with better ones, so files cannot say it.</summary>
    [JsonIgnore]
    public int Craft { get; init; }

    /// <summary>How often those things are enchanted that are so the most, see <see cref="GameContent.MostEnchantedOf"/>.</summary>
    [JsonIgnore]
    public int Blessing { get; init; }

    /// <summary>The colour of the element that weapons shine in which are enchanted or always do that, or null for all others.</summary>
    [JsonIgnore]
    public string? Glow { get; init; }

    /// <summary>What it wears because of its culture, see <see cref="CultureDef.Dress"/>. Null for the clothes that everybody has.</summary>
    [JsonIgnore]
    public DressDef? Dress { get; init; }

    /// <summary>Whether it rides on somebody who can go on without it. Nothing is left of a rider who grows from the mount.</summary>
    [JsonIgnore]
    public bool LeavesMount => Mount is not null && !MountFalls && !Joined;

    /// <summary>What it wears on its head, or null for its hair or the usual helmet.</summary>
    [JsonIgnore]
    public HeadDef? Headgear => Helmet ? Dress?.Helmet : Dress?.Cap;

    /// <summary>For units of packs that say nothing about it.</summary>
    public static LookDef Of(UnitRole role) => role switch
    {
        UnitRole.Cavalry => new LookDef(Weapon: WeaponShape.Sword, Mount: BodyShape.Horse),
        UnitRole.Missile => new LookDef(Weapon: WeaponShape.Dagger, Shot: WeaponShape.Bow),
        UnitRole.Champion => new LookDef(Weapon: WeaponShape.Sword, Shield: ShieldShape.Round, Cape: true),
        UnitRole.Creature => new LookDef(BodyShape.Hound, Skin: "6b6660"),
        _ => new LookDef(Weapon: WeaponShape.Spear, Shield: ShieldShape.Round),
    };
}
