using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Who somebody is, for a picture of them.</summary>
/// <param name="Cloth">Colour of their side.</param>
/// <param name="Still">What a content pack shows instead of the figure that the game draws, if it has pictures of them.</param>
/// <param name="IsLeader">Whether the picture is larger and on the colour of their side, because it stands for all of it.</param>
public readonly record struct Person(LookDef Look, Color Cloth, Still? Still = null, bool IsLeader = false);

/// <summary>A small picture of a unit, as large as it is told to be, and never larger than others beside it would look.</summary>
/// <param name="largest">A grown human is this large in every picture that has the room.</param>
internal sealed partial class Portrait(Person person, float largest = 0.5f) : Control
{
    /// <summary>Between the figure and the edges.</summary>
    private const float Margin = 4;
    private readonly PortraitPainter _painter = new();

    public Person Person => person;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        // Spears are longer than whoever holds them.
        ClipContents = true;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public override void _Draw()
    {
        if (person.IsLeader)
        {
            // Dark enough that somebody who wears the same colour shows on it.
            Rect2 ground = new Rect2(Vector2.Zero, Size).Grow(-1);
            (Color top, Color bottom) = (person.Cloth.Darkened(0.5f), person.Cloth.Darkened(0.8f));
            DrawPolygon([ground.Position, new(ground.End.X, ground.Position.Y), ground.End, new(ground.Position.X, ground.End.Y)], [top, top, bottom, bottom]);
        }

        _painter.Paint(person, new Rect2(Vector2.Zero, Size).Grow(-Margin), largest);
        _painter.DrawOn(this);
    }
}

/// <summary>Draws a unit into a box, standing on its lower edge.</summary>
internal sealed class PortraitPainter
{
    /// <summary>It looks a little past whoever looks at it, so that its weapon and shield show.</summary>
    private const float Facing = 0.3f;

    /// <summary>Whoever has a shield or a great weapon turns so that it takes less room, and hides neither the body nor the face.</summary>
    private const float ShieldFacing = 0.5f;
    private const float GreatFacing = -0.25f;

    /// <summary>So much closer to the edge than people their shields and great weapons may come.</summary>
    private const float Spare = 3;

    /// <summary>Animals and riders are seen more from the side.</summary>
    private const float LongFacing = -0.2f;

    /// <summary>So much below the feet belongs to the picture, for the shadow.</summary>
    private const float Below = 8;

    /// <summary>How long a horse is, or any other animal of the usual size, in tiles.</summary>
    private const float Length = 1.3f;
    private readonly Brush _brush = new();
    private readonly FigureModel _figures;
    private readonly bool _fitsAll;
    private (Texture2D Texture, Rect2 Place)? _still;

    /// <param name="outline">See <see cref="FigureModel.Outline"/>.</param>
    /// <param name="fitsAll">Whether everybody is measured first. On a small card the end of a tail may be cut off, but not on a large picture.</param>
    public PortraitPainter(float outline = 1.6f, bool fitsAll = false)
    {
        _figures = new FigureModel(_brush) { Outline = outline };
        _fitsAll = fitsAll;
    }

    /// <summary>Whatever draws a still picture should use its smaller copies, because it is much larger than a card.</summary>
    public void DrawOn(CanvasItem item)
    {
        _brush.DrawOn(item);
        if (_still is { } still)
        {
            item.DrawTextureRect(still.Texture, still.Place, tile: false);
        }
    }

    /// <summary>For the test: what shows of whoever was drawn last.</summary>
    internal Rect2 Shown => _brush.BoundsOf((0, _brush.Mark));

    /// <param name="usual">Points of the screen for one of the view. Whoever does not fit into the box is drawn smaller.</param>
    /// <param name="breath">See <see cref="FigurePose.Breath"/>. A small picture holds its breath.</param>
    public void Paint(Person person, Rect2 box, float usual, float breath = 0)
    {
        LookDef look = person.Look;
        bool isLong = look.Mount is not null || look.Body != BodyShape.Person;
        float high = -Ground.ToView(0, 0, FigureModel.HeightOf(look)).Y;
        float wide = Ground.Unit * (isLong ? Length : 0.9f) * (look.Mount is null ? look.Size / 10000f : 1);
        bool hasShield = !isLong && look.Shield != ShieldShape.None;
        bool isGreat = !isLong && look.Great;
        FigurePose pose = new() { Facing = isLong ? LongFacing : hasShield ? ShieldFacing : isGreat && look.Weapon != WeaponShape.Spear ? GreatFacing : Facing, Shoots = look.Shot != WeaponShape.None, Folded = 1 };
        (float aside, float spare, float below) = (0, 0, Below);
        bool isWide = look.Wings != WingShape.None || look.Tail || look.Joined || look.Body is BodyShape.Bird or BodyShape.Dragon or BodyShape.Serpent;
        if (person.Still is null && (_fitsAll || hasShield || isGreat || isWide))
        {
            // They reach out at one side, so the middle of the picture is not where the feet are. Spears end high above the head. Wings
            // and long tails would not fit otherwise.
            _brush.Clear();
            _brush.Move(Vector2.Zero, 1);
            if (_fitsAll)
            {
                DrawShadow(isLong);
            }

            _figures.Draw(look, pose, Vector2.Zero, person.Cloth);
            Rect2 all = _brush.BoundsOf((0, _brush.Mark));
            (aside, wide, high) = (-all.GetCenter().X, all.Size.X, Math.Max(high, -all.Position.Y));

            // The hooves at the near side stand below the middle of a horse.
            (spare, below) = _fitsAll ? (0, Math.Max(below, all.End.Y)) : (Spare, below);
        }

        float scale = Math.Min(usual, Math.Min((box.Size.Y + spare) / (high + below), (box.Size.X + (2 * spare)) / wide));
        Vector2 feet = new(box.GetCenter().X + (aside * scale), box.End.Y - (below * scale));
        _still = person.Still is { } still ? (still.Texture, new Rect2(feet - (still.Feet * scale), still.Size * scale)) : null;
        _brush.Clear();
        _brush.Move(feet, scale);
        DrawShadow(isLong);
        if (_still is null)
        {
            pose.Breath = breath;
            _figures.Draw(look, pose, Vector2.Zero, person.Cloth);
        }
    }

    private void DrawShadow(bool isLong) => _brush.Disc(Vector2.Zero, isLong ? 0.62f : 0.42f, new Color(0, 0, 0, 0.35f), new Color(0, 0, 0, 0), corners: 16);
}
