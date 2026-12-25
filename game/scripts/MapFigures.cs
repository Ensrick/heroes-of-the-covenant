using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The leaders of armies on the world map for whom a content pack has pictures, the same as in battle. They lie in front of
/// every ring and flag. So everybody else on the map is drawn here again as long as somebody has pictures, and whoever stands
/// further in front hides those behind, however they are shown.
/// </summary>
internal sealed partial class MapFigures : Node2D
{
    /// <summary>In bytes. A map shows few people, and all of them only stand or run.</summary>
    private const long Room = 192L << 20;

    /// <summary>Where a sack stands beside somebody, on the ground.</summary>
    public static readonly Vector2 SackBeside = new(0.42f, 0.1f);

    private readonly Dictionary<int, MapFigure> _figures = [];

    /// <summary>Those who are on the screen now, from the back to the front.</summary>
    private readonly List<Stand> _stands = [];
    private readonly Brush _brush = new();
    private readonly FigureModel _model;
    private readonly Scenery _scenery;
    private readonly float _size;
    private BattleSprites? _sprites;

    /// <param name="size">How large figures are, compared to a battle.</param>
    /// <param name="outline">See <see cref="FigureModel.Outline"/>.</param>
    public MapFigures(float size, float outline)
    {
        _size = size;
        _model = new FigureModel(_brush) { Outline = outline };
        _scenery = new Scenery(_brush);
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    /// <summary>Whether everybody with pictures shows in the one that belongs to what they do. There has to be somebody.</summary>
    internal bool IsReady => Pictured.Any() && Pictured.All(figure => figure.Shown?.Sheet == figure.Motion.Views[figure.View]);

    /// <summary>What those with pictures do.</summary>
    internal IEnumerable<SpriteAction> Actions => Pictured.Select(figure => figure.Motion.Action);

    /// <summary>Which pictures those have who have any.</summary>
    internal IEnumerable<SpriteDef> Sprites => Pictured.Select(figure => figure.Sprites);

    /// <summary>How many of those are here whom the game draws itself.</summary>
    internal int Drawn => _stands.Count(stand => stand.Figure is null);

    private IEnumerable<MapFigure> Pictured => _stands.Select(stand => stand.Figure).OfType<MapFigure>();

    /// <summary>The map is about to say anew who is on the screen.</summary>
    public void Clear()
    {
        _stands.Clear();
        QueueRedraw();
    }

    /// <summary>Somebody without pictures. Those who are further back have to come first, with or without pictures.</summary>
    /// <param name="hasSack">Puts a sack beside them.</param>
    public void Add(Vector2 foot, LookDef look, FigurePose pose, Color side, bool hasSack = false) => _stands.Add(new Stand(null, foot, look, pose, side, hasSack));

    /// <summary>Somebody with pictures.</summary>
    /// <param name="id">Whoever has the same one goes on with what they were doing.</param>
    /// <param name="foot">Where they stand, in points of the view.</param>
    /// <param name="look">What the game draws until the pictures have been loaded.</param>
    /// <param name="side">Colour of their side.</param>
    public void Add(int id, UnitPictures pictures, Vector2 foot, LookDef look, FigurePose pose, Color side)
    {
        if (_sprites is null)
        {
            _sprites = new BattleSprites(Room);
            Material = _sprites.Material;
        }

        if (!_figures.TryGetValue(id, out MapFigure? figure) || figure.Pictures != pictures)
        {
            // Whoever has just got better armour is seen in the old one until the new pictures are there.
            bool isTheSame = figure?.Sprites.Unit == pictures.Sprites.Unit && figure.Sprites.Scale == pictures.Sprites.Scale;
            _figures[id] = figure = new MapFigure(pictures, _size) { Shown = isTheSame ? figure!.Shown : null };
        }

        if (figure.Look(pose.Facing, isGoing: pose.Pace > 0))
        {
            _sprites.Prepare(figure);
        }

        _stands.Add(new Stand(figure, foot, look, pose, side, HasSack: false));
    }

    public override void _Process(double delta)
    {
        if (!Pictured.Any() || !IsVisibleInTree())
        {
            return;
        }

        _sprites?.Update();
        foreach (MapFigure figure in Pictured)
        {
            figure.Move((float)delta);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        // Without pictures everybody is part of the map itself.
        if (!Pictured.Any())
        {
            return;
        }

        foreach (Stand stand in _stands)
        {
            if (stand.Figure is null || _sprites?.Draw(this, stand.Figure, stand.Foot, stand.Side, light: 1) != true)
            {
                _brush.Clear();
                _brush.Move(stand.Foot, _size);
                _model.Draw(stand.Look, stand.Pose, Vector2.Zero, stand.Side);
                if (stand.HasSack)
                {
                    _scenery.Sack(SackBeside);
                }

                _brush.DrawOn(this);
            }
        }
    }

    public override void _ExitTree()
    {
        Material = null;
        _sprites?.Dispose();
        _sprites = null;
        _figures.Clear();
        _stands.Clear();
    }

    /// <param name="Figure">Null for somebody without pictures.</param>
    private sealed record Stand(MapFigure? Figure, Vector2 Foot, LookDef Look, FigurePose Pose, Color Side, bool HasSack);
}

/// <summary>Finds the picture that shows somebody on the world map, where they only stand or run.</summary>
/// <param name="size">How large they are, compared to a battle.</param>
internal sealed class MapFigure(UnitPictures pictures, float size) : ISpriteState
{
    private float _time;
    private bool _hasLooked;

    public UnitPictures Pictures => pictures;

    public SpriteDef Sprites => pictures.Sprites;

    public Vector2 Size { get; } = SpritePlayer.SizeOf(pictures) * size;

    /// <summary>All that they ever do here.</summary>
    public IReadOnlyList<SpriteMotion> Motions { get; } = [Always(pictures.Sprites, SpriteAction.Idle), Always(pictures.Sprites, SpriteAction.Run)];

    public SpriteMotion Motion { get; private set; } = Always(pictures.Sprites, SpriteAction.Idle);

    public int View { get; private set; }

    public int Frame => (int)(_time * Sprites.FramesPerSecond) % Motion.Frames;

    public (SpriteSheet Sheet, int Frame)? Shown { get; set; }

    /// <param name="facing">An angle on the ground.</param>
    /// <returns>Whether they look elsewhere than before.</returns>
    public bool Look(float facing, bool isGoing)
    {
        int view = SpritePlayer.ViewOf(facing);
        bool hasTurned = view != View || !_hasLooked;
        (View, _hasLooked) = (view, true);
        SpriteMotion motion = Always(Sprites, isGoing ? SpriteAction.Run : SpriteAction.Idle);
        if (motion != Motion)
        {
            (Motion, _time) = (motion, 0);
        }

        return hasTurned;
    }

    public void Move(float seconds) => _time += seconds;

    /// <summary>Everybody can stand and walk, but not everybody can run.</summary>
    private static SpriteMotion Always(SpriteDef sprites, SpriteAction action) =>
        sprites.Motions.FirstOrDefault(motion => motion.Action == action) ?? sprites.Motions.First(motion => motion.Action == SpriteAction.Walk);
}
