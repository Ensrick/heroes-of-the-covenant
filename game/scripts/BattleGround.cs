using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Paints where a battle takes place: an open field, and around it the land that the map shows there, seen from close by. What
/// grows or stands there never hides anybody on the field.
/// </summary>
internal sealed class BattleGround
{
    /// <summary>How many tiles of the battle one tile of the map measures here.</summary>
    public const int Scale = 3;

    /// <summary>Everything outside of the field is a little darker, so that one sees where it ends.</summary>
    private const float Shade = 0.24f;

    /// <summary>Roads are drawn for the map. This makes them wide enough for a cart beside the figures.</summary>
    private const float Closer = 6;

    /// <summary>
    /// How far from the middle of the field the land goes on, in points of the view. The camera stays above the field, so nobody
    /// sees more of it, unless their screen is far wider or higher than usual. There it ends in bare ground.
    /// </summary>
    private static readonly Vector2 Seen = new(3900, 1900);

    /// <summary>The land is painted in squares of this many tiles of the map, and only those that can be seen.</summary>
    private const int Patch = 8;

    private readonly Brush _brush = new();
    private readonly Scenery _scenery;
    private readonly Rect2 _field;
    private readonly Func<int, int, Land> _landAt;
    private readonly Land _here;

    /// <summary>The place that is attacked, and how far it reaches.</summary>
    private readonly (PlaceShape Shape, Vector2 At, float Reach)? _place;

    /// <param name="width">Of the field, in tiles.</param>
    /// <param name="height">Of the field, in tiles.</param>
    /// <param name="landAt">
    /// What lies around the battle, in tiles of the map from there. The battle itself is at 0, 0. What nobody has seen yet looks
    /// like the land of the battle.
    /// </param>
    /// <param name="place">Whose people defend it, or null for a fight in the open.</param>
    public BattleGround(int width, int height, Func<int, int, Land> landAt, PlaceShape? place)
    {
        _scenery = new Scenery(_brush) { Fog = Shade * 0.6f };
        _field = new Rect2(0, 0, width, height);
        _here = FieldFrom(landAt);
        Land unknown = _here with { Shape = _here.Shape == LandShape.Water ? LandShape.Water : LandShape.Plain };
        _landAt = (x, y) => landAt(x, y) is { IsUnknown: false } land ? land : unknown;
        if (place is { } shape)
        {
            // Beside the field, where it hides nobody, on the side of those who defend it.
            float reach = Scenery.MeasuresOf(shape).Reach * Closer;
            _place = (shape, new Vector2(width * 0.7f, -reach - 1.2f), reach);
        }
    }

    /// <summary>Of the field.</summary>
    public Color Color => _here.Color;

    /// <param name="owner">Colour of whoever owns the place.</param>
    /// <returns>A brush with all of it. Nothing on it changes during the battle.</returns>
    public Brush Paint(Color owner)
    {
        // The corners of what can be seen, in tiles of the map.
        int side = Patch * Mathf.CeilToInt(((Seen.X / Ground.TileWidth) + (Seen.Y / Ground.TileHeight)) / Scale / Patch);

        const float Farthest = 100;
        Color far = _here.Color.Darkened(Shade);
        Rect2 all = _field.Grow(Farthest);
        _brush.Quad(
            Ground.ToView(all.Position.X, all.Position.Y), Ground.ToView(all.End.X, all.Position.Y), Ground.ToView(all.End.X, all.End.Y), Ground.ToView(all.Position.X, all.End.Y), far, far);

        // Growth is painted here instead, because close by it has another size than on the map.
        Brush flat = new();
        LandPainter land = new(_brush, flat, new Brush(), Scale / Closer);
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

        _brush.Append(flat);
        _brush.Move(Vector2.Zero, 1);
        Border();
        Patches();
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

        foreach ((float _, Action draw) in things.OrderBy(thing => thing.Depth))
        {
            draw();
        }

        return _brush;
    }

    /// <param name="size">Of what is there, in tiles.</param>
    private bool IsSeen(Vector2 at, float size)
    {
        Vector2 aside = Ground.ToView(at.X - _field.GetCenter().X, at.Y - _field.GetCenter().Y).Abs();
        return aside.X <= Seen.X + (size * Ground.TileWidth / 2) && aside.Y <= Seen.Y + (size * Ground.TileHeight / 2);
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

        return land with { Hash = LandPainter.HashOf(x, y), Fog = isInside ? 0 : Shade, IsBare = true };
    }

    /// <summary>A battle on a road takes place on the land that the road leads through.</summary>
    private static Land FieldFrom(Func<int, int, Land> landAt)
    {
        Land here = landAt(0, 0);
        IEnumerable<Land> beside = Enumerable.Range(0, 9).Select(number => landAt((number % 3) - 1, (number / 3) - 1));
        return here.Shape == LandShape.Road ? beside.FirstOrDefault(land => !land.IsUnknown && land.Shape is not (LandShape.Road or LandShape.Water), here with { Shape = LandShape.Plain }) : here;
    }

    /// <summary>A line on the ground that nobody crosses.</summary>
    private void Border()
    {
        const float Half = 0.05f;
        Color line = new(0, 0, 0, 0.35f);
        Rect2 inner = _field.Grow(Half);
        Rect2 outer = _field.Grow(3 * Half);
        Strip(outer.Position, new Vector2(outer.End.X, inner.Position.Y));
        Strip(new Vector2(outer.Position.X, inner.End.Y), outer.End);
        Strip(new Vector2(outer.Position.X, inner.Position.Y), new Vector2(inner.Position.X, inner.End.Y));
        Strip(new Vector2(inner.End.X, inner.Position.Y), new Vector2(outer.End.X, inner.End.Y));

        void Strip(Vector2 from, Vector2 to) => _brush.Quad(
            Ground.ToView(from.X, from.Y), Ground.ToView(to.X, from.Y), Ground.ToView(to.X, to.Y), Ground.ToView(from.X, to.Y), line, line);
    }

    /// <summary>Lighter and darker spots, grass, flowers and small stones, so that one sees how the view and the figures move over the ground.</summary>
    private void Patches()
    {
        const int Beyond = 14;
        bool isWet = _here.Shape == LandShape.Water;
        for (int number = 0; number < 1500; number++)
        {
            uint hash = LandPainter.HashOf(number, 5);
            Vector2 at = new Vector2(hash % 9973 / 9973f, hash / 9973 % 9941 / 9941f) * (_field.Size + (2 * Beyond * Vector2.One)) - (Beyond * Vector2.One);
            uint kind = LandPainter.HashOf(number, 6);
            bool isInside = _field.HasPoint(at);
            Land land = LandUnder(at);

            // Nothing lies across the border, on a road or on the water.
            float room = number < 90 ? 2.2f : 0.3f;
            if (land.Shape is LandShape.Road || (land.Shape == LandShape.Water && !(isWet && isInside)) || (isInside ? !_field.Grow(-room).HasPoint(at) : _field.Grow(room).HasPoint(at)))
            {
                continue;
            }

            Color color = land.Color.Darkened(land.Fog);
            if (number < 90)
            {
                Color middle = number % 2 == 0 ? color.Lightened(0.08f) : color.Darkened(0.09f);
                float radius = 1 + (kind % 100 / 80f);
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
                    Vector2 tip = foot + new Vector2(blade * 5, -5 - (kind / 7 % 5));
                    _brush.Quad(root - new Vector2(1, 0), root + new Vector2(1, 0), tip, tip, grass, grass);
                }
            }
        }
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
        _scenery.Place(shape, Vector2.Zero, owner, 3);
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
                Color color = land.Color.Lightened(0.08f * Part(12));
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
                Add(Vector2.Zero, 2.8f, 1, at => _scenery.Tree(at, 2.6f + Part(4), new Color("3e6b3a"), (int)(hash % 97)));
                break;
            default:
                break;
        }

        // From 0 to almost 1.
        float Part(int shift) => ((hash >> shift) & 15) / 16f;

        void Add(Vector2 aside, float high, float reach, Action<Vector2> draw)
        {
            Vector2 at = MiddleOf(x, y) + aside;
            if (_field.Grow(reach + 0.4f).HasPoint(at) || IsAtPlace(at, reach + 0.8f) || Hides(at, high, reach))
            {
                return;
            }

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
