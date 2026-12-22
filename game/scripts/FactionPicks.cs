using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Six lists in which somebody puts together a faction: its faith from two elements, its three races and its culture. Whatever
/// does not fit the choices before it can be read, but not chosen.
/// </summary>
internal sealed class FactionPicks
{
    /// <summary>What the lists are called, in the order in which they stand side by side.</summary>
    public static IReadOnlyList<string> Names { get; } = ["Faith 1", "Faith 2", "Primary race", "Secondary race", "Tertiary race", "Culture"];

    private const string Open = "Any";
    private const int Culture = 5;

    /// <summary>The numbers of the lists in the order in which they depend on each other: a culture has only some races.</summary>
    private static readonly int[] Dependence = [0, 1, Culture, 2, 3, 4];

    /// <summary>Wide enough for whatever they say, so that all rows have the same columns.</summary>
    private static readonly int[] Widths = [84, 84, 92, 92, 92, 172];

    private readonly GameContent _content;
    private readonly bool _canStayOpen;

    /// <summary>The id behind every entry of every list. Null leaves it open.</summary>
    private readonly string?[][] _ids;
    private readonly OptionButton[] _lists;

    /// <param name="canStayOpen">Whether every list can be left to luck.</param>
    /// <param name="changed">Called whenever somebody chooses something.</param>
    public FactionPicks(GameContent content, FactionWish chosen, bool canStayOpen, Action changed)
    {
        (_content, _canStayOpen) = (content, canStayOpen);
        IEnumerable<(string Id, string Name)> elements = content.Elements.Values.Select(element => (element.Id, element.Name));
        IEnumerable<(string Id, string Name)> races = content.Races.Values.Select(race => (race.Id, race.Name));
        IEnumerable<(string Id, string Name)> cultures = content.Cultures.Values.Select(culture => (culture.Id, culture.Name));
        (string? Id, string Name)[][] entries = [.. new[] { elements, elements, races, races, races, cultures }.Select(EntriesOf)];
        _ids = [.. entries.Select(list => list.Select(entry => entry.Id).ToArray())];
        _lists = [.. entries.Select(list => Widgets.Choice(list.Select(entry => entry.Name), 0))];
        foreach ((int number, OptionButton list) in _lists.Index())
        {
            list.CustomMinimumSize = new Vector2(Widths[number], 0);
            list.TooltipText = Names[number];
            list.ItemSelected += _ =>
            {
                Fit();
                changed();
            };
        }

        Show(chosen);

        (string? Id, string Name)[] EntriesOf(IEnumerable<(string Id, string Name)> things)
        {
            IEnumerable<(string? Id, string Name)> all = things.OrderBy(thing => thing.Name, StringComparer.Ordinal).Select(thing => ((string?)thing.Id, thing.Name));
            return [.. canStayOpen ? all.Prepend((null, Open)) : all];
        }
    }

    public IReadOnlyList<OptionButton> Lists => _lists;

    /// <summary>What is chosen now.</summary>
    public FactionWish Wish => WishOf([.. _lists.Zip(_ids, (list, ids) => ids[list.Selected])]);

    /// <summary>Makes other choices. Something that does not exist becomes the first entry of its list.</summary>
    /// <param name="isLocked">Whether nobody can change them.</param>
    public void Show(FactionWish wish, bool isLocked = false)
    {
        string?[] chosen = [wish.Element, wish.OtherElement, .. wish.Races, wish.Culture];
        foreach ((int number, OptionButton list) in _lists.Index())
        {
            list.Select(Math.Max(0, Array.IndexOf(_ids[number], chosen[number])));
            list.Disabled = isLocked;
        }

        Fit();
    }

    private void Fit()
    {
        string?[] chosen = new string?[_lists.Length];
        foreach (int number in Dependence)
        {
            OptionButton list = _lists[number];
            bool[] fits = [.. _ids[number].Select(id => WishOf([.. chosen.Select((other, place) => place == number ? id : other)]).IsPossible(_content))];
            for (int entry = 0; entry < fits.Length; entry++)
            {
                list.SetItemDisabled(entry, !fits[entry]);
            }

            if (!fits[list.Selected])
            {
                list.Select(Math.Max(0, Array.IndexOf(fits, true)));
            }

            chosen[number] = _ids[number][list.Selected];
        }
    }

    private static FactionWish WishOf(string?[] chosen) => new(chosen[0], chosen[1], chosen[Culture], chosen[2..Culture]);
}

/// <summary>One faction below the other, with a heading above every column.</summary>
internal sealed partial class FactionTable : GridContainer
{
    private const int NameWidth = 62;
    private const int HeadingSize = 13;

    public FactionTable()
    {
        Columns = FactionPicks.Names.Count + 1;
        AddThemeConstantOverride("h_separation", 8);
        foreach (string name in FactionPicks.Names.Prepend(string.Empty))
        {
            Label heading = new() { Text = name };
            heading.AddThemeFontSizeOverride("font_size", HeadingSize);
            heading.AddThemeColorOverride("font_color", Widgets.Gilt);
            AddChild(heading);
        }
    }

    /// <returns>All parts of the new row, to hide or to show them.</returns>
    public IReadOnlyList<Control> Add(string name, FactionPicks picks)
    {
        Control[] row = [new Label { Text = name, CustomMinimumSize = new Vector2(NameWidth, 0) }, .. picks.Lists];
        foreach (Control part in row)
        {
            AddChild(part);
        }

        return row;
    }
}

/// <summary>What a faction brings, beside a picture of its first lord.</summary>
internal sealed partial class FactionSummary : HBoxContainer
{
    private readonly Label _text = new()
    {
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new Vector2(560, 0),
        SizeFlagsHorizontal = SizeFlags.ExpandFill,

        // Its explanation says what the spells do, and the wheel still scrolls the window.
        MouseFilter = MouseFilterEnum.Pass,
    };
    private readonly GameContent _content;
    private readonly Stills _stills;
    private Portrait? _lord;

    public FactionSummary(GameContent content, Stills stills)
    {
        (_content, _stills) = (content, stills);
        AddChild(_text);
    }

    public void Show(FactionDef faction, IReadOnlyList<SquadSpec> army)
    {
        _text.Text = EffectText.Describe(_content, faction);
        _text.TooltipText = EffectText.DescribeSpells(_content, faction.Faith);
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
}
