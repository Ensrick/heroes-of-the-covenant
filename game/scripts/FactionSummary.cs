using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// What a faction brings to a game, for whoever thinks about leading it: a picture of its people and its creatures, what it is
/// about, and all its spells. Everything in it explains itself under the mouse.
/// </summary>
internal sealed partial class FactionSummary : VBoxContainer
{
    private const int NameSize = 14;
    private readonly GameContent _content;
    private readonly FactionScene _scene;
    private readonly Label _text = new()
    {
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new Vector2(560, 0),
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
    };
    private readonly HFlowContainer _spells = Row();

    public FactionSummary(GameContent content, Stills stills)
    {
        _content = content;
        AddChild(_scene = new FactionScene(content, stills));
        AddChild(_text);
        AddChild(_spells);
    }

    /// <summary>Whom it describes.</summary>
    public FactionDef? Faction { get; private set; }

    /// <summary>Everybody and everything that explains itself: the first army, the creatures and then the spells.</summary>
    public IReadOnlyList<Control> Explained => [.. _scene.Figures, .. _spells.GetChildren().OfType<HBoxContainer>()];

    /// <param name="army">What the faction starts with.</param>
    /// <param name="isYours">Whether the reader leads it, or somebody else.</param>
    public void Show(FactionDef faction, IReadOnlyList<SquadSpec> army, bool isYours = true)
    {
        Faction = faction;
        _scene.Show(faction, army, isYours);
        _text.Text = EffectText.Describe(_content, faction, isYours);
        Fill(_spells, "Spells", _content.SpellsOf(faction.Faith).Select(spell => Thing(spell.Name, EffectText.Explain(_content, spell), new SpellSign(_content.Elements[spell.Element]))));
    }

    private static HFlowContainer Row()
    {
        HFlowContainer row = new();
        row.AddThemeConstantOverride("h_separation", 12);
        return row;
    }

    private static void Fill(HFlowContainer row, string name, IEnumerable<Control> things)
    {
        foreach (Node before in row.GetChildren())
        {
            row.RemoveChild(before);
            before.QueueFree();
        }

        Control[] all = [.. things];
        row.Visible = all.Length > 0;
        row.AddChild(Text(name, Widgets.Gilt));
        foreach (Control thing in all)
        {
            row.AddChild(thing);
        }
    }

    /// <summary>A small picture with a name. The mouse shows what it means, and its wheel still scrolls the window.</summary>
    private static HBoxContainer Thing(string name, string explanation, Control picture)
    {
        HBoxContainer thing = new() { TooltipText = Widgets.Wrapped(explanation), MouseFilter = MouseFilterEnum.Pass, MouseDefaultCursorShape = CursorShape.Help };
        thing.AddThemeConstantOverride("separation", 3);
        thing.AddChild(picture);
        thing.AddChild(Text(name, Colors.White));
        return thing;
    }

    private static Label Text(string text, Color color)
    {
        Label label = new() { Text = text, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", NameSize);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    /// <summary>What the spells of an element look like, in small.</summary>
    private sealed partial class SpellSign : Control
    {
        private readonly ElementDef _element;

        public SpellSign(ElementDef element)
        {
            _element = element;
            CustomMinimumSize = new Vector2(24, 26);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw()
        {
            Brush brush = new();
            new SpellPainter(brush).DrawSign(_element, Size / 2, Size.Y * 0.4f);
            brush.DrawOn(this);
        }
    }
}
