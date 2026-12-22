using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Here the maker of a map says when something happens, and what it is.</summary>
internal sealed partial class EventForm : VBoxContainer
{
    private const string Anything = "does not matter";

    private readonly MapEvent _planned;
    private readonly LineEdit _name;
    private readonly Options<(int? Player, bool IsForFirst)> _who;
    private readonly SpinBox _turn;
    private readonly Options<int?> _within;
    private readonly Options<string?> _holds;
    private readonly Options<int?> _fallen;
    private readonly Options<string?> _after;
    private readonly TextEdit _message;
    private readonly SpinBox _gold;
    private readonly SquadList _troops;
    private readonly SquadList _creatures;
    private readonly SpinBox _reveals;
    private readonly Options<EventEnding> _ending;

    public EventForm(GameContent content, MapFile map, MapEvent planned)
    {
        _planned = planned;
        (EventCause when, EventEffect then) = (planned.When, planned.Then);
        (string Name, int Number)[] starts = [.. map.Starts.Select((start, number) => (start.Faction.Name, number))];
        _name = Widgets.TextField(planned.Name);
        _who = new(
            [("every player, once each", (null, false)), ("only the first player", (null, true)), .. starts.Select(start => ($"only {start.Name}", ((int?)start.Number, false)))],
            (when.Player, when.Player is null && when.IsForFirst));
        _turn = Widgets.NumberField(when.Turn, 1, 10_000);
        _within = new(
            [(Anything, null), ("comes here", 0), ("comes next to it", 1), .. ((int[])[2, 4, 6, 10, 16, 24]).Select(steps => ($"comes within {steps} steps", (int?)steps))],
            when.Within);
        _holds = new([(Anything, null), .. map.Sites.Select(site => (NameOf(site), (string?)site.Id))], when.Holds);
        _fallen = new([(Anything, null), .. starts.Select(start => (start.Name, (int?)start.Number))], when.Fallen);
        _after = new([(Anything, null), .. map.Events.Where(other => other.Id != planned.Id).Select(other => (other.Name, (string?)other.Id))], when.After);
        _message = Widgets.TextArea(then.Message);
        _gold = Widgets.NumberField(then.Gold, -100_000, 100_000, step: 10);
        _troops = new SquadList(content, then.Troops ?? []);
        _creatures = new SquadList(content, then.Creatures ?? []);
        _reveals = Widgets.NumberField(then.Reveals, 0, MapFile.LargestSize / 2);
        _reveals.TooltipText = "How many tiles around it";
        _ending = new([("goes on", EventEnding.None), ("is won", EventEnding.Victory), ("is lost", EventEnding.Defeat)], then.Ending);
        AddChild(Widgets.Form(
            ("Name", _name),
            ("When", new Label { Text = "all of this is true in their own turn:" }),
            ("For", _who.List),
            ("From turn", _turn),
            ("Their army", _within.List),
            ("They hold", _holds.List),
            ("Fallen lord", _fallen.List),
            ("After", _after.List),
            ("Then", new Label { Text = "this happens to them:" }),
            ("Message", _message),
            ("Gold", _gold),
            ("Troops", _troops),
            ("Creatures", _creatures),
            ("Shows land", _reveals),
            ("The game", _ending.List)));

        string NameOf(MapSite site) => map.Sites.Count(other => other.Name == site.Name) == 1 ? site.Name : $"{site.Name} at {site.X}, {site.Y}";
    }

    /// <summary>The event as the form says it now.</summary>
    public MapEvent Event => _planned with
    {
        Name = _name.Text.Trim() is { Length: > 0 } name ? name : _planned.Name,
        When = new EventCause(
            _who.Chosen.Player, _who.Chosen.IsForFirst, Widgets.NumberIn(_turn), _within.Chosen, _holds.Chosen, _fallen.Chosen, _after.Chosen),
        Then = new EventEffect(
            _message.Text.Trim(), Widgets.NumberIn(_gold), SquadsIn(_troops), SquadsIn(_creatures), Widgets.NumberIn(_reveals), _ending.Chosen),
    };

    private static IReadOnlyList<SquadSpec>? SquadsIn(SquadList list) => list.Squads is { Count: > 0 } squads ? squads : null;

    /// <summary>A list that opens, with a value for every entry.</summary>
    private sealed class Options<T>
    {
        private readonly List<(string Text, T Value)> _entries;

        public Options(IEnumerable<(string Text, T Value)> entries, T chosen)
        {
            _entries = [.. entries];
            if (!_entries.Exists(entry => Equals(entry.Value, chosen)))
            {
                // A start, place or event that has been taken away, or a number that somebody wrote into the file.
                _entries.Add(($"something else ({chosen})", chosen));
            }

            List = Widgets.Choice(_entries.Select(entry => entry.Text), _entries.FindIndex(entry => Equals(entry.Value, chosen)));
        }

        public OptionButton List { get; }

        public T Chosen => _entries[List.Selected].Value;
    }
}
