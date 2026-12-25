using System.Diagnostics;
using System.Globalization;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// Only on a trial branch: the games of the report "handicaps" with switches for whatever could be the reason, and with a look at what
/// both players recruit, lose, heal and own.
/// </summary>
/// <param name="usual">The content as it is.</param>
internal sealed class WhyReport(GameContent usual, int games)
{
    private const int LastTurn = 60;

    private static readonly int[] Moments = [5, 10, 15, 20, 30];

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>What one player is like in one game, by name. Whatever is not there is 0.</summary>
    private sealed class Tally : Dictionary<string, double>
    {
        public void Add(string name, double amount) => this[name] = this.GetValueOrDefault(name) + amount;
    }

    private sealed record Outcome(int? Winner, int End, Tally[] Sides);

    /// <param name="rows">
    /// Each like "only-mages", "only-mages:mages=0" with numbers for everybody, or "none::rivalOdds=9000" with numbers by which only
    /// the player with the handicap decides. Several words for that player stand together like "hero-mage+gold-50". "from=400" goes on with
    /// other worlds for all rows after it.
    /// </param>
    public void Print(IReadOnlyList<string> rows)
    {
        Stopwatch watch = Stopwatch.StartNew();
        int from = 0;
        foreach (string row in rows)
        {
            if (row.StartsWith("from=", StringComparison.Ordinal))
            {
                from = int.Parse(row[5..], CultureInfo.InvariantCulture);
                continue;
            }

            string[] parts = row.Split(':', 3);

            // Ids of content have a colon of their own, so "/" stands for it.
            GameContent world = parts.Length > 1 && parts[1].Length > 0 ? Changes.Apply(usual, parts[1].Replace('/', ':')) : usual;
            GameContent own = parts.Length > 2 && parts[2].Length > 0 ? Changes.Apply(world, parts[2].Replace('/', ':')) : world;
            Print(row, from, parts[0].Split('+'), world, own);
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private void Print(string name, int from, string[] words, GameContent world, GameContent own)
    {
        Outcome[] outcomes = new Outcome[games];
        Parallel.For(0, games, Threads, number =>
        {
            int game = from + number;
            outcomes[number] = Play(game, words, world, own);
        });
        int won = outcomes.Index().Count(outcome => outcome.Item.Winner == (from + outcome.Index) / 2 % 2);
        int open = outcomes.Count(outcome => outcome.Winner is null);
        int[] ends = [.. outcomes.Select(outcome => outcome.End).Order()];
        double points = (won + (open / 2d)) * 100 / games;
        Console.WriteLine($"ROW {name} from {from}: {won} won, {games - won - open} lost, {open} open of {games}, points {points:F1}, ends on turn {ends[games / 10]}, {ends[games / 2]}, {ends[games * 9 / 10]}");
        Line("joined", "creatures", "from temples", "warriors", "rogues", "mages", "soldiers", "hired", "guards", "freed", "back");
        Line("gold for", "creatures gold", "heroes gold", "soldiers gold", "hired gold", "buildings gold", "buildings");
        Line("fell", "creatures fell", "heroes fell", "soldiers fell", "creatures worth fell", "heroes worth fell", "soldiers worth fell");
        Line("hurt", "creatures hurt", "heroes hurt", "soldiers hurt", "creatures healed", "heroes healed", "soldiers healed");
        Line("wins", "lairs won", "lairs lost", "duels won", "duels lost", "hunger");
        foreach (int moment in Moments)
        {
            Line($"turn {moment}", [.. new[] { "strength", "price", "net", "followers", "places", "creatures", "heroes", "mages", "soldiers", "mana", "level", "health", "gold" }.Select(what => $"{what}@{moment}")]);
        }

        for (int start = 0; start < games; start += 200)
        {
            Console.WriteLine($"  GAMES {from + start}: " + string.Concat(outcomes.Index().Skip(start).Take(200)
                .Select(outcome => outcome.Item.Winner is null ? 'O' : outcome.Item.Winner == (from + outcome.Index) / 2 % 2 ? 'W' : 'L')));
        }

        void Line(string title, params string[] names) => Console.WriteLine($"  {title}: " + string.Join(", ", names.Select(what => $"{what.Split('@')[0]} {Average(what, isOurs: true)}/{Average(what, isOurs: false)}")));

        // Of the games that are still going on then.
        string Average(string what, bool isOurs)
        {
            double[] all = [.. outcomes.Index().Where(outcome => !what.Contains('@') || outcome.Item.Sides[0].ContainsKey(what))
                .Select(outcome => outcome.Item.Sides[((from + outcome.Index) / 2 % 2) ^ (isOurs ? 0 : 1)].GetValueOrDefault(what))];
            double average = all.Length == 0 ? 0 : all.Average();
            return average.ToString(Math.Abs(average) >= 100 ? "F0" : Math.Abs(average) >= 10 ? "F1" : "F2", CultureInfo.InvariantCulture);
        }
    }

    private Outcome Play(int game, string[] words, GameContent world, GameContent own)
    {
        // With "any" two peoples meet who are drawn by lot, and not always Order and Chaos.
        IReadOnlyList<FactionDef> factions = words.Contains("any") ? Factions.ForGame(usual, [FactionWish.Any, FactionWish.Any], usual.ReadyMadeFactions(), (ulong)(game / 4)) : usual.ReadyMadeFactions();
        MapFile map = MapGenerator.Generate(usual, new MapSettings(MapSettings.SizeFor(players: 2), game % 2 == 0 ? factions : [.. factions.Reverse()]), (ulong)game);
        int ours = game / 2 % 2;
        Campaign campaign = map.StartCampaign(world, (ulong)game, humanStart: null);
        CampaignState state = campaign.State;
        Predicate<BuildingDef>? builds = null;
        foreach (string word in words)
        {
            string[] parts = word.Split('-', 2);
            switch (parts[0])
            {
                case "none" or "any":
                    break;
                case "nobuilding":
                    builds = _ => false;
                    break;
                case "not":
                    builds = building => building.District != $"base:{parts[1]}";
                    break;
                case "only":
                    (BuildingDef root, IReadOnlyList<BuildingDef> opening) = OpeningOf(world, parts[1]);
                    builds = building => !BringsTroops(world, building) || world.BranchOf(building) == root;
                    Open(opening);
                    break;

                // Begins like that and builds whatever it wants.
                case "open":
                    Open(OpeningOf(world, parts[1]).Opening);
                    break;

                // Begins like everybody, and this main building stands as well.
                case "and":
                    state.Sites.Single(site => site.Owner == ours).Buildings.Add(OpeningOf(world, parts[1]).Opening[0].Id);
                    break;

                // Begins like everybody and builds only this.
                case "branch":
                    BuildingDef branch = OpeningOf(world, parts[1]).Root;
                    builds = building => !BringsTroops(world, building) || world.BranchOf(building) == branch;
                    break;
                case "gold":
                    state.Players[ours].Gold += int.Parse(parts[1], CultureInfo.InvariantCulture);
                    break;

                // Both begin with a champion of this kind in place of the one of their army, or only the player with the handicap.
                case "hero":
                    Lead(ours, parts[1]);
                    break;
                case "rival":
                    Lead(1 - ours, parts[1]);
                    break;
                case "level":
                    DifficultyDef level = world.Rules.Difficulties.Single(level => level.Id == $"base:{parts[1]}" || level.Id == parts[1]);
                    (state.Players[ours].Income, state.Players[ours].RivalOdds, state.Players[ours].Home) = (level.Income, level.RivalOdds, level.Home);
                    break;
                default:
                    throw new ArgumentException($"Nobody knows \"{word}\".");
            }
        }

        void Open(IReadOnlyList<BuildingDef> opening)
        {
            List<string> capital = state.Sites.Single(site => site.Owner == ours).Buildings;
            capital.Clear();
            capital.AddRange(opening.Select(building => building.Id));
        }

        void Lead(int player, string kind)
        {
            Army army = campaign.ArmyOfLord(player)!;
            int index = army.Squads.FindIndex(squad => squad.Id == state.Players[player].Lord);
            Squad hero = Squad.Fresh(world, army.Squads[index].Id, $"base:{kind}", 1);
            hero.Specialization = army.Squads[index].Specialization;
            army.Squads[index] = hero;
        }

        Campaign changed = ReferenceEquals(own, world) ? campaign : new Campaign(own, campaign.Map, state);
        Tally[] sides = [new(), new()];
        Dictionary<int, (int Player, string Class, int Price, double Share)> before = Squads(campaign);
        HashSet<int> seen = [];
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            int turn = state.Turn;
            int mover = state.ActivePlayer;
            if (mover == 0 && Moments.Contains(turn) && seen.Add(turn))
            {
                Look(campaign, turn, sides);
            }

            int battles = state.BattleCount;
            IReadOnlyList<CampaignEvent> events = mover == ours ? state.Pending is null ? CampaignAi.Step(changed, builds) : CampaignAi.Step(campaign, builds) : CampaignAi.Step(campaign);
            Count(campaign, world, events, sides);
            Dictionary<int, (int Player, string Class, int Price, double Share)> after = Squads(campaign);
            foreach ((int id, (int player, string kind, int price, double share)) in before)
            {
                if (!after.TryGetValue(id, out (int Player, string Class, int Price, double Share) now))
                {
                    if (state.BattleCount != battles)
                    {
                        sides[player].Add($"{kind} fell", 1);
                        sides[player].Add($"{kind} worth fell", price * share);
                    }
                }
                else if (now.Share < share)
                {
                    sides[player].Add($"{kind} hurt", price * (share - now.Share));
                }
                else if (now.Share > share)
                {
                    sides[player].Add($"{kind} healed", price * (now.Share - share));
                }
            }

            before = after;
        }

        return new Outcome(state.Winner, state.Turn, sides);
    }

    /// <summary>All squads of both players in armies and on guard, by id, and which part of their health they have.</summary>
    private static Dictionary<int, (int Player, string Class, int Price, double Share)> Squads(Campaign campaign)
    {
        Dictionary<int, (int, string, int, double)> all = [];
        foreach ((int owner, Squad squad) in campaign.State.Armies.Where(army => army.Owner >= 0).SelectMany(army => army.Squads, (army, squad) => (army.Owner, squad))
            .Concat(campaign.State.Sites.Where(site => site.Owner >= 0).SelectMany(site => site.Guards, (site, squad) => (site.Owner, squad))))
        {
            UnitDef unit = campaign.Content.Units[squad.Unit];
            double full = (double)Combat.AtLevel(campaign.Content.Rules, unit, unit.Health, squad.Level) * unit.Figures;
            all[squad.Id] = (owner, ClassOf(unit), unit.Price, squad.FigureHealth.Sum() / full);
        }

        return all;
    }

    private static string ClassOf(UnitDef unit) => unit.Role switch { UnitRole.Creature => "creatures", UnitRole.Champion => "heroes", _ => "soldiers" };

    private static void Look(Campaign campaign, int turn, Tally[] sides)
    {
        CampaignState state = campaign.State;
        for (int player = 0; player < sides.Length; player++)
        {
            Squad[] squads = [.. state.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads)];
            Tally side = sides[player];
            side.Add($"strength@{turn}", state.Armies.Where(army => army.Owner == player).Sum(army => campaign.StrengthOf(army.Squads)));
            side.Add($"price@{turn}", squads.Sum(squad => campaign.Content.Units[squad.Unit].Price));
            side.Add($"net@{turn}", campaign.NetIncomeOf(player));
            side.Add($"followers@{turn}", campaign.FollowersOf(player));
            side.Add($"places@{turn}", state.Sites.Count(site => site.Owner == player));
            side.Add($"creatures@{turn}", squads.Count(squad => ClassOf(campaign.Content.Units[squad.Unit]) == "creatures"));
            side.Add($"heroes@{turn}", squads.Count(squad => ClassOf(campaign.Content.Units[squad.Unit]) == "heroes"));
            side.Add($"mages@{turn}", squads.Count(squad => campaign.Content.Units[squad.Unit].Mana > 0));
            side.Add($"soldiers@{turn}", squads.Count(squad => ClassOf(campaign.Content.Units[squad.Unit]) == "soldiers"));
            side.Add($"mana@{turn}", squads.Sum(squad => campaign.FullMana(player, squad)));
            side.Add($"level@{turn}", squads.Length == 0 ? 0 : squads.Average(squad => squad.Level));
            side.Add($"health@{turn}", squads.Length == 0 ? 0 : 100 * squads.Average(squad => squad.FigureHealth.Sum()
                / ((double)Combat.AtLevel(campaign.Content.Rules, campaign.Content.Units[squad.Unit], campaign.Content.Units[squad.Unit].Health, squad.Level) * campaign.Content.Units[squad.Unit].Figures)));
            side.Add($"gold@{turn}", state.Players[player].Gold);
        }
    }

    private static void Count(Campaign campaign, GameContent content, IEnumerable<CampaignEvent> events, Tally[] sides)
    {
        foreach (CampaignEvent happened in events)
        {
            switch (happened)
            {
                case SquadRecruited recruited:
                    UnitDef unit = content.Units[recruited.Unit];
                    Site site = campaign.State.Sites.Single(site => site.Id == recruited.Site);
                    string kind = ClassOf(unit);
                    sides[recruited.Player].Add(kind != "heroes" ? kind : unit.Mana > 0 ? "mages" : unit.Id == "base:rogue" ? "rogues" : "warriors", 1);
                    sides[recruited.Player].Add($"{kind} gold", campaign.PriceAt(site, unit));
                    if (campaign.PlaceOf(site).Kind == PlaceKind.Temple)
                    {
                        sides[recruited.Player].Add("from temples", 1);
                    }

                    break;
                case MercenaryHired hired:
                    sides[hired.Player].Add("hired", 1);
                    sides[hired.Player].Add("hired gold", content.Units[hired.Unit].Price);
                    break;
                case GuardEnlisted guard:
                    sides[guard.Player].Add("guards", 1);
                    break;
                case CaptiveFreed captive:
                    sides[captive.Player].Add("freed", 1);
                    break;
                case HeroReturned back:
                    sides[back.Player].Add("back", 1);
                    break;
                case HungerStruck hunger:
                    sides[hunger.Player].Add("hunger", 1);
                    break;
                case BuildingBegan { Building: { } building } began:
                    sides[began.Player].Add("buildings", 1);
                    sides[began.Player].Add("buildings gold", content.Buildings[building].Price);
                    break;
                case BattleResolved { Attacker: not Player.Nobody, Defender: Player.Nobody } fight:
                    sides[fight.Attacker].Add(fight.Outcome == BattleOutcome.AttackerWins ? "lairs won" : "lairs lost", 1);
                    break;
                case BattleResolved { Attacker: not Player.Nobody, Defender: not Player.Nobody } duel:
                    int winner = duel.Outcome == BattleOutcome.AttackerWins ? duel.Attacker : duel.Defender;
                    sides[winner].Add("duels won", 1);
                    sides[1 - winner].Add("duels lost", 1);
                    break;
                default:
                    break;
            }
        }
    }

    private static bool BringsTroops(GameContent content, BuildingDef building) => content.Units.Values.Any(unit => unit.Building == building.Id);

    /// <summary>The same as in the report "handicaps".</summary>
    private static (BuildingDef Root, IReadOnlyList<BuildingDef> Opening) OpeningOf(GameContent content, string word)
    {
        IGrouping<BuildingDef, BuildingDef> branch = content.Buildings.Values.GroupBy(content.BranchOf)
            .Where(branch => branch.Any(building => building != branch.Key && BringsTroops(content, building)))
            .Single(branch => branch.Key.Name.Contains(word, StringComparison.OrdinalIgnoreCase));
        return (branch.Key, branch.Where(building => building != branch.Key && BringsTroops(content, building)).Select(building => content.NeededFor(building, []))
            .OrderBy(way => way.Count).ThenBy(way => way[^1].Price).ThenBy(way => way[^1].Id, StringComparer.Ordinal).First());
    }
}
