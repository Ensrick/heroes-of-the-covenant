using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// A faction as it stands there before a game: its lord and its first army in front of a castle of its culture, and beside them
/// the creatures that can join it. Everybody explains themselves under the mouse.
/// </summary>
internal sealed partial class FactionScene : Control
{
    private const int CaptionSize = 13;
    private readonly GameContent _content;
    private readonly Stills _stills;
    private readonly List<Control> _figures = [];
    private readonly Label _people = Caption();
    private readonly Label _creatures = Caption();
    private Color _cloth;
    private BuildStyle _houses;
    private LandTint? _tint;
    private int _squads;
    private int _others;

    public FactionScene(GameContent content, Stills stills)
    {
        (_content, _stills) = (content, stills);
        CustomMinimumSize = new Vector2(FactionScenePainter.LeastWidth, FactionScenePainter.Height);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Pass;
        AddChild(_people);
        AddChild(_creatures);
        Resized += Arrange;
    }

    /// <summary>Everybody in the picture, each with an explanation: first the army, then the creatures.</summary>
    public IReadOnlyList<Control> Figures => _figures;

    /// <param name="army">What the faction starts with.</param>
    /// <param name="isYours">Whether the reader leads it, or somebody else.</param>
    public void Show(FactionDef faction, IReadOnlyList<SquadSpec> army, bool isYours = true)
    {
        _people.Text = isYours ? "Your lord and your first army" : "Their lord and their first army";
        _creatures.Text = $"Creatures that can join {(isYours ? "you" : "them")}";
        foreach (Control before in _figures)
        {
            RemoveChild(before);
            before.QueueFree();
        }

        _figures.Clear();
        (_cloth, _houses, _tint) = (new Color(faction.Color), _content.StyleOf(faction).Building, _content.LandAround(faction));

        // The lord comes first, wherever the army lists them.
        UnitDef[] squads = [.. army.Select(squad => _content.Units[_content.VersionFor(faction, squad.Unit)]).OrderByDescending(unit => unit.Role == UnitRole.Champion)];
        IReadOnlyList<UnitDef> creatures = _content.CreaturesOf(faction);
        (_squads, _others) = (squads.Length, creatures.Count);
        foreach ((int number, UnitDef unit) in squads.Concat(creatures).Index())
        {
            Control place = new() { TooltipText = EffectText.Explain(_content, faction, unit), MouseFilter = MouseFilterEnum.Pass, MouseDefaultCursorShape = CursorShape.Help };
            bool isLord = number == 0 && unit.Role == UnitRole.Champion;
            Portrait portrait = new(new Person(_content.LookOf(unit, faction), _cloth, _stills.Of(_content.PicturesOf(unit, faction, isLord: isLord), _cloth)), number == 0 ? 1 : FactionScenePainter.UsualSize);
            place.AddChild(portrait);
            portrait.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(place);
            _figures.Add(place);
        }

        _creatures.Visible = _others > 0;
        Arrange();
    }

    public override void _Draw()
    {
        Brush brush = new();
        new FactionScenePainter(brush).Paint(Size, _cloth, _houses, _tint);
        brush.DrawOn(this);
    }

    private void Arrange()
    {
        foreach ((Control place, Rect2 box) in _figures.Zip(FactionScenePainter.Boxes(Size.X, _squads, _others)))
        {
            (place.Position, place.Size) = (box.Position, box.Size);
        }

        _people.Position = new Vector2(10, 4);
        _creatures.Position = new Vector2(FactionScenePainter.CreaturesFrom(Size.X), 4);
        QueueRedraw();
    }

    private static Label Caption()
    {
        Label caption = new() { MouseFilter = MouseFilterEnum.Ignore };
        caption.AddThemeFontSizeOverride("font_size", CaptionSize);
        caption.AddThemeColorOverride("font_color", Widgets.Gilt);
        caption.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        caption.AddThemeConstantOverride("outline_size", 4);
        return caption;
    }
}
