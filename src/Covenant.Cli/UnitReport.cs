using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// What every kind of unit does for its gold in whole games that computers play against each other: who is recruited, who wins with it, and what it
/// does and suffers in battle.
/// </summary>
/// <param name="culture">Everybody is of this culture, with faiths and races that nobody has chosen. Without it the ready-made factions play first.</param>
internal sealed class UnitReport(GameContent content, int games, int turns, string? culture = null)
{
    /// <summary>A row with fewer squads in battle says nothing.</summary>
    private const int LeastSquads = 100;

    private enum Foe
    {
        Players,
        Others,
    }

    /// <summary>What squads of one kind brought into battle, did and lost there, all in gold.</summary>
    private sealed class Deeds
    {
        public long Brought { get; set; }

        public double Done { get; set; }

        public long Lost { get; set; }

        public int Squads { get; set; }

        public int Fell { get; set; }

        public void Add(Deeds other)
        {
            Brought += other.Brought;
            Done += other.Done;
            Lost += other.Lost;
            Squads += other.Squads;
            Fell += other.Fell;
        }
    }

    private sealed class Game
    {
        public Dictionary<(string Unit, Foe Foe), Deeds> Deeds { get; } = [];

        /// <summary>Gold that each player has paid for squads of a kind.</summary>
        public Dictionary<(int Player, string Unit), long> Paid { get; } = [];

        public int? Winner { get; set; }

        public int End { get; set; }
    }

    public void Print(IReadOnlyList<int> sizes)
    {
        Console.WriteLine($"What units do for their gold in {games} random worlds each, played by computers up to turn {turns}.");
        Console.WriteLine("\"Paid\" is the share of all gold for squads. \"Winners\" and \"losers\" are the same share for those who win and who do not, in games that somebody has won.");
        Console.WriteLine("\"Does\" and \"loses\" are in percent of what the squads are worth that come to a battle, and \"per loss\" is one divided by the other. \"Falls\" is how often a squad is lost.");
        Console.WriteLine("Whoever shoots or stands behind others loses less. So compare a kind with others who fight in the same way, and with what winners pay for.");
        foreach (int players in sizes)
        {
            Game[] played = [.. Enumerable.Range(0, games).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(seed => Play(players, (ulong)seed))];
            Print(players, played);
        }
    }

    /// <summary>
    /// How often somebody wins who never pays for a kind of unit, against somebody who does. Both play every world once from either side, so without a
    /// difference it is half of the games. Whoever does better without a kind has paid too much for it, and whoever does much worse could not do without it.
    /// </summary>
    public void PrintWithout(IReadOnlyList<string> kinds)
    {
        Console.WriteLine($"Two computers in {games} random worlds, each world twice with changed sides, up to turn {turns}. One of them never pays for a kind of unit, not even for a mercenary.");
        Console.WriteLine("\"Give or take\" is how much chance alone does to that share in 19 of 20 cases.");
        Console.WriteLine($"{"without",-34}{"wins",7}{"of",6}{"share",8}{"give or take",14}{"open",7}{"other side paid for it",25}");
        foreach (string kind in kinds)
        {
            string[] unknown = [.. kind.Split('+').Where(one => !content.Units.Values.Any(unit => KindOf(unit) == one))];
            if (unknown.Length > 0)
            {
                throw new ArgumentException($"There is no kind of unit called {string.Join(", ", unknown)}.");
            }

            HashSet<string> left = [.. kind.Split('+')];
            Game[] played = [.. Enumerable.Range(0, games * 2).AsParallel().AsOrdered().WithDegreeOfParallelism(4)
                .Select(number => Play(players: 2, (ulong)(number / 2), without: number % 2, unit => !left.Contains(KindOf(unit))))];
            int[] winners = [.. played.Index().Where(one => one.Item.Winner is not null).Select(one => one.Item.Winner == one.Index % 2 ? 1 : 0)];
            double share = winners.Length == 0 ? 0 : winners.Average();
            double paid = played.Index().Sum(one => one.Item.Paid.Where(entry => entry.Key.Player != one.Index % 2 && left.Contains(KindOf(content.Units[entry.Key.Unit]))).Sum(entry => (double)entry.Value));
            double all = played.Index().Sum(one => one.Item.Paid.Where(entry => entry.Key.Player != one.Index % 2).Sum(entry => (double)entry.Value));
            Console.WriteLine($"{kind,-34}{winners.Sum(),7}{winners.Length,6}{share,8:P0}{1.96 * Math.Sqrt(share * (1 - share) / Math.Max(1, winners.Length)),14:P0}{played.Length - winners.Length,7}{paid / Math.Max(1, all),25:P1}");
        }
    }

    private void Print(int players, Game[] played)
    {
        Game[] won = [.. played.Where(game => game.Winner is not null)];
        Console.WriteLine();
        Console.WriteLine($"{players} players, {MapSettings.SizeFor(players)} tiles: {won.Length} of {games} games were won, on turn {(won.Length == 0 ? "-" : $"{won.Average(game => game.End):F0}")} on average.");
        Console.WriteLine($"{"",-34}{"price",7}{"paid",7}{"winners",9}{"losers",8}   |{"against players: squads",24}{"does",7}{"loses",7}{"per loss",10}{"falls",7}   |{"against others: squads",23}{"does",7}{"loses",7}{"per loss",10}{"falls",7}");

        double all = played.Sum(game => game.Paid.Values.Sum());
        (string Name, Func<UnitDef, string> Of)[] groupings = [("Kinds, whatever their people", KindOf), ("Everybody", unit => unit.Id)];
        foreach ((string name, Func<UnitDef, string> groupOf) in groupings)
        {
            Console.WriteLine(name);
            string Group(string unit) => groupOf(content.Units[unit]);
            string[] groups = [.. played.SelectMany(game => game.Deeds.Keys.Select(key => key.Unit).Concat(game.Paid.Keys.Select(key => key.Unit))).Distinct().Select(Group).Distinct()];
            foreach (string group in groups.OrderByDescending(group => Paid(played, group, (_, _) => true)).ThenBy(group => group, StringComparer.Ordinal))
            {
                (Deeds ofPlayers, Deeds ofOthers) = (Sum(group, Foe.Players), Sum(group, Foe.Others));
                double paid = Paid(played, group, (_, _) => true);
                if (paid == 0 || ofPlayers.Squads + ofOthers.Squads < LeastSquads)
                {
                    continue;
                }

                int[] prices = [.. content.Units.Values.Where(unit => groupOf(unit) == group).Select(unit => unit.Price).Order()];
                Console.WriteLine(
                    $"  {group,-32}{(prices[0] == prices[^1] ? $"{prices[0]}" : $"{prices[0]}-{prices[^1]}"),7}{paid / all,7:P1}{ShareOf(won, group, isWinner: true),9:P1}{ShareOf(won, group, isWinner: false),8:P1}"
                    + $"   |{Row(ofPlayers, 24)}   |{Row(ofOthers, 23)}");
            }

            Deeds Sum(string group, Foe foe)
            {
                Deeds sum = new();
                foreach (Deeds deeds in played.SelectMany(game => game.Deeds).Where(entry => entry.Key.Foe == foe && Group(entry.Key.Unit) == group).Select(entry => entry.Value))
                {
                    sum.Add(deeds);
                }

                return sum;
            }

            double Paid(Game[] some, string group, Func<Game, int, bool> counts) =>
                some.Sum(game => game.Paid.Where(entry => Group(entry.Key.Unit) == group && counts(game, entry.Key.Player)).Sum(entry => entry.Value));

            double ShareOf(Game[] some, string group, bool isWinner)
            {
                double sum = some.Sum(game => game.Paid.Where(entry => entry.Key.Player == game.Winner == isWinner).Sum(entry => entry.Value));
                return sum == 0 ? 0 : Paid(some, group, (game, player) => player == game.Winner == isWinner) / sum;
            }
        }

        static string Row(Deeds deeds, int width) => deeds.Brought == 0 ? new string(' ', width + 31)
            : $"{deeds.Squads.ToString().PadLeft(width)}{deeds.Done / deeds.Brought,7:P0}{(double)deeds.Lost / deeds.Brought,7:P0}{deeds.Done / Math.Max(1, deeds.Lost),10:F2}{(double)deeds.Fell / deeds.Squads,7:P0}";
    }

    /// <summary>The kind of troops, without the people who carry it: "heavy-infantry" for those of all races.</summary>
    private string KindOf(UnitDef unit)
    {
        string name = unit.Id[(unit.Id.IndexOf(':', StringComparison.Ordinal) + 1)..];
        string? race = content.Races.Keys.Select(id => id[(id.IndexOf(':', StringComparison.Ordinal) + 1)..]).Where(id => name.StartsWith($"{id}-", StringComparison.Ordinal)).MaxBy(id => id.Length);
        return race is null ? name : name[(race.Length + 1)..];
    }

    /// <param name="without">The player who only pays for whom <paramref name="joins"/> allows, or nobody.</param>
    private Game Play(int players, ulong seed, int without = Player.Nobody, Predicate<UnitDef>? joins = null)
    {
        IReadOnlyList<FactionDef> factions = culture is null ? Factions.ForGame(content, players, seed)
            : Factions.ForGame(content, [.. Enumerable.Repeat(FactionWish.Any with { Culture = culture }, players)], content.ReadyMadeFactions(), seed);
        Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players), factions), seed).StartCampaign(content, seed, humanStart: null);
        Game game = new();
        while (campaign.State.Winner is null && campaign.State.Turn <= turns)
        {
            if (campaign.State.Pending is { } pending)
            {
                Fight(campaign, pending, game);
                continue;
            }

            foreach (CampaignEvent happened in CampaignAi.Step(campaign, joins: campaign.State.ActivePlayer == without ? joins : null))
            {
                (int player, string? unit) = happened switch
                {
                    SquadRecruited recruited => (recruited.Player, recruited.Unit),
                    MercenaryHired hired => (hired.Player, hired.Unit),
                    _ => (Player.Nobody, null),
                };
                if (unit is not null && player != Player.Nobody)
                {
                    game.Paid[(player, unit)] = game.Paid.GetValueOrDefault((player, unit)) + content.Units[unit].Price;
                }
            }
        }

        (game.Winner, game.End) = (campaign.State.Winner is { } winner && winner != Player.Nobody ? winner : null, campaign.State.Turn);
        return game;
    }

    /// <summary>Fights the battle that waits as the computer would, and notes who hurts whom.</summary>
    private void Fight(Campaign campaign, PendingBattle pending, Game game)
    {
        int[] owners = [campaign.FindArmy(pending.AttackingArmy)!.Owner, campaign.OwnerAt(pending.Target)];
        Battle battle = campaign.CreatePendingBattle();

        // Some squads only come to the field when there is room for them.
        Dictionary<(int By, int At), long> hurt = [];
        BattleAi.PlayOut(battle, happened =>
        {
            if (happened is FigureHit hit)
            {
                (int By, int At) pair = (battle.SquadOf(hit.ByFigure).Index, battle.SquadOf(hit.Figure).Index);
                hurt[pair] = hurt.GetValueOrDefault(pair) + hit.Damage;
            }
        });

        Foe foe = owners.Contains(Player.Nobody) ? Foe.Others : Foe.Players;
        foreach (BattleSquad squad in battle.Squads)
        {
            int left = Combat.StrengthOf(content.Rules, squad.Unit, squad.Level, squad.Figures.Sum(figure => figure.Health));
            int lost = Math.Max(0, squad.StrengthAtStart - left);
            Of(squad).Brought += squad.StrengthAtStart;
            Of(squad).Lost += lost;
            Of(squad).Squads++;
            Of(squad).Fell += left == 0 ? 1 : 0;

            // Whoever is healed in between has been hurt for more than is missing in the end, so everybody has done their share of that.
            (BattleSquad By, long Damage)[] by = [.. battle.Squads.Select(other => (other, hurt.GetValueOrDefault((other.Index, squad.Index)))).Where(one => one.Item2 > 0)];
            foreach ((BattleSquad other, long damage) in by.Where(one => one.By.Side != squad.Side))
            {
                Of(other).Done += (double)lost * damage / by.Sum(one => one.Damage);
            }
        }

        campaign.FinishPendingBattle(battle);

        // What nobody owns does nothing for the gold of a player.
        Deeds Of(BattleSquad squad)
        {
            if (owners[squad.Side] == Player.Nobody || !content.Units.ContainsKey(squad.Unit.Id))
            {
                return new Deeds();
            }

            if (!game.Deeds.TryGetValue((squad.Unit.Id, foe), out Deeds? deeds))
            {
                game.Deeds[(squad.Unit.Id, foe)] = deeds = new Deeds();
            }

            return deeds;
        }
    }
}
