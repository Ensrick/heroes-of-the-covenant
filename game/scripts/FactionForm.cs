using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Here the player puts together a faction and chooses a rival. All choices are in sight, and those that do not fit the
/// ones before them cannot be made.
/// </summary>
internal sealed partial class FactionForm : VBoxContainer
{
    private readonly GameContent _content;
    private readonly Stills _stills;
    private readonly GridContainer _rows = new() { Columns = 2 };
    private readonly Label _summary = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };

    /// <summary>The first lord of the faction stands beside the summary.</summary>
    private readonly HBoxContainer _result = new();
    private Portrait? _lord;

    /// <summary>In the order in which they depend on each other.</summary>
    private readonly List<Pick> _picks = [];
    private readonly Pick _element;
    private readonly Pick _otherElement;
    private readonly Pick _culture;
    private readonly Pick[] _races;
    private readonly Pick? _rival;

    /// <param name="remembered">What <see cref="Remember"/> said about an earlier form, or anything else to start with the first of everything.</param>
    /// <param name="asksForRival">Whether the player also chooses whom they fight.</param>
    /// <param name="stills">Pictures of units, for the lord of the faction.</param>
    public FactionForm(GameContent content, string remembered, bool asksForRival, Stills stills)
    {
        _content = content;
        _stills = stills;
        Queue<string> chosen = new(remembered.Split(' '));
        (string Id, string Name)[] elements = [.. content.Elements.Values.Select(element => (element.Id, element.Name)).OrderBy(element => element.Name, StringComparer.Ordinal)];
        _element = AddPick(AddRow("Faith"), elements, id => content.Faiths.Values.Any(faith => faith.Elements.Contains(id)));
        _otherElement = AddPick(AddRow("and"), elements, id => content.FaithOf(_element!.Chosen, id) is not null);
        _culture = AddPick(
            AddRow("Culture"),
            content.Cultures.Values.Select(culture => (culture.Id, culture.Name)).OrderBy(culture => culture.Name, StringComparer.Ordinal),
            content.Cultures.ContainsKey);
        HBoxContainer races = AddRow("Races");
        _races = [.. Enumerable.Range(0, FactionDef.RacePicks).Select(number =>
        {
            if (number > 0)
            {
                races.AddChild(new VSeparator());
            }

            return AddPick(
                races,
                content.Races.Values.Select(race => (race.Id, race.Name)).OrderBy(race => race.Name, StringComparer.Ordinal),
                id => content.Cultures[_culture!.Chosen].Races.Contains(id));
        })];
        _rival = !asksForRival ? null : AddPick(
            AddRow("Rival"),
            content.ReadyMadeFactions().Select(faction => (faction.Id, faction.Name)),
            id => content.Factions.TryGetValue(id, out FactionDef? rival) && !rival.IsSamePeopleAs(Faction));

        // Wide enough for every sentence of the summary, so that it stays low.
        _summary.CustomMinimumSize = new Vector2(700, 0);
        AddChild(_rows);
        AddChild(_result);
        _result.AddChild(_summary);
        Refresh();

        Pick AddPick(HBoxContainer row, IEnumerable<(string Id, string Name)> options, Predicate<string> fits)
        {
            Pick pick = new(fits) { Chosen = chosen.Count > 0 ? chosen.Dequeue() : string.Empty };
            foreach ((string id, string name) in options)
            {
                Button button = Widgets.Toggle(name, () => Choose(pick, id));
                row.AddChild(button);
                pick.Buttons.Add((id, button));
            }

            _picks.Add(pick);
            return pick;
        }
    }

    /// <summary>Whom the player fights, if the form asks for that.</summary>
    public FactionDef Rival => _content.Factions[_rival!.Chosen];

    /// <summary>Who the player will be.</summary>
    public FactionDef Faction => Factions.Create(
        _content, "own:faction", _content.FaithOf(_element.Chosen, _otherElement.Chosen)!, _content.Cultures[_culture.Chosen], [.. _races.Select(race => race.Chosen)]);

    /// <summary>All that is chosen in one line, for the next time.</summary>
    public string Remember() => string.Join(' ', _picks.Select(pick => pick.Chosen));

    private void Choose(Pick pick, string id)
    {
        pick.Chosen = id;
        Refresh();
    }

    private HBoxContainer AddRow(string name)
    {
        HBoxContainer row = new();
        _rows.AddChild(new Label { Text = name });
        _rows.AddChild(row);
        return row;
    }

    private void Refresh()
    {
        foreach (Pick pick in _picks)
        {
            if (!pick.Fits(pick.Chosen))
            {
                pick.Chosen = pick.Buttons.Select(button => button.Id).FirstOrDefault(id => pick.Fits(id)) ?? pick.Chosen;
            }

            foreach ((string id, Button button) in pick.Buttons)
            {
                button.Disabled = !pick.Fits(id);
                button.SetPressedNoSignal(id == pick.Chosen);
            }
        }

        _summary.Text = EffectText.Describe(_content, Faction);
        Person? first = Lords.Of(_content, Faction, _content.StartingArmyOf(Faction), _stills);
        if (first is { } lord)
        {
            if (_lord is null)
            {
                _result.AddChild(_lord = new Portrait(lord, largest: 1) { CustomMinimumSize = new Vector2(92, 104) });
                _result.MoveChild(_lord, 0);
            }

            _lord.Portray(lord);
        }

        // A people without a champion must not show the lord of those chosen before. The room for one stays, so that nothing jumps.
        if (_lord is not null)
        {
            _lord.Modulate = first is null ? Colors.Transparent : Colors.White;
        }
    }

    /// <summary>Buttons side by side, one of which is chosen.</summary>
    private sealed record Pick(Predicate<string> Fits)
    {
        public required string Chosen { get; set; }

        public List<(string Id, Button Button)> Buttons { get; } = [];
    }
}
