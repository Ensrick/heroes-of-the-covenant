using Godot;

namespace Covenant.Game;

/// <summary>
/// The land under a map. It is painted in square patches, each of them once, and after that only moved with the camera. A patch
/// is painted again when something in it has changed.
/// </summary>
internal sealed partial class LandLayer : Node2D
{
    public const int PatchSize = 16;
    private readonly Dictionary<Vector2I, Patch> _patches = [];

    /// <summary>Ground, what lies on it, growth, the veil over what is unknown, and mist. Each lies in front of all that come before it, whichever patch they belong to.</summary>
    private readonly Brush[] _brushes = [new(), new(), new(), new(), new()];
    private readonly Node2D[] _layers = [new(), new(), new(), new(), new()];
    private readonly LandPainter _painter;
    private readonly Brush _dry = new();
    private GroundPaint? _paint;

    /// <summary>What the map was like when all patches were last compared with it.</summary>
    private object? _version;

    /// <param name="step">How far apart the middles of two tiles are, in the tiles of <see cref="Ground"/>.</param>
    public LandLayer(float step)
    {
        _painter = new LandPainter(_brushes[0], _brushes[1], _brushes[2], _brushes[3], _brushes[4], step);
        ShowBehindParent = true;
        foreach (Node2D layer in _layers)
        {
            AddChild(layer);
        }
    }

    /// <summary>Has some patches painted, and forgets all others.</summary>
    /// <param name="shown">See <see cref="PatchOf"/>.</param>
    /// <param name="landAt">What is where. The tiles count on beyond the edges of the map.</param>
    /// <param name="version">The same thing for as long as no land can have changed. Then a camera that moves costs next to nothing.</param>
    public void Show(IReadOnlySet<Vector2I> shown, Func<int, int, Land> landAt, object version, GroundPaint? paint = null)
    {
        if (paint != _paint)
        {
            ClearPatches();
            _paint = paint;
            _painter.Dry = paint is null ? null : _dry;
        }

        foreach (Vector2I far in _patches.Keys.Where(patch => !shown.Contains(patch)).ToList())
        {
            Free(_patches[far]);
            _patches.Remove(far);
        }

        bool isSame = ReferenceEquals(version, _version);
        _version = version;
        foreach (Vector2I patch in shown)
        {
            bool isPainted = _patches.TryGetValue(patch, out Patch old);
            if (isSame && isPainted)
            {
                continue;
            }

            int stamp = StampOf(patch, landAt);
            if (isPainted)
            {
                if (old.Stamp == stamp)
                {
                    continue;
                }

                Free(old);
            }

            foreach (Brush brush in _brushes)
            {
                brush.Clear();
            }

            _dry.Clear();
            Land[] lands = _painter.Paint(patch * PatchSize, PatchSize, landAt);
            _patches[patch] = new Patch(stamp, [.. _brushes.Zip(_layers, (brush, layer) => ItemOf(brush, layer, patch, lands))]);
        }
    }

    /// <summary>The patch that a tile belongs to.</summary>
    public static Vector2I PatchOf(Vector2I cell) => new(Mathf.FloorToInt((float)cell.X / PatchSize), Mathf.FloorToInt((float)cell.Y / PatchSize));

    public override void _ExitTree() => ClearPatches();

    private void ClearPatches()
    {
        foreach (Patch patch in _patches.Values)
        {
            Free(patch);
        }

        _patches.Clear();
    }

    private static void Free(Patch patch)
    {
        foreach (Rid item in patch.Items)
        {
            RenderingServer.FreeRid(item);
        }
    }

    /// <summary>
    /// When a patch is drawn: nearer ones later, and those on the same height of the screen from left to right, as the tiles in them.
    /// No two have the same number, or the one that came into view first would be drawn first, and that depends on where the camera
    /// came from.
    /// </summary>
    internal static int PlaceOf(Vector2I patch)
    {
        // More than there are beside each other on any screen.
        const int Row = 1024;
        return ((patch.X + patch.Y) * Row) + patch.X;
    }

    private Rid ItemOf(Brush brush, Node2D parent, Vector2I patch, Land[] lands)
    {
        Rid item = RenderingServer.CanvasItemCreate();
        RenderingServer.CanvasItemSetParent(item, parent.GetCanvasItem());
        RenderingServer.CanvasItemSetDrawIndex(item, PlaceOf(patch));
        if (brush == _brushes[0] && _paint is not null)
        {
            _dry.DrawOn(item);
            _paint.DrawOn(item, patch * PatchSize, lands);
        }

        brush.DrawOn(item);
        return item;
    }

    /// <summary>The same number as long as the patch looks the same.</summary>
    private static int StampOf(Vector2I patch, Func<int, int, Land> landAt)
    {
        HashCode stamp = default;
        for (int y = -LandPainter.Beyond; y < PatchSize + LandPainter.Beyond; y++)
        {
            for (int x = -LandPainter.Beyond; x < PatchSize + LandPainter.Beyond; x++)
            {
                stamp.Add(landAt((patch.X * PatchSize) + x, (patch.Y * PatchSize) + y));
            }
        }

        return stamp.ToHashCode();
    }

    private readonly record struct Patch(int Stamp, Rid[] Items);
}
