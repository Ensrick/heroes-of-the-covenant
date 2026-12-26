using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>Only a trial: whom each player of a campaign gets, how long they live, and what the realm has on some turns.</summary>
public sealed class Tally(int players)
{
    private const int Early = 20;
    private const int LifeTurns = 10;
    private const int LifeUntil = 30;

    private static readonly int[] Turns = [5, 10, 15, 20, 30, 40];

    private readonly Dictionary<int, Life> _lives = [];
    private readonly Look?[,] _looks = new Look?[players, Turns.Length];
    private readonly List<(int Player, string Building, int Turn)> _built = [];
    private int _turn;

    private sealed record Life(int Player, string Unit, int From, bool IsHired)
    {
        public int? Until { get; set; }
    }

    private sealed record Look(int Strength, int Leading, int Squads, int Gold, int Income, int Idle);

    /// <summary>Call it before every step.</summary>
    public void Watch(Campaign campaign)
    {
        CampaignState state = campaign.State;
        if (state.Turn == _turn)
        {
            return;
        }

        _turn = state.Turn;
        HashSet<int> alive = [.. state.Armies.SelectMany(army => army.Squads).Select(squad => squad.Id), .. state.Sites.SelectMany(site => site.Guards).Select(squad => squad.Id)];
        foreach ((int id, Life life) in _lives)
        {
            if (life.Until is null && !alive.Contains(id))
            {
                life.Until = _turn;
            }
        }

        int column = Array.IndexOf(Turns, _turn);
        for (int player = 0; column >= 0 && player < players; player++)
        {
            Army[] armies = [.. state.Armies.Where(army => army.Owner == player)];
            _looks[player, column] = new Look(
                armies.Sum(army => campaign.StrengthOf(army.Squads)), armies.Select(army => campaign.StrengthOf(army.Squads)).DefaultIfEmpty().Max(), armies.Sum(army => army.Squads.Count),
                state.Players[player].Gold, campaign.NetIncomeOf(player), state.Sites.Where(site => site.Owner == player && campaign.PlaceOf(site).HasGuilds).Sum(site => site.Followers));
        }
    }

    public void Count(int turn, IReadOnlyList<CampaignEvent> events)
    {
        foreach (CampaignEvent happened in events)
        {
            if (happened is SquadRecruited recruited)
            {
                _lives[recruited.Squad] = new Life(recruited.Player, recruited.Unit, turn, IsHired: false);
            }
            else if (happened is MercenaryHired hired)
            {
                _lives[hired.Squad] = new Life(hired.Player, hired.Unit, turn, IsHired: true);
            }
            else if (happened is BuildingFinished built && built.Player >= 0)
            {
                _built.Add((built.Player, built.Building, turn));
            }
        }
    }

    /// <param name="games">For every game what it says, and which of its players it is about.</param>
    public static void Print(GameContent content, string name, IReadOnlyList<(Tally Game, int Player)> games)
    {
        double count = games.Count;
        (Life Life, int End)[] lives = [.. games.SelectMany(game => game.Game._lives.Values.Where(life => life.Player == game.Player), (game, life) => (life, game.Game._turn))];
        Console.WriteLine($"{name}: squads in a game up to turn {Early} and in all, and how many of those who came up to turn {LifeUntil} are there {LifeTurns} turns later");
        foreach (IGrouping<string, (Life Life, int End)> kind in lives.GroupBy(entry => (entry.Life.IsHired ? "hired " : string.Empty) + entry.Life.Unit).OrderByDescending(kind => kind.Count()))
        {
            Life[] watched = [.. kind.Where(entry => entry.Life.From <= LifeUntil && entry.End >= entry.Life.From + LifeTurns).Select(entry => entry.Life)];
            string living = watched.Length == 0 ? "-" : $"{100.0 * watched.Count(life => life.Until is null || life.Until > life.From + LifeTurns) / watched.Length:F0}%";
            Console.WriteLine($"  {kind.Key,-32}{kind.Count(entry => entry.Life.From <= Early) / count,7:F2}{kind.Count() / count,7:F2}{living,7}");
        }

        foreach (bool isHired in (bool[])[false, true])
        {
            Life[] some = [.. lives.Select(entry => entry.Life).Where(life => life.IsHired == isHired)];
            Life[] early = [.. some.Where(life => life.From <= Early)];
            Console.WriteLine($"  {(isHired ? "all hired" : "all recruits"),-32}{early.Length / count,7:F2}{some.Length / count,7:F2}, worth {early.Sum(PriceOf) / count:F0} and {some.Sum(PriceOf) / count:F0} gold, one of them {some.Select(PriceOf).DefaultIfEmpty().Average():F0}");
        }

        for (int column = 0; column < Turns.Length; column++)
        {
            Look[] looks = [.. games.Select(game => game.Game._looks[game.Player, column]).OfType<Look>()];
            if (looks.Length > 0)
            {
                Console.WriteLine($"  turn {Turns[column],2}, {looks.Length} games: armies {looks.Average(look => look.Strength):F0}, the largest {looks.Average(look => look.Leading):F0}, squads {looks.Average(look => look.Squads):F1}, gold {looks.Average(look => look.Gold):F0} and {looks.Average(look => look.Income):F0} more, followers in towns {looks.Average(look => look.Idle):F1}");
            }
        }

        (string Building, int Turn)[] built = [.. games.SelectMany(game => game.Game._built.Where(one => one.Player == game.Player).GroupBy(one => one.Building).Select(kind => (kind.Key, kind.Min(one => one.Turn))))];
        Console.WriteLine("  built in % of games by turn 15/30/60: " + string.Join(", ", built.GroupBy(one => one.Building).OrderByDescending(kind => kind.Count())
            .Select(kind => $"{kind.Key} {100 * kind.Count(one => one.Turn <= 15) / count:F0}/{100 * kind.Count(one => one.Turn <= LifeUntil) / count:F0}/{100 * kind.Count() / count:F0}")));

        int PriceOf(Life life) => content.Units[life.Unit].Price;
    }
}
