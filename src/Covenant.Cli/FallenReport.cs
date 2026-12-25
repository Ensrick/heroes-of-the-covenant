using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// What becomes of champions and squads who go down in battle, in whole games: how many of them are dead and how many only injured, how
/// long their players do without any champion, who is brought back, and which levels everybody reaches. Captains lead all battles.
/// </summary>
internal sealed class FallenReport(GameContent content, int games)
{
    private const int LastTurn = 60;

    /// <summary>A player who has had no champion for more turns than this in a row has done without one for long.</summary>
    private const int Long = 5;

    private const string From = "from=";

    private static readonly int[] Turns = [10, 20, 40, 60];

    /// <summary>Squads of both sides at most.</summary>
    private static readonly int[] Sizes = [8, 16, 24, int.MaxValue];

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>One side of a battle.</summary>
    /// <param name="Squads">Those of both sides.</param>
    /// <param name="IsFirst">Whether the player has never attacked anything of this kind before.</param>
    /// <param name="Down">Champions who went down.</param>
    /// <param name="Injured">Those of them who live.</param>
    /// <param name="SquadsDown">Ordinary squads of whom nobody was left standing.</param>
    private readonly record struct Side(string Where, int Squads, bool? IsWon, bool IsFirst, int Champions, int Down, int Injured, int SquadsDown, int SquadsInjured);

    /// <param name="Champion">Level of the best champion, or 0.</param>
    /// <param name="Champions">Average level of all champions.</param>
    /// <param name="Squads">Average level of all ordinary squads in armies.</param>
    /// <param name="Best">Level of the best of those.</param>
    private readonly record struct Look(int Turn, int Champion, double Champions, double Squads, int Best);

    /// <summary>What has happened to one player.</summary>
    private sealed class Record
    {
        public List<Side> Battles { get; } = [];

        public List<Look> Looks { get; } = [];

        public HashSet<string> Seen { get; } = [];

        /// <summary>The turns on which champions have fallen who have not come back yet, by the id of each.</summary>
        public Dictionary<int, int> Dead { get; } = [];

        public int Fallen { get; set; }

        /// <summary>After how many turns champions have come back.</summary>
        public List<int> Returned { get; } = [];

        /// <summary>Turns in a row without any champion until now, and the most so far.</summary>
        public int Without { get; set; }

        public int Longest { get; set; }
    }

    private sealed record Game(Record[] Players, int? Winner, int End);

    /// <param name="options">
    /// For every part of the report numbers of the rules that differ, see <see cref="Changes.Apply"/>. The first part changes nothing.
    /// "from=1000" begins with that world.
    /// </param>
    public void Print(IReadOnlyList<string> options)
    {
        ulong first = options.FirstOrDefault(option => option.StartsWith(From, StringComparison.Ordinal)) is { } from ? ulong.Parse(from[From.Length..]) : 0;
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} random worlds for every row, from number {first} on, up to turn {LastTurn}. Two computer players against each other, or a beginner against one of them.");
        Console.WriteLine("\"down\" is how many of 100 champions who fought went down in the battle, and \"dead\" how many of 100 did not live. Defeats are battles that the other side has won.");
        foreach (string change in options.Where(option => !option.StartsWith(From, StringComparison.Ordinal)).Prepend(string.Empty))
        {
            GameContent rules = change.Length == 0 ? content : Changes.Apply(content, change);
            Console.WriteLine();
            Console.WriteLine(change.Length == 0 ? "THE RULES AS THEY ARE" : change);
            Print("computers", PlayAll(rules, habits: null, first), player: null);
            foreach (Beginner.Habits habits in BeginnerReport.Kinds.Where(kind => !kind.StaysHome))
            {
                Print($"{habits.Name} beginner against somebody who has the same", PlayAll(rules, habits, first), player: 0);
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private Game[] PlayAll(GameContent rules, Beginner.Habits? habits, ulong first)
    {
        Game[] results = new Game[games];
        Parallel.For(0, games, Threads, game => results[game] = Play(rules, habits, first + (ulong)game));
        return results;
    }

    /// <param name="player">About whom it is. Null for everybody.</param>
    private static void Print(string name, Game[] results, int? player)
    {
        Record[] records = [.. results.SelectMany(game => player is { } one ? [game.Players[one]] : game.Players)];
        Side[] battles = [.. records.SelectMany(record => record.Battles)];
        double all = records.Length;
        string wins = player is null ? $"the first wins {results.Count(game => game.Winner == 0)}, the second {results.Count(game => game.Winner == 1)}" : $"won {results.Count(game => game.Winner == 0)}, lost {results.Count(game => game.Winner == 1)}";
        Console.WriteLine($"{name}: {wins}, open {results.Count(game => game.Winner is null)}, ends on turn {Middle([.. results.Select(game => game.End)])}");
        Console.WriteLine($"  champions dead {records.Sum(record => record.Fallen) / all:F2} for a player, brought back {records.Sum(record => record.Returned.Count) / all:F2} after {Middle([.. records.SelectMany(record => record.Returned)])} turns; "
            + $"without any champion for more than {Long} turns {100 * records.Count(record => record.Longest > Long) / all:F0}% of players, for any turn {100 * records.Count(record => record.Longest > 0) / all:F0}%");
        Side[] won = [.. battles.Where(battle => battle.IsWon == true)];
        Console.WriteLine($"  whole squads down in {won.Length} victories: {won.Sum(battle => battle.SquadsDown) / (double)won.Length:F2} for each, only injured {100.0 * won.Sum(battle => battle.SquadsInjured) / Math.Max(1, won.Sum(battle => battle.SquadsDown)):F0}%");
        Tell("all battles", battles);
        for (int size = 0; size < Sizes.Length; size++)
        {
            int least = size == 0 ? 0 : Sizes[size - 1] + 1;
            int most = Sizes[size];
            Tell(most == int.MaxValue ? $"{least} squads or more" : $"{least} to {most} squads", [.. battles.Where(battle => battle.Squads >= least && battle.Squads <= most)]);
        }

        foreach (IGrouping<string, Side> place in battles.GroupBy(battle => battle.Where).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            Tell(place.Key, [.. place]);
            if (place.Any(battle => battle.IsFirst))
            {
                Tell("  the first of a player", [.. place.Where(battle => battle.IsFirst)]);
            }
        }

        foreach (int turn in Turns)
        {
            Look[] looks = [.. records.SelectMany(record => record.Looks).Where(look => look.Turn == turn)];
            Look[] led = [.. looks.Where(look => look.Champion > 0)];
            Look[] followed = [.. looks.Where(look => look.Best > 0)];
            if (led.Length > 0 && followed.Length > 0)
            {
                Console.WriteLine($"  turn {turn}: {looks.Length} players, best champion {led.Average(look => look.Champion):F1} (highest {led.Max(look => look.Champion)}), all champions {led.Average(look => look.Champions):F1}, "
                    + $"best squad {followed.Average(look => look.Best):F1} (highest {followed.Max(look => look.Best)}), all squads {followed.Average(look => look.Squads):F1}");
            }
        }

        static void Tell(string name, Side[] battles) =>
            Console.WriteLine($"  {name,-26} {Share("won", [.. battles.Where(battle => battle.IsWon == true)])} | {Share("lost", [.. battles.Where(battle => battle.IsWon == false)])}");

        static string Share(string name, Side[] battles)
        {
            double champions = battles.Sum(battle => battle.Champions);
            return $"{name} {battles.Length,6}, champions {champions,6}" + (champions == 0 ? string.Empty
                : $", down {100 * battles.Sum(battle => battle.Down) / champions,5:F1}, dead {100 * battles.Sum(battle => battle.Down - battle.Injured) / champions,5:F1}");
        }
    }

    private static string Middle(int[] values)
    {
        Array.Sort(values);
        return values.Length == 0 ? "-" : $"{values[values.Length / 10]}, {values[values.Length / 2]}, {values[values.Length * 9 / 10]}";
    }

    /// <param name="habits">Those of the beginner, or null for two computers.</param>
    private static Game Play(GameContent content, Beginner.Habits? habits, ulong game)
    {
        IReadOnlyList<FactionDef> ready = content.ReadyMadeFactions();
        IReadOnlyList<FactionDef> factions = Factions.ForGame(content, [FactionWish.For(content, ready[(int)game % ready.Count]), FactionWish.Any], ready, game);
        MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players: 2), factions), game);
        Campaign campaign = map.StartCampaign(content, game, humanStart: habits is null ? null : 0);
        CampaignState state = campaign.State;
        Record[] records = [.. state.Players.Select(_ => new Record())];
        Beginner? beginner = habits is null ? null : new(campaign, player: 0, habits, () => Watch(campaign, records, () => campaign.Execute(new FightAutomatically()).Events));
        int looked = 0;
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            if (state.Turn > looked)
            {
                looked = state.Turn;
                LookAt(campaign, records);
            }

            Watch(campaign, records, () =>
            {
                if (campaign.IsHumanAttacked)
                {
                    return campaign.Execute(new FightAutomatically()).Events;
                }

                if (!campaign.IsHumanTurn)
                {
                    return CampaignAi.Step(campaign);
                }

                beginner!.PlayTurn();
                List<CampaignEvent> orders = [.. beginner.Events];
                beginner.Events.Clear();
                return orders;
            });
        }

        return new Game(records, state.Winner, state.Turn);
    }

    /// <summary>Everybody at the beginning of a turn.</summary>
    private static void LookAt(Campaign campaign, Record[] records)
    {
        CampaignState state = campaign.State;
        for (int player = 0; player < records.Length; player++)
        {
            if (state.Players[player].IsDefeated)
            {
                continue;
            }

            Record record = records[player];
            IReadOnlyList<Squad> champions = campaign.ChampionsOf(player);
            record.Without = champions.Count == 0 ? record.Without + 1 : 0;
            record.Longest = Math.Max(record.Longest, record.Without);
            if (Turns.Contains(state.Turn))
            {
                int[] others = [.. state.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads).Where(squad => campaign.Content.Units[squad.Unit].Role != UnitRole.Champion).Select(squad => squad.Level)];
                record.Looks.Add(new Look(
                    state.Turn, champions.Select(squad => squad.Level).DefaultIfEmpty().Max(), champions.Select(squad => (double)squad.Level).DefaultIfEmpty().Average(),
                    others.DefaultIfEmpty().Average(), others.DefaultIfEmpty().Max()));
            }
        }
    }

    /// <summary>Takes one step of a game, and writes down what became of whoever fought in it.</summary>
    private static void Watch(Campaign campaign, Record[] records, Func<IReadOnlyList<CampaignEvent>> step)
    {
        CampaignState state = campaign.State;
        string where = string.Empty;
        int attackers = 0;
        HashSet<int> champions = [];

        // The orders of a beginner fight their battles themselves, so there is none that waits when those begin.
        if (state.Pending is { } battle)
        {
            List<Squad> attacking = campaign.FindArmy(battle.AttackingArmy)!.Squads;
            attackers = attacking.Count;
            champions.UnionWith(attacking.Concat(campaign.DefendersAt(battle.Target)).Where(squad => campaign.Content.Units[squad.Unit].Role == UnitRole.Champion).Select(squad => squad.Id));
            where = campaign.ArmyAt(battle.Target) is not null ? "armies"
                : campaign.SiteAt(battle.Target) is not { Owner: Player.Nobody } site ? "places of players"
                : campaign.PlaceOf(site).Kind == PlaceKind.Lair ? "lairs" : $"free {campaign.PlaceOf(site).Kind.ToString().ToLowerInvariant()}s";
        }

        foreach (CampaignEvent happened in step())
        {
            switch (happened)
            {
                case BattleResolved resolved when where.Length > 0:
                    Add(resolved.Attacker, resolved, isAttacker: true);
                    Add(resolved.Defender, resolved, isAttacker: false);
                    break;
                case HeroFell fell:
                    records[fell.Player].Fallen++;
                    records[fell.Player].Dead[fell.Squad] = state.Turn;
                    break;
                case HeroReturned returned:
                    records[returned.Player].Returned.Add(state.Turn - records[returned.Player].Dead[returned.Squad]);
                    break;
                default:
                    break;
            }
        }

        void Add(int player, BattleResolved resolved, bool isAttacker)
        {
            if (player == Player.Nobody)
            {
                return;
            }

            ILookup<bool, SquadLeft> sides = resolved.Left.Select((left, index) => (Left: left, IsAttacker: index < attackers)).Where(entry => entry.IsAttacker == isAttacker)
                .ToLookup(entry => champions.Contains(entry.Left.Squad), entry => entry.Left);
            bool? isWon = resolved.Outcome == BattleOutcome.Stalemate ? null : resolved.Outcome == BattleOutcome.AttackerWins == isAttacker;
            records[player].Battles.Add(new Side(
                where, resolved.Left.Count, isWon, isAttacker && where != "armies" && records[player].Seen.Add(where), sides[true].Count(), sides[true].Count(IsDown), sides[true].Count(left => left.IsInjured),
                sides[false].Count(IsDown), sides[false].Count(left => left.IsInjured)));
        }

        static bool IsDown(SquadLeft left) => left.Figures == 0 || left.IsInjured;
    }
}
