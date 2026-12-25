using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Paints where a battle takes place: a field with what belongs to the place and the land there, and around it the land that the
/// map shows, seen from close by. What grows or stands there never hides anybody on the field.
/// </summary>
internal sealed partial class BattleGround
{
    /// <summary>How many tiles of the battle one tile of the map measures here.</summary>
    public const int Scale = 3;

    /// <summary>Everything outside of the field is a little darker, so that one sees where it ends. The shade begins softly over so many tiles.</summary>
    private const float Shade = 0.24f;
    private const float Dusk = 3.6f;

    /// <summary>Roads are drawn for the map. This makes them wide enough for a cart beside the figures.</summary>
    private const float Closer = 6;

    /// <summary>
    /// How far from the middle of the field the land goes on, in points of the view, for each tile that the field is long and wide.
    /// The camera stays above the field, so nobody sees more of it, unless their screen is far wider or higher than usual. There it
    /// ends in bare ground.
    /// </summary>
    private static readonly Vector2 SeenForEachTile = new(59, 29);

    /// <summary>In tiles. Beyond that there is only bare ground, and nobody sees it.</summary>
    private const float Farthest = 100;

    /// <summary>How far to the right the place stands beside those who defend it, as a share of the edge behind which it stands.</summary>
    private const float Beside = 0.7f;

    /// <summary>The land is painted in squares of this many tiles of the map, and only those that can be seen.</summary>
    private const int Patch = 8;

    private readonly Brush _brush = new();
    private readonly Scenery _scenery;
    private readonly Rect2 _field;
    private readonly Func<int, int, Land> _landAt;
    private readonly Land _here;
    private readonly Vector2 _seen;

    /// <summary>
    /// Whether the place stands behind the edge at the upper left. Otherwise it is at the upper right, and everything that lies on
    /// the field because of it is painted for that. So one is what the other would be in a mirror.
    /// </summary>
    private readonly bool _isMirrored;

    /// <summary>Where the way from the place meets the field, and where it leaves it towards those who attack. As if it were not mirrored.</summary>
    private readonly Vector2 _gate;
    private readonly Vector2I _attackers;

    /// <summary>The place that is attacked, and how far it reaches.</summary>
    private readonly (PlaceShape Shape, Vector2 At, float Reach)? _place;
    private readonly BuildStyle _houses;

    /// <summary>Two places of the same kind look a little different, but each of them always the same.</summary>
    private readonly uint _seed;

    /// <param name="size">Of the field as it is shown, in tiles.</param>
    /// <param name="landAt">
    /// What lies around the battle, in tiles of the map from there. The battle itself is at 0, 0. What nobody has seen yet looks
    /// like the land of the battle.
    /// </param>
    /// <param name="place">Whose people defend it, or null for a fight in the open.</param>
    /// <param name="houses">How they build.</param>
    /// <param name="defenders">Where they start, see <see cref="FieldTurn.EndOf"/>.</param>
    public BattleGround(Vector2 size, Func<int, int, Land> landAt, PlaceShape? place, BuildStyle houses, Vector2I defenders)
    {
        _scenery = new Scenery(_brush) { Fog = Shade * 0.6f };
        _houses = houses;
        _field = new Rect2(Vector2.Zero, size);
        _seen = SeenForEachTile * (size.X + size.Y);
        _isMirrored = defenders is { X: -1, Y: 0 } or { X: 0, Y: 1 };
        defenders = _isMirrored ? new Vector2I(defenders.Y, defenders.X) : defenders;
        _attackers = -defenders;
        float edge = _isMirrored ? size.Y : size.X;
        _gate = new Vector2(defenders switch { { X: 0 } => 0.5f * edge, { X: -1 } => 2, _ => Beside * edge }, 0);
        _here = FieldFrom(landAt);
        _seed = landAt(0, 0).Hash;
        Land unknown = _here with { Shape = _here.Shape == LandShape.Water ? LandShape.Water : LandShape.Plain };
        _landAt = (x, y) => landAt(x, y) is { IsUnknown: false } land ? land : unknown;
        if (place is { } shape)
        {
            // It stands behind those who defend it. But when they start at the lower end, it would hide them there, and the whole
            // field with them. So then it is beside the field, as close to them as that goes.
            float reach = Scenery.MeasuresOf(shape).Reach * Closer;
            float far = -reach - 1.2f;
            _place = (shape, Mirrored(defenders is { X: -1, Y: -1 } ? new Vector2(far, far) : new Vector2(_gate.X, far)), reach);
        }
    }

    /// <summary>Of the field.</summary>
    public Color Color => _here.Color;

    /// <summary>The part of the brush with everything that stands beside the field, once it has been painted.</summary>
    public (int From, int To) Standing { get; private set; }

    /// <param name="owner">Colour of whoever owns the place.</param>
    /// <returns>A brush with all of it. Nothing on it changes during the battle.</returns>
    public Brush Paint(Color owner)
    {
        // The corners of what can be seen, in tiles of the map.
        int side = Patch * Mathf.CeilToInt(((_seen.X / Ground.TileWidth) + (_seen.Y / Ground.TileHeight)) / Scale / Patch);

        Color far = _here.Color;
        Rect2 all = _field.Grow(Farthest);
        _brush.Quad(
            Ground.ToView(all.Position.X, all.Position.Y), Ground.ToView(all.End.X, all.Position.Y), Ground.ToView(all.End.X, all.End.Y), Ground.ToView(all.Position.X, all.End.Y), far, far);

        // Growth is painted here instead, because close by it has another size than on the map.
        Brush flat = new();
        LandPainter land = new(_brush, flat, growth: new Brush(), veil: new Brush(), mist: new Brush(), Scale / Closer);
        Vector2 middle = Ground.ToView(_field.GetCenter().X, _field.GetCenter().Y);
        _brush.Move(middle, Closer);
        flat.Move(middle, Closer);
        for (int y = -side; y < side; y += Patch)
        {
            for (int x = -side; x < side; x += Patch)
            {
                if (IsSeen(MiddleOf(x, y) + (Vector2.One * Scale * (Patch - 1) / 2f), Patch * Scale))
                {
                    land.Paint(new Vector2I(x, y), Patch, GroundAt);
                }
            }
        }

        _brush.Move(Vector2.Zero, 1);
        FieldPainter floor = new(_brush, new Rect2(Vector2.Zero, Mirrored(_field.Size)), at => ShownAt(Mirrored(at)), _here, _place?.Shape, _gate, _attackers, Mirrored, _seed);
        Patches();
        floor.PaintFloor();
        _brush.Append(flat);
        floor.PaintLitter();
        Surroundings();
        Edge();
        List<(float Depth, Action Draw)> things = [];
        if (_place is { } place)
        {
            things.Add((place.At.X + place.At.Y, () => DrawPlace(place.Shape, place.At, owner)));
        }

        for (int y = -side; y < side; y++)
        {
            for (int x = -side; x < side; x++)
            {
                if (IsSeen(MiddleOf(x, y), 8))
                {
                    AddGrowth(x, y, things);
                }
            }
        }

        AddRows(things);

        int before = _brush.Mark;
        foreach ((float _, Action draw) in things.OrderBy(thing => thing.Depth))
        {
            draw();
        }

        Standing = (before, _brush.Mark);
        return _brush;
    }

    /// <param name="size">Of what is there, in tiles.</param>
    private bool IsSeen(Vector2 at, float size)
    {
        Vector2 aside = Ground.ToView(at.X - _field.GetCenter().X, at.Y - _field.GetCenter().Y).Abs();
        return aside.X <= _seen.X + (size * Ground.TileWidth / 2) && aside.Y <= _seen.Y + (size * Ground.TileHeight / 2);
    }

    /// <summary>The middle of a tile of the map, on the battlefield.</summary>
    private Vector2 MiddleOf(int x, int y) => _field.GetCenter() + (new Vector2(x, y) * Scale);

    /// <summary>Nobody fights in deep water or on a peak, so the field itself is all like the tile where the armies met. Only roads cross it.</summary>
    private Land GroundAt(int x, int y)
    {
        Land land = _landAt(x, y);
        bool isInside = _field.Grow(Scale / 2f).HasPoint(MiddleOf(x, y));
        if ((isInside && land.Shape != LandShape.Road) || (IsAtPlace(MiddleOf(x, y), Scale) && land.Shape is LandShape.Water))
        {
            land = _here;
        }

        return land with { Hash = LandPainter.HashOf(x, y), IsBare = land.Shape != LandShape.Road };
    }

    /// <summary>A battle on a road takes place on the land that the road leads through.</summary>
    private static Land FieldFrom(Func<int, int, Land> landAt)
    {
        Land here = landAt(0, 0);
        IEnumerable<Land> beside = Enumerable.Range(0, 9).Select(number => landAt((number % 3) - 1, (number / 3) - 1));
        return here.Shape == LandShape.Road ? beside.FirstOrDefault(land => !land.IsUnknown && land.Shape is not (LandShape.Road or LandShape.Water), here with { Shape = LandShape.Plain }) : here;
    }

    /// <summary>The shade outside of the field.</summary>
    private void Surroundings()
    {
        const int Steps = 5;
        for (int step = 0; step <= Steps; step++)
        {
            // From nothing to all of it, and then the same as far as anybody can see.
            Vector2[] inner = Around(Dusk * step / Steps);
            Vector2[] outer = Around(step < Steps ? Dusk * (step + 1) / Steps : Farthest);
            Color from = new(0, 0, 0, Shade * Mathf.SmoothStep(0, Steps, step));
            Color to = new(0, 0, 0, Shade * Mathf.SmoothStep(0, Steps, Math.Min(step + 1, Steps)));
            for (int point = 0; point < inner.Length; point++)
            {
                int next = (point + 1) % inner.Length;
                _brush.Quad(inner[point], inner[next], outer[next], outer[point], from, to);
            }
        }

        // The corners of the field, so far away from it and round.
        Vector2[] Around(float far)
        {
            const int Parts = 6;
            Vector2[] corners = [_field.Position, new(_field.End.X, _field.Position.Y), _field.End, new(_field.Position.X, _field.End.Y)];
            return [.. corners.SelectMany((corner, side) => Enumerable.Range(0, Parts + 1).Select(part =>
            {
                Vector2 at = corner + (Vector2.FromAngle((Mathf.Pi / 2 * (side + 2 + ((float)part / Parts)))) * far);
                return Ground.ToView(at.X, at.Y);
            }))];
        }
    }

    /// <summary>Tall grass and flat stones where the field ends, and in water only stones. Nobody goes farther.</summary>
    private void Edge()
    {
        (Vector2 From, Vector2 To, Vector2 Out)[] sides =
        [
            (_field.Position, new(_field.End.X, _field.Position.Y), Vector2.Up),
            (new(_field.End.X, _field.Position.Y), _field.End, Vector2.Right),
            (_field.End, new(_field.Position.X, _field.End.Y), Vector2.Down),
            (new(_field.Position.X, _field.End.Y), _field.Position, Vector2.Left),
        ];
        int number = 0;
        foreach ((Vector2 from, Vector2 to, Vector2 way) in sides)
        {
            float length = from.DistanceTo(to);
            for (float along = 0.2f; along < length; along += 0.42f)
            {
                uint hash = LandPainter.HashOf(++number, 7);
                Vector2 at = from.MoveToward(to, along + (hash % 7 * 0.03f)) + (way * (0.12f + (hash / 7 % 9 * 0.025f)));
                Land land = LandUnder(at);
                bool isWet = land.Shape == LandShape.Water;
                if (land.Shape == LandShape.Road || isWet != (_here.Shape == LandShape.Water))
                {
                    continue;
                }

                Vector2 foot = Ground.ToView(at.X, at.Y);
                if (hash / 63 % 4 == 0)
                {
                    float size = 1 + (hash / 252 % 5 / 5f);
                    Color stone = new Color("8d857a").Lerp(land.Color, 0.25f);
                    _brush.Disc(at + new Vector2(0.04f, 0.02f), 0.12f * size, new Color(0, 0, 0, 0.3f), new Color(0, 0, 0, 0), corners: 10);
                    _brush.Fan(foot + (new Vector2(-1, -5) * size), stone.Lightened(0.2f), [
                        (foot + (new Vector2(-7, -1) * size), stone.Lightened(0.05f)), (foot + (new Vector2(-4, -6) * size), stone.Lightened(0.25f)), (foot + (new Vector2(3, -7) * size), stone.Lightened(0.1f)),
                        (foot + (new Vector2(7, -2) * size), stone.Darkened(0.25f)), (foot + (new Vector2(3, 2) * size), stone.Darkened(0.35f)), (foot + (new Vector2(-4, 2) * size), stone.Darkened(0.2f))]);
                    continue;
                }

                if (isWet)
                {
                    continue;
                }

                Color grass = land.Color.Darkened(0.28f);
                for (int blade = -2; blade <= 2; blade++)
                {
                    Vector2 root = foot + new Vector2(blade * 2.6f, 1 - Math.Abs(blade));
                    Vector2 tip = root + new Vector2((blade * 2.2f) + (hash % 5) - 2, -9 - ((hash >> (blade + 4)) % 6));
                    _brush.Quad(root - new Vector2(1.3f, 0), root + new Vector2(1.3f, 0), tip, tip, grass, grass.Lightened(0.18f));
                }
            }
        }
    }

    /// <summary>Lighter and darker spots, grass, flowers and small stones, so that one sees how the view and the figures move over the ground.</summary>
    private void Patches()
    {
        const int Beyond = 14;
        const float SpotsPerTile = 0.046f;
        const float DetailsPerTile = 0.65f;
        bool isWet = _here.Shape == LandShape.Water;
        float tiles = _field.Grow(Beyond).Area;
        int spots = Mathf.RoundToInt(SpotsPerTile * tiles);
        for (int number = 0; number < spots + Mathf.RoundToInt(DetailsPerTile * tiles); number++)
        {
            uint hash = LandPainter.HashOf(number, 5);
            Vector2 at = new Vector2(hash % 9973 / 9973f, hash / 9973 % 9941 / 9941f) * (_field.Size + (2 * Beyond * Vector2.One)) - (Beyond * Vector2.One);
            uint kind = LandPainter.HashOf(number, 6);
            bool isInside = _field.HasPoint(at);
            Land land = LandUnder(at);

            // Nothing lies across the border, on a road or on the water.
            float room = number < spots ? 2.2f : 0.3f;
            if (land.Shape is LandShape.Road || (land.Shape == LandShape.Water && !(isWet && isInside)) || (isInside ? !_field.Grow(-room).HasPoint(at) : _field.Grow(room).HasPoint(at)))
            {
                continue;
            }

            Color color = land.Color.Darkened(land.Fog);
            if (number < spots)
            {
                Color middle = number % 2 == 0 ? color.Lightened(0.07f) : color.Darkened(0.08f);
                float radius = 1 + (kind % 100 / 60f);
                if (((Vector2[])[Vector2.Left, Vector2.Right, Vector2.Up, Vector2.Down]).All(way => IsAlike(LandUnder(at + (way * radius)), land)))
                {
                    _brush.Disc(at, radius, middle, new Color(middle, 0));
                }

                continue;
            }

            Vector2 foot = Ground.ToView(at.X, at.Y);
            if (land.Shape == LandShape.Water)
            {
                if (kind % 4 == 0)
                {
                    Color light = new(color.Lightened(0.3f), 0.55f);
                    _brush.Quad(foot - new Vector2(16, 0), foot + new Vector2(0, -2), foot + new Vector2(16, 0), foot + new Vector2(0, 2), light, light);
                }
            }
            else if (kind % 11 == 0)
            {
                Color stone = new Color("857d74").Lerp(color, 0.35f);
                _brush.Quad(foot + new Vector2(-5, 0), foot + new Vector2(-2, -5), foot + new Vector2(4, -4), foot + new Vector2(6, 1), stone.Lightened(0.12f), stone.Darkened(0.2f));
            }
            else if (kind % 13 == 0 && land.Shape is LandShape.Meadow)
            {
                Color flower = (kind / 13 % 3) switch { 0 => new Color("f0ead2"), 1 => new Color("e8c84a"), _ => new Color("b98ad0") };
                for (int bloom = 0; bloom < 4; bloom++)
                {
                    Vector2 middle = foot + new Vector2((bloom * 7) - 10, (bloom * 5 % 7) - 4);
                    _brush.Quad(middle - new Vector2(1.8f, 0), middle - new Vector2(0, 1.8f), middle + new Vector2(1.8f, 0), middle + new Vector2(0, 1.8f), flower, flower.Darkened(land.Fog));
                }
            }
            else
            {
                Color grass = color.Darkened(0.2f);
                for (int blade = -1; blade <= 1; blade++)
                {
                    Vector2 root = foot + new Vector2(blade * 2.5f, 0);
                    Vector2 tip = foot + new Vector2(blade * 6, -6 - (kind / 7 % 7));
                    _brush.Quad(root - new Vector2(1.2f, 0), root + new Vector2(1.2f, 0), tip, tip, grass, grass.Lightened(0.1f));
                }
            }
        }
    }

    /// <summary>From the tiles that are shown to those of a field whose place is always at the upper right, and back.</summary>
    private Vector2 Mirrored(Vector2 at) => _isMirrored ? new Vector2(at.Y, at.X) : at;

    /// <summary>What the map shows at a point of the battlefield, also where the field itself hides it.</summary>
    private Land ShownAt(Vector2 at)
    {
        Vector2 tile = (at - _field.GetCenter()) / Scale;
        return _landAt(Mathf.RoundToInt(tile.X), Mathf.RoundToInt(tile.Y));
    }

    private Land LandUnder(Vector2 at)
    {
        Vector2 tile = (at - _field.GetCenter()) / Scale;
        return GroundAt(Mathf.RoundToInt(tile.X), Mathf.RoundToInt(tile.Y));
    }

    /// <summary>Whether there is no shore and no edge of a road between them.</summary>
    private static bool IsAlike(Land one, Land other) => one.Shape != LandShape.Road && (one.Shape == LandShape.Water) == (other.Shape == LandShape.Water);

    private void DrawPlace(PlaceShape shape, Vector2 at, Color owner)
    {
        _brush.Move(Ground.ToView(at.X, at.Y), Closer);
        _scenery.Outline = 0.35f;
        _scenery.Place(shape, Vector2.Zero, owner, 3, _houses);
        _scenery.Outline = 1.2f;
        _brush.Move(Vector2.Zero, 1);
    }

    /// <summary>Whether a point belongs to the ground of the place, or is no farther from it than this.</summary>
    private bool IsAtPlace(Vector2 at, float room) => _place is { } place && Math.Max(Math.Abs(at.X - place.At.X), Math.Abs(at.Y - place.At.Y)) <= place.Reach + room;

    private void AddGrowth(int x, int y, List<(float Depth, Action Draw)> things)
    {
        Land land = _landAt(x, y);
        uint hash = LandPainter.HashOf(x, y);
        switch (land.Shape)
        {
            case LandShape.Trees:
                for (int tree = 0; tree < 3; tree++)
                {
                    float size = 2.5f + Part(tree * 5) + (tree == 0 ? 0.5f : 0);
                    int kind = (int)((hash >> tree) % 97);
                    Add(new Vector2((tree % 2 == 0 ? -0.8f : 0.7f) + Part((tree * 3) + 2), tree - 1.2f + Part((tree * 4) + 1)), size, 0.35f * size, at => _scenery.Tree(at, size, land.Color, kind));
                }

                break;
            case LandShape.Hills when hash % 3 != 0:
                float wide = 4 + (2 * Part(8));
                Color color = LandPainter.HillColor(land, Part(12) / 2);
                Add(new Vector2(Part(0), Part(4)), 0.3f * wide, 0.45f * wide, at => _scenery.Hill(at, wide, color));
                break;
            case LandShape.Peaks:
                float high = 3.6f + (3 * Part(8));
                Add(new Vector2(Part(0), Part(4)), 1.3f * high, 0.6f * high, at => _scenery.Peak(at, high, land.Color, (int)(hash % 101)));
                break;
            case LandShape.Reeds:
                for (int bush = 0; bush < 3; bush++)
                {
                    float tall = 1.3f + Part(bush * 4);
                    Add(new Vector2(bush - 1 + Part(bush), Part(bush + 9) - 0.5f), 0.4f * tall, 0.3f, at => _scenery.Reeds(at, tall, land.Color));
                }

                break;
            case LandShape.Meadow when hash % 23 == 0:
                Add(Vector2.Zero, 2.8f, 1, at => _scenery.Tree(at, 2.6f + Part(4), land.Fit(new Color("3e6b3a"), LandShape.Trees), (int)(hash % 97)));
                break;
            default:
                break;
        }

        // From 0 to almost 1.
        float Part(int shift) => ((hash >> shift) & 15) / 16f;

        void Add(Vector2 aside, float high, float reach, Action<Vector2> draw) => this.Add(things, MiddleOf(x, y) + aside, high, reach, draw);
    }

    /// <summary>Something that stands beside the field, unless it would stand on it, in the place or in front of either.</summary>
    /// <param name="high">Of its top, in tiles.</param>
    /// <param name="reach">From its middle to its sides.</param>
    private void Add(List<(float Depth, Action Draw)> things, Vector2 at, float high, float reach, Action<Vector2> draw)
    {
        if (!_field.Grow(reach + 0.4f).HasPoint(at) && !IsAtPlace(at, reach + 0.8f) && !Hides(at, high, reach))
        {
            things.Add((at.X + at.Y, () => draw(at)));
        }
    }

    /// <summary>
    /// Whether something would cover a part of the field or of the place, seen from where we look. What is as high as a tile
    /// covers more than one tile of the ground behind it.
    /// </summary>
    private bool Hides(Vector2 at, float high, float reach)
    {
        // The ground that lies behind it, straight up on the screen, as far as its top is seen.
        float covered = (Ground.ToView(0, 0).Y - Ground.ToView(0, 0, high).Y) / Ground.TileHeight;
        for (float back = 0; back <= covered; back += 0.5f)
        {
            if (_field.Grow(reach).HasPoint(at - (back * Vector2.One)) || IsAtPlace(at - (back * Vector2.One), reach))
            {
                return true;
            }
        }

        return false;
    }
}
