using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <summary>What somebody does in a battle, as far as pictures show it.</summary>
public enum SpriteAction
{
    Idle,
    Walk,
    Run,

    /// <summary>A blow. With several of them, somebody strikes in turn with each.</summary>
    Attack,
    Shoot,
    Cast,

    /// <summary>Wards off a blow.</summary>
    Block,

    /// <summary>A push that keeps nobody from anything.</summary>
    Flinch,

    /// <summary>Reels, and can do nothing.</summary>
    Stagger,

    /// <summary>In the air, on the way to the ground.</summary>
    Thrown,

    /// <summary>Hits the ground.</summary>
    Land,
    Lie,
    Rise,
    Die,

    /// <summary>What flies when somebody shoots or throws, and not the one who does.</summary>
    Shot,

    /// <summary>Draws breath and breathes at everybody in front, see <see cref="BreathDef"/>.</summary>
    Breathe,
}

/// <summary>A picture with all frames of a motion side by side in rows, as seen from one direction.</summary>
/// <param name="File">A .png file, or a .dds file that was made of one, from the folder of the pack. Once loaded, it is a whole path.</param>
/// <param name="Width">Of one frame, in pixels.</param>
/// <param name="Columns">How many frames each row has. Only the last one may have fewer.</param>
/// <param name="X">
/// Where somebody stands on the ground, in pixels from the upper left corner of every frame. For a <see cref="SpriteAction.Shot"/>, what
/// follows its path.
/// </param>
/// <param name="From">
/// The place on the body from which something comes, in pixels to the right of X and below Y, so whatever is above the ground is below
/// zero. For <see cref="SpriteAction.Shoot"/> one point, where the shot leaves the hand. For <see cref="SpriteAction.Breathe"/> the
/// mouth: one point, or one for every frame in which the breath comes. Null if these pictures do not say it.
/// </param>
public sealed record SpriteSheet(string File, int Width, int Height, int Columns, int X, int Y, IReadOnlyList<IReadOnlyList<int>>? From = null)
{
    /// <summary>How many rows the frames of the motion fill. Whoever loads a pack counts them, and no file says it.</summary>
    public int Rows { get; init; }
}

/// <param name="Views">Eight of them. The first looks or flies along the x-axis of the ground, down to the right, and every other one an eighth of a turn further clockwise.</param>
/// <param name="Contact">The frame in which a blow strikes, a shot leaves, a spell works, a breath begins to hurt or a body hits the ground.</param>
/// <param name="Stride">How far one round of walking or running goes, in thousandths of a tile of the battlefield.</param>
/// <param name="Until">Only for <see cref="SpriteAction.Breathe"/>: the last frame in which the breath still hurts. Null for the last one of all.</param>
/// <param name="Blow">
/// Only for <see cref="SpriteAction.Attack"/>: the <see cref="BlowDef.Name"/> of the only blow that this shows. Null for all blows that
/// have no motion of their own.
/// </param>
public sealed record SpriteMotion(SpriteAction Action, int Frames, IReadOnlyList<SpriteSheet> Views, int Contact = 0, int Stride = 0, int? Until = null, string? Blow = null)
{
    /// <summary>The last frame in which a breath hurts.</summary>
    public int LastOfBreath() => Until ?? Frames - 1;
}

/// <summary>Pictures of a unit in battles, instead of the figure that its <see cref="LookDef"/> describes. No rule asks for them.</summary>
/// <param name="Unit">Id of a <see cref="UnitDef"/>, or of the version of one that a race has. That can be a captain, too, see <see cref="GameContent.ShownAs"/>.</param>
/// <param name="Scale">How many pixels there are to a point of the view. A tile of the battlefield is 96 points wide and 48 high.</param>
/// <param name="Dyed">Whether everything that is clearly blue takes the colour of the side.</param>
/// <param name="Culture">Id of the <see cref="CultureDef"/> whose people look like that, or null for everybody who has no pictures of their own.</param>
/// <param name="Grip">Whether they are for those with a shield or for those who fight with both hands. Null for both.</param>
/// <param name="Weapon">What those carry whom they show, for blows, shots or throws. Null for any weapon.</param>
/// <param name="Armour">Only for squads whose armour is made at least so many steps better than plain armour. Null for everybody.</param>
/// <param name="FigureOnly">Whether this shows no unit, but a mount that only the <paramref name="Riderless"/> of others name. It only walks.</param>
/// <param name="Riderless">What shows a rider and their mount once they are parted. Null if the two always fall together.</param>
/// <param name="Lord">Only for the lord of a player, and never for anybody else.</param>
/// <param name="Portrait">Shows them large. Without it, the panel that does so enlarges how they stand in a battle.</param>
public sealed record SpriteDef(
    string Unit, int FramesPerSecond, int Scale, IReadOnlyList<SpriteMotion> Motions, bool Dyed = true, string? Culture = null, Grip? Grip = null, WeaponShape? Weapon = null,
    int? Armour = null, bool FigureOnly = false, RiderlessDef? Riderless = null, bool Lord = false, PortraitDef? Portrait = null);

/// <summary>
/// Somebody seen from the front and much larger than in a battle, breathing, for the panel that says all about them. The camera may stand
/// lower than that of a battle, so whoever shows it only counts on where the feet are.
/// </summary>
/// <param name="File">As in a <see cref="SpriteSheet"/>, and so are the next five.</param>
/// <param name="Frames">They go round without an end.</param>
/// <param name="FramesPerSecond">Those of the motions do not count here.</param>
/// <param name="Scale">How many pixels there are to a point of the view. A grown human is 88 points high.</param>
public sealed record PortraitDef(string File, int Width, int Height, int Columns, int X, int Y, int Frames, int FramesPerSecond, int Scale)
{
    public SpriteSheet Sheet() => new(File, Width, Height, Columns, X, Y) { Rows = (Frames + Columns - 1) / Columns };
}

/// <summary>
/// The pictures of a mount that has lost its rider, and of the rider who falls from it. Both are ids of a <see cref="SpriteDef"/> that
/// is for no particular way to fight, no particular weapon, no better armour and not for lords alone.
/// </summary>
/// <param name="Mount">Who walks.</param>
/// <param name="Rider">Who dies on foot. If the rider had better armour on or was a lord, they do and are too, as far as there are pictures of it.</param>
public sealed record RiderlessDef(string Mount, string Rider);

/// <summary>Whom the pictures of a <see cref="SpriteDef"/> show. Nobody asks for what is null.</summary>
/// <param name="Lord">Whether they are only for lords. Others are for everybody, and lords are among them.</param>
public readonly record struct SpriteKey(string Unit, string? Culture = null, Grip? Grip = null, WeaponShape? Weapon = null, int? Armour = null, bool Lord = false)
{
    public static SpriteKey Of(SpriteDef sprites) => new(sprites.Unit, sprites.Culture, sprites.Grip, sprites.Weapon, sprites.Armour, sprites.Lord);
}

/// <summary>The pictures that show somebody.</summary>
/// <param name="Width">How much wider than in the pictures they are, in basis points. Whoever has pictures of their own is exactly like them.</param>
/// <param name="Height">How much higher.</param>
/// <param name="Shot">
/// Whose pictures show what they shoot or throw. Mostly it is the same record, or else another one of the same unit that fits them, too.
/// Null if the game draws it.
/// </param>
/// <param name="Hand">In the same way, whose pictures say where a shot leaves. Null if it leaves where the game has it for everybody.</param>
public readonly record struct UnitPictures(SpriteDef Sprites, int Width = FixedMath.Whole, int Height = FixedMath.Whole, SpriteDef? Shot = null, SpriteDef? Hand = null);
