using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// How fast armies learn. First a champion alone and with more and more troops, who do nothing but look for guards whom they can
/// beat, then what somebody might try who only wants to learn as fast as possible, and then everybody in whole games.
/// </summary>
internal sealed class LearningReport(GameContent content, int games)
{
    /// <summary>What the player's gold is set to every turn while an army wanders, so that everybody can be fed.</summary>
    private const int Plenty = 100_000;

    private static readonly int[] Turns = [10, 20, 30, 40];

    private static readonly Company[] Companies =
    [
        new("champion alone", Squads: 0),
        new("champion healed", Squads: 0, IsHealed: true),
        new("champion and 3", Squads: 3),
        new("champion and 6", Squads: 6),
        new("champion and 12", Squads: 12),
        new("trick: a cheap one", Squads: 1, AreCheap: true),
        new("trick: cheap dozen", Squads: 12, AreCheap: true),
        new("trick: idle dozen", Squads: 12, AreCheap: true, Others: SquadOrder.Hold),
        new("trick: gone dozen", Squads: 12, AreCheap: true, Others: SquadOrder.Retreat),
        new("trick: raids alone", Squads: 0, Raids: true),
        new("trick: raids of 13", Squads: 12, Raids: true),
    ];

    private const string Only = "only=";

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>Who goes with a champion, and what they do.</summary>
    /// <param name="AreCheap">Whether they are the cheapest troops that there are, and not those with whom a lord begins.</param>
    /// <param name="Others">What all of them are told in a battle that the champion seeks and then fights alone. Null when everybody fights.</param>
    /// <param name="Raids">See <see cref="Wanderer"/>.</param>
    /// <param name="IsHealed">Whether the champion gets every turn what healers do, wherever they are. That is more than anybody can have who has to go home for it.</param>
    private sealed record Company(string Name, int Squads, bool AreCheap = false, SquadOrder? Others = null, bool Raids = false, bool IsHealed = false);

    /// <summary>The leading army of a player at the beginning of a turn.</summary>
    /// <param name="Turn">Which one of <see cref="Turns"/>.</param>
    /// <param name="Champion">Level of its best champion, or 0.</param>
    /// <param name="Others">Average level of its other squads, or 0.</param>
    /// <param name="Squads">How many there are, or 0 when the player has no army.</param>
    /// <param name="Learned">The experience of everybody in it.</param>
    /// <param name="Beaten">Places of nobody that the player has taken by force so far.</param>
    private readonly record struct Look(int Turn, int Champion, double Others, int Squads, int Strength, long Learned, int Beaten);

    /// <param name="Winner">Null while nobody has won by the last turn.</param>
    private sealed record Game(Look[] Looks, int? Winner, int Battles, int End);

    /// <param name="options">
    /// For every part of the report numbers of the rules that differ, like "patience=20". The first part changes nothing. "only=alone,computers"
    /// plays only the rows that have one of these words, and "only=trick" those of somebody who tries to learn faster than others.
    /// </param>
    public void Print(IReadOnlyList<string> options)
    {
        string[] words = [.. options.Where(IsFilter).SelectMany(option => option[Only.Length..].Split(','))];
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} random worlds for every row, up to turn {Turns[^1]}. For every turn: level of the best champion / average level of the others in the leading army, squads in it, its strength,");
        Console.WriteLine("all the experience of its people, and places of nobody that were taken by force so far. Whoever has no army left counts as level 0 with 0 squads, and not at all among the others.");
        Console.WriteLine("Champions with their company only look for guards whom they can beat, and nobody joins them. Computers and beginners play whole games, and count as long as those go on.");
        Console.WriteLine("The champion who is healed gets every turn what healers give an army at their place, without going there.");
        Console.WriteLine("Tricks: cheap squads who fight, who only stand there or who leave at once, and raids on guards who are up to three times as strong, whenever the champion should get away from them.");
        foreach (string change in options.Where(option => !IsFilter(option)).Prepend(string.Empty))
        {
            GameContent rules = change.Length == 0 ? content : Changes.Apply(content, change);
            Console.WriteLine();
            Console.WriteLine(change.Length == 0 ? "The rules as they are" : change);
            foreach (Company company in Companies)
            {
                PlayAll(company.Name, game => Wander(rules, company, game), player: 0);
            }

            PlayAll("computers", game => Play(rules, game, habits: null), player: null);
            foreach (Beginner.Habits habits in BeginnerReport.Kinds)
            {
                PlayAll($"{habits.Name} beginner", game => Play(rules, game, habits), player: 0, "  and the computer");
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        static bool IsFilter(string option) => option.StartsWith(Only, StringComparison.Ordinal);

        void PlayAll(string name, Func<ulong, Game> play, int? player, string? other = null)
        {
            if (words.Length > 0 && !words.Any(word => name.Contains(word, StringComparison.Ordinal)))
            {
                return;
            }

            Game[] results = new Game[games];
            Parallel.For(0, games, Threads, game => results[game] = play((ulong)game));
            Print(name, results, player);
            if (other is not null)
            {
                Print(other, results, player: 1);
            }
        }
    }

    /// <param name="player">Whose looks to sum up. Null for those of both.</param>
    private void Print(string name, Game[] results, int? player)
    {
        IEnumerable<string> columns = Turns.Select((turn, number) =>
        {
            Look[] looks = [.. results.SelectMany(game => game.Looks.Where(look => look.Turn == turn))];
            int sides = looks.Length / Math.Max(1, results.Count(game => game.Looks.Any(look => look.Turn == turn)));
            Look[] seen = [.. looks.Where((_, index) => player is not { } wanted || index % sides == wanted)];
            Look[] followed = [.. seen.Where(look => look.Others > 0)];
            return seen.Length == 0 ? $"turn {turn}: -"
                : $"turn {turn}: {seen.Average(look => look.Champion):F1} / {(followed.Length == 0 ? "-" : $"{followed.Average(look => look.Others):F1}")}, {seen.Average(look => look.Squads):F1} squads, "
                    + $"{seen.Average(look => look.Strength):F0}, experience {seen.Average(look => look.Learned):F0}, beaten {seen.Average(look => look.Beaten):F1}";
        });
        Console.WriteLine($"{name,-19} {string.Join(" | ", columns)}"
            + (player is { } one ? $" | no champion left at the end in {results.Count(game => game.Looks.TakeLast(2).Skip(one).Take(1).Any(look => look.Champion == 0))}" : string.Empty)
            + $" | won {results.Count(game => game.Winner == (player ?? 0))}, lost {results.Count(game => game.Winner is { } winner && winner != (player ?? 0))}, "
            + $"{results.Average(game => game.Battles):F1} battles, half end by turn {results.Select(game => game.End).Order().ElementAt(games / 2)}");
    }

    /// <summary>One army in a world whose other player does nothing. It gets all the food that it wants, and nobody joins it.</summary>
    private static Game Wander(GameContent content, Company company, ulong seed)
    {
        // A captive who is freed would join the champion who is supposed to be alone.
        content = content with { Rules = content.Rules with { Captives = [] } };
        Campaign campaign = WorldFor(content, seed).StartCampaign(content, seed, humanStart: null);
        CampaignState state = campaign.State;
        Army army = campaign.ArmyOfLord(0)!;
        string[] kinds = company.AreCheap ? [CheapestOf(content)] : [.. army.Squads.Where(squad => squad.Id != state.Players[0].Lord).Select(squad => squad.Unit)];
        army.Squads.RemoveAll(squad => squad.Id != state.Players[0].Lord);
        army.Squads.AddRange(Enumerable.Range(0, company.Squads).Select(number => Squad.Fresh(content, state.TakeId(), kinds[number % kinds.Length], level: 1)));
        Wanderer wanderer = new(campaign, player: 0, Fight, fightsAlone: company.Others is not null, company.Raids);
        int healed = 0;
        Game game = Watch(campaign, () =>
        {
            if (state.Pending is not null)
            {
                campaign.Execute(new FightAutomatically());
            }
            else if (state.ActivePlayer == 0)
            {
                state.Players[0].Gold = Plenty;
                if (company.IsHealed && healed < state.Turn)
                {
                    healed = state.Turn;
                    HealChampions(campaign, player: 0);
                }

                wanderer.PlayTurn();
            }
            else if (state.ActivePlayer == Player.Nobody)
            {
                CampaignAi.Step(campaign);
            }
            else
            {
                campaign.Execute(new EndTurn());
            }
        });

        // Whoever has lost everything has learned nothing. Otherwise only those who were lucky would count on the later turns.
        return game with { Looks = [.. game.Looks, .. Turns.Where(turn => turn > game.End).SelectMany(turn => new Look[] { new() { Turn = turn }, new() { Turn = turn } })] };

        void Fight()
        {
            if (company.Others is { } order)
            {
                FightAlone(campaign, order);
            }
            else
            {
                campaign.Execute(new FightAutomatically());
            }
        }
    }

    /// <summary>What the best healers of the content give back to every champion of a player in a turn.</summary>
    private static void HealChampions(Campaign campaign, int player)
    {
        GameContent content = campaign.Content;
        int share = content.Buildings.Values.Max(building => building.Healing);
        foreach (Squad champion in campaign.ChampionsOf(player))
        {
            UnitDef unit = content.Units[champion.Unit];
            int full = Combat.AtLevel(content.Rules, unit, unit.Health, champion.Level);
            champion.FigureHealth[0] = Math.Min(full, champion.FigureHealth[0] + FixedMath.ApplyBasisPoints(full, share));
        }
    }

    private static string CheapestOf(GameContent content) => content.Units.Values.Where(unit => unit.Role is not (UnitRole.Champion or UnitRole.Creature))
        .OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal).First().Id;

    /// <summary>A battle that captains lead as always, but only the champions of the attacker fight in it.</summary>
    /// <param name="others">What everybody else on that side does from the beginning to the end.</param>
    private static void FightAlone(Campaign campaign, SquadOrder others)
    {
        Battle battle = campaign.CreatePendingBattle();
        BattleSquad[] idle = [.. battle.Squads.Where(squad => squad.Side == Battle.Attacker && squad.Unit.Role != UnitRole.Champion)];
        BattleAi attacker = new(Battle.Attacker);
        BattleAi defender = new(Battle.Defender);
        while (!battle.IsOver)
        {
            attacker.Act(battle);
            defender.Act(battle);
            foreach (BattleSquad squad in idle.Where(squad => squad.IsActive && squad.Order != others))
            {
                battle.Give(new BattleCommand(Battle.Attacker, squad.Index, others));
            }

            battle.Step();
        }

        campaign.FinishPendingBattle(battle);
    }

    /// <summary>A whole game between two computer players, or between a beginner and one of them.</summary>
    private static Game Play(GameContent content, ulong seed, Beginner.Habits? habits)
    {
        Campaign campaign = WorldFor(content, seed).StartCampaign(content, seed, humanStart: habits is null ? null : 0);
        Beginner? beginner = habits is null ? null : new(campaign, player: 0, habits, () => campaign.Execute(new FightAutomatically()));
        return Watch(campaign, () =>
        {
            if (campaign.IsHumanAttacked)
            {
                campaign.Execute(new FightAutomatically());
            }
            else if (campaign.IsHumanTurn)
            {
                beginner!.PlayTurn();
            }
            else
            {
                CampaignAi.Step(campaign);
            }
        });
    }

    private static MapFile WorldFor(GameContent content, ulong seed)
    {
        IReadOnlyList<FactionDef> factions = content.ReadyMadeFactions();
        return MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players: 2), seed % 2 == 0 ? factions : [.. factions.Reverse()]), seed);
    }

    private static Game Watch(Campaign campaign, Action step)
    {
        CampaignState state = campaign.State;
        List<Look> looks = [];
        HashSet<string>[] beaten = [.. state.Players.Select(_ => new HashSet<string>(StringComparer.Ordinal))];
        Dictionary<string, (int Owner, bool IsGuarded)> before = Places();
        int looked = 0;
        while (state.Winner is null && state.Turn <= Turns[^1])
        {
            if (state.Turn > looked && state.ActivePlayer != Player.Nobody)
            {
                looked = state.Turn;
                if (Turns.Contains(looked))
                {
                    looks.AddRange(state.Players.Select((_, player) => LookAt(campaign, player, beaten[player].Count)));
                }
            }

            int battles = state.BattleCount;
            step();
            Dictionary<string, (int Owner, bool IsGuarded)> after = Places();
            if (state.BattleCount > battles)
            {
                foreach ((string site, (int owner, _)) in after.Where(place => place.Value.Owner != Player.Nobody && before[place.Key] is { Owner: Player.Nobody, IsGuarded: true }))
                {
                    beaten[owner].Add($"{site} {state.Turn}");
                }
            }

            before = after;
        }

        return new Game([.. looks], state.Winner, state.BattleCount, state.Turn);

        Dictionary<string, (int Owner, bool IsGuarded)> Places() => state.Sites.ToDictionary(site => site.Id, site => (site.Owner, site.Defenders().Count > 0), StringComparer.Ordinal);
    }

    private static Look LookAt(Campaign campaign, int player, int beaten)
    {
        CampaignState state = campaign.State;
        if ((campaign.ArmyOfLord(player) ?? state.Armies.Where(army => army.Owner == player).MaxBy(army => campaign.StrengthOf(army.Squads))) is not { } army)
        {
            return new Look(state.Turn, 0, 0, 0, 0, 0, beaten);
        }

        ILookup<bool, Squad> squads = army.Squads.ToLookup(squad => campaign.Content.Units[squad.Unit].Role == UnitRole.Champion);
        return new Look(
            state.Turn, squads[true].Select(squad => squad.Level).DefaultIfEmpty().Max(), squads[false].Select(squad => (double)squad.Level).DefaultIfEmpty().Average(),
            army.Squads.Count, campaign.StrengthOf(army.Squads), army.Squads.Sum(squad => (long)squad.Experience), beaten);
    }
}
