using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// What a faction brings to a game, beside a picture of its lord, for whoever thinks about leading it: what it is about, and
/// all its creatures and spells, each of which explains itself under the mouse.
/// </summary>
internal sealed partial class FactionSummary : HBoxContainer
{
    private const int NameSize = 14;
    private readonly GameContent _content;
    private readonly Stills _stills;
    private readonly Label _text = new()
    {
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new Vector2(560, 0),
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
    };
    private readonly HFlowContainer _creatures = Row();
    private readonly HFlowContainer _spells = Row();
    private Portrait? _lord;

    public FactionSummary(GameContent content, Stills stills)
    {
        (_content, _stills) = (content, stills);
        VBoxContainer all = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        all.AddChild(_text);
        all.AddChild(_creatures);
        all.AddChild(_spells);
        AddChild(all);
    }

    /// <summary>Whom it describes.</summary>
    public FactionDef? Faction { get; private set; }

    public void Show(FactionDef faction, IReadOnlyList<SquadSpec> army)
    {
        Faction = faction;
        _text.Text = EffectText.Describe(_content, faction);
        Fill(_creatures, "Creatures", _content.CreaturesOf(faction).Select(unit => Thing(unit.Name, EffectText.Explain(_content, faction, unit), PictureOf(faction, unit))));
        Fill(_spells, "Spells", _content.SpellsOf(faction.Faith).Select(spell => Thing(spell.Name, EffectText.Explain(_content, spell), new SpellSign(_content.Elements[spell.Element]))));
        Person? first = Lords.Of(_content, faction, army, _stills);
        if (first is { } lord)
        {
            if (_lord is null)
            {
                AddChild(_lord = new Portrait(lord, largest: 1) { CustomMinimumSize = new Vector2(92, 104) });
                MoveChild(_lord, 0);
            }

            _lord.Portray(lord);
        }

        // A people without a champion must not show the lord of those chosen before. The room for one stays, so that nothing jumps.
        if (_lord is not null)
        {
            _lord.Modulate = first is null ? Colors.Transparent : Colors.White;
        }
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

    private Portrait PictureOf(FactionDef faction, UnitDef unit)
    {
        Color cloth = new(faction.Color);
        return new Portrait(new Person(_content.LookOf(unit, faction), cloth, _stills.Of(_content.PicturesOf(unit, faction), cloth)), largest: 0.45f) { CustomMinimumSize = new Vector2(40, 40) };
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
