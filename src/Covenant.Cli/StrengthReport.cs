using System.Collections.Frozen;
using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// Finds out how well the strength of two armies tells who wins. The armies are those of computer players in their campaigns:
/// whoever really fights each other, and every few turns the two leading armies, wherever they are.
/// </summary>
internal sealed class StrengthReport(GameContent content)
{
    private const int LastTurn = 60;

    /// <summary>How often each battle is fought, always with other dice.</summary>
    private const int Battles = 8;

    /// <summary>The leading armies are compared every so many turns.</summary>
    private const int Every = 3;

    /// <summary>Single squads and guards say little about armies.</summary>
    private const int Least = 300;

    /// <summary>One side is at most this many times as strong as the other, or everybody knows who wins.</summary>
    private const double MostOdds = 2.2;

    /// <summary>Within these odds it is hard to say who wins.</summary>
    private const double CloseOdds = 1.3;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="Numbers">What each way to count says about the attackers and the defenders. The first leaves out mana, artifacts, skills and abilities.</param>
    /// <param name="Won">Share of the battles that the attackers win.</param>
    /// <param name="WonPlain">The same if nobody had any mana, artifacts, skills or abilities.</param>
    private sealed record Sample((double Attackers, double Defenders)[] Numbers, double Won, double WonPlain);

    /// <param name="changes">Other numbers to count with, like "mana=9000".</param>
    public void Print(int games, IReadOnlyList<string> changes)
    {
        Stopwatch watch = Stopwatch.StartNew();
        GameContent withoutSkills = content with { Skills = content.Skills.ToFrozenDictionary(skill => skill.Key, skill => skill.Value with { Army = null, Bearer = null }) };
        GameContent[] ways = [content, withoutSkills, .. changes.Select(change => Changes.Apply(content, change))];
        List<Sample>[] found = new List<Sample>[games];
        Parallel.For(0, games, Threads, game => found[game] = PlayAlong((ulong)game, ways));
        Sample[] samples = [.. found.SelectMany(samples => samples)];
        Console.WriteLine($"{samples.Length} pairs of armies from {games} games of two computer players in random worlds, up to turn {LastTurn}. Each pair fought {Battles} times, and {Battles} times without mana, abilities, artifacts and skills.");
        Console.WriteLine("The columns show the side with more mana, abilities, artifacts and skills: how often it wins when it is so strong, in percent of the other side.");
        Console.WriteLine($"In close battles nobody is more than {CloseOdds} times as strong. Whoever is stronger should win them more often than not.");
        Console.WriteLine();
        int[] limits = [70, 85, 100, 115, 135];
        Console.WriteLine($"{"strength counts",-44}{string.Concat(limits.Select(limit => $"{$"up to {limit}%",16}"))}{"more",16}{"the stronger wins",19}{"close battles",15}{"the stronger wins",19}");
        PrintRow("wounds and levels, without any magic", samples, 0, limits, sample => sample.WonPlain);
        PrintRow("only wounds and levels", samples, 0, limits, sample => sample.Won);
        PrintRow("mana, abilities and artifacts too", samples, 2, limits, sample => sample.Won);
        PrintRow("mana, abilities, artifacts and skills", samples, 1, limits, sample => sample.Won);
        for (int change = 0; change < changes.Count; change++)
        {
            PrintRow($"the same with {changes[change]}", samples, change + 3, limits, sample => sample.Won);
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private static void PrintRow(string name, Sample[] samples, int number, int[] limits, Func<Sample, double> wonOf)
    {
        (double Odds, double Won)[] fromMagic = [.. samples.Select(sample =>
        {
            // The side that gains more when mana, abilities, artifacts and skills count is the one that has more of them.
            ((double worth, double worthOfOthers), (double strength, double strengthOfOthers)) = (sample.Numbers[0], sample.Numbers[1]);
            (double ours, double theirs) = sample.Numbers[number];
            return strength - worth >= strengthOfOthers - worthOfOthers ? (ours / theirs, wonOf(sample)) : (theirs / ours, 1 - wonOf(sample));
        })];
        IEnumerable<string> columns = limits.Append(int.MaxValue).Select((limit, column) =>
        {
            double[] won = [.. fromMagic.Where(sample => sample.Odds * 100 <= limit && (column == 0 || sample.Odds * 100 > limits[column - 1])).Select(sample => sample.Won)];
            return $"{(won.Length == 0 ? "-" : $"{100 * won.Average():F0}% of {won.Length}"),16}";
        });
        (double Odds, double Won)[] close = [.. fromMagic.Where(sample => sample.Odds is <= CloseOdds and >= 1 / CloseOdds)];
        Console.WriteLine($"{name,-44}{string.Concat(columns)}{RightIn(fromMagic),18:F1}%{close.Length,15}{RightIn(close),18:F1}%");

        static double RightIn((double Odds, double Won)[] battles) => battles.Length == 0 ? 0 : 100 * battles.Average(battle => battle.Odds >= 1 ? battle.Won : 1 - battle.Won);
    }

    private List<Sample> PlayAlong(ulong game, GameContent[] ways)
    {
        List<Sample> samples = [];
        IReadOnlyList<FactionDef> factions = Factions.ForGame(content, [FactionWish.Any, FactionWish.Any], content.ReadyMadeFactions(), game);
        Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players: 2), factions), game).StartCampaign(content, game, humanStart: null);
        CampaignState state = campaign.State;
        Campaign[] counting = [.. ways.Select(way => new Campaign(way, campaign.Map, state))];
        int compared = 0;
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            if (state.Pending is { } battle)
            {
                Army attacker = campaign.FindArmy(battle.AttackingArmy)!;
                if (attacker.Owner != Player.Nobody && campaign.OwnerAt(battle.Target) != Player.Nobody)
                {
                    Compare(attacker, battle.Target);
                }
            }
            else if (state.Turn % Every == 0 && state.Turn != compared && state.ActivePlayer != Player.Nobody
                && campaign.ArmyOfLord(state.ActivePlayer) is { } leading && campaign.ArmyOfLord(1 - state.ActivePlayer) is { } rival)
            {
                compared = state.Turn;
                Compare(leading, rival.Position);
            }

            CampaignAi.Step(campaign);
        }

        return samples;

        void Compare(Army attacker, GridPoint target)
        {
            List<Squad> defenders = campaign.DefendersAt(target);
            (double ours, double theirs) = (campaign.WorthLeftOf(attacker.Squads), campaign.WorthLeftOf(defenders));
            if (ours < Least || theirs < Least || ours > theirs * MostOdds || theirs > ours * MostOdds)
            {
                return;
            }

            Encounter encounter = campaign.EncounterAt(target, attacker.Squads, attacker.Owner);
            samples.Add(new Sample(
                [(ours, theirs), .. counting.Select(way => ((double)way.StrengthAt(target, attacker.Squads), (double)way.StrengthAt(target, defenders)))],
                Share(encounter),
                Share(new Encounter(content.Rules, WithoutMagic(encounter.Attackers, attacker.Owner), WithoutMagic(encounter.Defenders, campaign.OwnerAt(target)), encounter.Layout, encounter.Slots))));
        }

        // What their people change about them stays, and what they carry in them of their faith.
        SquadSetup[] WithoutMagic(IReadOnlyList<SquadSetup> squads, int owner) =>
            [.. squads.Select(squad => squad with { Mana = 0, Spells = [], Abilities = null, Magic = content.MagicOf(state.Players[owner].Faction, squad.Unit, kit: null), Changes = [.. content.ChangesOf(state.Players[owner].Faction, squad.Unit), .. content.KitChangesOf(squad.Unit, state.Players[owner].Faction)] })];

        double Share(Encounter encounter) => Enumerable.Range(0, Battles).Average(number =>
        {
            Battle battle = encounter.Begin(game, (state.BattleCount * Battles) + number);
            BattleAi.PlayOut(battle);
            return battle.HasLost(Battle.Defender) ? 1 : battle.HasLost(Battle.Attacker) ? 0 : 0.5;
        });
    }
}
