using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The leaders of armies on the world map for whom a content pack has pictures, the same as in battle. They lie in front of
/// those whom the game draws itself, and of every ring and flag.
/// </summary>
internal sealed partial class MapFigures : Node2D
{
    /// <summary>In bytes. A map shows few people, and all of them only stand or run.</summary>
    private const long Room = 192L << 20;

    private readonly Dictionary<int, MapFigure> _figures = [];

    /// <summary>Those who are on the screen now, from the back to the front.</summary>
    private readonly List<Stand> _stands = [];
    private readonly Brush _brush = new();
    private readonly FigureModel _model;
    private readonly float _size;
    private BattleSprites? _sprites;

    /// <param name="size">How large figures are, compared to a battle.</param>
    /// <param name="outline">See <see cref="FigureModel.Outline"/>.</param>
    public MapFigures(float size, float outline)
    {
        _size = size;
        _model = new FigureModel(_brush) { Outline = outline };
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    /// <summary>Whether everybody here shows in the picture that belongs to what they do. There has to be somebody.</summary>
    internal bool IsReady => _stands.Count > 0 && _stands.TrueForAll(stand => stand.Figure.Shown?.Sheet == stand.Figure.Motion.Views[stand.Figure.View]);

    /// <summary>What they do.</summary>
    internal IEnumerable<SpriteAction> Actions => _stands.Select(stand => stand.Figure.Motion.Action);

    /// <summary>The map is about to say anew who is on the screen.</summary>
    public void Clear()
    {
        _stands.Clear();
        QueueRedraw();
    }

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
            _figures[id] = figure = new MapFigure(pictures, _size);
        }

        figure.Look(pose.Facing, isGoing: pose.Pace > 0);
        _stands.Add(new Stand(figure, foot, look, pose, side));
    }

    public override void _Process(double delta)
    {
        if (_stands.Count == 0 || !IsVisibleInTree())
        {
            return;
        }

        _sprites?.Update();
        foreach (Stand stand in _stands)
        {
            stand.Figure.Move((float)delta);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (Stand stand in _stands)
        {
            if (_sprites?.Draw(this, stand.Figure, stand.Foot, stand.Side, light: 1) != true)
            {
                _brush.Clear();
                _brush.Move(stand.Foot, _size);
                _model.Draw(stand.Look, stand.Pose, Vector2.Zero, stand.Side);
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

    private sealed record Stand(MapFigure Figure, Vector2 Foot, LookDef Look, FigurePose Pose, Color Side);
}

/// <summary>Finds the picture that shows somebody on the world map, where they only stand or run.</summary>
/// <param name="size">How large they are, compared to a battle.</param>
internal sealed class MapFigure(UnitPictures pictures, float size) : ISpriteState
{
    private float _time;

    public UnitPictures Pictures => pictures;

    public SpriteDef Sprites => pictures.Sprites;

    public Vector2 Size { get; } = SpritePlayer.SizeOf(pictures) * size;

    public SpriteMotion Motion { get; private set; } = Always(pictures.Sprites, SpriteAction.Idle);

    public int View { get; private set; }

    public int Frame => (int)(_time * Sprites.FramesPerSecond) % Motion.Frames;

    public (SpriteSheet Sheet, int Frame)? Shown { get; set; }

    /// <param name="facing">An angle on the ground.</param>
    public void Look(float facing, bool isGoing)
    {
        View = SpritePlayer.ViewOf(facing);
        SpriteMotion motion = Always(Sprites, isGoing ? SpriteAction.Run : SpriteAction.Idle);
        if (motion != Motion)
        {
            (Motion, _time) = (motion, 0);
        }
    }

    public void Move(float seconds) => _time += seconds;

    /// <summary>Everybody can stand and walk, but not everybody can run.</summary>
    private static SpriteMotion Always(SpriteDef sprites, SpriteAction action) =>
        sprites.Motions.FirstOrDefault(motion => motion.Action == action) ?? sprites.Motions.First(motion => motion.Action == SpriteAction.Walk);
}
