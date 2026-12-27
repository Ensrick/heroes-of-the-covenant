using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// What peoples that differ a lot find around their start, on every map and in random worlds: how much of it is easy or dangerous for
/// the army they begin with, and how the first turns go for a <see cref="Beginner"/> who leads well or without care, and for a rival.
/// </summary>
internal sealed class StartReport(GameContent content, IReadOnlyList<MapFile> maps)
{
    /// <summary>Whatever lies within so many turns counts as close.</summary>
    private const int Turns = 3;

    private const int LastTurn = 20;

    /// <summary>A victory is cheap if this much of the strength is left even in the worst battle played ahead, in basis points.</summary>
    private const int Cheap = 7000;

    /// <summary>The first random world. No test looks at it.</summary>
    private const int FirstWorld = 1000;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="Forecast">What captains expect there.</param>
    /// <param name="Led">Ends of battles that captains lead.</param>
    /// <param name="Rushed">Ends of battles that somebody without care leads.</param>
    private sealed record Close(Site Site, PlaceKind Kind, double Days, int Share, Forecast Forecast, Ending[] Led, Ending[] Rushed)
    {
        public bool IsCheap => Forecast.Outlook == Outlook.Victory && Forecast.StrengthLeft.Worst >= Cheap;

        public bool IsHopeless => Forecast.Outlook is Outlook.Defeat or Outlook.LikelyDefeat;
    }

    /// <summary>The first turns of one player.</summary>
    private sealed class Opening
    {
        public int Battles { get; set; }

        public int Defeats { get; set; }

        /// <summary>The first turn that began with a Great Temple.</summary>
        public int? Temple { get; set; }

        public bool HasLostLord { get; set; }

        /// <summary>Turns that went by without a battle.</summary>
        public int Quiet { get; set; }

        /// <summary>All armies together at the beginning of each turn.</summary>
        public int[] Strength { get; } = new int[LastTurn + 1];
    }

    public void Print(int battles, int games, int worlds)
    {
        Stopwatch watch = Stopwatch.StartNew();
        FactionDef[] peoples = [.. Peoples()];
        PrintPlaces(peoples, battles, worlds);
        PrintOpenings(peoples, games);
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    /// <summary>
    /// The ready-made ones, and of every other race one that is all of it, each time with the next culture and with another faith.
    /// Those that are only there under some faiths or in some cultures come last, in one of these.
    /// </summary>
    private IEnumerable<FactionDef> Peoples()
    {
        IReadOnlyList<FactionDef> known = content.ReadyMadeFactions();
        CultureDef[] cultures = [.. content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal)];
        FaithDef[] faiths = [.. content.Faiths.Values.Where(faith => faith.Elements.Distinct().Count() == 1 && known.All(other => other.Faith != faith.Id)).OrderBy(faith => faith.Id, StringComparer.Ordinal)];
        return
        [
            .. known,
            .. content.Families().Concat(Branches.Of(content)).Select((race, number) =>
            {
                FaithDef faith = faiths.Skip(number % faiths.Length).Concat(faiths).Concat(content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal))
                    .First(faith => cultures.Any(culture => content.RacesFor(faith, culture).Contains(race)));
                CultureDef[] theirs = [.. cultures.Where(culture => content.RacesFor(faith, culture).Contains(race))];
                return Factions.Create(content, $"report:{number}", faith, theirs[number % theirs.Length], [race, race, race]);
            }),
        ];
    }

    private static string NameOf(FactionDef people) => $"{Short(people.Faith)} {Short(people.Culture)} {Short(people.LeadingRace)}";

    private static string Short(string id) => id.Split(':')[^1].Split('-')[0];

    /// <summary>The same map, but these people begin at its first start.</summary>
    private MapFile With(MapFile map, FactionDef people)
    {
        FactionDef other = content.ReadyMadeFactions().First(faction => !faction.IsSamePeopleAs(people));
        return map with
        {
            Starts = [.. map.Starts.Select((start, number) => (number, start.Faction.IsSamePeopleAs(people)) switch
            {
                (0, false) => start with { Faction = people, Squads = content.StartingArmyOf(people) },
                (> 0, true) => start with { Faction = other, Squads = content.StartingArmyOf(other) },
                _ => start,
            })],
        };
    }

    private MapFile World(int number, int players, FactionDef people)
    {
        IReadOnlyList<FactionDef> factions = Factions.ForGame(content, [FactionWish.For(content, people), .. Enumerable.Repeat(FactionWish.Any, players - 1)], [people], (ulong)number);
        return MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players), factions), (ulong)number);
    }

    private void PrintPlaces(FactionDef[] peoples, int battles, int worlds)
    {
        Console.WriteLine($"Places of nobody within {Turns} turns of the start, as they are on the first turn, for the army that everybody begins with.");
        Console.WriteLine($"Cheap: captains expect a victory that leaves {Cheap / 100}% of the army even in the worst of {Encounter.UsualForecast} battles. Hopeless: they expect a defeat. Costly: everything between.");
        Console.WriteLine($"Then the place of each kind that costs most: how many turns away, its worth in percent of the army, how many of {battles} battles captains win, and what of the strength they lose (one in ten less, one in ten more). The same without care.");
        (string Name, Func<FactionDef, MapFile> For)[] lands =
        [
            .. maps.Select(map => (map.Name, (Func<FactionDef, MapFile>)(people => With(map, people)))),
            .. Enumerable.Range(0, worlds).Select(number => ($"world {FirstWorld + number}, {2 + (number % 3)} players", (Func<FactionDef, MapFile>)(people => World(FirstWorld + number, 2 + (number % 3), people)))),
        ];
        (FactionDef People, int Land)[] rows = [.. peoples.SelectMany(people => Enumerable.Range(0, lands.Length).Select(land => (people, land)))];
        string[] lines = new string[rows.Length];
        List<Close>[] found = new List<Close>[rows.Length];
        Parallel.For(0, rows.Length, Threads, row => found[row] = Look(lands[rows[row].Land].For(rows[row].People).StartCampaign(content, 1, humanStart: 0), battles, out lines[row]));
        string head = $"| {"away",4} {"worth",6} {"captains",18} {"careless",18}";
        foreach (string line in Branches.About(content))
        {
            Console.WriteLine(line);
        }

        Console.WriteLine($"{"people",-24}{"world",-24}{"army",6}{"cheap",7}{"costly",7}{"hopeless",9} | {"temple",-55}| {"dangerous lair",-55}");
        Console.WriteLine($"{string.Empty,-84} {head,-57}{head}");
        for (int row = 0; row < rows.Length; row++)
        {
            Console.WriteLine($"{NameOf(rows[row].People),-24}{lands[rows[row].Land].Name,-24}{lines[row]}");
        }

        Console.WriteLine();
        Console.WriteLine($"{"All worlds together",-24}{"fewest cheap",14}{"temple worth",14}{"captains lose",15}{"careless lose",15}{"careless win",14}   dangerous {"worth",7}{"captains lose",15}{"captains win",14}{"careless lose",15}{"careless win",14}");
        foreach (IGrouping<FactionDef, int> people in Enumerable.Range(0, rows.Length).GroupBy(row => rows[row].People))
        {
            Close[] temples = [.. people.SelectMany(row => found[row].Where(place => place.Kind == PlaceKind.Temple))];
            Close[] lairs = [.. people.Select(row => Dangerous(found[row])).OfType<Close>()];
            Console.WriteLine($"{NameOf(people.Key),-24}{people.Min(row => found[row].Count(place => place.IsCheap)),14}{temples.Average(place => place.Share),13:F0}%{Lost(temples.SelectMany(place => place.Led)),14:F0}%{Lost(temples.SelectMany(place => place.Rushed)),14:F0}%{Won(temples.SelectMany(place => place.Rushed)),13:F0}%"
                + $"{string.Empty,12}{lairs.Average(place => place.Share),7:F0}%{Lost(lairs.SelectMany(place => place.Led)),14:F0}%{Won(lairs.SelectMany(place => place.Led)),13:F0}%{Lost(lairs.SelectMany(place => place.Rushed)),14:F0}%{Won(lairs.SelectMany(place => place.Rushed)),13:F0}%");
        }

        Console.WriteLine();
    }

    private static List<Close> Look(Campaign campaign, int battles, out string line)
    {
        CampaignState state = campaign.State;
        Army army = state.Armies.First(army => army.Owner == 0);
        int ours = campaign.StrengthOf(army.Squads);
        int march = campaign.FullMovement(army.Squads);
        TravelField ways = campaign.TravelCosts(army);
        List<Close> close = [];
        foreach (Site site in state.Sites.Where(site => site.Owner == Player.Nobody && site.Defenders().Count > 0 && ways.CostOf(site.Position) <= Turns * march))
        {
            Encounter encounter = campaign.EncounterAt(site.Position, army.Squads, army.Owner);
            int? lord = state.Players[0].Lord;
            Encounter unled = new(campaign.Content.Rules, [.. encounter.Attackers.Select(squad => squad with { Spells = null, Abilities = null })], encounter.Defenders, encounter.Layout, encounter.Slots);
            close.Add(new Close(
                site, campaign.PlaceOf(site).Kind, (double)ways.CostOf(site.Position) / march, campaign.StrengthOf(site.Defenders()) * 100 / ours, encounter.Foresee(Battle.Attacker, lord, seed: 7, Encounter.UsualForecast),
                [.. Enumerable.Range(0, battles).Select(number => Fight(encounter, lord, number, isCareless: false))], [.. Enumerable.Range(0, battles).Select(number => Fight(unled, lord, number, isCareless: true))]));
        }

        line = $"{ours,6}{close.Count(place => place.IsCheap),7}{close.Count(place => !place.IsCheap && !place.IsHopeless),7}{close.Count(place => place.IsHopeless),9} | {Describe(close.Find(place => place.Kind == PlaceKind.Temple))}| {Describe(Dangerous(close))}";
        return close;

        string Describe(Close? place) => place is null ? $"{"none",-55}"
            : $"{place.Days,4:F1} {place.Share,5}% {Sum(place.Led),18} {Sum(place.Rushed),18} {place.Site.Loot,5}";
    }

    /// <summary>Of the lairs that are worth 55 to 75% of the army, the one that costs captains most.</summary>
    private static Close? Dangerous(IEnumerable<Close> close) => close.Where(place => place.Kind == PlaceKind.Lair && place.Share is >= 55 and <= 75).MaxBy(place => Lost(place.Led));

    private static string Sum(Ending[] ends)
    {
        double[] lost = [.. ends.Select(end => 100 - (end.Strength / 100.0)).Order()];
        return $"{Won(ends):F0}% {lost.Average():F0}% ({lost[lost.Length / 10]:F0}-{lost[lost.Length * 9 / 10]:F0})";
    }

    private static double Won(IEnumerable<Ending> ends) => 100.0 * ends.Count(end => end.Result > 0) / ends.Count();

    private static double Lost(IEnumerable<Ending> ends) => 100 - ends.Average(end => end.Strength / 100.0);

    private static Ending Fight(Encounter encounter, int? lord, int number, bool isCareless)
    {
        Battle battle = encounter.Begin(seed: 11, number);
        Lead(battle, Battle.Attacker, isCareless);
        return encounter.EndingOf(battle, Battle.Attacker, lord);
    }

    /// <summary>Fights a battle to its end. Captains lead both sides, or somebody without care one of them.</summary>
    private static void Lead(Battle battle, int side, bool isCareless)
    {
        BattleAi captains = new(side);
        BattleAi others = new(1 - side);
        while (!battle.IsOver)
        {
            if (isCareless)
            {
                Careless.Act(battle, side);
            }
            else
            {
                captains.Act(battle);
            }

            others.Act(battle);
            battle.Step();
        }
    }

    private void PrintOpenings(FactionDef[] peoples, int games)
    {
        Beginner.Habits habits = new("usual", Wild: 62, Places: 80, Armies: 75);
        Console.WriteLine($"The first {LastTurn} turns, {games} games for every row. A beginner attacks guards up to {habits.Wild}% as strong as their army, and leads battles like captains or without care. The rival is the usual computer player.");
        Console.WriteLine("Battles against nobody and the share of them that was lost, the turn by which half of them hold a Great Temple (and how many never do), all armies on turns 5, 10 and 20, how often the lord fell, and turns without a battle.");
        string head = $"{"battles",8}{"lost",6}{"temple",11}{"armies",18}{"lord",6}{"quiet",7}";
        Console.WriteLine($"{"people",-24}{"world",-14}{"leads",-10}{head} | rival {head}");
        foreach (FactionDef people in peoples)
        {
            foreach (MapFile? map in (MapFile?[])[.. maps, null])
            {
                foreach (bool isCareless in (bool[])[false, true])
                {
                    Opening[][] results = new Opening[games][];
                    Parallel.For(0, games, Threads, game => results[game] = Play(map is null ? World(FirstWorld + game, 2, people) : With(map, people), (ulong)game, habits, isCareless));
                    Console.WriteLine($"{NameOf(people),-24}{map?.Name ?? "random",-14}{(isCareless ? "careless" : "captains"),-10}{Sum([.. results.Select(result => result[0])])} |       {Sum([.. results.Select(result => result[1])])}");
                }
            }
        }

        Console.WriteLine();
    }

    private static string Sum(Opening[] openings)
    {
        int[] temples = [.. openings.Select(opening => opening.Temple).OfType<int>().Order()];
        return $"{openings.Average(opening => opening.Battles),8:F1}{100.0 * openings.Sum(opening => opening.Defeats) / Math.Max(1, openings.Sum(opening => opening.Battles)),5:F0}%"
            + $"{$"{(temples.Length > 0 ? temples[temples.Length / 2] : "-")} ({openings.Length - temples.Length})",11}{string.Join(", ", ((int[])[5, 10, 20]).Select(turn => $"{openings.Average(opening => opening.Strength[turn]):F0}")),18}"
            + $"{100.0 * openings.Count(opening => opening.HasLostLord) / openings.Length,5:F0}%{openings.Average(opening => opening.Quiet),7:F1}";
    }

    private Opening[] Play(MapFile map, ulong seed, Beginner.Habits habits, bool isCareless)
    {
        Campaign campaign = map.StartCampaign(content, seed, humanStart: 0);
        CampaignState state = campaign.State;
        Opening[] openings = [new(), new()];
        Beginner beginner = new(campaign, player: 0, habits, Resolve);
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            Note();
            if (state.Pending is not null)
            {
                Resolve();
            }
            else if (campaign.IsHumanTurn)
            {
                int before = state.BattleCount;
                beginner.PlayTurn();
                openings[0].Quiet += state.BattleCount == before ? 1 : 0;
            }
            else
            {
                CampaignAi.Step(campaign);
            }
        }

        return openings;

        void Note()
        {
            for (int player = 0; player < openings.Length; player++)
            {
                openings[player].Strength[state.Turn] = state.Armies.Where(army => army.Owner == player).Sum(army => campaign.StrengthOf(army.Squads));
                openings[player].HasLostLord |= state.Players[player].Lord is null || state.Players[player].HasLostLord;
                openings[player].Temple ??= state.Sites.Exists(site => site.Owner == player && campaign.PlaceOf(site).Kind == PlaceKind.Temple) ? state.Turn : null;
            }
        }

        void Resolve()
        {
            PendingBattle pending = state.Pending!;
            (int attacker, int defender) = (campaign.FindArmy(pending.AttackingArmy)!.Owner, campaign.OwnerAt(pending.Target));
            Battle battle = campaign.CreatePendingBattle();
            Lead(battle, defender == 0 ? Battle.Defender : Battle.Attacker, isCareless && (attacker == 0 || defender == 0));
            foreach ((int player, int other, int side) in ((int, int, int)[])[(attacker, defender, Battle.Attacker), (defender, attacker, Battle.Defender)])
            {
                if (other == Player.Nobody && player >= 0 && player < openings.Length)
                {
                    openings[player].Battles++;
                    openings[player].Defeats += battle.HasLost(side) ? 1 : 0;
                }
            }

            campaign.FinishPendingBattle(battle);
        }
    }
}
