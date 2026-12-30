using System.Diagnostics;
using System.Text;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// Says why whole campaigns between two computer players do not end. It plays the same games as <see cref="CampaignReport"/> without
/// a handicap, writes down what both have, want and do on every turn, and tells it like somebody who watches. It can watch the games
/// of <see cref="BeginnerReport"/> on the normal level, too, and those against somebody who only ends the turn.
/// </summary>
internal sealed class WarsReport(GameContent content, IReadOnlyList<string> packs, int games)
{
    private const int LastTurn = 60;

    /// <summary>In an open game these last turns count.</summary>
    private const int Late = 20;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>A battle between two players, or one of a player for a place of nobody.</summary>
    /// <param name="Ours">Strength of the attacker there, as the computer reckons.</param>
    /// <param name="Theirs">That of everybody who defends.</param>
    /// <param name="Known">What the attacker thought that it would be.</param>
    /// <param name="Where">What was attacked.</param>
    private sealed record Fight(int Turn, int Attacker, int Defender, int Ours, int Theirs, int Known, int Squads, int Against, string Where, bool IsTown, bool HasArmy)
    {
        public BattleOutcome? Outcome { get; init; }

        /// <summary>What is left of the attacker and of the defenders.</summary>
        public int Left { get; init; }

        public int LeftThere { get; init; }

        public int Percent => Ours * 100 / Math.Max(1, Theirs);
    }

    /// <summary>What a player has when its turn ends, and what it did in it.</summary>
    private sealed record Day(int Turn, int Player)
    {
        public int Towns { get; init; }

        public int Villages { get; init; }

        public int Temples { get; init; }

        public int Hamlets { get; init; }

        /// <summary>Strength and squads of all who defend the largest town without any army, and of those in the army there.</summary>
        public (int Strength, int Squads) Home { get; init; }

        public (int Strength, int Squads) Leading { get; init; }

        /// <summary>What is left of its health, in percent.</summary>
        public int Health { get; init; }

        public int Level { get; init; }

        /// <summary>All of its other armies together.</summary>
        public (int Strength, int Squads, int Armies) Others { get; init; }

        public int Champions { get; init; }

        public int Fallen { get; init; }

        public int Gold { get; init; }

        public int Income { get; init; }

        public int Followers { get; init; }

        /// <summary>The town of a rival for which the leading army is the strongest, compared with who defends it there: as far as the player knows, and in truth. Null when it knows none.</summary>
        public (int Known, int True, int Days, string Name)? Best { get; init; }

        /// <summary>What the leading army went for, in the order in which it did.</summary>
        public List<CampaignAi.Aim> Aims { get; } = [];

        public List<string> Ways { get; } = [];

        /// <summary>What it would have liked better, but did not dare to go for because of somebody stronger nearby.</summary>
        public HashSet<CampaignAi.Aim> Feared { get; } = [];

        public string Place { get; init; } = string.Empty;

        public string Notes { get; set; } = string.Empty;

        /// <summary>Where all other armies are, and what they would do next.</summary>
        public string Rest { get; init; } = string.Empty;

        public int Armies => Leading.Strength + Others.Strength;
    }

    private sealed record Game(string World, ulong Seed, int? Winner, int End, string[] Names, List<Day>[] Days, List<Fight> Fights)
    {
        public Day? At(int player, int turn) => Days[player].Find(day => day.Turn == turn);
    }

    /// <param name="only">
    /// "first" or "random" for one of the worlds, "careful", "bold" or "home" for a beginner against a computer, "idle" for both worlds with somebody who only
    /// ends the turn, or null for both worlds.
    /// </param>
    /// <param name="traced">Numbers of the games that are told turn by turn. Null for all that stay open.</param>
    /// <param name="folder">Where these stories go. Null for nowhere.</param>
    public void Print(ulong first, string? only, IReadOnlyCollection<ulong>? traced, string? folder)
    {
        Stopwatch watch = Stopwatch.StartNew();
        IReadOnlyList<FactionDef> factions = content.ReadyMadeFactions();
        DifficultyDef level = content.Rules.Difficulties.First(level => level.Id == "normal");
        (string Name, Beginner.Habits? Habits, Func<ulong, Campaign> Begin)[] worlds =
        [
            .. MapFile.LoadAll(content, packs).Select(map => (map.Name, (Beginner.Habits?)null, (Func<ulong, Campaign>)(game =>
                (game % 2 == 0 ? map : map with { Starts = [.. map.Starts.Reverse()] }).StartCampaign(content, game, humanStart: null)))),
            ("Random", null, game => MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players: 2), game % 2 == 0 ? factions : [.. factions.Reverse()]), game)
                .StartCampaign(content, game, humanStart: null)),
            .. BeginnerReport.Kinds.Where(_ => only is not null).Select(kind => (kind.Name, (Beginner.Habits?)kind, (Func<ulong, Campaign>)(game => BeginnerReport.Begin(content, level, game)))),
        ];
        bool hasIdle = only == "idle";
        foreach ((string name, Beginner.Habits? habits, Func<ulong, Campaign> begin) in worlds.Where(world => hasIdle ? world.Habits is null : only is null || world.Name.Contains(only, StringComparison.OrdinalIgnoreCase)))
        {
            Game[] played = new Game[games];
            Parallel.For(0, games, Threads, game => played[game] = Play(name, begin(first + (ulong)game), first + (ulong)game, habits, idle: hasIdle ? game / 2 % 2 : null));
            Sum(hasIdle ? $"{name}, one only ends the turn" : name, played);
            foreach (Game game in played.Where(game => folder is not null && (traced?.Contains(game.Seed) ?? game.Winner is null)))
            {
                File.WriteAllText(Path.Combine(folder!, $"{name.Replace(' ', '-').ToLowerInvariant()}-{game.Seed}.txt"), Tell(game));
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    /// <param name="idle">Number of the player who only ends the turn, or null for nobody.</param>
    private static Game Play(string world, Campaign campaign, ulong seed, Beginner.Habits? habits, int? idle)
    {
        CampaignState state = campaign.State;
        string[] names = habits is null ? [.. state.Players.Select((player, number) => number == idle ? "Idle" : player.Faction.Name)] : ["Human", "Rival"];
        List<Day>[] days = [.. state.Players.Select(_ => new List<Day>())];
        List<Fight> fights = [];
        Beginner? beginner = habits is null ? null : new Beginner(campaign, player: 0, habits, Resolve);
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            if (beginner is not null && campaign.IsHumanTurn)
            {
                Day before = Look(campaign, 0, campaign.ViewOf(0));
                beginner.PlayTurn();
                before.Notes = string.Concat(beginner.Events.Select(happened => NoteOf(campaign, happened, 0)));
                beginner.Events.Clear();
                days[0].Add(before);
                continue;
            }

            int mover = state.ActivePlayer;
            int turn = state.Turn;
            List<(CampaignAi.Goal Goal, string Way)> goals = [];
            HashSet<CampaignAi.Aim> feared = [];
            StringBuilder notes = new();
            Day? day = null;
            string stays = string.Empty;
            while (state.Winner is null && state.ActivePlayer == mover)
            {
                CampaignCommand command = mover == idle ? new EndTurn() : CampaignAi.Decide(mover == Player.Nobody ? campaign : campaign.ViewOf(mover));
                if (mover != Player.Nobody)
                {
                    PlayerView view = campaign.ViewOf(mover);
                    if (command is MoveArmy move && Leading(view, mover) is { } leading && leading.Id == move.Army)
                    {
                        (CampaignAi.Goal? next, IReadOnlyList<CampaignAi.Goal> better) = CampaignAi.Explain(view, leading);
                        feared.UnionWith(better.Select(goal => goal.Aim));
                        if (next is { } goal && (goals.Count == 0 || goals[^1].Goal != goal))
                        {
                            goals.Add((goal, $"{goal.Aim}>{LabelOf(campaign, goal.Place)}"));
                        }
                    }

                    if (command is EndTurn)
                    {
                        if (goals.Count == 0 && Leading(view, mover) is { } resting)
                        {
                            (CampaignAi.Goal? next, IReadOnlyList<CampaignAi.Goal> better) = CampaignAi.Explain(view, resting);
                            stays = $"stays with {CampaignView.MovementLeft(resting.Squads)} of {view.FullMovement(resting.Squads)} left, next {(next is { } goal ? $"{goal.Aim}>{LabelOf(campaign, goal.Place)}" : "nothing")}, wants {string.Join(" ", better.Select(goal => $"{goal.Aim}>{LabelOf(campaign, goal.Place)}"))}; ";
                        }

                        day = Look(campaign, mover, view);
                    }
                }

                // Like CampaignAi.Step: whoever is refused once ends the turn.
                CommandResult result = campaign.Execute(command);
                IReadOnlyList<CampaignEvent> events = result.Events;
                if (!result.IsDone)
                {
                    day ??= mover == Player.Nobody ? null : Look(campaign, mover, campaign.ViewOf(mover));
                    events = campaign.Execute(new EndTurn()).Events;
                }

                if (command is not EndTurn && state.Pending is { } pending && campaign.FindArmy(pending.AttackingArmy) is { } attacker && fights.LastOrDefault() is not { Outcome: null })
                {
                    fights.Add(Begin(campaign, attacker, pending.Target));
                }

                if (events.OfType<BattleResolved>().LastOrDefault() is { } battle && fights.Count > 0)
                {
                    fights[^1] = Ended(fights[^1], battle);
                }

                foreach (CampaignEvent happened in events)
                {
                    notes.Append(NoteOf(campaign, happened, mover));
                }
            }

            if (mover != Player.Nobody)
            {
                day ??= Look(campaign, mover, campaign.ViewOf(mover));
                day.Aims.AddRange(goals.Select(goal => goal.Goal.Aim));
                day.Ways.AddRange(goals.Select(goal => goal.Way));
                day.Feared.UnionWith(feared);
                day.Notes = stays + notes.ToString();
                days[mover].Add(day);
            }
        }

        return new Game(world, seed, state.Winner, state.Turn, names, days, fights);

        void Resolve()
        {
            if (state.Pending is { } pending && campaign.FindArmy(pending.AttackingArmy) is { } attacker)
            {
                fights.Add(Begin(campaign, attacker, pending.Target));
            }

            if (campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>().LastOrDefault() is { } battle && fights.Count > 0)
            {
                fights[^1] = Ended(fights[^1], battle);
            }
        }
    }

    private static Fight Ended(Fight fight, BattleResolved battle) => fight with
    {
        Outcome = battle.Outcome,
        Left = LeftOf(battle.Attacking!, battle.Left.Take(battle.Attacking!.Squads)),
        LeftThere = LeftOf(battle.Defending!, battle.Left.Skip(battle.Attacking!.Squads)),
    };

    /// <summary>The share of its figures that is left of a side, in percent.</summary>
    private static int LeftOf(ArmyForce force, IEnumerable<SquadLeft> left) => left.Sum(squad => squad.Figures) * 100 / Math.Max(1, force.Figures);

    private static Army? Leading(CampaignView campaign, int player) => campaign.ArmyOfLord(player)
        ?? campaign.State.Armies.Where(army => army.Owner == player).MaxBy(army => campaign.StrengthOf(army.Squads));

    private static Fight Begin(Campaign campaign, Army attacker, GridPoint target)
    {
        List<Squad> defenders = campaign.DefendersAt(target);
        int defender = campaign.OwnerAt(target);
        int known = attacker.Owner == Player.Nobody ? 0 : campaign.ViewOf(attacker.Owner) is var view ? view.StrengthAt(target, view.DefendersAt(target)) : 0;
        return new Fight(
            campaign.State.Turn, attacker.Owner, defender, campaign.StrengthAt(target, attacker.Squads), campaign.StrengthAt(target, defenders), known, attacker.Squads.Count, defenders.Count,
            LabelOf(campaign, target), campaign.SiteAt(target) is { } site && campaign.PlaceOf(site).Kind == PlaceKind.Town, campaign.ArmyAt(target) is not null);
    }

    private static string LabelOf(CampaignView campaign, GridPoint place)
    {
        string army = campaign.ArmyAt(place) is { } there ? $"army of {NameOf(campaign, there.Owner)} ({there.Squads.Count})" : string.Empty;
        if (campaign.SiteAt(place) is not { } site)
        {
            return army.Length > 0 ? army : $"{place.X},{place.Y}";
        }

        string owner = NameOf(campaign, site.Owner);
        return $"{campaign.PlaceOf(site).Kind} {site.Id} of {owner}{(army.Length > 0 ? $" + {army}" : string.Empty)}";
    }

    private static string NameOf(CampaignView campaign, int player) => player == Player.Nobody ? "nobody" : campaign.State.Players[player].Faction.Name;

    private static string NoteOf(Campaign campaign, CampaignEvent happened, int mover) => happened switch
    {
        SiteTaken taken when campaign.State.Sites.Find(site => site.Id == taken.Site) is { } site && campaign.PlaceOf(site).Kind != PlaceKind.Lair =>
            $" takes {campaign.PlaceOf(site).Kind} {site.Id} from {NameOf(campaign, taken.From)};",
        LordFell fell => $" LORD of {NameOf(campaign, fell.Player)} falls;",
        HeroFell { IsLord: false } fell => $" hero of {NameOf(campaign, fell.Player)} falls;",
        HeroReturned back when back.Player == mover => " a hero comes back;",
        HungerStruck hunger when hunger.Player == mover => " HUNGER;",
        SquadRecruited joined when joined.Player == mover => " +r",
        MercenaryHired joined when joined.Player == mover => " +m",
        BuildingBegan began when began.Player == mover => $" +{began.Building ?? "grows"}",
        ArmyHealed healed when healed.Player == mover => " healed",
        _ => string.Empty,
    };

    private static Day Look(Campaign campaign, int player, PlayerView view)
    {
        CampaignState state = campaign.State;
        Site[] places = [.. state.Sites.Where(site => site.Owner == player)];
        Site? home = places.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Town).MaxBy(site => campaign.StrengthAt(site.Position, site.Defenders()));
        Army? leading = Leading(campaign, player);
        Army[] others = [.. state.Armies.Where(army => army.Owner == player && army != leading)];
        (int, int, int, string)? best = null;
        if (leading is not null)
        {
            TravelField costs = view.TravelCosts(leading);
            best = view.State.Sites.Where(site => site.Owner != player && site.Owner != Player.Nobody && view.PlaceOf(site).Kind == PlaceKind.Town)
                .Select(site => (Known: Share(view, site), True: Share(campaign, campaign.SiteAt(site.Position)!), Days: DaysTo(costs.CostOf(site.Position)), Name: site.Id))
                .OrderByDescending(town => town.Known).Select(town => ((int, int, int, string)?)town).FirstOrDefault();
        }

        int all = leading is null ? 1 : leading.Squads.Sum(campaign.WorthOf);
        return new Day(state.Turn, player)
        {
            Rest = string.Join(", ", others.OrderByDescending(army => army.Squads.Count).Select(army => $"{army.Squads.Count} at {(campaign.SiteAt(army.Position)?.Id ?? $"{army.Position.X},{army.Position.Y}")} {CampaignAi.Explain(view, view.FindArmy(army.Id)!).Next?.Aim.ToString() ?? "stay"}")),
            Towns = Count(PlaceKind.Town),
            Villages = Count(PlaceKind.Village),
            Temples = Count(PlaceKind.Temple),
            Hamlets = places.Count(site => campaign.PlaceOf(site).Kind is not (PlaceKind.Town or PlaceKind.Village or PlaceKind.Temple or PlaceKind.Lair or PlaceKind.Castle)),
            Home = home is null ? (0, 0) : (campaign.StrengthAt(home.Position, home.Defenders()), home.Defenders().Count),
            Leading = leading is null ? (0, 0) : (campaign.StrengthOf(leading.Squads), leading.Squads.Count),
            Health = leading is null ? 0 : campaign.WorthLeftOf(leading.Squads) * 100 / Math.Max(1, all),
            Level = leading is null ? 0 : leading.Squads.Sum(squad => squad.Level) * 10 / leading.Squads.Count,
            Others = (others.Sum(army => campaign.StrengthOf(army.Squads)), others.Sum(army => army.Squads.Count), others.Length),
            Champions = campaign.ChampionsOf(player).Count,
            Fallen = state.Players[player].Fallen.Count,
            Gold = state.Players[player].Gold,
            Income = campaign.NetIncomeOf(player),
            Followers = places.Sum(site => site.Followers + site.Guards.Count),
            Best = best,
            Place = leading is null ? "no army" : LabelOf(campaign, leading.Position),
        };

        int Count(PlaceKind kind) => places.Count(site => campaign.PlaceOf(site).Kind == kind);

        int DaysTo(int cost) => cost == Pathfinder.Unreachable ? 99 : cost / Math.Max(1, view.FullMovement(leading!.Squads));

        int Share(CampaignView seen, Site site) => (int)(seen.StrengthAt(site.Position, leading!.Squads) * 100L / Math.Max(1, seen.StrengthAt(site.Position, CampaignAi.ExpectedAt(seen, site))));
    }

    /// <summary>The whole story of a game, one line for each turn of a player and for each of their battles.</summary>
    private static string Tell(Game game)
    {
        StringBuilder story = new();
        story.AppendLine($"{game.World} {game.Seed}: {(game.Winner is { } winner ? $"{game.Names[winner]} wins on turn {game.End}" : "open")}. T V G H: towns, villages, temples, others. \"home\": who defends the largest town without an army. \"lead\": the leading army with squads, health and average level.");
        story.AppendLine("\"town\": strength of the leading army in percent of who holds the easiest town of the rival, as it knows and in truth, and the days to it.");
        foreach (IGrouping<int, Day> turn in game.Days.SelectMany(days => days).OrderBy(day => day.Turn).ThenBy(day => day.Player).GroupBy(day => day.Turn))
        {
            foreach (Day day in turn)
            {
                story.Append($"T{day.Turn,-3}{game.Names[day.Player],-6}{day.Towns}{day.Villages}{day.Temples}{day.Hamlets,2} gold {day.Gold,4}{day.Income,5:+0;-0;0} f{day.Followers,3} | home {day.Home.Strength,5} ({day.Home.Squads,2}) | lead {day.Leading.Strength,5} ({day.Leading.Squads,2}) {day.Health,3}% L{day.Level / 10.0:F1} + {day.Others.Strength,4} ({day.Others.Squads} in {day.Others.Armies}) | ch {day.Champions}/{day.Fallen} | ");
                story.Append(day.Best is { } best ? $"town {best.Known}%/{best.True}% {best.Days}d" : "no town known");
                story.Append($" | at {day.Place} | {string.Join(", ", day.Ways)}{(day.Feared.Count > 0 ? $" (fears {string.Join(' ', day.Feared)})" : string.Empty)} |{day.Notes}");
                story.AppendLine();
                if (day.Rest.Length > 0)
                {
                    story.AppendLine($"       others: {day.Rest}");
                }

                foreach (Fight fight in game.Fights.Where(fight => fight.Turn == day.Turn && fight.Attacker == day.Player))
                {
                    story.AppendLine($"       {(fight.Defender == Player.Nobody ? "fight" : "WAR")}: {game.Names[day.Player]} {fight.Ours} ({fight.Squads}) attacks {fight.Where}: {fight.Theirs} ({fight.Against}), thought {fight.Known}, {fight.Percent}%: {fight.Outcome}, left {fight.Left}% and {fight.LeftThere}%");
                }
            }
        }

        return story.ToString();
    }

    private static void Sum(string world, Game[] played)
    {
        Game[] open = [.. played.Where(game => game.Winner is null)];
        Fight[] wars = [.. played.SelectMany(game => game.Fights).Where(fight => fight.Attacker != Player.Nobody && fight.Defender != Player.Nobody)];
        int[] meetings = [.. played.Select(game => game.Fights.Find(fight => fight.Attacker != Player.Nobody && fight.Defender != Player.Nobody)?.Turn).OfType<int>()];
        Console.WriteLine($"{world}: {played.Length} games, {string.Join(", ", played.SelectMany(game => game.Names).Distinct().Order(StringComparer.Ordinal).Select(name => $"{name} wins {played.Count(game => game.Winner is { } winner && game.Names[winner] == name)}"))}, "
            + $"whoever moves first {played.Count(game => game.Winner == 0)}, {open.Length} open on turn {LastTurn}: {string.Join(' ', open.Select(game => game.Seed))}");
        Console.WriteLine($"  ends on turn {Middle(played.Select(game => game.End))} (tenth, middle and nine tenths of the games), first battle between the two in {meetings.Length} games on turn {Middle(meetings)}, {wars.Length / (double)played.Length:F1} battles between them in a game");
        Fight[] towns = [.. wars.Where(fight => fight.IsTown)];
        foreach (bool hasArmy in (bool[])[false, true])
        {
            foreach (IGrouping<int, Fight> row in towns.Where(fight => fight.HasArmy == hasArmy).GroupBy(fight => Math.Min(20, fight.Percent / 10)).OrderBy(row => row.Key))
            {
                Console.WriteLine($"  attacks on a town of a rival {(hasArmy ? "with" : "without")} an army in it, {row.Key * 10}% as strong: {row.Count()}, won {row.Count(fight => fight.Outcome == BattleOutcome.AttackerWins)}");
            }
        }

        static string Middle(IEnumerable<int> values) => values.Order().ToArray() is { Length: > 0 } sorted ? $"{sorted[sorted.Length / 10]}, {sorted[sorted.Length / 2]}, {sorted[sorted.Length * 9 / 10]}" : "-";
    }
}
