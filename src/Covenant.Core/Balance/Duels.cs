using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <param name="Margin">
/// Average share of health kept by the winner, in basis points: positive when the first army wins.
/// Win rate alone hides by how much, because small edges already win almost always.
/// </param>
/// <param name="Casts">How often the casters of the first army cast each spell, by its id, in all battles together.</param>
public sealed record DuelResult(int Wins, int Losses, int Draws, int Margin, int AverageTicks, IReadOnlyDictionary<string, int> Casts);

/// <summary>Plays the same match-up many times, half of them with the sides swapped. Unless told otherwise, half of them on each kind of field.</summary>
public static class Duels
{
    /// <param name="spells">What the casters of the first side know, with all their mana. Those of the second side know nothing.</param>
    public static DuelResult Play(
        GameRules rules, IReadOnlyList<UnitDef> first, IReadOnlyList<UnitDef> second, int battles, ulong seed, IReadOnlyList<SpellDef>? spells = null, FieldLayout? layout = null) =>
        Play(rules, Setups(first, spells), Setups(second), battles, seed, layout);

    /// <summary>The same for squads that differ in more than what they are.</summary>
    /// <param name="gap">See <see cref="Arena.Gap"/>.</param>
    /// <param name="watch">Is told everything that happens, with the tick in which it does.</param>
    /// <param name="slots">See <see cref="Battle.Slots"/>. Null for the open, where everybody fights at once.</param>
    public static DuelResult Play(
        GameRules rules, IReadOnlyList<SquadSetup> ours, IReadOnlyList<SquadSetup> theirs, int battles, ulong seed, FieldLayout? layout = null, int gap = Formation.UsualGap,
        Action<int, BattleEvent>? watch = null, int? slots = null)
    {
        int wins = 0;
        int losses = 0;
        long margin = 0;
        long ticks = 0;
        Dictionary<string, int> casts = [];
        for (int number = 0; number < battles; number++)
        {
            bool isSwapped = number % 2 == 1;
            int side = isSwapped ? Battle.Defender : Battle.Attacker;

            // Each pair of swapped battles shares a field and dice.
            Arena arena = ArenaFactory.Create(
                Rng.ForPurpose(seed, "arena", number / 2), slots ?? Math.Max(ours.Count, theirs.Count), layout ?? (number / 2 % 2 == 0 ? FieldLayout.Sides : FieldLayout.Corners), gap);
            Rng dice = Rng.ForPurpose(seed, "battle", number / 2);
            Battle battle = new(rules, arena, isSwapped ? theirs : ours, isSwapped ? ours : theirs, dice, slots);
            BattleAi.PlayOut(battle, happened =>
            {
                if (happened is SpellCast cast)
                {
                    casts[cast.Spell.Id] = casts.GetValueOrDefault(cast.Spell.Id) + 1;
                }

                watch?.Invoke(battle.Tick, happened);
            });
            int kept = HealthShare(battle, side);
            int lost = HealthShare(battle, 1 - side);
            margin += kept - lost;
            ticks += battle.Tick;
            wins += battle.Outcome != BattleOutcome.Stalemate && kept > 0 && lost == 0 ? 1 : 0;
            losses += battle.Outcome != BattleOutcome.Stalemate && lost > 0 && kept == 0 ? 1 : 0;
        }

        return new DuelResult(wins, losses, battles - wins - losses, (int)(margin / battles), (int)(ticks / battles), casts);
    }

    /// <summary>
    /// Healthy squads of level 1 who fight for nobody, so they resist only what their race does by nature. Whoever carries the
    /// elements of a faith in them strikes with those of one that nobody here resists. Otherwise a report would find them too weak.
    /// </summary>
    /// <param name="changesOf">What is different about each of them, see <see cref="GameContent.ChangesOf"/>.</param>
    public static List<SquadSetup> Setups(
        IReadOnlyList<UnitDef> units, IReadOnlyList<SpellDef>? spells = null, Func<UnitDef, IReadOnlyList<SquadChange>>? changesOf = null) =>
        [.. units.Select((unit, index) => new SquadSetup(
            index, unit, 1, [.. Enumerable.Repeat(unit.Health, unit.Figures)], unit.Mana, unit.Mana > 0 ? spells : null, changesOf?.Invoke(unit), unit.Resistance, Magic: OfNoFaith(unit)))];

    /// <summary>Every faith has two elements, or one of them twice.</summary>
    private static StrikingMagic? OfNoFaith(UnitDef unit)
    {
        if (unit.Gift is not { Attack: > 0 } gift)
        {
            return null;
        }

        Dictionary<string, int> magic = new() { [string.Empty] = 2 * gift.Attack };
        return new StrikingMagic(magic, magic);
    }

    private static int HealthShare(Battle battle, int side)
    {
        long left = 0;
        long full = 0;
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side))
        {
            left += squad.Figures.Sum(figure => Math.Max(0, figure.Health));
            full += (long)squad.MaximumHealth * squad.Figures.Count;
        }

        return FixedMath.MulDiv(left, FixedMath.Whole, full);
    }
}
