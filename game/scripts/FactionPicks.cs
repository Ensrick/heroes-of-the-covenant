using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The lists in which somebody puts together a faction: its faith from two elements, its three races, its culture and how its
/// infantry fights. Whatever does not fit the choices before it can be read, but not chosen. Races that are not there under the
/// chosen elements and culture are not even listed.
/// </summary>
internal sealed class FactionPicks
{
    /// <summary>What the lists are called, in the order in which they stand side by side.</summary>
    public static IReadOnlyList<string> Names { get; } = ["Faith 1", "Faith 2", "Primary race", "Secondary race", "Tertiary race", "Culture", "Fights with"];

    internal const string Open = "Any";
    private const int FirstRace = 2;
    private const int Culture = 5;
    private const int Fighting = 6;

    /// <summary>The numbers of the lists in the order in which they depend on each other: a culture has only some races.</summary>
    private static readonly int[] Dependence = [0, 1, Culture, 2, 3, 4, Fighting];

    /// <summary>Wide enough for whatever they say, so that all rows have the same columns.</summary>
    private static readonly int[] Widths = [84, 84, 92, 92, 92, 184, 124];

    /// <summary>With large text there is no room for the whole name of every culture. The list and its explanation still have it.</summary>
    private const int NarrowCulture = 110;

    /// <summary>So much wider the lists of the races can be, because packs have races with longer names. The culture makes room for them with large text.</summary>
    private const int MostForRaces = 12;

    private readonly GameContent _content;
    private readonly bool _canStayOpen;

    /// <summary>The id behind every entry of every list. Null leaves it open.</summary>
    private readonly string?[][] _ids;
    private readonly OptionButton[] _lists;

    /// <summary>How much wider than usual the lists of the races are. It counts all races there are, so that no column moves when others stand in for them.</summary>
    private readonly int _moreForRaces;

    /// <param name="canStayOpen">Whether every list can be left to luck.</param>
    /// <param name="changed">Called whenever somebody chooses something.</param>
    public FactionPicks(GameContent content, FactionWish chosen, bool canStayOpen, Action changed)
    {
        (_content, _canStayOpen) = (content, canStayOpen);
        IEnumerable<(string Id, string Name)> elements = content.Elements.Values.Select(element => (element.Id, element.Name));
        IEnumerable<(string Id, string Name)> cultures = content.Cultures.Values.Select(culture => (culture.Id, culture.Name));
        (string? Id, string Name)[] grips = [.. Enum.GetValues<Grip>().Select(grip => ((string?)grip.ToString(), KitText.NameOf(grip)))];
        (string? Id, string Name)[] races = RacesFor(FirstRace, new string?[Names.Count]);
        (string? Id, string Name)[][] entries = [.. new[] { elements, elements }.Select(EntriesOf), .. Enumerable.Repeat(races, FactionDef.RacePicks), EntriesOf(cultures), [.. OrOpen(grips)]];
        _ids = [.. entries.Select(list => list.Select(entry => entry.Id).ToArray())];
        _lists = [.. entries.Select(list => Widgets.Choice(list.Select(entry => entry.Name), 0))];
        _moreForRaces = Math.Clamp(Mathf.CeilToInt(content.Races.Values.Max(race => WidthFor(_lists[FirstRace], race.Name))) - Widths[FirstRace], 0, MostForRaces);
        foreach ((int number, OptionButton list) in _lists.Index())
        {
            list.CustomMinimumSize = new Vector2(Widths[number] + (number is >= FirstRace and < Culture ? _moreForRaces : 0), 0);
            list.TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis;
            list.TooltipText = number == Fighting ? KitText.AboutGrips : Names[number];
            list.ItemSelected += _ =>
            {
                Fit();
                changed();
            };
        }

        Show(chosen);
    }

    public IReadOnlyList<OptionButton> Lists => _lists;

    /// <summary>What is chosen now.</summary>
    public FactionWish Wish => WishOf([.. _lists.Zip(_ids, (list, ids) => ids[list.Selected])]);

    /// <summary>Makes other choices. Something that does not exist becomes the first entry of its list.</summary>
    /// <param name="isLocked">Whether nobody can change them.</param>
    public void Show(FactionWish wish, bool isLocked = false)
    {
        string?[] wanted = [wish.Element, wish.OtherElement, .. wish.Races, wish.Culture, wish.Grip?.ToString()];
        string?[] chosen = new string?[_lists.Length];
        foreach (int number in Dependence)
        {
            if (number is >= FirstRace and < Culture)
            {
                Offer(number, wanted[number], chosen);
            }
            else
            {
                _lists[number].Select(Math.Max(0, Array.IndexOf(_ids[number], wanted[number])));
            }

            _lists[number].Disabled = isLocked;
            chosen[number] = _ids[number][_lists[number].Selected];
        }

        Fit();
    }

    /// <summary>Makes the lists as narrow as they can be read, or as wide as usual.</summary>
    public void Squeeze(bool isNarrow) =>
        _lists[Culture].CustomMinimumSize = new Vector2(isNarrow ? NarrowCulture - (FactionDef.RacePicks * _moreForRaces) : Widths[Culture], 0);

    /// <summary>Lists the races that fit the choices before this one.</summary>
    /// <param name="wanted">The race to choose. If another one stands in for it, that one is chosen, and it comes back with the elements and the culture.</param>
    /// <param name="chosen">What the lists before this one say, and null for all others.</param>
    private void Offer(int number, string? wanted, string?[] chosen)
    {
        (string? Id, string Name)[] entries = RacesFor(number, chosen);
        if (!entries.Select(entry => entry.Id).SequenceEqual(_ids[number]))
        {
            _ids[number] = [.. entries.Select(entry => entry.Id)];
            _lists[number].Clear();
            foreach ((_, string name) in entries)
            {
                _lists[number].AddItem(name);
            }
        }

        _lists[number].Select(Math.Max(0, Array.IndexOf(_ids[number], wanted is null ? null : _content.RaceIn(WishOf(chosen).Elements, chosen[Culture], wanted))));
    }

    /// <summary>A culture that is chosen already can lack some races, and a race that no culture has cannot be chosen at all.</summary>
    private (string? Id, string Name)[] RacesFor(int number, string?[] chosen)
    {
        IReadOnlyList<string> there = _content.RacesFor(WishOf(chosen).Elements, chosen[Culture]);
        string[] fitting = [.. there.Where(race => Fits(number, race, chosen))];

        // Nobody fits two elements that no faith joins. A wish can still bring them, until the second one gives way.
        return EntriesOf((fitting.Length > 0 ? fitting : there).Select(race => (race, _content.Races[race].Name)));
    }

    /// <summary>
    /// Whom each culture has under the elements chosen now, or nobody would find a people that is only there in some. Whoever is there
    /// with other elements is named as well. As long as the culture makes no difference, there is nothing to say.
    /// </summary>
    private string AboutCultures()
    {
        if (!_content.HasRacesOfCultures())
        {
            return Names[Culture];
        }

        IReadOnlyList<string> elements = Wish.Elements;
        return string.Join('\n', _content.Cultures.Values.OrderBy(culture => culture.Name, StringComparer.Ordinal).Select(culture =>
        {
            RaceDef[] there = [.. _content.RacesFor(elements, culture.Id).Select(race => _content.Races[race]).Where(race => culture.Races.Contains(race.Branch?.Of ?? race.Id))];
            RaceDef[] elsewhere = [.. _content.Races.Values.Where(race => race.Branch?.Cultures?.Contains(culture.Id) == true && !there.Contains(race))];
            return $"{culture.Name}: {Listed(there)}{(elsewhere.Length > 0 ? $" ({(elements.Count > 0 ? "with other elements" : "with some elements")} also {Listed(elsewhere)})" : string.Empty)}";
        }).Prepend(elements.Count > 0 ? "Whom each culture has with these elements:" : "Whom each culture has:"));

        static string Listed(IEnumerable<RaceDef> races) => string.Join(", ", races.Select(race => race.Name).Order(StringComparer.Ordinal));
    }

    /// <summary>Whether there are any people like that.</summary>
    private bool Fits(int number, string? id, string?[] chosen) => WishOf([.. chosen.Select((other, place) => place == number ? id : other)]).IsPossible(_content);

    private (string? Id, string Name)[] EntriesOf(IEnumerable<(string Id, string Name)> things) =>
        [.. OrOpen(things.OrderBy(thing => thing.Name, StringComparer.Ordinal).Select(thing => ((string?)thing.Id, thing.Name)))];

    private IEnumerable<(string? Id, string Name)> OrOpen(IEnumerable<(string? Id, string Name)> all) => _canStayOpen ? all.Prepend((null, Open)) : all;

    private void Fit()
    {
        string?[] chosen = new string?[_lists.Length];
        foreach (int number in Dependence)
        {
            OptionButton list = _lists[number];
            if (number is >= FirstRace and < Culture)
            {
                Offer(number, _ids[number][list.Selected], chosen);
            }

            bool[] fits = [.. _ids[number].Select(id => Fits(number, id, chosen))];
            for (int entry = 0; entry < fits.Length; entry++)
            {
                list.SetItemDisabled(entry, !fits[entry]);
            }

            if (!fits[list.Selected])
            {
                list.Select(Math.Max(0, Array.IndexOf(fits, true)));
            }

            chosen[number] = _ids[number][list.Selected];
            if (number is >= FirstRace and < Culture)
            {
                // A pack can have a name that is too long for the closed list. Its explanation has all of it.
                string name = list.GetItemText(list.Selected);
                list.TooltipText = WidthFor(list, name) > list.CustomMinimumSize.X ? $"{Names[number]}: {name}" : Names[number];
            }
        }

        _lists[Culture].TooltipText = AboutCultures();
    }

    /// <summary>How wide a list has to be so that one can read all of an entry.</summary>
    private static float WidthFor(OptionButton list, string entry) =>
        list.GetThemeFont("font").GetStringSize(entry, fontSize: list.GetThemeFontSize("font_size")).X
            + list.GetThemeStylebox("normal").GetMinimumSize().X + list.GetThemeIcon("arrow").GetWidth() + list.GetThemeConstant("h_separation");

    private static FactionWish WishOf(string?[] chosen) =>
        new(chosen[0], chosen[1], chosen[Culture], chosen[2..Culture], chosen[Fighting] is { } grip ? Enum.Parse<Grip>(grip) : null);
}

/// <summary>One faction below the other, with a heading above every column.</summary>
internal sealed partial class FactionTable : GridContainer
{
    private const int NameWidth = 62;
    private const int NarrowName = 52;
    private const int HeadingSize = 13;

    /// <summary>With less room than this in the whole window, the columns stand closer together.</summary>
    private const int LeastWidth = 960;

    private readonly List<(Label Name, FactionPicks Picks)> _rows = [];
    private bool _isNarrow;

    public FactionTable()
    {
        Columns = FactionPicks.Names.Count + 1;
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
        Label label = new() { Text = name };
        Control[] row = [label, .. picks.Lists];
        foreach (Control part in row)
        {
            AddChild(part);
        }

        _rows.Add((label, picks));
        Arrange();
        return row;
    }

    public override void _EnterTree()
    {
        GetViewport().SizeChanged += Arrange;
        Arrange();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Arrange;

    private void Arrange()
    {
        _isNarrow = IsInsideTree() ? GetViewportRect().Size.X < LeastWidth : _isNarrow;
        AddThemeConstantOverride("h_separation", _isNarrow ? 4 : 8);
        foreach ((Label name, FactionPicks picks) in _rows)
        {
            name.CustomMinimumSize = new Vector2(_isNarrow ? NarrowName : NameWidth, 0);
            picks.Squeeze(_isNarrow);
        }
    }
}
