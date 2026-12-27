using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// How mercenaries and merchants spend their time in random worlds, how often players have somebody to hire, and what they do
/// with it. Everything is told for each player in the order in which they move, because nobody may gain from that.
/// </summary>
internal sealed class TravellerReport(GameContent content, int games)
{
    /// <summary>What happened up to each of these turns is told by itself. The games end with the last one.</summary>
    private static readonly int[] Turns = [40, 80];

    private static readonly int[] Worlds = [2, 4];

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private enum What
    {
        /// <summary>A turn that a player began.</summary>
        Turn,

        /// <summary>A turn that a player began with squads for hire at a place of theirs.</summary>
        HasBand,

        /// <summary>A turn that a player began with mercenaries in sight on the road, no farther than a march from an army of theirs.</summary>
        HasBandNearby,

        /// <summary>A squad that was hired on the road. It counts as <see cref="Hired"/> too.</summary>
        HiredOnTheRoad,

        /// <summary>The same for a merchant at a place.</summary>
        HasMerchant,

        /// <summary>A turn that somebody spent at a place. It belongs to nobody, like the next one.</summary>
        Stays,

        /// <summary>A turn that somebody spent on the road.</summary>
        Walks,

        /// <summary>Somebody came to a player. The value is the number of followers there.</summary>
        Visit,

        Hired,
        Recruited,
        Deal,
        Artifact,
        Set,
    }

    /// <param name="Player">In the order in which they move.</param>
    private readonly record struct Note(int Turn, int Player, What What, int Value = 1);

    /// <param name="Winner">Null while nobody has won by the last turn.</param>
    /// <param name="Beginner">Who plays by simple rules of thumb instead of like a computer player, or null.</param>
    /// <param name="Shift">By how many places in the turn order the peoples have moved.</param>
    private sealed record Game(int? Winner, int End, int? Beginner, int Shift, List<Note> Notes);

    /// <param name="options">
    /// "players=2" or "players=4", "only=computers" or "only=beginner", "swap" to let the same peoples play every world once in every
    /// place of the turn order, "never=base:tavern" for what the beginner does not build, and for every other row numbers of the travellers
    /// that differ, like "stay=5,roamMost=6".
    /// </param>
    public void Print(IReadOnlyList<string> options)
    {
        const string Players = "players=";
        const string Only = "only=";
        const string Swap = "swap";
        bool areSwapped = options.Contains(Swap);
        Stopwatch watch = Stopwatch.StartNew();
        int[] worlds = [.. options.Where(option => option.StartsWith(Players, StringComparison.Ordinal)).Select(option => int.Parse(option[Players.Length..]))];
        string? only = options.FirstOrDefault(option => option.StartsWith(Only, StringComparison.Ordinal))?[Only.Length..];
        string[] changes = [.. options.Where(option => !option.StartsWith(Players, StringComparison.Ordinal) && !option.StartsWith(Only, StringComparison.Ordinal) && !option.StartsWith(BeginnerReport.Never, StringComparison.Ordinal) && option != Swap)];
        Beginner.Habits habits = Beginner.Bold with { Never = options.FirstOrDefault(option => option.StartsWith(BeginnerReport.Never, StringComparison.Ordinal))?[BeginnerReport.Never.Length..] };
        Console.WriteLine($"{games} random worlds for every row. Numbers with a slash between them are for the players in the order in which they move.");
        Console.WriteLine("\"Band\" is the share of their turns that players began with squads for hire at a place of theirs, \"nearby\" with mercenaries in sight on the road, no farther than a march from an army, and \"merchant\" with one at a place.");
        Console.WriteLine(areSwapped ? "Every world is played once for every place in the turn order, with the peoples moved on by one each time." : "Without \"swap\", the first players always lead the ready-made factions, so what looks like the turn order can also be the people.");
        Console.WriteLine("All other numbers are for one player and one game. The beginner plays by simple rules of thumb, like a person, and moves first, second and so on in turn.");
        foreach (string change in changes.DefaultIfEmpty(string.Empty))
        {
            GameContent rules = change.Length == 0 ? content : content with { Rules = content.Rules with { Travellers = Changed(content.Rules.Travellers, change) } };
            foreach (int players in worlds.Length == 0 ? Worlds : worlds)
            {
                foreach (bool hasBeginner in ((bool[])[false, true]).Where(hasBeginner => only is null || only == (hasBeginner ? "beginner" : "computers")))
                {
                    Game[] played = new Game[games];
                    Parallel.For(0, games, Threads, game => played[game] = areSwapped
                        ? Play(rules, players, (ulong)(game / players), game % players, hasBeginner ? game / players % players : null, habits)
                        : Play(rules, players, (ulong)game, shift: 0, hasBeginner ? game % players : null, habits));
                    Console.WriteLine();
                    Console.WriteLine($"{players} players, {(hasBeginner ? "one of them a beginner" : "all of them computers")}{(change.Length == 0 ? string.Empty : $", {change}")}");
                    foreach (int turn in Turns)
                    {
                        Print(played, players, turn);
                    }
                }
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private static TravellerRules Changed(TravellerRules rules, string change)
    {
        JsonObject numbers = JsonSerializer.SerializeToNode(rules, JsonSerializerOptions.Web)!.AsObject();
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            numbers[pair[0]] = numbers[pair[0]] is JsonValue ? int.Parse(pair[1])
                : throw new ContentException([$"Travellers have no number \"{pair[0]}\", only {string.Join(", ", numbers.Where(number => number.Value is JsonValue).Select(number => number.Key))}."]);
        }

        return numbers.Deserialize<TravellerRules>(JsonSerializerOptions.Web)!;
    }

    private static void Print(Game[] played, int players, int turn)
    {
        Note[] notes = [.. played.SelectMany(game => game.Notes.Where(note => note.Turn <= turn))];
        int over = played.Count(game => game.Winner is not null && game.End <= turn);
        int[] ends = [.. played.Select(game => Math.Min(game.End, turn)).Order()];
        double stays = Sum(notes, What.Stays);
        double walks = Sum(notes, What.Walks);
        double visits = Math.Max(1, Sum(notes, What.Visit));
        int[] followers = [.. notes.Where(note => note.What == What.Visit).Select(note => note.Value).Order().DefaultIfEmpty()];
        Console.WriteLine($"  up to turn {turn}: {over} of {played.Length} games are over, they last until turn {ends[ends.Length / 10]}, {ends[ends.Length / 2]}, {ends[ends.Length * 9 / 10]}. "
            + $"Travellers spend {stays * 100 / Math.Max(1, stays + walks):F0}% of their time at places, {stays / visits:F1} turns at each, with {walks / visits:F1} on the road between two. "
            + $"Where they come live {followers[followers.Length / 10]}, {followers[followers.Length / 2]}, {followers[followers.Length * 9 / 10]} followers.");
        PrintRow("everybody", [.. Enumerable.Range(0, players).Select(player => (Func<Game, int, bool>)((_, mover) => mover == player))]);
        if (played.Any(game => game.Shift > 0))
        {
            PrintRow("by people", [.. Enumerable.Range(0, players).Select(people => (Func<Game, int, bool>)((game, mover) => (mover + game.Shift) % players == people))]);
        }

        if (played[0].Beginner is not null)
        {
            PrintRow("beginner/others", [(game, mover) => mover == game.Beginner, (game, mover) => mover != game.Beginner]);
        }

        void PrintRow(string name, Func<Game, int, bool>[] columns)
        {
            Console.WriteLine($"    {name}: wins {Each(column => played.Count(game => game.Winner is { } winner && game.End <= turn && column(game, winner)), "F0")}, "
                + $"band {Share(What.HasBand)}, nearby {Share(What.HasBandNearby)}, merchant {Share(What.HasMerchant)}, visits {Mean(What.Visit, isCount: true)}, hired {Mean(What.Hired)}, of them on the road {Mean(What.HiredOnTheRoad)}, recruited {Mean(What.Recruited)}, "
                + $"deals {Mean(What.Deal)}, artifacts {Mean(What.Artifact)}, sets {Mean(What.Set)}");

            string Each(Func<Func<Game, int, bool>, double> value, string format) => string.Join(" / ", columns.Select(column => value(column).ToString(format)));

            string Share(What what) => Each(column => Of(column, what) * 100 / Math.Max(1, Of(column, What.Turn)), "F0") + "%";

            string Mean(What what, bool isCount = false) => Each(column => Of(column, what, isCount) / played.Sum(game => Enumerable.Range(0, players).Count(player => column(game, player))), "F2");
        }

        double Of(Func<Game, int, bool> column, What what, bool isCount = false) =>
            played.Sum(game => game.Notes.Where(note => note.What == what && note.Turn <= turn && column(game, note.Player)).Sum(note => isCount ? 1.0 : note.Value));

        static double Sum(Note[] notes, What what) => notes.Where(note => note.What == what).Sum(note => what == What.Visit ? 1.0 : note.Value);
    }

    private static Game Play(GameContent content, int players, ulong seed, int shift, int? beginner, Beginner.Habits habits)
    {
        IReadOnlyList<FactionDef> peoples = Factions.ForGame(content, players, seed);
        FactionDef[] factions = [.. peoples.Skip(shift), .. peoples.Take(shift)];
        Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players), factions), seed).StartCampaign(content, seed, beginner);
        CampaignState state = campaign.State;
        List<Note> notes = [];
        (int Turn, int Player) seen = default;
        Beginner? person = beginner is { } number ? new Beginner(campaign, number, habits, () => Watch(campaign.Execute(new FightAutomatically()).Events)) : null;
        while (state.Winner is null && state.Turn <= Turns[^1])
        {
            int turn = state.Turn;
            if (turn != seen.Turn)
            {
                notes.AddRange(state.Travellers.Select(traveller => new Note(turn, Player.Nobody, traveller.Site is null ? What.Walks : What.Stays)));
            }

            if ((turn, state.ActivePlayer) != seen && state.ActivePlayer != Player.Nobody)
            {
                LookAround(campaign, state.ActivePlayer, notes);
            }

            seen = (turn, state.ActivePlayer);
            if (campaign.IsHumanAttacked)
            {
                Watch(campaign.Execute(new FightAutomatically()).Events);
            }
            else if (campaign.IsHumanTurn && person is not null)
            {
                person.PlayTurn();
                Watch(person.Events);
                person.Events.Clear();
            }
            else
            {
                Watch(CampaignAi.Step(campaign));
            }
        }

        return new Game(state.Winner, state.Turn, beginner, shift, notes);

        void Watch(IEnumerable<CampaignEvent> events) => notes.AddRange(events.Select(happened => happened switch
        {
            MercenaryHired hired => new Note(seen.Turn, hired.Player, What.Hired),
            SquadRecruited recruited => new Note(seen.Turn, recruited.Player, What.Recruited),
            TradeImproved improved => new Note(seen.Turn, improved.Player, What.Deal),
            ArtifactBought bought => new Note(seen.Turn, bought.Player, What.Artifact),
            SetBought bought => new Note(seen.Turn, bought.Player, What.Set),
            TravellerArrived arrived => new Note(seen.Turn, arrived.Player, What.Visit, state.Sites.Single(site => site.Id == arrived.Site).Followers),
            _ => (Note?)null,
        }).OfType<Note>().Concat(events.OfType<MercenaryHired>().Where(hired => hired.Site is null).Select(hired => new Note(seen.Turn, hired.Player, What.HiredOnTheRoad))));
    }

    /// <summary>What a player finds at the beginning of their turn.</summary>
    private static void LookAround(Campaign campaign, int player, List<Note> notes)
    {
        PlayerView view = campaign.ViewOf(player);
        Site[] places = [.. view.State.Sites.Where(site => site.Owner == player)];
        notes.Add(new Note(view.State.Turn, player, What.Turn));
        if (Array.Exists(places, site => view.MercenariesAt(site).Count > 0))
        {
            notes.Add(new Note(view.State.Turn, player, What.HasBand));
        }

        if (Array.Exists(places, site => view.MerchantsAt(site).Count > 0))
        {
            notes.Add(new Note(view.State.Turn, player, What.HasMerchant));
        }

        GridPoint[] bands = [.. view.State.Travellers.Where(traveller => traveller.Kind == TravellerKind.Mercenaries && traveller.Site is null).Select(traveller => traveller.Position)];
        if (bands.Length > 0 && view.State.Armies.Where(army => army.Owner == player).Any(army => bands.Any(band => view.TravelCosts(army).CostOf(band) <= CampaignView.MovementLeft(army.Squads))))
        {
            notes.Add(new Note(view.State.Turn, player, What.HasBandNearby));
        }
    }
}
