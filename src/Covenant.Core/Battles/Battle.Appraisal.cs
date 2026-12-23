using Covenant.Core.Balance;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>What captains need to know about squads to choose between them.</content>
public sealed partial class Battle
{
    /// <summary>
    /// Dice for whatever makes one captain different from another. They come from the seed of the battle, so the same battle has the
    /// same captains. They are not the dice of the fight, so nobody strikes or misses because of them.
    /// </summary>
    internal Rng DiceOfCaptain(int side) => Rng.ForPurpose(_seed, "captain", side);

    /// <summary>Damage per second that everybody of a squad together does to another one, after armour. Riders in a charge do more.</summary>
    internal long DamagePerSecond(BattleSquad squad, BattleSquad others, bool shoots) =>
        squad.FigureList.Count(figure => figure.IsAlive && (!shoots || figure.ShotsLeft > 0)) * DamageOfOne(squad, others, shoots);

    /// <summary>Damage per second that everybody of a squad together does to somebody without armour.</summary>
    internal static long HarmOf(BattleSquad squad, bool shoots) => squad.FigureList.Count(figure => figure.IsAlive) * (shoots
        ? (long)squad.RangedAttack * 1000 * squad.Unit.Ranged!.Accuracy / FixedMath.Whole / squad.RangedInterval
        : (long)squad.MeleeAttack * 1000 * squad.Unit.Melee.Accuracy / FixedMath.Whole / squad.MeleeInterval);

    /// <summary>What the fighters of a squad who are left are worth, with the mana that they have. Wounds do not count, because the wounded strike as hard.</summary>
    internal long WorthOfLiving(BattleSquad squad, bool magic = true) =>
        ((long)squad.Worth * squad.FigureList.Count(figure => figure.IsAlive) / squad.Unit.Figures) + (squad.Spells.Count == 0 || !magic ? 0 : Combat.MagicOf(_rules, squad.Unit, squad.Level, squad.Mana));

    /// <summary>
    /// Which squads fight hand to hand, by their index: those who have somebody in reach of their blows, and those whom somebody
    /// else strikes.
    /// </summary>
    internal bool[] InMelee()
    {
        bool[] found = new bool[_squads.Count];
        foreach (BattleFigure figure in _figures)
        {
            if (figure.IsAlive && figure.Victim >= 0 && IsInReach(figure, _figures[figure.Victim]))
            {
                found[_squadOfFigure[figure.Id].Index] = true;
                found[_squadOfFigure[figure.Victim].Index] = true;
            }
        }

        return found;
    }

    private bool IsInReach(BattleFigure figure, BattleFigure victim)
    {
        BattleSquad squad = _squadOfFigure[figure.Id];
        long reach = squad.Unit.Melee.Reach + squad.Unit.Radius + _squadOfFigure[victim.Id].Unit.Radius;
        return figure.Position.SquaredDistanceTo(victim.Position) <= reach * reach;
    }
}
