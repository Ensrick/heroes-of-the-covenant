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
    private Person _person = person;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        // Spears are longer than whoever holds them.
        ClipContents = true;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    /// <summary>Somebody else takes the place of whoever it shows.</summary>
    public void Portray(Person person)
    {
        _person = person;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_person.IsLeader)
        {
            // Dark enough that somebody who wears the same colour shows on it.
            Rect2 ground = new Rect2(Vector2.Zero, Size).Grow(-1);
            (Color top, Color bottom) = (_person.Cloth.Darkened(0.5f), _person.Cloth.Darkened(0.8f));
            DrawPolygon([ground.Position, new(ground.End.X, ground.Position.Y), ground.End, new(ground.Position.X, ground.End.Y)], [top, top, bottom, bottom]);
        }

        _painter.Paint(_person, new Rect2(Vector2.Zero, Size).Grow(-Margin), largest);
        _painter.DrawOn(this);
    }
}

/// <summary>Draws a unit into a box, standing on its lower edge.</summary>
internal sealed class PortraitPainter
{
    /// <summary>It looks a little past whoever looks at it, so that its weapon and shield show.</summary>
    private const float Facing = 0.3f;

    /// <summary>Animals and riders are seen more from the side.</summary>
    private const float LongFacing = -0.2f;

    /// <summary>How long a horse is, or any other animal of the usual size, in tiles.</summary>
    private const float Length = 1.3f;
    private readonly Brush _brush = new();
    private readonly FigureModel _figures;
    private (Texture2D Texture, Rect2 Place)? _still;

    public PortraitPainter() => _figures = new FigureModel(_brush) { Outline = 1.6f };

    /// <summary>Whatever draws a still picture should use its smaller copies, because it is much larger than a card.</summary>
    public void DrawOn(CanvasItem item)
    {
        _brush.DrawOn(item);
        if (_still is { } still)
        {
            item.DrawTextureRect(still.Texture, still.Place, tile: false);
        }
    }

    /// <param name="usual">Points of the screen for one of the view. Whoever does not fit into the box is drawn smaller.</param>
    public void Paint(Person person, Rect2 box, float usual)
    {
        LookDef look = person.Look;
        bool isLong = look.Mount is not null || look.Body != BodyShape.Person;
        float high = -Ground.ToView(0, 0, FigureModel.HeightOf(look)).Y;
        float wide = Ground.Unit * (isLong ? Length * (look.Mount is null ? look.Size / 10000f : 1) : 0.9f);
        float scale = Math.Min(usual, Math.Min(box.Size.Y / (high + 8), box.Size.X / wide));
        Vector2 feet = new(box.GetCenter().X, box.End.Y - (8 * scale));
        _still = person.Still is { } still ? (still.Texture, new Rect2(feet - (still.Feet * scale), still.Size * scale)) : null;
        _brush.Clear();
        _brush.Move(feet, scale);
        _brush.Disc(Vector2.Zero, isLong ? 0.62f : 0.42f, new Color(0, 0, 0, 0.35f), new Color(0, 0, 0, 0), corners: 16);
        if (_still is null)
        {
            _figures.Draw(look, new FigurePose { Facing = isLong ? LongFacing : Facing, Shoots = look.Shot != WeaponShape.None }, Vector2.Zero, person.Cloth);
        }
    }
}
