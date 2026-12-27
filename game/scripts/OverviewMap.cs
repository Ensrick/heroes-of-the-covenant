using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Whose a place or an army on a small map is.</summary>
internal enum MarkKind
{
    Nobody,
    Other,
    Own,
}

/// <summary>A place or an army on a small map.</summary>
internal readonly record struct Mark(GridPoint Tile, Color Color, MarkKind Whose, bool IsArmy = false);

/// <summary>
/// The whole world, small and in a corner, seen from the same angle as the large map. A frame shows which part of it is on the
/// screen, and a click goes there. Where the player chooses among the land in reach, a line goes around it. The world has no edges, so the
/// picture has to be cut somewhere: as far as possible from where the player began, and there for the whole game.
/// </summary>
internal sealed partial class OverviewMap : Control
{
    /// <summary>A part of the width of the screen, between these two.</summary>
    private const float Share = 0.2f;
    private const float Narrowest = 130;
    private const float Widest = 300;
    private const float Margin = 6;

    /// <summary>While the computer plays, the world changes many times in a second.</summary>
    private const ulong PauseMs = 150;
    private static readonly Color Edge = new("a5854c");

    private TileView? _view;
    private GridPoint _middle;
    private Torus _grid = null!;
    private float _scale;
    private ImageTexture? _land;

    /// <summary>What the picture was made from, and when.</summary>
    private object? _version;
    private ulong _painted;
    private Rect2 _seen;
    private (GridPoint Centre, int Distance)? _reach;

    /// <summary>Whether the left button went down here and has not been released since.</summary>
    private bool _isDragged;

    public OverviewMap()
    {
        TooltipText = "The whole world, with the place where you began in the middle.\nA click shows that part of it. The frame is what you see now.";
        MouseDefaultCursorShape = CursorShape.PointingHand;

        // Beyond its edges there is nothing to blend with.
        (TextureFilter, TextureRepeat) = (TextureFilterEnum.Linear, TextureRepeatEnum.Disabled);
    }

    /// <summary>The part of the screen that no bar covers.</summary>
    public required Func<Rect2> FreeArea { get; init; }

    /// <summary>Marks and lines shrink with the map. On a small one they would hide the land and each other.</summary>
    private float SizeOfMarks => Math.Min(1, Size.X / Widest);

    /// <summary>How wide the largest mark is.</summary>
    internal float WidestMark => 10 * SizeOfMarks;

    /// <param name="middle">Stays in the middle.</param>
    public void Begin(TileView view, GridPoint middle)
    {
        (_view, _grid, _middle, _version) = (view, view.Grid, middle, null);
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree() && _view is not null)
        {
            Refresh();
        }
    }

    public override bool _HasPoint(Vector2 point) => _view is not null && Geometry2D.IsPointInPolygon(point, Corners());

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            _isDragged = button.Pressed;
        }
        else if (@event is InputEventMouseMotion motion)
        {
            _isDragged &= motion.ButtonMask.HasFlag(MouseButtonMask.Left);
        }
        else
        {
            return;
        }

        if (_isDragged)
        {
            Vector2 cell = TileView.CellOf((((InputEventMouse)@event).Position - (Size / 2)) / _scale);
            _view!.Focus(_grid.Wrap(_middle.X + Mathf.RoundToInt(cell.X), _middle.Y + Mathf.RoundToInt(cell.Y)));
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        if (_view is null || _land is null)
        {
            return;
        }

        Vector2[] corners = Corners();
        Color[] unchanged = [Colors.White];
        Vector2[] picture = [Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down];
        DrawPolygon(corners, unchanged, picture, _land);
        DrawPolyline([.. corners, corners[0]], Edge, 2 * SizeOfMarks, antialiased: true);
        foreach (Mark mark in _view.Marks.OrderBy(mark => mark.IsArmy).ThenBy(mark => mark.Whose))
        {
            DrawMark(mark, PointOf(mark.Tile));
        }

        // The part on the screen can reach over an edge of the picture, and then the rest of it is on the other side.
        Vector2 half = _seen.Size * _scale / 2;
        DrawAround(TileView.CellOf(_seen.GetCenter()), [-half, new Vector2(half.X, -half.Y), half, new Vector2(-half.X, half.Y)]);
        if (_reach is { } reach)
        {
            DrawAround(new Vector2(reach.Centre.X, reach.Centre.Y), [.. TileView.CornersOf(reach.Distance).Select(corner => TileView.PointOf(corner) * _scale)]);
        }

        void DrawAround(Vector2 cell, Vector2[] outline)
        {
            Vector2 middle = Nearest(cell - new Vector2(_middle.X, _middle.Y));
            for (int copy = 0; copy < 9; copy++)
            {
                Vector2 centre = (Size / 2) + (TileView.PointOf(middle + new Vector2(((copy % 3) - 1) * _grid.Width, ((copy / 3) - 1) * _grid.Height)) * _scale);
                Vector2[] around = [.. outline.Append(outline[0]).Select(corner => centre + corner)];
                foreach (Vector2[] line in Geometry2D.IntersectPolylineWithPolygon(around, corners))
                {
                    DrawPolyline(line, Colors.White, 1.5f * SizeOfMarks);
                }
            }
        }
    }

    /// <summary>What belongs to the player is the largest and has a white edge, and places of nobody are only a frame.</summary>
    private void DrawMark(Mark mark, Vector2 at)
    {
        bool isOwn = mark.Whose == MarkKind.Own;
        float size = SizeOfMarks;
        if (mark.IsArmy)
        {
            DrawCircle(at, (isOwn ? 5 : 4) * size, Colors.Black, antialiased: true);
            if (isOwn)
            {
                DrawCircle(at, 4 * size, Colors.White, antialiased: true);
            }

            DrawCircle(at, 2.8f * size, mark.Color, antialiased: true);
            return;
        }

        // In whole pixels of the screen, or the edges of a small square would not be equally wide on all sides.
        float pixel = 1 / GetViewport().GetFinalTransform().Scale.X;
        float inside = Math.Max(2, Mathf.Round(6 * size / pixel)) * pixel;
        float edge = Math.Max(1, Mathf.Round(size / pixel)) * pixel;
        Vector2 origin = GetGlobalTransformWithCanvas().Origin;
        Rect2 square = new((((origin + at - (Vector2.One * inside / 2)) / pixel).Round() * pixel) - origin, new Vector2(inside, inside));
        if (mark.Whose == MarkKind.Nobody)
        {
            DrawRect(square, Colors.Black, filled: false, width: 3 * edge);
            DrawRect(square, new Color("c3c7ce"), filled: false, width: edge);
            return;
        }

        DrawRect(square.Grow(isOwn ? 2 * edge : edge), Colors.Black);
        if (isOwn)
        {
            DrawRect(square.Grow(edge), Colors.White);
        }

        DrawRect(square, mark.Color);
    }

    /// <summary>Where a tile is on the screen.</summary>
    internal Vector2 ToScreen(GridPoint tile) => GetGlobalTransformWithCanvas() * PointOf(tile);

    private void Refresh()
    {
        Rect2 free = FreeArea();

        // Whole numbers, because the engine gives back others a little changed, and then it would be drawn again in every frame.
        float width = 2 * Mathf.Round(Mathf.Clamp(free.Size.X * Share, Narrowest, Widest) / 2);
        Vector2 size = new(width, width / 2);
        Vector2 at = new Vector2(free.End.X - width - Margin, free.Position.Y + Margin).Round();
        if (Size != size || Position != at)
        {
            (Position, Size) = (at, size);
            QueueRedraw();
        }

        _scale = width / TileView.PointOf(new Vector2(_grid.Width, -_grid.Height)).X;
        if (_view!.Seen != _seen || _view.LandInReach != _reach)
        {
            (_seen, _reach) = (_view.Seen, _view.LandInReach);
            QueueRedraw();
        }

        ulong now = Time.GetTicksMsec();
        if (!ReferenceEquals(_view.Version, _version) && (_version is null || now - _painted >= PauseMs))
        {
            (_version, _painted) = (_view.Version, now);
            PaintLand();
            QueueRedraw();
        }
    }

    /// <summary>One pixel for every tile.</summary>
    private void PaintLand()
    {
        byte[] pixels = new byte[_grid.Count * 3];
        for (int index = 0; index < _grid.Count; index++)
        {
            Land land = _view!.LandOf(_grid.Wrap(_middle.X - (_grid.Width / 2) + (index % _grid.Width), _middle.Y - (_grid.Height / 2) + (index / _grid.Width)));
            Color color = land.IsUnknown ? Land.Unknown : land.Dim(land.Color);
            (pixels[index * 3], pixels[(index * 3) + 1], pixels[(index * 3) + 2]) = ((byte)color.R8, (byte)color.G8, (byte)color.B8);
        }

        using Image image = Image.CreateFromData(_grid.Width, _grid.Height, useMipmaps: false, Image.Format.Rgb8, pixels);
        if (_land is null || _land.GetSize() != new Vector2(_grid.Width, _grid.Height))
        {
            _land = ImageTexture.CreateFromImage(image);
        }
        else
        {
            _land.Update(image);
        }
    }

    /// <summary>The corners of the world: at the back, on the right, in front and on the left.</summary>
    private Vector2[] Corners()
    {
        Vector2 first = new(-(_grid.Width / 2) - 0.5f, -(_grid.Height / 2) - 0.5f);
        Vector2[] cells = [first, first + new Vector2(_grid.Width, 0), first + new Vector2(_grid.Width, _grid.Height), first + new Vector2(0, _grid.Height)];
        return [.. cells.Select(cell => (Size / 2) + (TileView.PointOf(cell) * _scale))];
    }

    private Vector2 PointOf(GridPoint tile) => (Size / 2) + (TileView.PointOf(Nearest(new Vector2(tile.X - _middle.X, tile.Y - _middle.Y))) * _scale);

    /// <summary>The same place in the world, as few cells from the middle as possible.</summary>
    private Vector2 Nearest(Vector2 cells) => new(
        Mathf.PosMod(cells.X + (_grid.Width / 2), _grid.Width) - (_grid.Width / 2), Mathf.PosMod(cells.Y + (_grid.Height / 2), _grid.Height) - (_grid.Height / 2));
}
