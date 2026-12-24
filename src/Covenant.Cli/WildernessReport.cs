using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// Plays many whole campaigns without a human and counts, every ten turns, what is left in the wilderness for the strongest
/// army of each player: places that are too easy for it, a real fight, or too much.
/// </summary>
internal sealed class WildernessReport(IReadOnlyList<string> packs, int games)
{
    /// <summary>So many turns of marching away still count as in reach. In a duel that is about a player's own half of the world.</summary>
    private const int Days = 5;

    /// <summary>What is worth less than this share of an army, in percent, is no match for it.</summary>
    private const int LeastMatch = 60;

    /// <summary>What is worth more than this share of it is too much for it, or costs most of the army.</summary>
    private const int MostMatch = 90;

    private static readonly int[] Turns = [10, 20, 30, 40];

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private readonly GameContent _content = ContentLoader.Load(packs);

    /// <summary>What one player finds on one turn.</summary>
    /// <param name="Turn">Which one of <see cref="Turns"/>.</param>
    /// <param name="IsAhead">Whether nobody else in that game has a stronger army.</param>
    /// <param name="Army">Strength of the strongest army.</param>
    /// <param name="Weaker">Places in reach that are no match for it.</param>
    /// <param name="Matches">Places in reach that are.</param>
    /// <param name="Stronger">Places in reach that are worth more.</param>
    /// <param name="Strongest">Strength of the strongest guards in reach.</param>
    /// <param name="Beaten">Places of nobody that the player has taken by force in the ten turns before.</param>
    /// <param name="Gold">What the player has.</param>
    private readonly record struct Sight(int Turn, bool IsAhead, int Army, int Weaker, int Matches, int Stronger, int Strongest, int Beaten, int Gold);

    /// <param name="changes">For every row more numbers in "wild" of the rules that differ, like "turnsPerLevel=5". The first rows change nothing.</param>
    public void Print(IReadOnlyList<string> changes)
    {
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} games between computer players on every world. How many places of nobody lie within {Days} turns of marching from the strongest army of a player,");
        Console.WriteLine($"and are worth less than {LeastMatch}% of it / {LeastMatch} to {MostMatch}% / more. All of it is on average for one player at the beginning of that turn, in the games that still go on.");
        Console.WriteLine("The second line of a world counts only the player with the strongest army of all, because whoever has just lost one finds everything dangerous.");
        Console.WriteLine("\"Army\" is the strength of that army and \"guards\" that of the strongest guards in reach. \"Beaten\" are places of nobody that were taken by force in the ten turns before.");
        foreach (string change in changes.Prepend(string.Empty))
        {
            GameContent content = change.Length == 0 ? _content : _content with { Rules = _content.Rules with { Wild = Changed(_content.Rules.Wild, change) } };
            if (change.Length > 0)
            {
                Console.WriteLine(change);
            }

            foreach (MapFile map in MapFile.LoadAll(content, packs))
            {
                PrintWorld(map.Name, content, game => game % 2 == 0 ? map : map with { Starts = [.. map.Starts.Reverse()] });
            }

            IReadOnlyList<FactionDef> factions = content.ReadyMadeFactions();
            PrintWorld("Random", content, game =>
                MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players: 2), game % 2 == 0 ? factions : [.. factions.Reverse()]), (ulong)game));
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private static WildRules Changed(WildRules rules, string change)
    {
        JsonObject numbers = JsonSerializer.SerializeToNode(rules, JsonSerializerOptions.Web)!.AsObject();
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            numbers[pair[0]] = numbers[pair[0]] is JsonValue ? int.Parse(pair[1])
                : throw new ContentException([$"The wilderness has no number \"{pair[0]}\", only {string.Join(", ", numbers.Where(number => number.Value is JsonValue).Select(number => number.Key))}."]);
        }

        return numbers.Deserialize<WildRules>(JsonSerializerOptions.Web)!;
    }

    private void PrintWorld(string name, GameContent content, Func<int, MapFile> worldOf)
    {
        Sight[][] played = new Sight[games][];
        int[] ends = new int[games];
        Parallel.For(0, games, Threads, game => (played[game], ends[game]) = Play(content, worldOf(game), (ulong)game));
        Sight[] sights = [.. played.SelectMany(sight => sight)];
        Console.WriteLine($"{name,-12} {Sum(sights)} | still going on after turn {Turns[^1]}: {ends.Count(end => end > Turns[^1])}");
        Console.WriteLine($"{"  strongest",-12} {Sum([.. sights.Where(sight => sight.IsAhead)])}");
    }

    private static string Sum(Sight[] sights) => string.Join(" | ", sights.GroupBy(sight => sight.Turn).OrderBy(turn => turn.Key).Select(turn =>
    {
        Sight[] seen = [.. turn];
        return $"turn {turn.Key}: {seen.Average(sight => sight.Weaker):F1} / {seen.Average(sight => sight.Matches):F1} / {seen.Average(sight => sight.Stronger):F1}"
            + $", army {seen.Average(sight => sight.Army):F0}, guards {seen.Average(sight => sight.Strongest):F0}, beaten {seen.Average(sight => sight.Beaten):F1}, gold {seen.Average(sight => sight.Gold):F0}";
    }));

    private static (Sight[] Seen, int End) Play(GameContent content, MapFile map, ulong seed)
    {
        Campaign campaign = map.StartCampaign(content, seed, humanStart: null);
        CampaignState state = campaign.State;
        List<Sight> seen = [];
        int[] beaten = new int[state.Players.Count];
        int looked = 0;
        while (state.Winner is null && state.Turn <= Turns[^1])
        {
            // Everybody looks around at the same time, before the first of them moves.
            if (state.Turn > looked && state.ActivePlayer != Player.Nobody)
            {
                looked = state.Turn;
                if (Turns.Contains(looked))
                {
                    Sight[] now = [.. state.Players.Index().Where(player => !player.Item.IsDefeated).SelectMany(player => LookAround(campaign, player.Index, beaten[player.Index]))];
                    seen.AddRange(now.Select(sight => sight with { IsAhead = sight.Army == now.Max(other => other.Army) }));
                    Array.Clear(beaten);
                }
            }

            foreach (BattleResolved battle in CampaignAi.PlayTurn(campaign).OfType<BattleResolved>())
            {
                if (battle is { Attacker: not Player.Nobody, Defender: Player.Nobody, Outcome: BattleOutcome.AttackerWins } && campaign.SiteAt(battle.Target) is not null)
                {
                    beaten[battle.Attacker]++;
                }
            }
        }

        return ([.. seen], state.Turn);
    }

    /// <returns>Nothing for a player who has no army.</returns>
    private static IEnumerable<Sight> LookAround(Campaign campaign, int player, int beaten)
    {
        CampaignState state = campaign.State;
        if (state.Armies.Where(army => army.Owner == player).MaxBy(army => campaign.StrengthOf(army.Squads)) is not { } strongest)
        {
            yield break;
        }

        int ours = campaign.StrengthOf(strongest.Squads);
        int farthest = Days * campaign.FullMovement(strongest.Squads);
        TravelField costs = campaign.TravelCosts(strongest, farthest);
        int[] guards = [.. state.Sites.Where(site => site.Owner == Player.Nobody && site.Defenders().Count > 0 && costs.IsWithin(site.Position, farthest)).Select(site => campaign.StrengthOf(site.Defenders()))];
        int weaker = guards.Count(theirs => theirs * 100L < ours * (long)LeastMatch);
        int stronger = guards.Count(theirs => theirs * 100L > ours * (long)MostMatch);
        yield return new Sight(state.Turn, IsAhead: false, ours, weaker, guards.Length - weaker - stronger, stronger, guards.DefaultIfEmpty().Max(), beaten, state.Players[player].Gold);
    }
}
