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
}

/// <summary>
/// How the placeholder figure of a unit is drawn until it has art. No rule ever asks for it. Colours are RRGGBB.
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
    bool LongHair = false)
{
    public const string UsualSkin = "d8a47f";
    public const string UsualHair = "4a3526";

    /// <summary>How well the best of its things are made, see <see cref="GameContent.BestOf"/>. No unit is born with better ones, so files cannot say it.</summary>
    [JsonIgnore]
    public int Craft { get; init; }

    /// <summary>How often they are consecrated, see <see cref="Kit.Blessing"/>.</summary>
    [JsonIgnore]
    public int Blessing { get; init; }

    /// <summary>The colour of the element that consecrated weapons shine in, or null if they do not.</summary>
    [JsonIgnore]
    public string? Glow { get; init; }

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
