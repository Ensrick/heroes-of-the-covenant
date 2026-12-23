using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out what the places around a start cost the army that everybody begins with, led well or without any care, how much one
/// battle differs from the next, and whether archers behind infantry beat everybody.
/// </summary>
/// <param name="map">Any world with two starts. The report only borrows its places and armies.</param>
internal sealed class FightReport(GameContent content, MapFile map)
{
    /// <summary>Whoever leads without any care looks after their squads this often.</summary>
    private const int LookTicks = Battle.TicksPerSecond;

    /// <summary>Everybody but the champion sets out this much later.</summary>
    private const int LeadTicks = 2 * Battle.TicksPerSecond;

    /// <summary>Somebody careful sends a squad away that has less than this share of its health, in percent.</summary>
    private const int Spared = 35;

    /// <summary>What the armies are worth in the last part.</summary>
    private const int Gold = 1350;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private static readonly Way[] Ways =
    [
        new("captains", HasSpells: true, side => new BattleAi(side).Act),
        new("careless", HasSpells: false, Rush),
        new("careful", HasSpells: true, side => Spare(new BattleAi(side), side)),
    ];

    /// <summary>Guards for the second part, from an easy place to one where the army may lose.</summary>
    private static readonly string[][] Samples =
    [
        ["restless-dead", "restless-dead", "restless-dead"],
        ["goblin", "goblin", "outlaw-archer", "outlaw-archer"],
        ["goblin", "goblin", "wolf-rider", "outlaw-archer"],
        ["cave-troll", "wolf", "wolf", "wolf"],
    ];

    /// <summary>In percent of full health.</summary>
    private static readonly int[] Healths = [100, 70, 40];

    /// <summary>Infantry in front and shooters behind it, all worth about the same.</summary>
    private static readonly (string Name, string[] Units)[] Walls =
    [
        ("light infantry and archers", [.. Times(4, "light-infantry"), .. Times(10, "archer")]),
        ("light infantry and armoured archers", [.. Times(4, "light-infantry"), .. Times(5, "armoured-archer")]),
        ("heavy infantry and archers", [.. Times(2, "heavy-infantry"), .. Times(8, "archer")]),
        ("heavy infantry and armoured archers", [.. Times(2, "heavy-infantry"), .. Times(4, "armoured-archer")]),
        ("light infantry and rangers", [.. Times(4, "light-infantry"), .. Times(4, "ranger")]),
        ("light infantry and mounted archers", [.. Times(4, "light-infantry"), .. Times(6, "mounted-archer")]),
    ];

    /// <param name="Begin">Starts to lead one side of a battle, and gives back what is done before each of its ticks.</param>
    private sealed record Way(string Name, bool HasSpells, Func<int, Action<Battle>> Begin);

    /// <param name="Lost">Of the strength of the army, in percent.</param>
    /// <param name="Fallen">Figures.</param>
    private readonly record struct Result(bool IsWon, double Lost, int Fallen, int Squads, bool HasLordFallen);

    public void Print(int battles)
    {
        Stopwatch watch = Stopwatch.StartNew();
        (Campaign Campaign, Army Army)[] peoples = [.. Peoples().Select(Begin)];
        int each = Math.Max(1, battles / peoples.Length);
        PrintPlaces(peoples, each);
        PrintLuck(peoples, each);
        PrintWalls(battles);
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    /// <summary>Those of one element, because the first spell decides more about an even fight than anything else that differs.</summary>
    private IEnumerable<FactionDef> Peoples()
    {
        FactionDef usual = map.Starts[0].Faction;
        return content.Faiths.Values.Where(faith => faith.Elements.Distinct().Count() == 1).OrderBy(faith => faith.Id, StringComparer.Ordinal)
            .Select(faith => Factions.Create(content, $"report:{faith.Id}", faith, content.Cultures[usual.Culture], usual.Races));
    }

    private (Campaign Campaign, Army Army) Begin(FactionDef people)
    {
        FactionDef other = map.Starts.Select(start => start.Faction).First(faction => !faction.IsSamePeopleAs(people));
        MapFile world = map with
        {
            Starts = [.. map.Starts.Take(2).Zip((FactionDef[])[people, other], (start, faction) => start with { Faction = faction, Squads = content.StartingArmyOf(faction) })],
        };
        Campaign campaign = world.StartCampaign(content, seed: 1, humanStart: null);
        return (campaign, campaign.State.Armies.First(army => army.Owner == 0));
    }

    /// <summary>What happens at every place of the first three tiers, as it is on the first turn.</summary>
    private void PrintPlaces((Campaign Campaign, Army Army)[] peoples, int each)
    {
        (string Kind, IReadOnlyList<SquadSpec> Guards)[] groups =
        [
            .. content.Places.Values.Where(place => place.Tier <= 3 && place is not { Kind: PlaceKind.Town, Tier: 1 }).OrderBy(place => place.Kind).ThenBy(place => place.Tier).ThenBy(place => place.Id, StringComparer.Ordinal)
                .SelectMany(place => (place.OtherGuards ?? []).Prepend(place.Guards).Select(guards => ($"{place.Kind} {place.Tier}", guards))).DistinctBy(group => (group.Item1, Title(group.guards))),
        ];
        Result[][][] results = [.. groups.Select(_ => new Result[Ways.Length][])];
        int[] shares = new int[groups.Length];
        Parallel.For(0, groups.Length, Threads, group =>
        {
            shares[group] = Share(peoples[0], groups[group].Guards);
            for (int way = 0; way < Ways.Length; way++)
            {
                results[group][way] = Play(peoples, groups[group].Guards, Ways[way], each, health: 100);
            }
        });
        Console.WriteLine($"The army that everybody begins with, {Title(peoples[0].Army.Squads.Select(squad => new SquadSpec(squad.Unit, squad.Level)))}, attacks places of nobody, {each * peoples.Length} battles for each way to lead.");
        Console.WriteLine("Captains lead, or somebody without care whose champion runs ahead while every squad attacks whoever is closest and nobody casts, or captains who send squads away that are nearly gone.");
        Console.WriteLine("First what the guards are worth in percent of the army. Then for each: battles won, strength lost (in one of ten battles less than the first number, and in one of ten more than the second), figures and squads lost, and how often the lord falls.");
        string head = string.Concat(Ways.Select(way => $" | {way.Name,-36}"));
        Console.WriteLine($"{"place",-10}{"guards",-54}{"worth",6}{head}");
        for (int group = 0; group < groups.Length; group++)
        {
            Console.WriteLine($"{groups[group].Kind,-10}{Title(groups[group].Guards),-54}{shares[group],5}%{string.Concat(results[group].Select(Sum))}");
        }

        Console.WriteLine();
        Console.WriteLine($"{"All of a kind together",-64}{"worth",6}{head}");
        foreach (IGrouping<string, int> kind in Enumerable.Range(0, groups.Length).GroupBy(group => groups[group].Kind))
        {
            Console.WriteLine($"{kind.Key,-64}{kind.Average(group => shares[group]),5:F0}%{string.Concat(Enumerable.Range(0, Ways.Length).Select(way => Sum([.. kind.SelectMany(group => results[group][way])])))}");
        }

        Console.WriteLine();
    }

    /// <summary>How sure anybody can be before a battle of what it costs.</summary>
    private void PrintLuck((Campaign Campaign, Army Army)[] peoples, int each)
    {
        Console.WriteLine("How much the same battle differs from one try to the next, with captains, on other fields and with other dice. \"Same field\" is what dice alone do.");
        Console.WriteLine($"{"guards",-46}{"worth",6}{"health",8}{"won",6}{"lost",7}{"+-",6}{"same field",12} | {"figures lost",13}{"+-",6}{"1 of 10 less, more",20}{"none",7}{"squads",8}{"lord falls",12}");
        foreach (string[] sample in Samples)
        {
            SquadSpec[] guards = [.. sample.Select(unit => new SquadSpec($"base:{unit}"))];
            foreach (int health in Healths)
            {
                Result[][] perPeople = [.. peoples.Select(_ => Array.Empty<Result>())];
                Result[][] onOneField = [.. peoples.Select(_ => Array.Empty<Result>())];
                Parallel.For(0, peoples.Length, Threads, people =>
                {
                    perPeople[people] = Play([peoples[people]], guards, Ways[0], each, health);
                    onOneField[people] = Play([peoples[people]], guards, Ways[0], each, health, field: people);
                });

                // Peoples differ too, and nobody is surprised by that. So only what differs for the same one counts.
                Result[] all = [.. perPeople.SelectMany(result => result)];
                Console.WriteLine($"{Title(guards),-46}{Share(peoples[0], guards),5}%{health,7}%{100.0 * all.Count(result => result.IsWon) / all.Length,5:F0}%{all.Average(result => result.Lost),6:F1}%"
                    + $"{Spread(perPeople, result => result.Lost),6:F1}{Spread(onOneField, result => result.Lost),12:F1} | {all.Average(result => result.Fallen),13:F1}{Spread(perPeople, result => result.Fallen),6:F1}"
                    + $"{$"{At(all, result => result.Fallen, 10):F0}, {At(all, result => result.Fallen, 90):F0}",20}{100.0 * all.Count(result => result.Fallen == 0) / all.Length,6:F0}%{all.Average(result => result.Squads),8:F2}{100.0 * all.Count(result => result.HasLordFallen) / all.Length,11:F0}%");
            }
        }

        Console.WriteLine();
    }

    private void PrintWalls(int battles)
    {
        UnitDef[] troops = [.. content.Units.Values.Where(unit => unit.Conventional && (unit.Race is null || content.Races[unit.Race].Traits is null)).OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
        int edge = Appraiser.EdgeOfTenPercent(content.Rules, troops, 400, seed: 1);
        Console.WriteLine($"Shooters behind infantry against armies of the same price, drawn at random from the nine types of troops, {battles} battles each, with captains on both sides.");
        Console.WriteLine("Lead: how much better the first army is. 10% is as much as if all of its figures were 10% better.");
        Console.WriteLine($"{"army",-40}{"price",7}{"won",6}{"lost",6}{"lead",9}");
        DuelResult[] results = new DuelResult[Walls.Length];
        UnitDef[][] armies = [.. Walls.Select(wall => (UnitDef[])[.. wall.Units.Select(unit => content.Units[$"base:{unit}"])])];
        Parallel.For(0, Walls.Length, Threads, wall =>
        {
            int gold = armies[wall].Sum(unit => unit.Price);
            DuelResult[] duels = [.. Enumerable.Range(0, Math.Max(1, battles / 2)).Select(number =>
                Duels.Play(content.Rules, armies[wall], Appraiser.Draw(troops, gold, Rng.ForPurpose(1, "walls", number)), 2, (ulong)number + 1))];
            results[wall] = new DuelResult(duels.Sum(duel => duel.Wins), duels.Sum(duel => duel.Losses), duels.Sum(duel => duel.Draws), duels.Sum(duel => duel.Margin) / duels.Length, 0, duels[0].Casts);
        });
        for (int wall = 0; wall < Walls.Length; wall++)
        {
            DuelResult result = results[wall];
            double all = (result.Wins + result.Losses + result.Draws) / 100.0;
            Console.WriteLine($"{Walls[wall].Name,-40}{armies[wall].Sum(unit => unit.Price),7}{result.Wins / all,5:F0}%{result.Losses / all,5:F0}%{10.0 * result.Margin / Math.Max(1, edge),8:F1}%");
        }

        Console.WriteLine();
    }

    /// <param name="field">Number of the one field on which all of them fight. Null for another one every time.</param>
    private Result[] Play((Campaign Campaign, Army Army)[] peoples, IReadOnlyList<SquadSpec> guards, Way way, int each, int health, int? field = null) =>
        [.. peoples.SelectMany(people =>
        {
            Encounter encounter = Against(people, guards);
            SquadSetup[] ours = [.. encounter.Attackers.Select(squad => squad with
            {
                Spells = way.HasSpells ? squad.Spells : null,
                FigureHealth = [.. squad.FigureHealth.Select(full => full * health / 100)],
            })];
            return Enumerable.Range(0, each).Select(number => Play(new Encounter(content.Rules, ours, encounter.Defenders), way, people.Campaign.State.Players[0].Lord, field ?? number, number));
        })];

    private Result Play(Encounter encounter, Way way, int? lord, int field, int dice)
    {
        Battle battle = new(content.Rules, ArenaFactory.Create(Rng.ForPurpose(5, "arena", field)), encounter.Attackers, encounter.Defenders, Rng.ForPurpose(5, "battle", dice));
        Action<Battle> lead = way.Begin(Battle.Attacker);
        BattleAi computer = new(Battle.Defender);
        while (!battle.IsOver)
        {
            lead(battle);
            computer.Act(battle);
            battle.Step();
        }

        Ending ending = encounter.EndingOf(battle, Battle.Attacker, lord);
        return new Result(
            ending.Result > 0, 100 - (ending.Strength / 100.0), battle.Squads.Where(squad => squad.Side == Battle.Attacker).Sum(squad => squad.Figures.Count(figure => !figure.IsAlive)), ending.Squads - ending.Left, ending.HasLordFallen);
    }

    /// <summary>The battle as it would be on the map, with all that the people of the army bring along.</summary>
    private Encounter Against((Campaign Campaign, Army Army) people, IReadOnlyList<SquadSpec> guards)
    {
        lock (people.Campaign)
        {
            Site site = PutInto(people.Campaign, guards);
            return people.Campaign.EncounterAt(site.Position, people.Army.Squads, people.Army.Owner);
        }
    }

    private int Share((Campaign Campaign, Army Army) people, IReadOnlyList<SquadSpec> guards)
    {
        lock (people.Campaign)
        {
            return (int)Math.Round(100.0 * people.Campaign.StrengthOf(PutInto(people.Campaign, guards).Guards) / people.Campaign.StrengthOf(people.Army.Squads));
        }
    }

    private Site PutInto(Campaign campaign, IReadOnlyList<SquadSpec> guards)
    {
        Site site = campaign.State.Sites.First(site => content.Places[site.Place].Kind == PlaceKind.Lair);
        site.Guards.Clear();
        site.Guards.AddRange(guards.Select((squad, index) => Squad.Fresh(content, 1_000_000 + index, squad.Unit, squad.Level)));
        return site;
    }

    private static string Title(IEnumerable<SquadSpec> squads) =>
        string.Join(", ", squads.GroupBy(squad => squad).Select(group => $"{(group.Count() > 1 ? $"{group.Count()} " : string.Empty)}{group.Key.Unit.Split(':')[^1]}{(group.Key.Level > 1 ? $" of level {group.Key.Level}" : string.Empty)}"));

    private static string Sum(Result[] results)
    {
        double all = results.Length / 100.0;
        return $" | {results.Count(result => result.IsWon) / all,3:F0}%{results.Average(result => result.Lost),4:F0}% ({At(results, result => result.Lost, 10),2:F0}-{At(results, result => result.Lost, 90),3:F0})"
            + $"{results.Average(result => result.Fallen),6:F1}{results.Average(result => result.Squads),5:F1}{results.Count(result => result.HasLordFallen) / all,7:F0}%";
    }

    private static double At(Result[] results, Func<Result, double> measure, int percent) => results.Select(measure).Order().ElementAt(results.Length * percent / 100);

    /// <summary>The standard deviation within each group.</summary>
    private static double Spread(Result[][] groups, Func<Result, double> measure) => Math.Sqrt(groups.Average(group =>
    {
        double middle = group.Average(measure);
        return group.Sum(result => Math.Pow(measure(result) - middle, 2)) / Math.Max(1, group.Length - 1);
    }));

    private static IEnumerable<string> Times(int count, string unit) => Enumerable.Repeat(unit, count);

    /// <summary>Everybody runs at whoever is closest, the champion first, and goes on until that squad is gone.</summary>
    private static Action<Battle> Rush(int side) => battle =>
    {
        if (battle.Tick % LookTicks != 0)
        {
            return;
        }

        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side && squad.IsActive).ToArray())
        {
            bool isBusy = squad.Told.Kind == OrderKind.Attack && battle.Squads[squad.Told.TargetSquad].IsActive;
            if (isBusy || (squad.Unit.Role != UnitRole.Champion && battle.Tick < LeadTicks))
            {
                continue;
            }

            if (battle.Squads.Where(enemy => enemy.Side != side && enemy.IsActive).MinBy(enemy => enemy.Centre.SquaredDistanceTo(squad.Centre)) is { } closest)
            {
                battle.Give(new BattleCommand(side, squad.Index, SquadOrder.AttackSquad(closest.Index)));
            }
        }
    };

    /// <summary>Captains lead, but a squad that is nearly gone leaves the field while the others are strong enough without it.</summary>
    private static Action<Battle> Spare(BattleAi captains, int side) => battle =>
    {
        captains.Act(battle);
        if (battle.Tick % (LookTicks / 2) != 0)
        {
            return;
        }

        BattleSquad[] ours = [.. battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.Order.Kind != OrderKind.Retreat)];
        long left = ours.Sum(squad => (long)squad.Strength);
        long theirs = battle.Squads.Where(squad => squad.Side != side && squad.IsActive).Sum(squad => (long)squad.Strength);
        foreach (BattleSquad squad in ours.Where(squad => squad.Figures.Sum(figure => (long)Math.Max(0, figure.Health)) * 100 < (long)squad.MaximumHealth * squad.Unit.Figures * Spared))
        {
            if ((left - squad.Strength) * 10 > theirs * 12)
            {
                left -= squad.Strength;
                battle.Give(new BattleCommand(side, squad.Index, SquadOrder.Retreat));
            }
        }
    };
}
