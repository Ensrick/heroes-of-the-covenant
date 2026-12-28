using System.Collections.Frozen;
using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <content>What the skills of champions are worth, in battles and in whole games, and how often computer players choose them.</content>
internal sealed partial class CampaignReport
{
    /// <summary>The parts of the report on skills, in the order in which they are printed.</summary>
    private static readonly string[] SkillParts = ["duels", "levels", "none", "only", "never", "own", "pace", "rush", "studies", "schools", "paths"];

    private IReadOnlyList<SkillDef> Skills => [.. _content.Skills.Values.OrderBy(skill => skill.Id, StringComparer.Ordinal)];

    /// <param name="parts">Which of <see cref="SkillParts"/> to print, or none for all of them.</param>
    public void PrintSkills(IReadOnlyList<string> parts)
    {
        if (parts.FirstOrDefault(part => !SkillParts.Contains(part)) is { } unknown)
        {
            throw new ContentException([$"The report on skills has no part \"{unknown}\", only {string.Join(", ", SkillParts)}."]);
        }

        Stopwatch watch = Stopwatch.StartNew();
        foreach (string part in SkillParts.Where(part => parts.Count == 0 || parts.Contains(part)))
        {
            switch (part)
            {
                case "duels":
                    PrintSkillDuels();
                    break;
                case "levels":
                    PrintChoices();
                    break;
                case "none":
                    PrintLearners("The champions of one side only have their specialization and learn nothing. The other side should win more often, or nobody would feel what they choose.",
                        [("learns nothing", new Handicap(Learns: _ => false))]);
                    break;
                case "only":
                    PrintLearners("The champions of one side learn a single skill as far as they can, and nothing after that.",
                        [.. Skills.Select(skill => ($"only {skill.Name}", new Handicap(Learns: other => other == skill)))]);
                    break;
                case "never":
                    PrintLearners("The champions of one side never choose a skill. If they win about half of the games, nobody has to have it.",
                        [.. Skills.Select(skill => ($"never {skill.Name}", new Handicap(Learns: other => other != skill)))]);
                    break;
                case "pace":
                    PrintLearners("Both sides are equal. The rows differ in the skills that there are in the whole world, and tell whether games end sooner with them.",
                        [("no skills", new Handicap(World: WithSkills(_ => false))), ("all skills", new Handicap())]);
                    break;
                case "rush":
                    PrintLearners("One side never builds anything and spends all its gold on troops. Skills help the larger army more, but buildings should still pay. The rows differ in the skills that there are in the whole world, for both sides.",
                        [
                            ("no skills", new Handicap(Builds: _ => false, World: WithSkills(_ => false))),
                            ("all skills", new Handicap(Builds: _ => false)),
                            .. Skills.Select(skill => ($"just {skill.Name}", new Handicap(Builds: _ => false, World: WithSkills(other => other == skill)))),
                        ]);
                    break;
                case "studies":
                    PrintStudies();
                    break;
                case "schools":
                    PrintSchools();
                    break;
                case "paths":
                    PrintPaths();
                    break;
                default:
                    PrintLearners("The first lord of one side has this specialization, and that of the other side has any.",
                        [.. Skills.Select(skill => ($"lord of {skill.Name}", new Handicap(Specialization: skill.Id)))]);
                    break;
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private GameContent WithSkills(Func<SkillDef, bool> isThere) => _content with { Skills = Skills.Where(isThere).ToFrozenDictionary(skill => skill.Id) };

    /// <summary>The same army on both sides, and one of the two captains knows a skill that helps in battle.</summary>
    private void PrintSkillDuels()
    {
        const int CaptainLevel = 3;
        GameRules rules = _content.Rules;
        UnitDef captain = _content.Units[rules.StartingArmy.First(squad => _content.Units[squad.Unit].Role == UnitRole.Champion).Unit];
        UnitDef[] troops = [.. Troops.Ordinary(_content).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
        SkillDef[] skills = [.. Skills.Where(skill => skill.IsForBattle)];
        Console.WriteLine($"Battles between equal armies, {games} for every number, in which one captain of level {CaptainLevel} knows a skill. The numbers are how much more army that is worth, in percent, for the ranks 1 to {rules.Skills.OwnRanks}, and in brackets the gold for rank 1.");
        Console.WriteLine($"{"squads",-9}{"shoot",-8}" + string.Concat(skills.Select(skill => $"{skill.Name,-28}")));
        foreach (int size in (int[])[4, 8, 12])
        {
            foreach (int thirds in (int[])[0, 1, 2])
            {
                int shooters = size * thirds / 3;
                UnitDef[][] armies = [.. Enumerable.Range(0, games / 2).Select(number => Draw(size, shooters, Rng.ForPurpose(1, $"skills-{size}-{thirds}", number)))];
                int edge = Math.Max(1, MarginOf(armies, (unit, _) => SetupOf(unit, LevelOf(unit) + 1, [])));
                int gold = (int)armies.Average(army => army.Sum(unit => Combat.WorthOf(rules, unit, LevelOf(unit))));
                Console.WriteLine($"{size,-9}{shooters,-8}" + string.Concat(skills.Select(skill =>
                {
                    double[] shares = [.. Enumerable.Range(1, rules.Skills.OwnRanks).Select(rank => 10d * MarginOf(armies, (unit, index) => SetupOf(unit, LevelOf(unit), ChangesOf(skill, rank, unit, index))) / edge)];
                    return $"{$"{string.Join(" / ", shares.Select(share => $"{share:F1}"))} ({gold * shares[0] / 100:F0})",-28}";
                })));
            }
        }

        foreach (UnitDef infantry in troops.Where(unit => unit.Role == UnitRole.Infantry && unit.Ranged is null).OrderBy(unit => unit.Price))
        {
            PrintLoneChampions(captain, infantry);
        }

        UnitDef[] Draw(int size, int shooters, Rng dice)
        {
            UnitDef[][] kinds = [[.. troops.Where(unit => unit.Ranged is null)], [.. troops.Where(unit => unit.Ranged is not null)]];
            return [captain, .. Enumerable.Range(1, size - 1).Select(squad => kinds[squad <= shooters ? 1 : 0]).Select(kind => kind[dice.Next(kind.Length)])];
        }

        int LevelOf(UnitDef unit) => unit == captain ? CaptainLevel : 1;

        static IReadOnlyList<SquadChange> ChangesOf(SkillDef skill, int rank, UnitDef unit, int index) =>
        [
            .. Enumerable.Repeat(skill.Army, skill.Shoots is null || skill.Shoots == unit.Ranged is not null ? rank : 0).OfType<SquadChange>(),
            .. Enumerable.Repeat(skill.Bearer, index == 0 ? rank : 0).OfType<SquadChange>(),
        ];

        int MarginOf(UnitDef[][] armies, Func<UnitDef, int, SquadSetup> ours)
        {
            long[] margins = new long[armies.Length];
            Parallel.For(0, armies.Length, Threads, number => margins[number] = Duels.Play(
                rules,
                [.. armies[number].Select((unit, index) => ours(unit, index) with { SquadId = index })],
                [.. armies[number].Select((unit, index) => SetupOf(unit, LevelOf(unit), []) with { SquadId = index })],
                2,
                seed: 1 + (ulong)number).Margin);
            return (int)(margins.Sum() / armies.Length);
        }

        SquadSetup SetupOf(UnitDef unit, int level, IReadOnlyList<SquadChange> changes) =>
            new(0, unit, level, [.. Enumerable.Repeat(Combat.AtLevel(rules, unit, unit.Health, level), unit.Figures)], Changes: changes);
    }

    /// <summary>How far a champion gets alone who knows what helps them alone. Levels have a limit there, and skills must not break it.</summary>
    private void PrintLoneChampions(UnitDef champion, UnitDef infantry)
    {
        const int Battles = 40;
        const int Most = 12;
        GameRules rules = _content.Rules;
        int[] levels = [1, 3, 5, 10, 20, 30];
        foreach (SkillDef skill in Skills.Where(skill => skill.Bearer is not null))
        {
            Console.WriteLine($"How many squads of {infantry.Name} of level 1 a single {champion.Name} is as strong as, from {Battles} battles each, without {skill.Name} and with the ranks 1 to {rules.Skills.OwnRanks}. It looks no further than {Most}.");
            string[] rows = new string[levels.Length];
            Parallel.For(0, levels.Length, Threads, row => rows[row] = $"level {levels[row],-4}" + string.Concat(Enumerable.Range(0, rules.Skills.OwnRanks + 1)
                .Select(rank => Appraiser.SquadsMatchedBy(rules, champion, levels[row], infantry, Most, Battles, seed: 1, [.. Enumerable.Repeat(skill.Bearer!, rank)]))
                .Select(hundredths => $"{hundredths / 100m,8:F1}")));
            Array.ForEach(rows, Console.WriteLine);
        }
    }

    /// <summary>What computer players choose in ordinary games, and when.</summary>
    private void PrintChoices()
    {
        int[] stages = [1, 6, 13, 20, 27, LastTurn + 1];
        int[] days = [10, 20, 30, 40];
        int[][,] chosen = new int[games][,];
        List<(int Day, int Level)>[] levels = new List<(int, int)>[games];
        int[] choices = new int[games];
        Parallel.For(0, games, Threads, game =>
        {
            chosen[game] = new int[Skills.Count, stages.Length - 1];
            levels[game] = [];
            Campaign campaign = RandomWorld(game).StartCampaign(_content, (ulong)game, humanStart: null);
            CampaignState state = campaign.State;
            while (state.Winner is null && state.Turn <= LastTurn)
            {
                (int turn, int mover) = (state.Turn, state.ActivePlayer);
                if (mover != Player.Nobody && days.Contains(turn) && campaign.ChampionsOf(mover).FirstOrDefault(squad => squad.Id == state.Players[mover].Lord) is { } lord)
                {
                    levels[game].Add((turn, lord.Level));
                }

                foreach (SkillLearned learned in CampaignAi.PlayTurn(campaign).OfType<SkillLearned>())
                {
                    chosen[game][Skills.Index().First(skill => skill.Item.Id == learned.Skill).Index, Array.FindLastIndex(stages, first => first <= turn)]++;
                    choices[game]++;
                }
            }
        });
        Console.WriteLine($"{games} ordinary games in random worlds between two computer players, up to turn {LastTurn}. Each of them chose {choices.Average() / 2:F1} times.");
        Console.WriteLine("Level of the lords: " + string.Join(", ", days.Select(day => levels.SelectMany(game => game).Where(lord => lord.Day == day).Select(lord => lord.Level).ToArray() is { Length: > 0 } seen
            ? $"{seen.Average():F1} on turn {day}" : $"nobody left on turn {day}")) + ".");
        Console.WriteLine($"{"share of the choices",-22}" + string.Concat(stages.SkipLast(1).Select((first, stage) => $"{$"turn {first}-{stages[stage + 1] - 1}",13}")) + $"{"all",8}");
        for (int skill = 0; skill < Skills.Count; skill++)
        {
            Console.WriteLine($"{Skills[skill].Name,-22}" + string.Concat(Enumerable.Range(0, stages.Length - 1).Select(stage => $"{Share(skill, [stage]),12}%")) + $"{Share(skill, [.. Enumerable.Range(0, stages.Length - 1)]),7}%");
        }

        int Share(int skill, int[] when) => chosen.Sum(game => when.Sum(stage => game[skill, stage])) * 100
            / Math.Max(1, chosen.Sum(game => when.Sum(stage => Enumerable.Range(0, Skills.Count).Sum(any => game[any, stage]))));
    }

    /// <summary>Games in random worlds between two who are equal but for what the champions of one of them learn.</summary>
    private void PrintLearners(string title, IReadOnlyList<(string Name, Handicap Handicap)> rows)
    {
        Console.WriteLine($"{title} {games} games in random worlds for every row, up to turn {LastTurn}.");
        foreach ((string name, Handicap handicap) in rows)
        {
            Result[] results = Play(RandomWorld, handicap, (_, game) => game / 2 % 2);
            int won = results.Index().Count(result => result.Item.Winner == result.Index / 2 % 2);
            int open = results.Count(result => result.Winner is null);
            Console.WriteLine($"{name,-24}{won,4} won,{games - won - open,4} lost,{open,4} open: {won * 100d / Math.Max(1, games - open),5:F1}% of the decided games, ends on turn {Spread(results.Select(result => result.End), "")}");
        }
    }
}
