using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>What all the mana of a caster is worth, in gold.</summary>
/// <param name="Error">With other dice the gold would be different by about this much, more in one case of three.</param>
/// <param name="Casts">How often each spell was cast in all battles together, by its id.</param>
public sealed record ManaWorth(int Gold, int Error, IReadOnlyDictionary<string, int> Casts);

/// <summary>What the abilities of a champion are worth, in gold.</summary>
/// <param name="Error">With other dice the gold would be different by about this much, more in one case of three.</param>
/// <param name="Used">In how many of 100 battles the champion used one of them.</param>
/// <param name="Reached">How many squads it helped each time, in tenths.</param>
/// <param name="Second">After how long, on average.</param>
public sealed record AbilityWorth(int Gold, int Error, int Used, int Reached, int Second);

/// <summary>
/// Measures what a unit is worth in mixed armies. Two armies of the same price fight each other. Two thirds of
/// their squads are the same. The rest is the unit in question on one side, and any others on the other side.
/// </summary>
public static class Appraiser
{
    /// <summary>Gold for the squads in which the two armies differ.</summary>
    private const int Stake = 450;

    /// <summary>Margin of an army whose figures are all 10% better, in basis points. It tells what a margin means in gold.</summary>
    public static int EdgeOfTenPercent(GameRules rules, IReadOnlyList<UnitDef> troops, int battles, ulong seed)
    {
        long margin = 0;
        for (int number = 0; number < battles / 2; number++)
        {
            List<UnitDef> army = Draw(troops, 3 * Stake, Rng.ForPurpose(seed, "edge", number));
            margin += Duels.Play(rules, [.. army.Select(Better)], army, 2, seed + (ulong)number).Margin;
        }

        return (int)(margin / (battles / 2));
    }

    /// <summary>The price at which a unit would be neither too cheap nor too expensive.</summary>
    /// <param name="edge">See <see cref="EdgeOfTenPercent"/>.</param>
    /// <param name="changes">What is different about it, but not about the others, like better weapons. It costs nothing here.</param>
    public static int WorthOf(GameRules rules, UnitDef unit, IReadOnlyList<UnitDef> troops, int battles, int edge, ulong seed, IReadOnlyList<SquadChange>? changes = null)
    {
        List<UnitDef> others = [.. troops.Where(other => other.Id != unit.Id)];
        int squads = Math.Max(1, (Stake + (unit.Price / 2)) / unit.Price);
        int stake = squads * unit.Price;
        long margin = 0;
        for (int number = 0; number < battles / 2; number++)
        {
            Rng rng = Rng.ForPurpose(seed, unit.Id, number);
            List<UnitDef> common = Draw(others, 2 * stake, rng);
            List<UnitDef> replaced = Draw(others, stake, rng);
            List<SquadSetup> ours = Duels.Setups([.. common, .. Enumerable.Repeat(unit, squads)], changesOf: changes is null ? null : other => other == unit ? changes : []);
            margin += Duels.Play(rules, ours, Duels.Setups([.. common, .. replaced]), 2, seed + (ulong)number).Margin;
        }

        // A third of the army makes the whole difference, so the unit is off by three times as much.
        margin /= battles / 2;
        return unit.Price + (int)(unit.Price * margin * 3 / (10L * Math.Max(1, edge)));
    }

    /// <summary>
    /// Gold that all the mana of a caster is worth if these are the spells they know. Two equal armies fight each other,
    /// and only one of the two casters knows anything.
    /// </summary>
    /// <param name="edge">See <see cref="EdgeOfTenPercent"/>.</param>
    public static ManaWorth WorthOfMana(
        GameRules rules, UnitDef caster, IReadOnlyList<SpellDef> spells, IReadOnlyList<UnitDef> troops, int battles, int edge, ulong seed)
    {
        int pairs = battles / 2;
        long margin = 0;
        long squares = 0;
        Dictionary<string, int> casts = [];
        for (int number = 0; number < pairs; number++)
        {
            List<UnitDef> army = [caster, .. Draw(troops, 2 * Stake, Rng.ForPurpose(seed, "mana", number))];
            DuelResult result = Duels.Play(rules, army, army, 2, seed + (ulong)number, spells);
            margin += result.Margin;
            squares += (long)result.Margin * result.Margin;
            foreach ((string spell, int times) in result.Casts)
            {
                casts[spell] = casts.GetValueOrDefault(spell) + times;
            }
        }

        margin /= pairs;
        long error = FixedMath.Sqrt(Math.Max(0, (squares / pairs) - (margin * margin)) / pairs);
        return new ManaWorth(InGold(margin), InGold(error), casts);

        int InGold(long basisPoints) => (int)(((2 * Stake) + caster.Price) * basisPoints / (10L * Math.Max(1, edge)));
    }

    /// <summary>
    /// Gold that abilities are worth to a champion in a battle. Two equal armies fight each other, both led by captains, and only one
    /// of the two champions can do anything but fight. Nobody casts.
    /// </summary>
    /// <param name="edge">See <see cref="EdgeOfTenPercent"/>.</param>
    public static AbilityWorth WorthOfAbilities(
        GameRules rules, UnitDef champion, IReadOnlyList<AbilityDef> abilities, IReadOnlyList<UnitDef> troops, int battles, int edge, ulong seed)
    {
        int pairs = battles / 2;
        long margin = 0;
        long squares = 0;
        long uses = 0;
        long reached = 0;
        long ticks = 0;
        for (int number = 0; number < pairs; number++)
        {
            List<SquadSetup> theirs = Duels.Setups([champion with { Mana = 0 }, .. Draw(troops, 2 * Stake, Rng.ForPurpose(seed, "ability", number))]);
            List<SquadSetup> ours = [theirs[0] with { Abilities = abilities }, .. theirs.Skip(1)];
            DuelResult result = Duels.Play(rules, ours, theirs, 2, seed + (ulong)number, watch: (tick, happened) =>
            {
                if (happened is AbilityUsed used)
                {
                    (uses, reached, ticks) = (uses + 1, reached + used.Reached, ticks + tick);
                }
            });
            margin += result.Margin;
            squares += (long)result.Margin * result.Margin;
        }

        margin /= pairs;
        long error = FixedMath.Sqrt(Math.Max(0, (squares / pairs) - (margin * margin)) / pairs);
        return new AbilityWorth(
            InGold(margin), InGold(error), (int)(uses * 100 / (2 * pairs)), (int)(reached * 10 / Math.Max(1, uses)), (int)(ticks / Math.Max(1, uses) / Battle.TicksPerSecond));

        int InGold(long basisPoints) => (int)(((2 * Stake) + champion.Price) * basisPoints / (10L * Math.Max(1, edge)));
    }

    /// <summary>
    /// Gold that something is worth in a battle that one of two armies has and the other has not. Otherwise both are the same. What a margin
    /// means in gold tell the same armies when all figures of one of them are 10% better.
    /// </summary>
    /// <param name="armyOf">The squads for a pair of battles, with it or without it.</param>
    /// <returns>The gold, and by about how much it would be different with other dice, more in one case of three.</returns>
    public static (int Gold, int Error) WorthOfDifference(GameRules rules, Func<int, bool, IReadOnlyList<SquadSetup>> armyOf, int battles, ulong seed)
    {
        int pairs = battles / 2;
        long margin = 0;
        long squares = 0;
        long edge = 0;
        long price = 0;
        for (int number = 0; number < pairs; number++)
        {
            IReadOnlyList<SquadSetup> without = armyOf(number, false);
            long lead = Duels.Play(rules, armyOf(number, true), without, 2, seed + (ulong)number).Margin;
            margin += lead;
            squares += lead * lead;
            edge += Duels.Play(rules, [.. without.Select(Better)], without, 2, seed + (ulong)number).Margin;
            price += without.Sum(squad => (long)Combat.WorthOf(rules, squad.Unit, squad.Level));
        }

        margin /= pairs;
        long error = FixedMath.Sqrt(Math.Max(0, (squares / pairs) - (margin * margin)) / pairs);
        return (InGold(margin), InGold(error));

        int InGold(long basisPoints) => (int)(price * basisPoints / (10L * Math.Max(1, edge)));
    }

    /// <summary>
    /// How much better the army of a people is than one of the same types of troops as they are in the unit files. It is in
    /// basis points: 1000 is as much as an army whose figures are all 10% better. Every squad is of one of the races that the
    /// people have picked.
    /// </summary>
    /// <param name="types">The conventional types to choose from, in the version of the race without traits.</param>
    /// <param name="edge">See <see cref="EdgeOfTenPercent"/>.</param>
    /// <param name="kit">What every squad has found, or null for the usual things.</param>
    /// <param name="caster">Who comes along on both sides and casts, without anything found. Null for nobody.</param>
    /// <param name="spells">What both casters know. Null for nothing.</param>
    public static int LeadOf(
        GameContent content, FactionDef people, IReadOnlyList<UnitDef> types, int battles, int edge, ulong seed, Kit? kit = null, UnitDef? caster = null, IReadOnlyList<SpellDef>? spells = null)
    {
        long margin = 0;
        for (int number = 0; number < battles / 2; number++)
        {
            Rng rng = Rng.ForPurpose(seed, "people", number);
            List<UnitDef> army = Draw(types, 3 * Stake, rng);
            IReadOnlyList<UnitDef> versions = [.. army.Select(type => content.VersionOf(people.Races[rng.Next(people.Races.Count)], type.Id, people))];
            UnitDef[] casters = caster is null ? [] : [caster];
            List<SquadSetup> squads = [.. Duels.Setups([.. versions, .. casters], spells, ChangesOf).Select(squad => squad.Unit == caster ? squad : squad with
            {
                Magic = content.MagicOf(people, squad.Unit, kit),
                Resistance = content.EnchantmentOf(squad.Unit, kit).Resistance > 0 ? content.ResistanceOf(people, squad.Unit, kit) : squad.Resistance,
            })];
            margin += Duels.Play(content.Rules, squads, Duels.Setups([.. army, .. casters], spells), 2, seed + (ulong)number).Margin;
        }

        return (int)(1000 * margin / (battles / 2) / Math.Max(1, edge));

        IReadOnlyList<SquadChange> ChangesOf(UnitDef unit) => unit == caster ? [] : [.. content.ChangesOf(people, unit), .. content.KitChangesOf(unit, people, kit is null ? null : content.Fit(kit, unit))];
    }

    /// <summary>
    /// What <see cref="LeadOf"/> says about an army whose figures all have as much more health and do as much more damage, in the
    /// same battles. A small edge already wins most battles, so the margin grows ever more slowly, and only an army that is
    /// 10% better leads by just that much. Anything else has to be compared with this.
    /// </summary>
    /// <param name="share">How much better they are, in basis points.</param>
    /// <param name="edge">See <see cref="EdgeOfTenPercent"/>.</param>
    public static int LeadOfBetter(GameRules rules, IReadOnlyList<UnitDef> types, int share, int battles, int edge, ulong seed)
    {
        long margin = 0;
        for (int number = 0; number < battles / 2; number++)
        {
            List<UnitDef> army = Draw(types, 3 * Stake, Rng.ForPurpose(seed, "people", number));
            margin += Duels.Play(rules, [.. army.Select(unit => Change(unit, value => value + FixedMath.ApplyBasisPoints(value, share)))], army, 2, seed + (ulong)number).Margin;
        }

        return (int)(1000 * margin / (battles / 2) / Math.Max(1, edge));
    }

    /// <summary>Margin of one unit over another, with two to eight squads on each side, so many that the prices come closest.</summary>
    public static int MarginAtEqualPrice(GameRules rules, UnitDef unit, UnitDef other, int battles, ulong seed)
    {
        (int squads, int others) = (
            from first in Enumerable.Range(2, 7)
            from second in Enumerable.Range(2, 7)
            let difference = Math.Abs((first * unit.Price) - (second * other.Price)) * 100 / (first * unit.Price)
            orderby difference, Math.Abs(first + second - 8)
            select (first, second)).First();
        return Duels.Play(rules, [.. Enumerable.Repeat(unit, squads)], [.. Enumerable.Repeat(other, others)], battles, seed).Margin;
    }

    /// <summary>A unit that is at level 1 what this one is at another level.</summary>
    public static UnitDef AtLevel(GameRules rules, UnitDef unit, int level) => Change(unit, value => Combat.AtLevel(rules, unit, value, level));

    /// <summary>How many basic squads at once a single squad of some level is as strong as, in hundredths.</summary>
    /// <param name="most">More of them than this are never tried.</param>
    /// <param name="changes">What is different about the single squad, like the skills of a champion.</param>
    public static int SquadsMatchedBy(GameRules rules, UnitDef unit, int level, UnitDef basic, int most, int battles, ulong seed, IReadOnlyList<SquadChange>? changes = null)
    {
        List<SquadSetup> veteran = Duels.Setups([AtLevel(rules, unit, level)], changesOf: _ => changes ?? []);
        int before = FixedMath.Whole;
        for (int squads = 1; squads <= most; squads++)
        {
            int margin = Duels.Play(rules, veteran, Duels.Setups([.. Enumerable.Repeat(basic, squads)]), battles, seed).Margin;
            if (margin < 0)
            {
                return (100 * (squads - 1)) + (100 * before / (before - margin));
            }

            before = margin;
        }

        return 100 * most;
    }

    /// <summary>Random squads for an amount of gold. They come as close to it as the prices allow.</summary>
    public static List<UnitDef> Draw(IReadOnlyList<UnitDef> units, int gold, Rng rng)
    {
        for (int tolerance = gold / 50; ; tolerance++)
        {
            List<UnitDef> squads = [];
            int left = gold;
            while (left > tolerance)
            {
                squads.Add(units[rng.Next(units.Count)]);
                left -= squads[^1].Price;
            }

            if (left >= -tolerance)
            {
                return squads;
            }
        }
    }

    private static UnitDef Better(UnitDef unit) => Change(unit, value => value * 11 / 10);

    private static SquadSetup Better(SquadSetup squad) => squad with { Unit = Better(squad.Unit), FigureHealth = [.. squad.FigureHealth.Select(health => health * 11 / 10)] };

    /// <summary>A unit that is worth what this one would be if it cost something else: as much more health and damage as gold, or as much less.</summary>
    public static UnitDef For(UnitDef unit, int price) => Change(unit, value => FixedMath.MulDiv(value, price, unit.Price)) with { Price = price };

    /// <summary>The same unit with other health and other damage.</summary>
    private static UnitDef Change(UnitDef unit, Func<int, int> change) => unit with
    {
        Health = change(unit.Health),
        Melee = unit.Melee with { Attack = change(unit.Melee.Attack) },
        Ranged = unit.Ranged is { } ranged ? ranged with { Attack = change(ranged.Attack) } : null,
        Charge = unit.Charge is { } charge ? charge with { Impact = change(charge.Impact) } : null,
        Crash = unit.Crash is { } crash ? crash with { Impact = change(crash.Impact) } : null,
        Breath = unit.Breath is { } breath ? breath with { Damage = change(breath.Damage) } : null,
    };
}
