using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <summary>
/// Picks targets for one side. It only issues orders a player could issue. It does not tell shooters to fight hand to
/// hand yet, and leaves them as the player told them when it takes over.
/// </summary>
public sealed class BattleAi(int side)
{
    private const int ThinkTicks = Battle.TicksPerSecond / 2;

    /// <summary>Fast shooters let nobody come closer than this, and get this much farther away at once.</summary>
    private const int Danger = 4 * BattlePoint.Tile;
    private const int Flight = 7 * BattlePoint.Tile;

    /// <summary>How far a caster walks for a spell.</summary>
    private const int Detour = 3 * BattlePoint.Tile;

    /// <summary>Gold that 100 mana have to be worth.</summary>
    private const int LeastWorth = 90;

    /// <summary>For this long a fight goes on as it is, so what lasts longer is worth no more.</summary>
    private const int TypicalFightMs = 15_000;

    public void Act(Battle battle)
    {
        if (battle.Tick % ThinkTicks != 0)
        {
            return;
        }

        foreach (BattleSquad squad in battle.Squads)
        {
            if (squad.Side != side || !squad.IsActive || squad.Order.Kind == OrderKind.Retreat)
            {
                continue;
            }

            SquadOrder order = Decide(battle, squad);
            if (squad.Order != order)
            {
                battle.Give(new BattleCommand(side, squad.Index, order));
            }
        }
    }

    /// <summary>Plays the rest of a battle with an AI on both sides. Automatic battles are exactly this.</summary>
    public static void PlayOut(Battle battle)
    {
        BattleAi attacker = new(Battle.Attacker);
        BattleAi defender = new(Battle.Defender);
        while (!battle.IsOver)
        {
            attacker.Act(battle);
            defender.Act(battle);
            battle.Step();
        }
    }

    private static SquadOrder Decide(Battle battle, BattleSquad squad)
    {
        if (squad.CastingMs > 0)
        {
            return squad.Order;
        }

        if (BestSpell(battle, squad) is { } spell)
        {
            return spell;
        }

        // Spears can only stop a charge while their squad waits for it.
        if (squad.Unit.Braces && battle.IsCharged(squad))
        {
            return SquadOrder.Guard;
        }

        if (squad.Order.Kind == OrderKind.Move)
        {
            return squad.Order;
        }

        if (Escape(battle, squad) is { } refuge)
        {
            return SquadOrder.MoveTo(refuge);
        }

        int target = BestTarget(battle, squad);
        return target < 0 ? SquadOrder.Guard : SquadOrder.AttackSquad(target);
    }

    /// <summary>The spell that does most for its mana. Null when nothing is worth it, or while the battle is still far away.</summary>
    private static SquadOrder? BestSpell(Battle battle, BattleSquad caster)
    {
        if (caster.Spells.All(spell => spell.Mana > caster.Mana))
        {
            return null;
        }

        BattlePoint centre = caster.Centre;
        (long[] dealt, long[] taken) = Losses(battle);
        long best = LeastWorth;
        SquadOrder? found = null;
        for (int number = 0; number < caster.Spells.Count; number++)
        {
            SpellDef spell = caster.Spells[number];
            long reach = spell.Range + Detour;
            foreach (BattleSquad target in battle.Squads.Where(target => battle.CanCast(caster, number, target.Index)))
            {
                SquadOrder order = SquadOrder.Cast(number, target.Index);
                long worth = centre.SquaredDistanceTo(target.Centre) > reach * reach ? 0
                    : battle.AffectedBy(spell, target).Sum(squad => WorthOf(battle, caster, spell, squad, dealt[squad.Index], taken[squad.Index])) * 100 / spell.Mana;
                worth = caster.Order == order ? worth * 4 / 3 : worth;
                if (worth > best)
                {
                    (best, found) = (worth, order);
                }
            }
        }

        return found;
    }

    /// <summary>What every squad makes others lose at the moment, and what it loses itself, in gold per 1000 seconds.</summary>
    private static (long[] Dealt, long[] Taken) Losses(Battle battle)
    {
        long[] dealt = new long[battle.Squads.Count];
        long[] taken = new long[battle.Squads.Count];
        foreach (BattleFigure figure in battle.Figures)
        {
            long damage = battle.DamagePerSecond(figure);
            if (damage > 0)
            {
                BattleSquad victims = battle.SquadOf(figure.Victim);
                long gold = damage * 1000 * victims.Unit.Price / FullHealth(victims);
                dealt[battle.SquadOf(figure.Id).Index] += gold;
                taken[victims.Index] += gold;
            }
        }

        return (dealt, taken);
    }

    private static long FullHealth(BattleSquad squad) => (long)squad.MaximumHealth * squad.Unit.Figures;

    /// <summary>Gold that the effect of a spell on one squad is worth to its caster. Only what really happens counts.</summary>
    /// <param name="dealt">See <see cref="Losses"/>.</param>
    /// <param name="taken">See <see cref="Losses"/>.</param>
    private static long WorthOf(Battle battle, BattleSquad caster, SpellDef spell, BattleSquad squad, long dealt, long taken)
    {
        long left = squad.Figures.Sum(figure => Math.Max(0, figure.Health));
        long damage = Math.Min(left, Battle.Resisted(battle.StrengthOf(caster, spell.Damage), spell, squad));
        long healing = Math.Min(battle.StrengthOf(caster, spell.Healing), squad.Figures.Sum(figure => figure.IsAlive ? squad.MaximumHealth - figure.Health : 0));
        long worth = (damage + healing) * squad.Unit.Price / FullHealth(squad);
        if (spell.Change is { } change && squad.Changes.All(entry => entry.Spell.Id != spell.Id))
        {
            // A stronger squad makes others lose more, and so does one that strikes faster. A tougher one loses less itself.
            long lasting = Math.Min(Battle.DurationOf(spell, squad), TypicalFightMs);
            long more = dealt * (change.Attack - change.Interval) / FixedMath.Whole * lasting / 1_000_000;
            long less = taken * change.Armour / Math.Max(50, 100 + squad.Armour + change.Armour) * lasting / 1_000_000;
            long most = left * squad.Unit.Price / FullHealth(squad);
            worth += (spell.Target == SpellTarget.Friend ? 1 : -1) * (more + Math.Clamp(less, -most, most));
        }

        return worth;
    }

    /// <summary>
    /// Where shooters go when someone slower comes too close: the open side of the field from which they can
    /// shoot again. Null when there is no need, or no room. Shooters whom the player told to fight hand to hand
    /// have no need.
    /// </summary>
    private static BattlePoint? Escape(Battle battle, BattleSquad squad)
    {
        if (!squad.HasShotsLeft || squad.FightsHandToHand)
        {
            return null;
        }

        BattlePoint centre = squad.Centre;
        List<BattleSquad> enemies = [.. battle.Squads.Where(enemy => enemy.Side != squad.Side && enemy.IsActive)];
        BattleSquad nearest = enemies.MinBy(enemy => centre.SquaredDistanceTo(enemy.Centre))!;
        bool canBeCaught = nearest.Unit.Speed * 5 / 4 > squad.Unit.Speed;
        if (canBeCaught || centre.SquaredDistanceTo(nearest.Centre) > (long)Danger * Danger)
        {
            return null;
        }

        BattlePoint refuge = Torus.Directions
            .Select(direction => battle.Arena.Clamp(new BattlePoint(centre.X + (direction.X * Flight), centre.Y + (direction.Y * Flight))))
            .MaxBy(Distance);
        return Distance(refuge) > 4L * Danger * Danger ? refuge : null;

        long Distance(BattlePoint point) => enemies.Min(enemy => point.SquaredDistanceTo(enemy.Centre));
    }

    /// <summary>Near enemies first, with a pull towards favourable fights and the current target.</summary>
    private static int BestTarget(Battle battle, BattleSquad squad)
    {
        BattlePoint centre = squad.Centre;
        long best = long.MaxValue;
        int found = -1;
        foreach (BattleSquad enemy in battle.Squads)
        {
            if (enemy.Side == squad.Side || !enemy.IsActive)
            {
                continue;
            }

            long score = FixedMath.Sqrt(centre.SquaredDistanceTo(enemy.Centre));
            score = squad.Unit.StrongAgainst.Contains(enemy.Unit.Role) ? score * 2 / 3 : score;
            score = squad.Unit.Charge is not null && enemy.Unit.Braces ? score * 2 : score;
            score = squad.Order == SquadOrder.AttackSquad(enemy.Index) ? score * 3 / 4 : score;
            if (score < best)
            {
                best = score;
                found = enemy.Index;
            }
        }

        return found;
    }
}
