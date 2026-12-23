using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>For whoever works on the captains: why squads change their target, and which units the captains lead well.</summary>
internal static class CaptainProbe
{
    public static void Print(GameContent content, IReadOnlyList<UnitDef> troops, UnitDef champion, int battles)
    {
        Dictionary<string, int> why = [];
        long ticks = 0;
        Dictionary<string, List<int>> margins = [];
        foreach (int size in (int[])[3, 8])
        {
            why.Clear();
            margins.Clear();
            ticks = 0;
            for (int number = 0; number < battles; number++)
            {
                Rng rng = Rng.ForPurpose(9, "why", (size * 100_000) + (number / 2));
                UnitDef[] one = [champion, .. Enumerable.Range(1, size - 1).Select(_ => troops[rng.Next(troops.Count)])];
                int side = number % 2;
                Battle battle = new Encounter(content.Rules, Duels.Setups(one), Duels.Setups(one)).Begin(1, number / 2);
                BattleAi ours = new(side);
                BattleAi theirs = CaptainReport.Former(1 - side);
                int[] was = [.. battle.Squads.Select(_ => -1)];
                int[] before = [.. was];
                int[] since = new int[was.Length];
                while (!battle.IsOver)
                {
                    if (side == 0)
                    {
                        ours.Act(battle);
                        theirs.Act(battle);
                    }
                    else
                    {
                        theirs.Act(battle);
                        ours.Act(battle);
                    }

                    foreach (BattleSquad squad in battle.Squads.Where(squad => squad.IsActive && squad.Side == side))
                    {
                        ticks++;
                        if (squad.Order.Kind != OrderKind.Attack || squad.Order.TargetSquad == was[squad.Index])
                        {
                            continue;
                        }

                        if (was[squad.Index] >= 0 && battle.Squads[was[squad.Index]].IsActive)
                        {
                            BattleSquad old = battle.Squads[was[squad.Index]];
                            BattleSquad next = battle.Squads[squad.Order.TargetSquad];
                            bool shoots = squad.HasShotsLeft && !squad.FightsHandToHand;
                            bool fights = squad.Figures.Any(figure => figure.IsAlive && figure.Victim >= 0);
                            string key = $"{(shoots ? "shooters" : squad.Unit.Role == UnitRole.Cavalry ? "riders" : "foot")}{(fights ? " fighting" : " walking")}"
                                + $", from {Kind(squad, old)} to {Kind(squad, next)}{(before[squad.Index] == next.Index ? ", back" : "")}{(battle.Tick - since[squad.Index] < 40 ? ", at once" : "")}";
                            why[key] = why.GetValueOrDefault(key) + 1;
                        }

                        (before[squad.Index], was[squad.Index], since[squad.Index]) = (was[squad.Index], squad.Order.TargetSquad, battle.Tick);
                    }

                    battle.Step();
                }

                int margin = battle.HasLost(1 - side) ? 100 : battle.HasLost(side) ? -100 : 0;
                foreach (string unit in one.Skip(1).Select(unit => unit.Glyph).Distinct())
                {
                    margins.TryAdd(unit, []);
                    margins[unit].Add(margin);
                }
            }

            Console.WriteLine($"{size} squads: {why.Values.Sum() * 60.0 * Battle.TicksPerSecond / ticks:F1} changes in a minute");
            foreach ((string key, int count) in why.OrderByDescending(entry => entry.Value).Take(24))
            {
                Console.WriteLine($"{100.0 * count / why.Values.Sum(),6:F1}% {key}");
            }

            Console.WriteLine("Won with: " + string.Join(", ", margins.OrderBy(entry => entry.Key).Select(entry => $"{entry.Key} {50 + (entry.Value.Average() / 2):F0}% of {entry.Value.Count}")));
        }
    }

    private static string Kind(BattleSquad squad, BattleSquad enemy)
    {
        long left = enemy.Figures.Sum(figure => (long)Math.Max(0, figure.Health)) * 100 / ((long)enemy.MaximumHealth * enemy.Unit.Figures);
        return (enemy.HasShotsLeft && !enemy.FightsHandToHand ? "shooters" : enemy.Unit.Role == UnitRole.Cavalry ? "riders" : enemy.Unit.Role == UnitRole.Champion ? "champion" : "foot")
            + (squad.Unit.Speed * 5 / 4 < enemy.Unit.Speed ? "*" : "") + (left < 25 ? " (weak)" : "");
    }
}
