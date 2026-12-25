using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What a plot of a district looks like: bare ground, pegs, pegs with a rope around them, or the building.</summary>
internal enum PlotState
{
    /// <summary>Waits for another building.</summary>
    Waiting,

    /// <summary>Can be built, but there is not enough gold.</summary>
    Later,

    /// <summary>Can be built right now.</summary>
    Offered,

    /// <summary>Is being built.</summary>
    UnderWay,
    Built,
}

/// <param name="State">What the plot looks like.</param>
/// <param name="Next">The same for what a click on it is about. That is another building where one that stands can be made larger.</param>
/// <param name="Tier">See <see cref="BuildingDef.Tier"/>.</param>
/// <param name="Extends">Whether it extends the building of another plot.</param>
/// <param name="IsMain">Whether all others of its district wait for it. See <see cref="DistrictDef.Main"/>.</param>
/// <param name="Note">A few words that always show there. Empty for most.</param>
internal readonly record struct Plot(PlotState State, PlotState Next, int Tier, BuildingUse Use, bool Extends, bool IsMain, string Note = "");

/// <summary>
/// Draws a town between its walls: a lot for every district, which fills with what is built there, the keep, and the people who
/// live there. Distances are in points of the view, as large as the <see cref="Ground"/> says. Real art will replace it.
/// </summary>
internal sealed class TownPainter
{
    private const float WallHeight = 34;
    private const float PersonSize = 0.3f;
    private const float TreeSize = 0.62f;

    /// <summary>How far the crown of a tree reaches up, in tiles for every tile that it is large.</summary>
    private const float Crown = 0.85f;

    /// <summary>The houses of a town in which nobody lives any more.</summary>
    private const int FewestHouses = 9;
    private static readonly Color Meadow = new("5b8542");
    private static readonly Color Earth = new("988964");
    private static readonly Color Lawn = new("5f8f45");
    private static readonly Color Paving = new("a89d80");
    private static readonly Color Slab = new("b9ae95");
    private static readonly Color WallColor = new("a39c90");
    private static readonly Color Line = new("1c1814");

    /// <summary>Nobody can do anything with the houses, so they are nearly as dull as the ground.</summary>
    private const float Dull = 0.45f;

    private readonly Brush _ground = new();
    private readonly Brush _things = new();
    private readonly Scenery _scenery;
    private readonly FigureModel _figures;
    private readonly List<(int Lot, int Plot, int From, int To)> _parts = [];

    /// <summary>The bare earth of plots where nothing stands yet, which is on the ground.</summary>
    private readonly List<(int Lot, int Plot, int From, int To)> _squares = [];
    private readonly List<(int Lot, int Plot, Rect2 Place)> _buildings = [];

    /// <summary>Those whom a content pack shows in pictures, and how much was painted before each of them.</summary>
    private readonly List<(int Mark, Still Still, Vector2 Foot)> _stills = [];
    private Vector2 _origin;
    private float _scale = 1;
    private bool _isVillage;
    private BuildStyle _houses;
    private LandTint? _tint;

    public TownPainter()
    {
        _scenery = new Scenery(_things) { Outline = 1.4f };
        _figures = new FigureModel(_things) { Outline = 1.2f };
    }

    /// <summary>The land, the streets and the lots.</summary>
    public Brush Under => _ground;

    /// <summary>For the test.</summary>
    internal IEnumerable<Still> Stills => _stills.Select(one => one.Still);

    /// <summary>What stands on it.</summary>
    public void DrawOver(CanvasItem item)
    {
        int from = 0;
        foreach ((int mark, Still still, Vector2 foot) in _stills)
        {
            _things.DrawOn(item.GetCanvasItem(), (from, mark));
            item.DrawTextureRect(still.Texture, new Rect2(foot - (still.Feet * _scale * PersonSize), still.Size * _scale * PersonSize), tile: false);
            from = mark;
        }

        _things.DrawOn(item.GetCanvasItem(), (from, _things.Mark));
    }

    /// <summary>Every building on the lots, and what it covers of the screen.</summary>
    public IReadOnlyList<(int Lot, int Plot, Rect2 Place)> Buildings => _buildings;

    /// <param name="origin">Where zero of the plan is on the screen.</param>
    /// <param name="scale">Points of the screen for one of the view.</param>
    /// <param name="view">What the picture shows, in points of the view.</param>
    /// <param name="houses">How its people build.</param>
    /// <param name="tint">How the land around it differs, or null.</param>
    /// <param name="owner">Colour of whoever owns the town.</param>
    /// <param name="shape">Capitals have a keep. Villages have no walls.</param>
    /// <param name="followers">The more people live here, the more houses there are.</param>
    /// <param name="people">Those who stand around, one figure for each.</param>
    /// <param name="guards">Those who stand at the keep and at the walls.</param>
    public void Paint(
        Vector2 origin, float scale, Rect2 view, TownPlan plan, IReadOnlyList<(DistrictShape Shape, IReadOnlyList<Plot> Plots)> lots, BuildStyle houses, LandTint? tint, Color owner,
        PlaceShape shape, int followers, IReadOnlyList<LookDef> people, IReadOnlyList<Person> guards)
    {
        bool hasKeep = shape == PlaceShape.Castle;
        _isVillage = shape == PlaceShape.Village;
        _ground.Clear();
        _things.Clear();
        _parts.Clear();
        _squares.Clear();
        _buildings.Clear();
        _stills.Clear();
        (_origin, _scale, _houses, _scenery.Houses, _tint) = (origin, scale, houses, houses, tint);
        _ground.Move(origin, scale);
        _things.Move(origin, scale);
        Land(view, plan);
        Streets(view, plan);
        BackWall(view, plan, owner, hasKeep);
        List<(float Depth, Action Draw)> things = [];
        for (int lot = 0; lot < lots.Count; lot++)
        {
            AddLot(lot, plan, lots[lot].Shape, lots[lot].Plots, owner, things);
        }

        AddHouses(view, plan, hasKeep, followers, things);
        AddPeople(plan, hasKeep, people, guards, owner, things);

        // Not in the middle of the square, because whatever stands on the lot in front of it would hide it.
        Vector2 square = Ground.FromView(plan.Square + new Vector2(0, -14));
        things.Add((square.X + square.Y, () => _scenery.Well(square, 1)));
        if (hasKeep)
        {
            Vector2 keep = Ground.FromView(plan.Keep);
            things.Add((keep.X + keep.Y, () => _scenery.Keep(houses, keep, 1.35f, owner)));
        }

        foreach ((float _, Action draw) in things.OrderBy(thing => thing.Depth))
        {
            draw();
        }

        FrontWall(view, plan, owner);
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

    /// <summary>The grass between the houses.</summary>
    private Color OfLawn => LandColors.Fit(Lawn, _tint, LandShape.Meadow);

    private static float ShadeOf(int number) => 0.02f * (((number * 7) % 5) - 2);

    /// <summary>The land behind the town, and its bare earth.</summary>
    private void Land(Rect2 view, TownPlan plan)
    {
        (float left, float right, float foot) = (view.Position.X, view.End.X, plan.WallFoot);
        (Color meadow, Color lawn) = (LandColors.Fit(Meadow, _tint, LandShape.Meadow), OfLawn);
        _ground.Quad(view.Position, new Vector2(right, view.Position.Y), new Vector2(right, foot), new Vector2(left, foot), meadow.Darkened(0.42f), meadow.Darkened(0.05f));
        Color earth = _isVillage ? lawn.Lerp(Earth, 0.25f) : Earth;
        _ground.Quad(new Vector2(left, foot), new Vector2(right, foot), view.End, new Vector2(left, view.End.Y), earth.Darkened(_isVillage ? 0.08f : 0.2f), earth);

        // Grass grows wherever nobody walks, and there are stones everywhere.
        Vector2 size = new(right - left, view.End.Y - foot);
        for (int patch = 0; patch < (int)(size.X * size.Y / 5200); patch++)
        {
            uint hash = LandPainter.HashOf(patch, 11);
            Vector2 at = new(left + (hash % 4093 / 4093f * size.X), foot + 10 + (hash / 4093 % 1021 / 1021f * size.Y));
            _ground.Disc(Ground.FromView(at), 0.3f + (hash % 7 * 0.07f), new Color(lawn.Darkened(0.12f), 0.5f), new Color(lawn.Darkened(0.12f), 0), corners: 10);
        }

        for (int stone = 0; stone < (int)(size.X * size.Y / (_isVillage ? 4000 : 1000)); stone++)
        {
            uint hash = LandPainter.HashOf(stone, 3);
            Vector2 at = new(left + (hash % 4093 / 4093f * size.X), foot + (hash / 4093 % 1021 / 1021f * size.Y));
            Color tone = stone % 2 == 0 ? Earth.Lightened(0.12f) : Earth.Darkened(0.2f);
            _ground.Quad(at - new Vector2(4, 0), at - new Vector2(0, 2), at + new Vector2(4, 0), at + new Vector2(0, 2), tone, tone);
        }
    }

    /// <summary>Slabs of stone from the gate to the keep, and on the square before it.</summary>
    private void Streets(Rect2 view, TownPlan plan)
    {
        const float Side = 0.25f;
        Vector2[] corners = [.. ((Vector2[])[view.Position, new(view.End.X, view.Position.Y), view.End, new(view.Position.X, view.End.Y)]).Select(Ground.FromView)];
        for (int x = Mathf.FloorToInt(corners.Min(corner => corner.X) / Side); x * Side < corners.Max(corner => corner.X); x++)
        {
            for (int y = Mathf.FloorToInt(corners.Min(corner => corner.Y) / Side); y * Side < corners.Max(corner => corner.Y); y++)
            {
                Vector2 at = new((x + 0.5f) * Side, (y + 0.5f) * Side);
                Vector2 seen = Ground.ToView(at.X, at.Y);
                if (!view.HasPoint(seen) || seen.Y < plan.WallFoot || !plan.IsPaved(at))
                {
                    continue;
                }

                uint hash = LandPainter.HashOf(x, y);
                if (_isVillage)
                {
                    // Nobody has paved it. It is only where everybody walks.
                    Tile(at, 0.56f * Side, Earth.Darkened(0.04f + (hash % 5 * 0.02f)));
                    continue;
                }

                Color tone = hash % 3 == 0 ? Slab.Darkened(0.1f) : hash % 3 == 1 ? Slab.Lightened(0.06f) : Slab;
                Tile(at, 0.5f * Side, Slab.Darkened(0.38f));
                Tile(at, 0.43f * Side, tone);
            }
        }

        void Tile(Vector2 at, float half, Color color) => _ground.Quad(
            Ground.ToView(at.X - half, at.Y - half), Ground.ToView(at.X + half, at.Y - half), Ground.ToView(at.X + half, at.Y + half), Ground.ToView(at.X - half, at.Y + half), color, color);
    }

    /// <summary>The far side of the wall, with towers, and what grows behind it. Without a keep the main street leaves the town there.</summary>
    private void BackWall(Rect2 view, TownPlan plan, Color owner, bool hasKeep)
    {
        float foot = plan.WallFoot;
        const float Row = 21;
        for (int row = Mathf.CeilToInt((foot - view.Position.Y) / Row); row > 0; row--)
        {
            for (int tree = Mathf.FloorToInt(view.Position.X / 52); tree * 52 < view.End.X; tree++)
            {
                uint hash = LandPainter.HashOf(tree, 77 + row);
                Vector2 at = new((tree + (hash % 97 / 97f)) * 52, foot - 8 - ((row + (hash / 97 % 5 * 0.2f)) * Row));
                if (hash % 4 != 0)
                {
                    _scenery.Tree(Ground.FromView(at), 0.62f + (hash % 5 * 0.05f), LandColors.Fit(new Color("3a6437"), _tint, LandShape.Trees), (int)(hash % 12));
                }
            }
        }

        if (_isVillage)
        {
            FenceAcross(view.Position.X, -30, foot);
            FenceAcross(30, view.End.X, foot);
            return;
        }

        WallAcross(view.Position.X, view.End.X, foot);
        float apart = Math.Abs(plan.Gate) * 2 / 1.5f;
        for (int tower = Mathf.CeilToInt((view.Position.X - 30) / apart); tower * apart < view.End.X + 30; tower++)
        {
            if (tower != 0)
            {
                TowerAt(new Vector2(tower * apart, foot + 3), 0.27f, 0.86f, tower % 2 == 0 ? owner : null);
            }
        }

        if (!hasKeep)
        {
            Gatehouse(new Vector2(0, foot + 3), owner);
        }
    }

    /// <summary>The wall in front of the town, which hides no more of it than has to be.</summary>
    private void FrontWall(Rect2 view, TownPlan plan, Color owner)
    {
        float foot = plan.FrontWallFoot;
        if (_isVillage)
        {
            FenceAcross(view.Position.X, plan.Gate - 30, foot);
            FenceAcross(plan.Gate + 30, view.End.X, foot);
            return;
        }

        WallAcross(view.Position.X, plan.Gate - 30, foot);
        WallAcross(plan.Gate + 30, view.End.X, foot);
        float apart = Math.Abs(plan.Gate) * 2;
        for (int tower = Mathf.CeilToInt((view.Position.X - 30 - plan.Gate) / apart); (tower * apart) + plan.Gate < view.End.X + 30; tower++)
        {
            if (tower != 0)
            {
                TowerAt(new Vector2((tower * apart) + plan.Gate, foot + 6), 0.27f, 0.78f, null);
            }
        }

        Gatehouse(new Vector2(plan.Gate, foot + 6), owner);
    }

    /// <summary>Two towers with an arch between them, wide enough for the main street.</summary>
    private void Gatehouse(Vector2 foot, Color owner)
    {
        Vector2 aside = new(38, 0);
        _things.Bar(new Rect2(foot - aside - new Vector2(0, 54), new Vector2(aside.X * 2, 21)), Line);
        _things.Bar(new Rect2(foot - aside - new Vector2(0, 52.6f), new Vector2(aside.X * 2, 18)), OfWalls.Darkened(0.12f));
        _things.Bar(new Rect2(foot - aside - new Vector2(0, 52.6f), new Vector2(aside.X * 2, 4)), OfWalls.Lightened(0.14f));
        TowerAt(foot - aside, 0.26f, 0.98f, owner);
        TowerAt(foot + aside, 0.26f, 0.98f, owner);
    }

    private Color OfWalls => Scenery.OfFence(_houses, _houses.Houses switch { HouseShape.Longhouse => new Color("6d563f"), HouseShape.Roundhouse => new Color("8d8878"), _ => WallColor });

    /// <param name="foot">In points of the view.</param>
    /// <param name="roof">Null for one that has none, or only a plain one.</param>
    private void TowerAt(Vector2 foot, float radius, float high, Color? roof)
    {
        Vector2 at = Ground.FromView(foot);
        if (Scenery.FenceOf(_houses) == FenceShape.Stakes)
        {
            _scenery.WoodenTower(at, 0.85f * radius, high, roof ?? new Color("6b5138"), _houses.Build?.FenceColor is { } wood ? new Color(wood) : null);
        }
        else if (_houses.Houses == HouseShape.Roundhouse)
        {
            _scenery.Tower(at, radius, 0.75f * high, OfWalls, roof ?? new Color("a07f45"));
        }
        else
        {
            _scenery.Tower(at, radius, high, OfWalls, roof);
        }
    }

    /// <summary>All that a village has instead of a wall.</summary>
    private void FenceAcross(float left, float right, float foot)
    {
        const float Piece = 110;
        int pieces = Math.Max(1, Mathf.CeilToInt((right - left) / Piece));
        for (int piece = 0; piece < pieces; piece++)
        {
            float from = left + ((right - left) * piece / pieces);
            _scenery.Fence(Ground.FromView(new Vector2(from, foot)), Ground.FromView(new Vector2(from + ((right - left) / pieces), foot)), 1.3f);
        }
    }

    /// <summary>Straight across the view, so its front is as high everywhere.</summary>
    private void WallAcross(float left, float right, float bottom)
    {
        if (right <= left)
        {
            return;
        }

        if (Scenery.FenceOf(_houses) == FenceShape.Stakes)
        {
            _scenery.Palisade(new Vector2(left, bottom), new Vector2(right, bottom), 0.6f, (right - left) / 11, _houses.Build?.FenceColor is { } wood ? new Color(wood) : null);
            return;
        }

        Color wall = OfWalls;
        Vector2 top = new(left, bottom - WallHeight);
        Vector2 foot = new(left, bottom);
        Vector2 across = new(right - left, 0);
        Color light = wall.Lightened(0.14f);
        _things.Quad(top - new Vector2(0, 9), top - new Vector2(0, 9) + across, foot + across + new Vector2(0, 1.4f), foot + new Vector2(0, 1.4f), Line, Line);
        _things.Quad(top - new Vector2(0, 7), top - new Vector2(0, 7) + across, top + across, top, light, light);
        _things.Quad(top, top + across, foot + across, foot, wall.Darkened(0.08f), wall.Darkened(0.3f));
        for (int stone = 0; stone < (int)((right - left) / 14); stone++)
        {
            uint hash = LandPainter.HashOf(stone, 5);
            Vector2 at = top + new Vector2((stone + (hash % 13 / 13f)) * 14, 5 + (hash / 13 % 4 * 7));
            Color tone = new(hash % 2 == 0 ? wall.Lightened(0.05f) : wall.Darkened(0.32f), 0.5f);
            _things.Bar(new Rect2(at, new Vector2(9, 4)), tone);
        }

        // Only walls of hewn stone have teeth.
        for (float tooth = _houses.Houses == HouseShape.Gabled ? 4 : float.MaxValue; tooth < right - left - 9; tooth += 17)
        {
            Vector2 at = top + new Vector2(tooth, -5);
            _things.Bar(new Rect2(at - new Vector2(1.2f, 1.2f), new Vector2(11.4f, 11)), Line);
            _things.Bar(new Rect2(at, new Vector2(9, 9)), wall);
            _things.Bar(new Rect2(at, new Vector2(9, 3)), light);
        }
    }

    private void AddLot(int lot, TownPlan plan, DistrictShape shape, IReadOnlyList<Plot> plots, Color owner, List<(float Depth, Action Draw)> things)
    {
        Vector2 centre = plan.CentreOf(lot);
        Vector2[] corners = plan.CornersOf(lot);
        bool isAlive = plots.Any(plot => plot.State == PlotState.Built);
        Color floor = (isAlive ? Paving.Lerp(OfLawn, 0.4f) : OfLawn).Lightened(0.03f + ShadeOf(lot));

        // A kerb with light on its far sides, and the ground of the lot inside of it.
        Grown(3, Line, Line);
        Grown(1.5f, Slab.Lightened(0.1f), Slab.Darkened(0.12f));
        Grown(-3, floor.Darkened(0.28f), floor.Darkened(0.2f));
        Grown(-5, floor.Lightened(0.05f), floor.Darkened(0.05f));
        Vector2[] places = plan.PlotsOf(lot);
        float size = plan.SizeOn(lot);
        bool hasMain = plots.Any(plot => plot.IsMain);
        for (int number = 0; number < plots.Count; number++)
        {
            Plot plot = plots[number];

            // Nobody practises in the hall of a guild, in a workshop or where healers work, so each of them is a house: a ring of stones would
            // say that creatures come. Beside a tower, whatever needs it looks as if it extended it.
            DistrictShape look = plot.Use is BuildingUse.Healing or BuildingUse.Making || (plot.IsMain && shape is DistrictShape.Barracks or DistrictShape.Range) ? DistrictShape.Houses : shape;
            bool extends = plot.Extends || (shape == DistrictShape.Tower && hasMain && !plot.IsMain);
            Vector2 at = Ground.FromView(places[number]);
            if (plot.State != PlotState.Built)
            {
                int before = _ground.Mark;
                Color earth = plot.State switch
                {
                    PlotState.Offered or PlotState.UnderWay => new Color("9a7d4c"),
                    PlotState.Later => floor.Lerp(new Color("8d7650"), 0.55f),
                    _ => floor.Darkened(0.12f),
                };
                Square(at, TownPlan.PlotReach * size, earth);
                _squares.Add((lot, number, before, _ground.Mark));
            }

            int own = number;
            things.Add((at.X + at.Y, () =>
            {
                int from = _things.Mark;
                if (plot.State == PlotState.Built)
                {
                    _scenery.Building(look, at, size, plot.Tier, plot.Use, extends, owner);
                    _buildings.Add((lot, own, _things.BoundsOf((from, _things.Mark))));
                }
                else if (plot.State != PlotState.Waiting)
                {
                    _scenery.Stakes(at, size, hasRope: plot.State == PlotState.Offered);
                }

                _parts.Add((lot, own, from, _things.Mark));
            }));
        }

        // The colours are of the two sides at the back and the two in front.
        void Grown(float by, Color back, Color front)
        {
            Vector2 At(int corner) => corners[corner] + ((corners[corner] - centre) * by / (centre.DistanceTo(corners[0]) * 2));
            _ground.Quad(At(0), At(1), At(2), At(3), back, front);
        }
    }

    private void Square(Vector2 at, float half, Color color)
    {
        Vector2 Corner(float x, float y) => Ground.ToView(at.X + (x * half), at.Y + (y * half));
        _ground.Quad(Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), color.Lightened(0.06f), color.Darkened(0.06f));
    }

    /// <summary>Where the people live. The more there are, the more houses, as far as there is room. Here and there a tree grows on what is left.</summary>
    private void AddHouses(Rect2 view, TownPlan plan, bool hasKeep, int followers, List<(float Depth, Action Draw)> things)
    {
        int houses = (_isVillage ? FewestHouses / 2 : FewestHouses) + ((followers + 1) / 2);
        foreach ((Vector2 spot, int number) in plan.HousesIn(view, hasKeep).Select((spot, number) => (spot, number)))
        {
            uint hash = LandPainter.HashOf(Mathf.RoundToInt(spot.X), Mathf.RoundToInt(spot.Y));
            Vector2 at = Ground.FromView(spot);
            if (number < houses)
            {
                things.Add((at.X + at.Y, () => Quietly(() => _scenery.Home(_houses, at, 1.12f + (hash % 5 * 0.05f), (int)(hash % 3), Dull))));
            }
            else if (hash / 97 % 5 < 3)
            {
                // Houses stand in rows. Trees do not, and none of them hides what lies on a lot behind it.
                Vector2 foot = spot + new Vector2((hash / 7 % 29) - 14, (hash / 211 % 13) - 6);
                float size = TreeSize + (hash % 7 * 0.03f);
                if (!plan.IsOnLot(foot + Ground.ToView(0, 0, Crown * size)))
                {
                    Vector2 grows = Ground.FromView(foot);
                    things.Add((grows.X + grows.Y, () => Quietly(() => _scenery.Tree(grows, size, LandColors.Fit(new Color("4d7a3c"), _tint, LandShape.Trees), (int)(hash % 4 * 4)))));
                }
            }
        }

        // Thinner lines than around whatever can be clicked.
        void Quietly(Action draw)
        {
            float usual = _scenery.Outline;
            _scenery.Outline = 0.9f;
            draw();
            _scenery.Outline = usual;
        }
    }

    /// <summary>People stand around the well. Guards stand before the keep, or where the main street leaves a town without one, and then on both sides of the gate at the front.</summary>
    private void AddPeople(
        TownPlan plan, bool hasKeep, IReadOnlyList<LookDef> people, IReadOnlyList<Person> guards, Color owner, List<(float Depth, Action Draw)> things)
    {
        for (int number = 0; number < people.Count; number++)
        {
            uint hash = LandPainter.HashOf(number, 31);
            Vector2 way = Vector2.FromAngle((number * 2.4f) + (hash % 10 / 20f)) * (0.48f + (hash / 10 % 10 * 0.04f));
            Vector2 at = Ground.FromView(plan.Square + new Vector2(0, -8)) + way;
            Add(new Person(people[number], owner), Ground.ToView(at.X, at.Y), hash % 628 / 100f);
        }

        for (int number = 0; number < guards.Count; number++)
        {
            float side = number % 2 == 0 ? -1 : 1;
            int turn = number / 2;
            Vector2 post = turn > 0 ? new Vector2(plan.Gate + (side * (34 + (30 * turn))), plan.FrontWallFoot - 52) : hasKeep ? plan.Keep + new Vector2(side * 74, 40) : new Vector2(side * 42, plan.WallFoot + 16);
            Add(guards[number], post, Mathf.Pi / 4);
        }

        void Add(Person person, Vector2 view, float facing)
        {
            Vector2 at = Ground.FromView(view);
            things.Add((at.X + at.Y, () =>
            {
                if (person.Still is { } still)
                {
                    _stills.Add((_things.Mark, still, _origin + (view * _scale)));
                    return;
                }

                _things.Move(_origin + (view * _scale), _scale * PersonSize);
                _figures.Draw(person.Look, new FigurePose { Facing = facing, Breath = facing }, Vector2.Zero, person.Cloth);
                _things.Move(_origin, _scale);
            }));
        }
    }
}
