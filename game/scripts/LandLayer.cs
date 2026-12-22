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
    private readonly Brush _ground = new();
    private readonly Brush _flat = new();
    private readonly Brush _growth = new();
    private readonly LandPainter _painter;

    /// <summary>All growth lies in front of all roads, and these in front of all ground, whichever patch they belong to.</summary>
    private readonly Node2D _lower = new();
    private readonly Node2D _middle = new();
    private readonly Node2D _upper = new();

    /// <summary>What the map was like when all patches were last compared with it.</summary>
    private object? _version;

    /// <param name="step">How far apart the middles of two tiles are, in the tiles of <see cref="Ground"/>.</param>
    public LandLayer(float step)
    {
        _painter = new LandPainter(_ground, _flat, _growth, step);
        ShowBehindParent = true;
        AddChild(_lower);
        AddChild(_middle);
        AddChild(_upper);
    }

    /// <summary>Has some patches painted, and forgets all others.</summary>
    /// <param name="shown">See <see cref="PatchOf"/>.</param>
    /// <param name="landAt">What is where. The tiles count on beyond the edges of the map.</param>
    /// <param name="version">The same thing for as long as no land can have changed. Then a camera that moves costs next to nothing.</param>
    public void Show(IReadOnlySet<Vector2I> shown, Func<int, int, Land> landAt, object version)
    {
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

            _ground.Clear();
            _flat.Clear();
            _growth.Clear();
            _painter.Paint(patch * PatchSize, PatchSize, landAt);
            _patches[patch] = new Patch(stamp, ItemOf(_ground, _lower, patch), ItemOf(_flat, _middle, patch), ItemOf(_growth, _upper, patch));
        }
    }

    /// <summary>The patch that a tile belongs to.</summary>
    public static Vector2I PatchOf(Vector2I cell) => new(Mathf.FloorToInt((float)cell.X / PatchSize), Mathf.FloorToInt((float)cell.Y / PatchSize));

    public override void _ExitTree()
    {
        foreach (Patch patch in _patches.Values)
        {
            Free(patch);
        }

        _patches.Clear();
    }

    private static void Free(Patch patch)
    {
        RenderingServer.FreeRid(patch.Ground);
        RenderingServer.FreeRid(patch.Flat);
        RenderingServer.FreeRid(patch.Growth);
    }

    /// <summary>Nearer patches are drawn later.</summary>
    private static Rid ItemOf(Brush brush, Node2D parent, Vector2I patch)
    {
        Rid item = RenderingServer.CanvasItemCreate();
        RenderingServer.CanvasItemSetParent(item, parent.GetCanvasItem());
        RenderingServer.CanvasItemSetDrawIndex(item, patch.X + patch.Y);
        brush.DrawOn(item);
        return item;
    }

    /// <summary>The same number as long as the patch looks the same. The painter looks two tiles beyond it.</summary>
    private static int StampOf(Vector2I patch, Func<int, int, Land> landAt)
    {
        HashCode stamp = default;
        for (int y = -2; y < PatchSize + 2; y++)
        {
            for (int x = -2; x < PatchSize + 2; x++)
            {
                stamp.Add(landAt((patch.X * PatchSize) + x, (patch.Y * PatchSize) + y));
            }
        }

        return stamp.ToHashCode();
    }

    private readonly record struct Patch(int Stamp, Rid Ground, Rid Flat, Rid Growth);
}
