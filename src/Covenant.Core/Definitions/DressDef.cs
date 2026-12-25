namespace Covenant.Core.Definitions;

/// <summary>What stands on a head. Whoever wears none of it shows their hair.</summary>
public enum HeadTop
{
    None,

    /// <summary>Close to the head.</summary>
    Round,

    /// <summary>It runs to a point.</summary>
    Point,

    /// <summary>A cylinder.</summary>
    Flat,

    /// <summary>Round, with a comb from front to back.</summary>
    Comb,

    /// <summary>Hair, with a fan of feathers.</summary>
    Fan,

    /// <summary>Hair, tied to a knot on top.</summary>
    Knot,

    /// <summary>Round, with two flat prongs in front.</summary>
    Horns,

    /// <summary>The head of an animal over the own one, with two ears and a snout.</summary>
    Beast,
}

/// <summary>What goes around a head.</summary>
public enum HeadRim
{
    None,

    /// <summary>A thick band.</summary>
    Narrow,

    /// <summary>A brim like a plate.</summary>
    Wide,

    /// <summary>Down over the neck and the ears.</summary>
    Neck,

    /// <summary>It covers the face but for a slit.</summary>
    Face,
}

/// <summary>A cap or a helmet, put together from two parts. Colours are RRGGBB.</summary>
/// <param name="Height">How high a point, a cylinder or a fan rises, in basis points of the highest one.</param>
/// <param name="Color">Null for the second colour of the dress for a cap, and for its metal for a helmet.</param>
/// <param name="RimColor">Also of a comb and of prongs. Null for the same colour, a little darker.</param>
public sealed record HeadDef(HeadTop Top = HeadTop.None, HeadRim Rim = HeadRim.None, int Height = HeadDef.UsualHeight, string? Color = null, string? RimColor = null)
{
    public const int UsualHeight = 5000;
    public const int MostHeight = 12_000;
}

/// <summary>How the clothes of somebody are cut below the belt.</summary>
public enum CutShape
{
    /// <summary>To the hips, over trousers.</summary>
    Tunic,

    /// <summary>To the knee, with bare legs below.</summary>
    Skirt,

    /// <summary>Below the knee, open in front, with a hem.</summary>
    Coat,

    /// <summary>To the ankles, with a hem.</summary>
    Robe,

    /// <summary>A cloth around the hips. Whoever has no armour has a bare upper body but for a sash.</summary>
    Wrap,
}

/// <summary>What the conventional troops, the captains and the townspeople of a culture wear. No rule ever asks for it. Colours are RRGGBB.</summary>
/// <param name="Cap">On everybody who wears no helmet. Null for their hair.</param>
/// <param name="Helmet">On everybody else. Null for the usual one.</param>
/// <param name="Second">Of everything below the belt, and of caps. Null for a darker shade of the colour of their side. It never colours the torso.</param>
/// <param name="Metal">Of helmets and armour. Null for the usual one. Weapons have their own.</param>
public sealed record DressDef(HeadDef? Cap = null, HeadDef? Helmet = null, CutShape Cut = CutShape.Tunic, string? Second = null, string? Metal = null);

/// <summary>
/// What a culture looks like under some faiths. The first one that fits a faith wins. In files it only writes what is different, and
/// the loader fills in the rest from its culture.
/// </summary>
/// <param name="Elements">Ids of <see cref="ElementDef"/>. It fits every faith with one of them.</param>
/// <param name="Faiths">Ids of <see cref="FaithDef"/>. It fits these as well.</param>
public sealed record SideDef(
    IReadOnlyList<string>? Elements = null, IReadOnlyList<string>? Faiths = null, HouseShape Houses = HouseShape.Gabled, BuildDef? Build = null, DressDef? Dress = null,
    ShieldShape? Shield = null, IReadOnlyDictionary<string, string>? Land = null)
{
    public bool Fits(FaithDef faith) => Faiths?.Contains(faith.Id) == true || Elements?.Any(faith.Elements.Contains) == true;
}

/// <summary>Whose pictures somebody shows who has none of their own.</summary>
public enum PictureUse
{
    /// <summary>Those that were made for everybody.</summary>
    Any,

    /// <summary>None. The game draws them.</summary>
    Own,
}

/// <summary>
/// What sets the body of a race, or of one form of it, apart from others. Whatever is null is as the general traits or the unit files say.
/// What only fits somebody on foot or only a rider does not show on others, so one record is right for all types. Colours are RRGGBB.
/// </summary>
/// <param name="Horn">See <see cref="LookDef.Horn"/>. All others are fields of it, too.</param>
/// <param name="Beard">See <see cref="LookDef.Mane"/>.</param>
public sealed record FeaturesDef(
    bool? Horn = null, SnoutShape? Snout = null, bool? Tail = null, LegShape? Legs = null, WingShape? Wings = null, bool? Joined = null, bool? Beard = null, bool? Ears = null,
    bool? LongHair = null, string? Skin = null, string? Hair = null)
{
    /// <summary>These features, and those of somebody else wherever these say nothing.</summary>
    public FeaturesDef Over(FeaturesDef? others) => others is null ? this : new(
        Horn ?? others.Horn, Snout ?? others.Snout, Tail ?? others.Tail, Legs ?? others.Legs, Wings ?? others.Wings, Joined ?? others.Joined, Beard ?? others.Beard,
        Ears ?? others.Ears, LongHair ?? others.LongHair, Skin ?? others.Skin, Hair ?? others.Hair);

    /// <param name="look">Whose own signs come first.</param>
    public LookDef On(LookDef look)
    {
        bool walks = look is { Body: BodyShape.Person, Mount: null };
        return look with
        {
            Horn = look.Horn || Horn == true,
            Snout = look.Snout == SnoutShape.None ? Snout ?? SnoutShape.None : look.Snout,
            Tail = look.Tail || (walks && Tail == true),
            Legs = look.Legs == LegShape.None && walks ? Legs ?? LegShape.None : look.Legs,
            Wings = look.Wings == WingShape.None ? Wings ?? WingShape.None : look.Wings,
            Joined = look.Joined || (Joined == true && look.Mount == BodyShape.Horse),
        };
    }
}
