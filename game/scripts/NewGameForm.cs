using System.Globalization;
using Covenant.Content;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

/// <summary>All that somebody chooses before a game, in one window: who they are, whom they meet and how hard it shall be.</summary>
internal sealed partial class NewGameForm : VBoxContainer
{
    /// <summary>In a random world. A map says itself how many there are.</summary>
    private const int MostRivals = 7;

    /// <summary>The explanation of the list that chooses the land.</summary>
    internal const string AboutLand = "What most of the world looks like. Armies are slow in woods, hills and marshes, and nobody crosses the open sea.";

    private readonly GameContent _content;
    private readonly MapFile? _map;

    /// <summary>Who has a name already, if somebody chooses these people.</summary>
    private readonly IReadOnlyList<FactionDef> _known;

    /// <summary>One for every start, of which the player leads one.</summary>
    private readonly FactionWish[] _wishes;
    private int _start;

    /// <summary>The first one is the player, and the others are the rivals in the order of their starts.</summary>
    private readonly List<(FactionPicks Picks, IReadOnlyList<Control> Parts)> _rows = [];
    private bool _hasChosenRivals;
    private readonly FactionSummary _summary;
    private readonly Button _surprise;
    private readonly OptionButton _rivals;

    /// <summary>Whom the player meets, in one line. The lists for it only open for whoever wants to choose.</summary>
    private readonly Label _others = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    private readonly OptionButton _difficulty;
    private readonly Label _income = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Label _problem = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color("ff9a86") };

    /// <param name="map">Where to play, or null for a random world.</param>
    /// <param name="before">What to begin with, or null for the usual choices.</param>
    /// <param name="stills">Pictures of units, for the lord of the player.</param>
    public NewGameForm(GameContent content, MapFile? map, Choices? before, Stills stills)
    {
        (_content, _map) = (content, map = map?.AsPlayed(content));
        _known = map is null ? content.ReadyMadeFactions() : [.. map.Starts.Select(start => start.Faction)];
        _wishes = before is not null ? [.. before.Wishes] : map is null ? Remembered(content) : [.. _known.Select(faction => FactionWish.For(content, faction))];
        IReadOnlyList<int> starts = map?.StartsForPlayers() ?? [0];
        _start = before?.Start ?? starts[0];
        _summary = new FactionSummary(content, stills);
        _surprise = Widgets.Button("Surprise me", Surprise);
        _surprise.TooltipText = "Chooses a random faction for you.";
        _rivals = Widgets.Choice(Enumerable.Range(1, MostRivals).Select(count => count.ToString(CultureInfo.InvariantCulture)), Math.Clamp(Settings.Rivals, 1, MostRivals) - 1);
        _rivals.ItemSelected += _ => Refresh();
        IReadOnlyList<DifficultyDef> levels = content.Rules.Difficulties;
        DifficultyDef usual = UsualDifficulty(content);
        _difficulty = Widgets.Choice(levels.Select(level => level.Name), levels.Index().First(level => level.Item == usual).Index);
        _difficulty.ItemSelected += _ => Refresh();

        AddFirstRow(starts);
        FactionTable you = new();
        AddRow(you, "You");
        AddChild(you);
        AddChild(_summary);
        AddChild(new HSeparator());
        AddRules();
        FactionTable others = new() { Visible = before is { HasChosenRivals: true } };
        HBoxContainer meeting = new();
        meeting.AddChild(_others);
        Button choose = Widgets.Button("Choose your rivals", () => { });
        (choose.ToggleMode, choose.ButtonPressed) = (true, others.Visible);
        choose.TooltipText = "Opens lists like yours for every rival. Whatever says \"Any\" is left to luck.";
        choose.Toggled += isOpen =>
        {
            others.Visible = isOpen;
            _hasChosenRivals = isOpen;
        };
        _hasChosenRivals = others.Visible;
        meeting.AddChild(choose);
        AddChild(meeting);
        for (int rival = 1; rival < _wishes.Length; rival++)
        {
            AddRow(others, $"Rival {rival}");
        }

        AddChild(others);
        AddChild(_problem);
        ShowWishes();
    }

    /// <summary>Who takes part, also after the window has closed.</summary>
    public Choices Chosen => new(_start, _wishes, _hasChosenRivals);

    /// <summary>As the list says. It is gone when somebody tries again to start a game that could not begin.</summary>
    private DifficultyDef Difficulty { get; set; } = null!;

    /// <summary>The level that the player chose last, or the usual one.</summary>
    public static DifficultyDef UsualDifficulty(GameContent content) =>
        content.Rules.Difficulties.OrderByDescending(level => level.Id == Settings.Difficulty).ThenByDescending(level => level.Usual).ThenByDescending(level => level.IsFair).First();

    /// <summary>What most of the random world looks like. Null when luck shall decide. It outlives the list like the difficulty.</summary>
    private LandscapeDef? Landscape { get; set; }

    /// <summary>How many take part, with the player.</summary>
    private int Count { get; set; }

    /// <summary>Remembers all choices for the next game.</summary>
    /// <returns>What begins this one. That can take a while, and does not need this form any more.</returns>
    public Func<GameSession> Start()
    {
        (ulong seed, FactionWish[] wishes, DifficultyDef difficulty, LandscapeDef? landscape) = (GameSession.NewSeed(), [.. _wishes], Difficulty, Landscape);
        Settings.Difficulty = difficulty.Id;
        if (_map is not null)
        {
            return () => GameSession.OnMap(_content, _map.WithFactions(_content, wishes, seed), _start, seed, difficulty);
        }

        Settings.Landscape = landscape?.Id ?? string.Empty;
        Settings.Rivals = Count - 1;
        Settings.Factions = [.. wishes.Select(wish => wish.ToString())];
        FactionWish[] playing = wishes[..Count];
        return () => GameSession.InRandomWorld(_content, playing, landscape, seed, difficulty);
    }

    /// <summary>In a random world: what was chosen the last time, and at first the ready-made factions, with everybody else left to luck.</summary>
    private static FactionWish[] Remembered(GameContent content)
    {
        IReadOnlyList<string> before = Settings.Factions;
        FactionWish[] wishes = [.. before.Count > 0 ? before.Select(line => FactionWish.Recall(content, line)) : content.ReadyMadeFactions().Reverse().Select(faction => FactionWish.For(content, faction))];
        return [.. wishes.Concat(Enumerable.Repeat(FactionWish.Any, MostRivals + 1)).Take(MostRivals + 1)];
    }

    /// <summary>On a map with several starts for players it asks whose place they take.</summary>
    private void AddFirstRow(IReadOnlyList<int> starts)
    {
        HBoxContainer row = new();
        if (_map is not null && starts.Count > 1)
        {
            OptionButton leader = Fixed(Widgets.Choice(starts.Select(start => _known[start].Name), starts.ToList().IndexOf(_start)), 172);
            leader.ItemSelected += entry =>
            {
                _start = starts[(int)entry];
                ShowWishes();
            };
            row.AddChild(new Label { Text = "You take the place of" });
            row.AddChild(leader);
        }

        if (_map is null)
        {
            row.AddChild(new Label { Text = "Land" });
            row.AddChild(Fixed(LandChoice(), 150));
        }

        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row.AddChild(_surprise);
        AddChild(row);
    }

    /// <summary>A map has its land already, so only random worlds ask for it.</summary>
    private OptionButton LandChoice()
    {
        LandscapeDef?[] entries = [null, .. _content.Landscapes.Values.OrderBy(landscape => landscape.Name, NameOrder.Instance)];
        OptionButton choice = Widgets.Choice(entries.Select(landscape => landscape?.Name ?? FactionPicks.Open), Math.Max(0, Array.FindIndex(entries, landscape => landscape?.Id == Settings.Landscape)));
        choice.TooltipText = AboutLand;
        choice.ItemSelected += entry => Landscape = entries[entry];
        Landscape = entries[choice.Selected];
        return choice;
    }

    private void AddRules()
    {
        HBoxContainer row = new();
        row.AddChild(new Label { Text = "Rivals", Visible = _map is null });
        row.AddChild(Fixed(_rivals, 60));
        _rivals.Visible = _map is null;
        row.AddChild(new Label { Text = "How hard" });
        row.AddChild(Fixed(_difficulty, 100));
        row.AddChild(_income);
        AddChild(row);
    }

    private static OptionButton Fixed(OptionButton list, int width)
    {
        // Beside a text of several lines a list would otherwise grow as tall as the text.
        (list.SizeFlagsHorizontal, list.SizeFlagsVertical, list.CustomMinimumSize) = (SizeFlags.Fill, SizeFlags.ShrinkCenter, new Vector2(width, 0));
        return list;
    }

    private void AddRow(FactionTable table, string name)
    {
        int row = _rows.Count;
        FactionPicks picks = null!;
        picks = new FactionPicks(_content, FactionWish.Any, canStayOpen: row > 0, () =>
        {
            _wishes[StartOf(row)] = picks.Wish;
            Refresh();
        });
        _rows.Add((picks, table.Add(name, picks)));
    }

    /// <summary>The number of the start that a row is about.</summary>
    private int StartOf(int row) => row == 0 ? _start : row <= _start ? row - 1 : row;

    private bool IsOpen(int start) => _map is null || _map.Starts[start].Kind == StartKind.Open;

    private void ShowWishes()
    {
        foreach ((int row, (FactionPicks picks, _)) in _rows.Index())
        {
            int start = StartOf(row);
            picks.Show(_wishes[start], isLocked: !IsOpen(start));
            _wishes[start] = picks.Wish;
        }

        Refresh();
    }

    private void Surprise()
    {
        _wishes[_start] = FactionWish.For(_content, Factions.ForGame(_content, [FactionWish.Any], [], GameSession.NewSeed())[0]);
        ShowWishes();
    }

    private void Refresh()
    {
        Difficulty = _content.Rules.Difficulties[_difficulty.Selected];
        Count = _map is null ? _rivals.Selected + 2 : _wishes.Length;
        foreach ((int row, (_, IReadOnlyList<Control> parts)) in _rows.Index())
        {
            foreach (Control part in parts)
            {
                part.Visible = row < Count;
            }
        }

        (IReadOnlyList<FactionDef>? all, string problem) = Everyone();

        // Whoever has to look different from somebody else shows it here already.
        FactionDef faction = all?[_start] ?? Factions.ForGame(_content, [_wishes[_start]], _known, seed: 0)[0];
        _summary.Show(faction, _map is not null && faction.IsSamePeopleAs(_known[_start]) ? _map.Starts[_start].Squads : _content.StartingArmyOf(faction));
        _surprise.Disabled = !IsOpen(_start);
        _income.Text = (Difficulty.Income == FixedMath.Whole ? "The same places pay your rivals as much as you." : $"The same places pay your rivals {Difficulty.Income / 100}% of what they pay you.")
            + (Difficulty.RivalOdds > _content.Rules.Opponent.RivalOdds ? " They only attack you when they are clearly stronger." : string.Empty)
            + (Difficulty.Home < FixedMath.Whole ? " Fewer people defend their places." : string.Empty);
        _others.Text = all is null ? string.Empty : Meeting(all);
        _problem.Text = problem;
        _problem.Visible = _problem.Text.Length > 0;
    }

    /// <param name="Start">Number of the start that the player leads.</param>
    /// <param name="Wishes">One for every start.</param>
    /// <param name="HasChosenRivals">Whether the lists for the rivals are open.</param>
    public sealed record Choices(int Start, IReadOnlyList<FactionWish> Wishes, bool HasChosenRivals);

    /// <summary>Everybody whom the player has chosen by name, and how many more there are.</summary>
    private string Meeting(IReadOnlyList<FactionDef> all)
    {
        int[] rivals = [.. Enumerable.Range(0, Count).Where(start => start != _start)];
        string[] known = [.. rivals.Where(start => _wishes[start].IsComplete).Select(start => all[start].Name)];
        int others = rivals.Length - known.Length;
        string more = known.Length > 0 ? "other " : string.Empty;
        return $"You meet {EffectText.Listed([.. known, .. others == 0 ? Array.Empty<string>() : [others == 1 ? $"one {more}rival" : $"{others} {more}rivals"]])}.";
    }

    /// <summary>Everybody who could take part, or why nobody could play like this.</summary>
    private (IReadOnlyList<FactionDef>? Factions, string Problem) Everyone()
    {
        try
        {
            return (Factions.ForGame(_content, _wishes[..Count], _known, seed: 0), string.Empty);
        }
        catch (ContentException problem)
        {
            return (null, problem.Problems[0]);
        }
    }
}
