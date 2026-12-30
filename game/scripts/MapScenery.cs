using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Pictures of places, between the same neighbours as the places they replace. Only the little moving pictures change.
/// A turn of a wheel never asks the map to draw itself again.
/// </summary>
internal sealed class MapScenery : IDisposable
{
    /// <summary>A tile looks 48 points wide, and that is 25 metres. So a hut beside a mill is as much smaller as in life.</summary>
    private const float PointsPerMetre = 48 / 25f;

    private readonly Dictionary<(SceneryDef Definition, int Tier), Picture?> _loaded = [];
    private readonly HashSet<(Picture Picture, int Phase)> _visible = [];
    private readonly List<Place> _places = [];
    private double _seconds;

    public IReadOnlyDictionary<(string Place, string? Culture, string? Terrain), SceneryDef> Definitions { get; } = SceneryFiles.In(ContentLoader.PacksIn(GameSession.ContentFolder));

    public void Clear()
    {
        _visible.Clear();
        _places.Clear();
    }

    public void Move(double delta)
    {
        _seconds += delta;
        foreach ((Picture picture, int phase) in _visible)
        {
            picture.Move(phase, _seconds);
        }
    }

    /// <summary>The painted part of the place. A missing or broken picture leaves the place to the usual painter.</summary>
    /// <param name="culture">Whoever has built it. Null if nobody knows.</param>
    /// <param name="terrains">The id of the one it stands on and of those close to it, the closest first.</param>
    /// <param name="buildings">What stands there, as far as the player knows.</param>
    public Rect2? Add(
        PlaceDef place, string? culture, IReadOnlyList<string> terrains, IReadOnlyCollection<string>? buildings, int phase, Vector2 centre, int mark, Color tint)
    {
        if (Definitions.For(place.Id, culture, terrains) is not { } definition)
        {
            return null;
        }

        // A place's Tier measures danger, so it says nothing about how far the place has grown.
        int tier = definition.TierWith(buildings);
        if (!_loaded.TryGetValue((definition, tier), out Picture? picture))
        {
            _loaded[(definition, tier)] = picture = Picture.Read(definition, tier);
        }

        if (picture is null)
        {
            return null;
        }

        if (_visible.Add((picture, phase)))
        {
            picture.Move(phase, _seconds);
        }

        float scale = ScaleOf(definition, place);
        Vector2 origin = centre - (Point(definition.Pivot) * scale);
        _places.Add(new Place(mark, picture, phase, centre, origin, scale, tint));
        Rect2 bounds = picture.Bounds;
        foreach (Moving part in picture.Parts[phase])
        {
            bounds = bounds.Merge(part.Box);
        }

        return new Rect2(origin + (bounds.Position * scale), bounds.Size * scale);
    }

    /// <summary>Where a road ends at the picture of this place, seen from the middle of its tile. Null if it leads on to there.</summary>
    public Vector2? RoadTo(PlaceDef place, string? culture, IReadOnlyList<string> terrains) =>
        Definitions.For(place.Id, culture, terrains) is { Road: { } road } definition ? (Point(road) - Point(definition.Pivot)) * ScaleOf(definition, place) : null;

    private static float ScaleOf(SceneryDef definition, PlaceDef place) => definition.PixelsPerMetre is { } fine ? PointsPerMetre / fine
        : 2 * Ground.TileWidth * Scenery.MeasuresOf(place.Appearance).Reach / (definition.WidthPixels ?? definition.Canvas[0]);

    /// <summary>Transparent corners must not take clicks meant for the land behind them.</summary>
    public bool Covers(Vector2 centre, Vector2 point)
    {
        Place place = _places.First(shown => shown.Centre == centre);
        Vector2 pixel = (point - place.Origin) / place.Scale;
        if (place.Picture.Bounds.HasPoint(pixel) && place.Picture.Mask.GetBitv((Vector2I)pixel))
        {
            return true;
        }

        foreach (Moving part in place.Picture.Parts[place.Phase])
        {
            if (part.Box.HasPoint(pixel))
            {
                Vector2 at = (pixel - part.Box.Position) / part.Box.Size;
                if (part.Cell.GetPixelv((Vector2I)(at * part.Cell.GetSize())).A >= 0.5f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public void DrawOn(CanvasItem item, Brush brush)
    {
        int from = 0;
        foreach (Place place in _places)
        {
            brush.DrawOn(item.GetCanvasItem(), (from, place.Mark));
            place.Picture.DrawOn(item, place.Phase, place.Origin, place.Scale, place.Tint);
            from = place.Mark;
        }

        brush.DrawOn(item.GetCanvasItem(), (from, brush.Mark));
    }

    internal int FrameOf(string place, int phase) => FirstPart(place, phase).Frame;

    /// <summary>For the headless test. Read the very cell that was given to the texture on the map.</summary>
    internal (int Frame, byte[] Pixels) Sample(string place, int phase)
    {
        Moving part = FirstPart(place, phase);
        return (part.Frame, part.Cell.GetData());
    }

    /// <summary>For the headless test. The tiers of this picture on the screen. None if another one or the usual painter has drawn the place.</summary>
    internal IReadOnlyList<int> TiersOf(SceneryDef picture) => [.. _places.Where(entry => entry.Picture.Shows(picture)).Select(entry => entry.Picture.Tier).Distinct().Order()];

    /// <summary>For the headless test. How wide this picture is on the map before anybody zooms, in points.</summary>
    internal float WidthOf(SceneryDef picture) => _places.Where(entry => entry.Picture.Shows(picture)).Max(entry => entry.Picture.Bounds.Size.X * entry.Scale);

    private Moving FirstPart(string place, int phase) => _places.First(entry => entry.Picture.Place == place && entry.Phase == phase).Picture.Parts[phase][0];

    public void Dispose()
    {
        Clear();
        foreach (Picture? picture in _loaded.Values)
        {
            picture?.Dispose();
        }

        _loaded.Clear();
    }

    private static Vector2 Point(IReadOnlyList<float> pair) => new(pair[0], pair[1]);

    private readonly record struct Place(int Mark, Picture Picture, int Phase, Vector2 Centre, Vector2 Origin, float Scale, Color Tint);

    /// <param name="sheet">Null if nothing moves.</param>
    private sealed class Picture(SceneryDef definition, int tier, ImageTexture still, Rect2 bounds, Bitmap mask, Image? sheet, Vector2I cell) : IDisposable
    {
        public string Place => definition.Place;

        /// <summary>The test has read the same manifests by itself, so the file says which one it is.</summary>
        public bool Shows(SceneryDef other) => definition.Tiers[1] == other.Tiers[1];

        public int Tier => tier;

        public Rect2 Bounds => bounds;

        public Bitmap Mask => mask;

        /// <summary>The eight looks of a tile share both the still picture and the sheet.</summary>
        public Dictionary<int, Moving[]> Parts { get; } = [];

        public static Picture? Read(SceneryDef definition, int tier)
        {
            using Image still = new();
            if (!Load(still, definition.Tiers[tier], definition.Canvas[0], definition.Canvas[1]) || still.IsInvisible())
            {
                return null;
            }

            Image? sheet = null;
            Vector2I cell = Vector2I.Zero;
            if (definition.Atlas is { } atlas && (sheet = SheetOf(atlas, out cell)) is null)
            {
                return null;
            }

            Bitmap mask = new();
            mask.CreateFromImageAlpha(still, 0.5f);
            Rect2 bounds = still.GetUsedRect();
            still.FixAlphaEdges();
            still.GenerateMipmaps();
            return new Picture(definition, tier, ImageTexture.CreateFromImage(still), bounds, mask, sheet, cell);
        }

        private static Image? SheetOf(SceneryAtlas atlas, out Vector2I cell)
        {
            Image sheet = new();
            cell = new Vector2I(atlas.Cell[0], atlas.Cell[1]);
            if (!Load(sheet, atlas.File, cell.X * atlas.Columns, cell.Y * atlas.Rows))
            {
                sheet.Dispose();
                return null;
            }

            // Keep whole cells when shrinking a large sheet. Smaller copies of a moving picture are made only after
            // cutting it out, so the colours of the next frame never show around its edges.
            while (cell.X % 2 == 0 && cell.Y % 2 == 0 && Math.Min(cell.X, cell.Y) / 2 >= 96)
            {
                sheet.ShrinkX2();
                cell /= 2;
            }

            if (Math.Max(cell.X, cell.Y) > 256)
            {
                cell = cell.Min(new Vector2I(256, 256));
                sheet.Resize(cell.X * atlas.Columns, cell.Y * atlas.Rows, Image.Interpolation.Bilinear);
            }

            sheet.FixAlphaEdges();
            return sheet;
        }

        public void Move(int phase, double seconds)
        {
            if (!Parts.TryGetValue(phase, out Moving[]? parts))
            {
                Parts[phase] = parts = sheet is null
                    ? []
                    : [.. (definition.Parts ?? []).Where(part => part.FromTier <= tier).Select(part => new Moving(part, definition.Atlas!, cell, sheet.GetFormat()))];
            }

            foreach (Moving part in parts)
            {
                part.Show(sheet!, definition.FrameAt(part.Part, seconds, phase));
            }
        }

        public void DrawOn(CanvasItem item, int phase, Vector2 origin, float scale, Color tint)
        {
            item.DrawTextureRectRegion(still, new Rect2(origin + (Bounds.Position * scale), Bounds.Size * scale), Bounds, tint);
            foreach (Moving part in Parts[phase])
            {
                Rect2 box = part.Box;
                item.DrawTextureRect(part.Texture, new Rect2(origin + (box.Position * scale), box.Size * scale), tile: false, tint);
            }
        }

        public void Dispose()
        {
            foreach (Moving part in Parts.Values.SelectMany(group => group))
            {
                part.Dispose();
            }

            still.Dispose();
            mask.Dispose();
            sheet?.Dispose();
        }

        private static bool Load(Image image, string path, int width, int height)
        {
            try
            {
                using FileStream stream = File.OpenRead(path);
                if (stream.Length <= 80L << 20)
                {
                    byte[] file = new byte[stream.Length];
                    stream.ReadExactly(file);
                    if (SceneryFiles.Fits(file, width, height) && image.LoadPngFromBuffer(file) == Error.Ok)
                    {
                        return true;
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The pack can have gone away since the menu opened.
            }

            GD.PushWarning($"Cannot show the picture of a place in {path}.");
            return false;
        }
    }

    private sealed class Moving(SceneryPart part, SceneryAtlas atlas, Vector2I cell, Image.Format format) : IDisposable
    {
        public SceneryPart Part => part;

        public Rect2 Box { get; } = new(Point(part.Centre) - (Point(atlas.Pivot) * (part.SizePixels / atlas.Cell[0])),
            new Vector2(part.SizePixels, part.SizePixels * atlas.Cell[1] / atlas.Cell[0]));

        public int Frame { get; private set; } = -1;

        public Image Cell { get; } = Image.CreateEmpty(cell.X, cell.Y, useMipmaps: false, format);

        public ImageTexture Texture { get; private set; } = null!;

        public void Show(Image sheet, int frame)
        {
            if (Frame == frame)
            {
                return;
            }

            Vector2I at = new(frame % atlas.Columns, frame / atlas.Columns);
            Cell.ClearMipmaps();
            Cell.BlitRect(sheet, new Rect2I(at * cell, cell), Vector2I.Zero);
            Cell.GenerateMipmaps();
            if (Frame < 0)
            {
                Texture = ImageTexture.CreateFromImage(Cell);
            }
            else
            {
                Texture.Update(Cell);
            }

            Frame = frame;
        }

        public void Dispose()
        {
            Texture?.Dispose();
            Cell.Dispose();
        }
    }
}
