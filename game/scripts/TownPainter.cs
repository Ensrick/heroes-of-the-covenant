using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What a plot of a district looks like: nothing yet, stakes, or the building.</summary>
internal enum PlotState
{
    Waiting,
    Offered,
    Built,
}

/// <param name="Tier">See <see cref="BuildingDef.Tier"/>.</param>
/// <param name="Extends">Whether it extends another building.</param>
internal readonly record struct Plot(PlotState State, int Tier, BuildingUse Use, bool Extends);

/// <summary>Where the lots of a town lie, in points of the view.</summary>
/// <param name="RowHeight">From one row to the next. There is a street between them, with room for the names of the lots.</param>
internal readonly record struct TownPlan(int Columns, float RowHeight)
{
    /// <summary>The middle of a lot. Those of every second row lie between those of the row before.</summary>
    public Vector2 CentreOf(int lot)
    {
        int row = lot / Columns;
        return new Vector2(((lot % Columns) + 0.5f + (row % 2 * 0.5f)) * TownPainter.LotWidth, row * RowHeight);
    }

    /// <summary>The corners of a lot: at the back, on the right, in front and on the left.</summary>
    public Vector2[] CornersOf(int lot)
    {
        Vector2 centre = CentreOf(lot);
        Vector2 half = new(TownPainter.Reach * Ground.TileWidth, TownPainter.Reach * Ground.TileHeight);
        return [centre - new Vector2(0, half.Y), centre + new Vector2(half.X, 0), centre + new Vector2(0, half.Y), centre - new Vector2(half.X, 0)];
    }

    /// <summary>The middle of a plot.</summary>
    /// <param name="count">How many plots the lot has.</param>
    public Vector2 PlotCentre(int lot, int plot, int count)
    {
        Vector2 place = TownPainter.PlotsFor(count).Places[plot];
        return CentreOf(lot) + Ground.ToView(place.X, place.Y);
    }

    /// <summary>How far down the last row reaches.</summary>
    public float BottomOf(int lots) => ((((lots + Columns - 1) / Columns) - 1) * RowHeight) + TownPainter.Below;
}

/// <summary>
/// Draws a town from inside of its walls: a lot for every district, which fills with what is built there, and the people who
/// live there. Distances are in points of the view, as large as the <see cref="Ground"/> says. Real art will replace it.
/// </summary>
internal sealed class TownPainter
{
    /// <summary>From one lot to the next in a row.</summary>
    public const float LotWidth = 336;
    public const float LotHeight = LotWidth / 2;

    /// <summary>See <see cref="TownPlan"/>. Large names need more.</summary>
    public const float LeastRowHeight = 116;

    /// <summary>What lies above the middle of the first row, and below that of the last one.</summary>
    public const float Above = 184;
    public const float Below = 118;

    /// <summary>How far a lot reaches from its middle along the ground, in tiles.</summary>
    public const float Reach = 1.62f;
    private const float WallFoot = -LotHeight / 2;
    private const float WallHeight = 34;
    private const float PersonSize = 0.27f;
    private static readonly Color Meadow = new("5f8a45");
    private static readonly Color Street = new("8f8468");
    private static readonly Color Lawn = new("6f9a4d");
    private static readonly Color Paving = new("a0957a");
    private static readonly Color WallColor = new("a39c90");
    private static readonly Color Line = new("1c1814");

    private readonly Brush _ground = new();
    private readonly Brush _things = new();
    private readonly Scenery _scenery;
    private readonly FigureModel _figures;
    private readonly List<(int Lot, int Plot, int From, int To)> _parts = [];

    /// <summary>The bare earth of plots where nothing stands yet, which is on the ground.</summary>
    private readonly List<(int Lot, int Plot, int From, int To)> _squares = [];
    private Vector2 _origin;
    private float _scale = 1;

    public TownPainter()
    {
        _scenery = new Scenery(_things) { Outline = 1.4f };
        _figures = new FigureModel(_things) { Outline = 1.2f };
    }

    /// <summary>The land, the wall and the lots.</summary>
    public Brush Under => _ground;

    /// <summary>What stands on it.</summary>
    public Brush Over => _things;

    /// <param name="origin">Where the middle of the first row begins on the screen.</param>
    /// <param name="scale">Points of the screen for one of the view.</param>
    /// <param name="sides">Where the picture begins and ends on the left and on the right, in points of the view.</param>
    /// <param name="owner">Colour of whoever owns the town.</param>
    /// <param name="hasKeep">Capitals have one.</param>
    /// <param name="people">Those who stand around, one figure for each.</param>
    /// <param name="guards">Those who stand at the wall.</param>
    public void Paint(
        Vector2 origin, float scale, Vector2 sides, TownPlan plan, IReadOnlyList<(DistrictShape Shape, IReadOnlyList<Plot> Plots)> lots, Color owner, bool hasKeep,
        IReadOnlyList<LookDef> people, IReadOnlyList<LookDef> guards)
    {
        _ground.Clear();
        _things.Clear();
        _parts.Clear();
        _squares.Clear();
        (_origin, _scale) = (origin, scale);
        _ground.Move(origin, scale);
        _things.Move(origin, scale);
        Land(sides.X, sides.Y, plan.BottomOf(lots.Count));
        Wall(sides.X, sides.Y, plan.Columns, owner, hasKeep);
        List<(float Depth, Action Draw)> things = [];
        for (int lot = 0; lot < lots.Count; lot++)
        {
            AddLot(lot, plan.CentreOf(lot), lots[lot].Shape, lots[lot].Plots, owner, things);
        }

        AddPeople(plan.Columns, people, guards, owner, things);
        foreach ((float _, Action draw) in things.OrderBy(thing => thing.Depth))
        {
            draw();
        }
    }

    /// <summary>What was painted at a point of the screen: a lot and one of its plots.</summary>
    public (int Lot, int Plot)? PlotAt(Vector2 point)
    {
        foreach ((int lot, int plot, int from, int to) in Enumerable.Reverse(_parts))
        {
            if (_things.Covers(point, (from, to)))
            {
                return (lot, plot);
            }
        }

        foreach ((int lot, int plot, int from, int to) in _squares)
        {
            if (_ground.Covers(point, (from, to)))
            {
                return (lot, plot);
            }
        }

        return null;
    }

    /// <summary>Where the buildings of a lot stand, in tiles from its middle, and how large they are.</summary>
    public static (Vector2[] Places, float Size) PlotsFor(int count)
    {
        // As many rows as columns, so that they stay on the lot however many there are.
        int side = Mathf.CeilToInt(Mathf.Sqrt(count));
        const float Across = 2.12f;
        return count switch
        {
            <= 1 => ([Vector2.Zero], 2.1f),
            2 => ([new(-0.6f, 0.3f), new(0.6f, -0.3f)], 1.7f),
            3 => ([new(-0.72f, -0.72f), new(0.92f, -0.5f), new(-0.5f, 0.92f)], 1.35f),
            4 => ([new(-0.75f, -0.75f), new(0.75f, -0.75f), new(-0.75f, 0.75f), new(0.75f, 0.75f)], 1.4f),
            5 => ([new(-1, -1), new(1, -1), Vector2.Zero, new(-1, 1), new(0.95f, 0.95f)], 1.12f),
            _ => ([.. Enumerable.Range(0, count).Select(plot => (new Vector2(plot % side, plot / side) * Across / (side - 1)) - (Vector2.One * Across / 2))], 0.9f * Across / (side - 1)),
        };
    }

    private static float ShadeOf(int number) => 0.03f * (((number * 7) % 5) - 2);

    private void Land(float left, float right, float bottom)
    {
        const float Top = -Above;
        _ground.Quad(new Vector2(left, Top), new Vector2(right, Top), new Vector2(right, WallFoot), new Vector2(left, WallFoot), Meadow.Darkened(0.3f), Meadow);

        // The picture can be higher than that, for the names of the last row.
        _ground.Quad(new Vector2(left, WallFoot), new Vector2(right, WallFoot), new Vector2(right, bottom), new Vector2(left, bottom), Street.Darkened(0.12f), Street);
        _ground.Quad(new Vector2(left, bottom), new Vector2(right, bottom), new Vector2(right, bottom + Below), new Vector2(left, bottom + Below), Street, Street);

        // Stones in the streets.
        for (int stone = 0; stone < (int)((right - left) * (bottom - WallFoot) / 900); stone++)
        {
            uint hash = LandPainter.HashOf(stone, 3);
            Vector2 at = new(left + (hash % 4093 / 4093f * (right - left)), WallFoot + (hash / 4093 % 1021 / 1021f * (bottom - WallFoot)));
            Color tone = stone % 2 == 0 ? Street.Lightened(0.09f) : Street.Darkened(0.16f);
            _ground.Quad(at - new Vector2(5, 0), at - new Vector2(0, 2.5f), at + new Vector2(5, 0), at + new Vector2(0, 2.5f), tone, tone);
        }
    }

    /// <summary>The far side of the wall, with towers, and what grows behind it.</summary>
    private void Wall(float left, float right, int columns, Color owner, bool hasKeep)
    {
        for (int tree = Mathf.FloorToInt(left / 34); tree * 34 < right; tree++)
        {
            uint hash = LandPainter.HashOf(tree, 77);
            Vector2 at = new((tree + (hash % 97 / 97f)) * 34, WallFoot - 22 - (hash / 97 % 40));
            if (hash % 3 != 0)
            {
                _scenery.Tree(Ground.FromView(at), 0.62f, new Color("3e6b3a"), (int)(hash % 12));
            }
        }

        if (hasKeep)
        {
            Vector2 keep = Ground.FromView(new Vector2(((columns / 2) - 0.5f) * LotWidth, WallFoot - 22));
            _scenery.Tower(keep, 0.44f, 0.56f, WallColor.Lightened(0.08f), null);
            _scenery.Flag(keep, 0.78f, 0.36f, owner);
        }

        // Straight across the view, so its front is as high everywhere.
        Vector2 top = new(left, WallFoot - WallHeight);
        Vector2 foot = new(left, WallFoot);
        Vector2 across = new(right - left, 0);
        Color light = WallColor.Lightened(0.14f);
        _things.Quad(top - new Vector2(0, 9), top - new Vector2(0, 9) + across, foot + across + new Vector2(0, 1.4f), foot + new Vector2(0, 1.4f), Line, Line);
        _things.Quad(top - new Vector2(0, 7), top - new Vector2(0, 7) + across, top + across, top, light, light);
        _things.Quad(top, top + across, foot + across, foot, WallColor.Darkened(0.08f), WallColor.Darkened(0.3f));
        for (int stone = 0; stone < (int)((right - left) / 14); stone++)
        {
            uint hash = LandPainter.HashOf(stone, 5);
            Vector2 at = top + new Vector2((stone + (hash % 13 / 13f)) * 14, 5 + (hash / 13 % 4 * 7));
            Color tone = new(hash % 2 == 0 ? WallColor.Lightened(0.05f) : WallColor.Darkened(0.32f), 0.5f);
            _things.Bar(new Rect2(at, new Vector2(9, 4)), tone);
        }

        for (float tooth = 4; tooth < right - left; tooth += 17)
        {
            Vector2 at = top + new Vector2(tooth, -5);
            _things.Bar(new Rect2(at - new Vector2(1.2f, 1.2f), new Vector2(11.4f, 11)), Line);
            _things.Bar(new Rect2(at, new Vector2(9, 9)), WallColor);
            _things.Bar(new Rect2(at, new Vector2(9, 3)), light);
        }

        for (int tower = Mathf.FloorToInt(left / LotWidth); (tower - 1) * LotWidth < right; tower++)
        {
            _scenery.Tower(Ground.FromView(new Vector2(tower * LotWidth, WallFoot + 3)), 0.27f, 0.86f, WallColor, tower % 2 == 0 ? owner : null);
        }
    }

    private void AddLot(int lot, Vector2 centre, DistrictShape shape, IReadOnlyList<Plot> plots, Color owner, List<(float Depth, Action Draw)> things)
    {
        Vector2 middle = Ground.FromView(centre);
        Vector2[] corners = [new(-Reach, -Reach), new(Reach, -Reach), new(Reach, Reach), new(-Reach, Reach)];
        Vector2 At(int corner, float grown) => centre + (Ground.ToView(corners[corner].X, corners[corner].Y) * grown);
        bool isAlive = plots.Any(plot => plot.State == PlotState.Built);
        Color floor = (isAlive ? Paving.Lerp(Lawn, 0.45f) : Lawn.Darkened(0.12f)).Lightened(0.04f + ShadeOf(lot));
        _ground.Quad(At(0, 1.02f), At(1, 1.02f), At(2, 1.03f), At(3, 1.02f), Street.Darkened(0.45f), Street.Darkened(0.45f));
        _ground.Quad(At(0, 1), At(1, 1), At(2, 1), At(3, 1), floor.Lightened(0.05f), floor.Darkened(0.05f));
        (Vector2[] places, float size) = PlotsFor(plots.Count);
        for (int number = 0; number < plots.Count; number++)
        {
            Plot plot = plots[number];
            Vector2 at = middle + places[number];
            Color earth = plot.State == PlotState.Waiting ? floor.Darkened(0.1f) : new Color("8d7650");
            if (plot.State != PlotState.Built)
            {
                int before = _ground.Mark;
                Square(at, 0.42f * size, earth);
                _squares.Add((lot, number, before, _ground.Mark));
            }

            int own = number;
            things.Add((at.X + at.Y, () =>
            {
                int from = _things.Mark;
                if (plot.State == PlotState.Built)
                {
                    _scenery.Building(shape, at, size, plot.Tier, plot.Use, plot.Extends, owner);
                }
                else if (plot.State == PlotState.Offered)
                {
                    _scenery.Stakes(at, size);
                }

                _parts.Add((lot, own, from, _things.Mark));
            }));
        }
    }

    private void Square(Vector2 at, float half, Color color)
    {
        Vector2 Corner(float x, float y) => Ground.ToView(at.X + (x * half), at.Y + (y * half));
        _ground.Quad(Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), color.Lightened(0.06f), color.Darkened(0.06f));
    }

    /// <summary>People stand on the squares between two lots of a row, and guards beside the towers of the wall, where no house hides them.</summary>
    private void AddPeople(
        int columns, IReadOnlyList<LookDef> people, IReadOnlyList<LookDef> guards, Color owner, List<(float Depth, Action Draw)> things)
    {
        for (int number = 0; number < people.Count; number++)
        {
            uint hash = LandPainter.HashOf(number, 31);
            int square = number % Math.Max(1, columns - 1);
            Vector2 spread = new((((number / Math.Max(1, columns - 1)) * 37 % 96) - 48) + (hash % 9), (hash / 9 % 26) - 13f);
            Vector2 at = new Vector2((square + 1) * LotWidth, -46) + (spread * new Vector2(0.8f, 1));
            Add(people[number], at, hash % 628 / 100f);
        }

        // One on each side of every tower, and the next ones farther from it.
        int posts = 2 * columns;
        for (int number = 0; number < guards.Count; number++)
        {
            int turn = number / posts;
            int post = number % posts * posts / Math.Min(posts, guards.Count - (turn * posts));
            float aside = (post % 2 == 0 ? 1 : -1) * (42 + (24 * turn));
            Add(guards[number], new Vector2(((post + 1) / 2 * LotWidth) + aside, WallFoot + 12), Mathf.Pi / 4);
        }

        void Add(LookDef look, Vector2 view, float facing)
        {
            Vector2 at = Ground.FromView(view);
            things.Add((at.X + at.Y, () =>
            {
                _things.Move(_origin + (view * _scale), _scale * PersonSize);
                _figures.Draw(look, new FigurePose { Facing = facing, Breath = facing }, Vector2.Zero, owner);
                _things.Move(_origin, _scale);
            }));
        }
    }
}
