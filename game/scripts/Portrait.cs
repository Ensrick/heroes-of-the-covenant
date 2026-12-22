using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Who somebody is, for a picture of them.</summary>
/// <param name="Cloth">Colour of their side.</param>
public readonly record struct Person(LookDef Look, Color Cloth);

/// <summary>A small picture of a unit, as large as it is told to be, and never larger than others beside it would look.</summary>
internal sealed partial class Portrait : Control
{
    /// <summary>A grown human is this large in every picture that has the room.</summary>
    private const float UsualScale = 0.5f;

    /// <summary>Between the figure and the edges.</summary>
    private const float Margin = 4;
    private readonly PortraitPainter _painter = new();
    private readonly Person _person;

    public Portrait(Person person)
    {
        _person = person;
        MouseFilter = MouseFilterEnum.Ignore;

        // Spears are longer than whoever holds them.
        ClipContents = true;
    }

    public override void _Draw()
    {
        _painter.Paint(_person, new Rect2(Vector2.Zero, Size).Grow(-Margin), UsualScale);
        _painter.Brush.DrawOn(this);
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
    private readonly FigureModel _figures;

    public PortraitPainter() => _figures = new FigureModel(Brush) { Outline = 1.6f };

    public Brush Brush { get; } = new();

    /// <param name="usual">Points of the screen for one of the view. Whoever does not fit into the box is drawn smaller.</param>
    public void Paint(Person person, Rect2 box, float usual)
    {
        LookDef look = person.Look;
        bool isLong = look.Mount is not null || look.Body != BodyShape.Person;
        float high = -Ground.ToView(0, 0, FigureModel.HeightOf(look)).Y;
        float wide = Ground.Unit * (isLong ? Length * (look.Mount is null ? look.Size / 10000f : 1) : 0.9f);
        float scale = Math.Min(usual, Math.Min(box.Size.Y / (high + 8), box.Size.X / wide));
        Brush.Clear();
        Brush.Move(new Vector2(box.GetCenter().X, box.End.Y - (8 * scale)), scale);
        Brush.Disc(Vector2.Zero, isLong ? 0.62f : 0.42f, new Color(0, 0, 0, 0.35f), new Color(0, 0, 0, 0), corners: 16);
        _figures.Draw(look, new FigurePose { Facing = isLong ? LongFacing : Facing, Shoots = look.Shot != WeaponShape.None }, Vector2.Zero, person.Cloth);
    }
}
