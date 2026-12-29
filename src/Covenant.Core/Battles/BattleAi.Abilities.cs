using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// When captains use the abilities of champions. Each one is there once, so they wait until it is worth something. They weigh what
/// an ability changes, whom a swing would hit and whom somebody could reach out of hiding, but not that blows have more force or
/// that nobody is thrown.
/// </content>
public sealed partial class BattleAi
{
    /// <summary>
    /// An ability has to be worth this share of what it is worth on average, in percent. A small or a hurt army never gets a better
    /// moment, and whoever waits for one gets nothing in the end. In large armies nothing is lost by it.
    /// </summary>
    private const int LeastShare = 50;

    /// <summary>Whoever hides has to be there after this share of the time, because the way is never straight.</summary>
    private const int TimeToArrive = 7500;

    /// <summary>
    /// Lets a champion use the ability that is worth most now, if one of them is worth it. The order stays, but whoever hides gets a
    /// victim.
    /// </summary>
    /// <param name="victims">Whom they may go for out of hiding. Without any they do not hide.</param>
    /// <param name="isForOthers">Whether they only do what helps others as well, because they do not fight on themselves.</param>
    /// <returns>Whom they go for out of hiding, or null.</returns>
    private static BattleSquad? UseAbility(Battle battle, BattleSquad squad, IReadOnlyList<BattleSquad> victims, bool isForOthers = false)
    {
        if (!squad.CastsAlone || !Enumerable.Range(0, squad.Abilities.Count).Any(ability => battle.HurdleFor(squad, ability) == AbilityHurdle.None))
        {
            return null;
        }

        (long[] dealt, long[] taken) = Losses(battle, squad.Side);
        long best = LeastShare;
        int found = -1;
        BattleSquad? victim = null;
        for (int number = 0; number < squad.Abilities.Count; number++)
        {
            AbilityDef ability = squad.Abilities[number];
            if ((isForOthers && ability.Radius == 0) || battle.HurdleFor(squad, number) != AbilityHurdle.None)
            {
                continue;
            }

            // Out of hiding nobody casts, and a mage who strikes with a staff does less than with the spells that are left.
            if (ability.Hide is not null && squad.Spells.Any(spell => spell.Mana <= squad.Mana))
            {
                continue;
            }

            (BattleSquad? prey, long gold) = ability.Hide is { } hide ? BestVictim(battle, squad, victims, hide, ability.DurationMs) : (null, 0);
            gold += ability.Change is { } change
                ? battle.ReachedBy(squad, ability).Where(helped => !helped.VoiceList.Exists(voice => voice.Ability.Id == ability.Id))
                    .Sum(helped => WorthOfChange(battle, helped, change, ability.DurationMs, dealt[helped.Index], taken[helped.Index]))
                : 0;
            gold += ability.Sweep is { } sweep
                ? dealt[squad.Index] * battle.WouldHitBeside(squad, sweep) / Math.Max(1, squad.Figures.Count(figure => figure.IsAlive))
                    * sweep.Share / FixedMath.Whole * Math.Min(ability.DurationMs, TypicalFightMs) / 1_000_000
                : 0;
            long worth = ability.Hide is not null && prey is null ? 0 : gold * 100 / Math.Max(1, ability.Worth);
            if (worth > best)
            {
                (best, found, victim) = (worth, number, prey);
            }
        }

        return found >= 0 && battle.Give(new AbilityCall(squad.Side, squad.Index, found)) ? victim : null;
    }

    /// <summary>
    /// What somebody does who hides or has just struck out of hiding: they go for one enemy until that one is gone. Null for everybody
    /// else, and for whoever finds nobody.
    /// </summary>
    /// <param name="chosen">Whom they have hidden for just now, or null.</param>
    private static SquadOrder? Ambush(Battle battle, BattleSquad squad, BattleSquad? chosen)
    {
        if (chosen is not null)
        {
            return SquadOrder.AttackSquad(chosen.Index);
        }

        if (!squad.IsHidden && squad.StrikesHardMs == 0)
        {
            return null;
        }

        if (squad.Order.Kind == OrderKind.Attack && battle.Squads[squad.Order.TargetSquad] is { IsActive: true } target && Battle.CanSee(squad.Side, target))
        {
            return squad.Order;
        }

        return squad.IsHidden && squad.Hiding is { } hide && BestVictim(battle, squad, battle.Squads, hide, squad.HiddenMs).Victim is { } next ? SquadOrder.AttackSquad(next.Index) : null;
    }

    /// <summary>
    /// Whom the hard blows out of hiding hurt most, in gold, of all whom somebody can reach in time. Champions and shooters are dear
    /// and soft, so it is mostly them.
    /// </summary>
    private static (BattleSquad? Victim, long Gold) BestVictim(Battle battle, BattleSquad squad, IReadOnlyList<BattleSquad> victims, HideDef hide, int durationMs)
    {
        BattlePoint centre = squad.Centre;
        long far = (long)squad.Speed * durationMs / 1000 * TimeToArrive / FixedMath.Whole;
        int blows = 1 + (Math.Max(0, hide.StrikesHardMs - 1) / squad.MeleeInterval);
        BattleSquad? found = null;
        long best = 0;
        foreach (BattleSquad victim in victims)
        {
            if (victim.Side == squad.Side || !IsFighting(victim) || !Battle.CanSee(squad.Side, victim))
            {
                continue;
            }

            long way = FixedMath.Sqrt(centre.SquaredDistanceTo(victim.Centre)) - squad.Unit.Melee.Reach - squad.Unit.Radius - victim.Unit.Radius;
            long harm = blows * squad.Figures.Count(figure => figure.IsAlive) * battle.HardBlowOf(squad, victim);
            long gold = Math.Min(harm, victim.Figures.Sum(figure => (long)Math.Max(0, figure.Health))) * victim.Unit.Price / FullHealth(victim);
            if (way <= far && gold > best)
            {
                (found, best) = (victim, gold);
            }
        }

        return (found, best);
    }
}
