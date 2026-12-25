using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The same piece of land several times, each time as it is around another home, for a picture of the smoke test: every kind of land, a
/// road across all of it, a way as an army would go it, a village and somebody who stands there. So people can judge whether they can
/// tell the lands apart, and whether they see everything on each of them.
/// </summary>
internal sealed partial class LandSheet : Control
{
    /// <summary>With more than nine one could not see enough of each.</summary>
    public const int OnOne = Columns * Lines;
    private const int Columns = 3;
    private const int Lines = 3;
    private const int NameSize = 15;

    /// <summary>So many tiles in each direction from the middle, which is more than there is room for.</summary>
    private const int Reach = 16;
    private const float Zoom = 0.85f;

    private readonly IReadOnlyList<Sample> _samples;

    public LandSheet(IReadOnlyList<Sample> samples)
    {
        _samples = samples;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override void _Ready()
    {
        Vector2 room = GetViewportRect().Size / new Vector2(Columns, Lines);
        foreach ((int number, Sample sample) in _samples.Index())
        {
            Control piece = new() { Position = room * new Vector2(number % Columns, number / Columns), Size = room - (2 * Vector2.One), ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
            Brush painted = Paint(sample, room / 2);
            piece.Draw += () => painted.DrawOn(piece);
            Label label = new() { Text = sample.Name, Position = new Vector2(8, 2) };
            label.AddThemeFontSizeOverride("font_size", NameSize);
            label.AddThemeConstantOverride("outline_size", 6);
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            piece.AddChild(label);
            AddChild(piece);
        }
    }

    public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, Size), WorldView.Night);

    /// <summary>One of them, as it would be on the map.</summary>
    /// <param name="middle">Of the picture.</param>
    internal static Brush Paint(Sample sample, Vector2 middle)
    {
        Brush[] brushes = [new(), new(), new(), new(), new()];
        foreach (Brush brush in brushes)
        {
            brush.Move(middle, Zoom);
        }

        GridPoint village = new(1, 8);
        new LandPainter(brushes[0], brushes[1], brushes[2], brushes[3], brushes[4], TileView.Step).Paint(new Vector2I(-Reach, -Reach), 2 * Reach, LandAt);
        Brush whole = brushes[0];
        foreach (Brush above in brushes.Skip(1))
        {
            whole.Append(above);
        }

        Scenery scenery = new(whole);
        scenery.Place(PlaceShape.Village, new Vector2(village.X, village.Y) * TileView.Step, sample.Side, 0, sample.Houses);
        for (int step = -Reach; step < Reach; step++)
        {
            Color color = step < 0 ? WorldView.ThisTurn : WorldView.LaterTurn;
            Vector2 at = new Vector2(step, 5) * TileView.Step;
            whole.Disc(at, 0.145f, WorldView.Night);
            whole.Disc(at, 0.11f, color);
        }

        Vector2 foot = new Vector2(8, 6) * TileView.Step;
        whole.Disc(foot, 0.35f, new Color(0, 0, 0, 0.32f));
        new FigureModel(whole) { Outline = 1.9f }.Draw(sample.Look, new FigurePose { Facing = 0.7f }, foot, sample.Side);
        return whole;

        Land LandAt(int x, int y)
        {
            uint hash = LandPainter.HashOf(x, y);
            LandShape shape = ShapeAt(x, y);
            TerrainDef terrain = sample.Lands[shape];
            Color usual = new(terrain.Color);
            bool isUnder = Math.Abs(x - village.X) <= 1 && Math.Abs(y - village.Y) <= 1;
            return new Land(LandColors.Changed(usual, sample.Tint?.For(terrain) ?? default), shape == LandShape.Plain ? LandShape.Water : shape, hash, IsBare: isUnder, Tint: sample.Tint);
        }

        // From the left to the right mountains, hills, woods, a marsh and water, with a road in front of them and grass before that.
        static LandShape ShapeAt(int x, int y)
        {
            int across = x - y + (int)(LandPainter.HashOf(x, y) % 3);
            return y == 2 ? LandShape.Road : y > 3 ? LandShape.Meadow
                : across switch { < -7 => LandShape.Meadow, < -1 => LandShape.Peaks, < 5 => LandShape.Hills, < 11 => LandShape.Trees, < 15 => LandShape.Reeds, < 18 => LandShape.Water, _ => LandShape.Plain };
        }
    }

    /// <param name="Lands">What to show for each kind of land. Water is what somebody can enter, and <see cref="LandShape.Plain"/> stands for that where nobody can.</param>
    /// <param name="Tint">How the colours differ, or null.</param>
    internal sealed record Sample(string Name, IReadOnlyDictionary<LandShape, TerrainDef> Lands, LandTint? Tint, BuildStyle Houses, LookDef Look, Color Side);
}
