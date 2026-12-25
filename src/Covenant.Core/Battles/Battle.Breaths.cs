using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// Creatures that breathe fire, or something else that hurts, at those in front of them. They do it by themselves, as they swing and
/// break out, whenever enough enemies stand there. Nothing here happens in a battle without a <see cref="BreathDef"/>.
/// </content>
public sealed partial class Battle
{
    /// <summary>After it has found no good direction it does not look again for so long.</summary>
    private const int LookAgainMs = 500;

    /// <summary>"In front" is the direction of its enemy and so many steps of <see cref="Turns"/> to either side.</summary>
    private const int TurnsOfBreath = 2;

    /// <summary>A friend in the way counts against so many enemies.</summary>
    private const int FriendCounts = 2;

    /// <summary>Whether a creature draws breath or breathes. The dead and those who only wait for the next breath do not.</summary>
    public static bool IsBreathing(BattleFigure figure) => figure is { IsAlive: true, Breath: { IsDrawing: true } or { IsBurning: true } };

    /// <summary>
    /// Whether somebody would be in the breath of a figure, in the direction in which it breathes or will in a moment. It does not ask
    /// whether it does.
    /// </summary>
    /// <param name="radius">Half of how wide their body is. With 0 it is about a point of the ground.</param>
    public bool IsInBreath(BattleFigure figure, BattlePoint at, int radius) =>
        _squadOfFigure[figure.Id].Unit is { Breath: { } def } unit && IsInBreath(figure.Position, figure.Heading, unit.Radius, def, at, radius);

    /// <summary>Whether a body touches the strip, which begins at the edge of the creature and ends at rocks.</summary>
    private bool IsInBreath(BattlePoint from, (int X, int Y) way, int ownRadius, BreathDef def, BattlePoint at, int radius)
    {
        (long along, long across) = Along(from, at, way);
        return along >= Math.Max(1, ownRadius - radius) && along <= ownRadius + def.Range + radius && 2 * Math.Abs(across) <= def.Width + (2 * radius) && Arena.IsClearLine(from, at);
    }

    /// <summary>Goes on with a breath, or begins one if it is time.</summary>
    /// <param name="isInterrupted">Whether something has thrown it off its feet, which ends the breath.</param>
    /// <returns>Where the figure is after this tick. Null while it does something else.</returns>
    private BattlePoint? Breathe(BattleSquad squad, BattleFigure figure, int quarry, bool isInterrupted, BattlePoint[] before)
    {
        if (figure.Breath is not { } breath || squad.Unit.Breath is not { } def)
        {
            return null;
        }

        // Whoever advances is not on the way in this sense: they stop for whomever they meet, and a breath is a part of the fight.
        bool isSent = squad.Order.Kind is OrderKind.Move or OrderKind.Retreat && !figure.HasArrived;
        if (isInterrupted || isSent)
        {
            if (IsBreathing(figure))
            {
                EndBreath(breath, def);
            }

            return null;
        }

        if (!IsBreathing(figure) && !BeginsBreath(squad, figure, breath, def, quarry, before))
        {
            return null;
        }

        figure.StandingMs = 0;
        if (breath.IsDrawing)
        {
            breath.WindUpMs = Math.Max(0, breath.WindUpMs - TickMs);
        }
        else
        {
            Burn(squad, figure, breath, def, before);
        }

        return Fly(figure, before[figure.Id]);
    }

    /// <summary>However it ends, the pause comes afterwards.</summary>
    private static void EndBreath(BattleBreath breath, BreathDef def)
    {
        (breath.WindUpMs, breath.LastsMs, breath.PauseMs) = (0, 0, def.PauseMs);
        breath.Burnt.Clear();
    }

    private bool BeginsBreath(BattleSquad squad, BattleFigure figure, BattleBreath breath, BreathDef def, int quarry, BattlePoint[] before)
    {
        if (breath.PauseMs > 0 || squad.Order.Kind == OrderKind.Cast)
        {
            return false;
        }

        if (WayOfBreath(squad, figure, def, quarry, before) is not { } way)
        {
            breath.PauseMs = LookAgainMs;
            return false;
        }

        (breath.WindUpMs, breath.LastsMs) = (def.WindUpMs, def.LastsMs);

        // It draws back as for a blow. If its last one was only a moment ago, it wins no time for the next one either.
        figure.Cooldown = Math.Max(figure.Cooldown, def.WindUpMs);
        figure.Heading = way;
        _events.Add(new BreathDrawn(figure.Id));
        return true;
    }

    /// <summary>
    /// The direction in which a breath meets the most enemies, or null if there are not enough in any. The middle one leads to the squad
    /// that it goes for, if that is in reach, and otherwise to the closest enemy.
    /// </summary>
    private (int X, int Y)? WayOfBreath(BattleSquad squad, BattleFigure figure, BreathDef def, int quarry, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        int closest = ClosestVictim(squad, figure, quarry, def.Range, quarryOnly: false, before);
        if (closest < 0 || before[closest] == from)
        {
            return null;
        }

        (int X, int Y) ahead = WayTo(from, before[closest]);
        List<int> close = CloseToBreath(squad, figure, def, before);
        int needed = Math.Max(1, Math.Min(def.Enemies, _squads.Where(others => others.Side != squad.Side && others.IsActive && !others.IsHidden)
            .Sum(others => others.FigureList.Count(other => other.IsAlive))));
        (int best, (int X, int Y)? found) = (needed - 1, null);
        for (int number = 0; number <= 2 * TurnsOfBreath; number++)
        {
            (int X, int Y) way = Turned(ahead, figure, number);
            int score = ScoreOfBreath(squad, figure, def, way, close, before);
            (best, found) = score > best ? (score, way) : (best, found);
        }

        return found;
    }

    /// <summary>How many enemies a breath would meet, less those whom friends count for. No good at all with a champion of its own in the way.</summary>
    private int ScoreOfBreath(BattleSquad squad, BattleFigure figure, BreathDef def, (int X, int Y) way, List<int> close, BattlePoint[] before)
    {
        int score = 0;
        foreach (int id in close)
        {
            BattleSquad others = _squadOfFigure[id];
            bool isFriend = others.Side == squad.Side;

            // Nobody can count on whoever hides there.
            if ((!isFriend && others.IsHidden) || !IsInBreath(before[figure.Id], way, squad.Unit.Radius, def, before[id], others.Unit.Radius))
            {
                continue;
            }

            if (isFriend && others.Unit.Role == UnitRole.Champion)
            {
                return int.MinValue;
            }

            score += isFriend ? -FriendCounts : 1;
        }

        return score;
    }

    /// <summary>Everybody who can be in a breath, whatever its direction, in the order of their numbers. The creature itself never is.</summary>
    private List<int> CloseToBreath(BattleSquad squad, BattleFigure figure, BreathDef def, BattlePoint[] before)
    {
        List<int> close = [.. _grid.Near(before[figure.Id], (long)squad.Unit.Radius + def.Range + (def.Width / 2) + _widest, side: null)];
        close.Remove(figure.Id);
        close.Sort();
        return close;
    }

    /// <summary>Hurts everybody in the strip whom this breath has not hurt yet, friends and those who hide as well.</summary>
    private void Burn(BattleSquad squad, BattleFigure figure, BattleBreath breath, BreathDef def, BattlePoint[] before)
    {
        if (breath.LastsMs == def.LastsMs)
        {
            figure.Interruptions = 0;
            _events.Add(new BreathBegun(figure.Id));
        }

        foreach (int id in CloseToBreath(squad, figure, def, before))
        {
            BattleSquad others = _squadOfFigure[id];
            if (breath.Burnt.Contains(id) || !IsInBreath(before[figure.Id], figure.Heading, squad.Unit.Radius, def, before[id], others.Unit.Radius))
            {
                continue;
            }

            breath.Burnt.Add(id);
            _hits.Add(new PendingHit(figure.Id, id, StrengthOf(squad, def.Damage), HitKind.Breath));

            // Friends know that it was not meant for them, and do not go for whoever did it.
            if (others.Side != squad.Side)
            {
                NoticeShot(others, squad.Index);
            }
        }

        breath.LastsMs -= TickMs;
        if (breath.LastsMs <= 0)
        {
            EndBreath(breath, def);
        }
    }
}
