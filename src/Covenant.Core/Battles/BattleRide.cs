using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>
/// The riders of one side go around both wings at archers whom others stand in front of. Captains do that when nobody can catch these
/// riders, when there is a wall to go around, and when others of the side keep it busy. It is drawn up anew each time that they think.
/// </summary>
internal sealed class BattleRide
{
    /// <summary>Riders keep this far away from everybody who could stop them until they are beside the archers.</summary>
    private const int Berth = 5 * BattlePoint.Tile;

    /// <summary>Whoever is this close to where they should be goes on.</summary>
    private const int CloseEnough = 2 * BattlePoint.Tile;

    private readonly Battle _battle;
    private readonly int _side;

    /// <summary>All of the side who ever rode, so that nobody changes the wing when another one falls.</summary>
    private readonly List<BattleSquad> _riders;

    /// <summary>Archers whom the side sees, and everybody else whom it sees, as they stand from its own end of the field.</summary>
    private readonly BattleSquad[] _archers;
    private readonly (int Ahead, int Aside)[] _wall;

    private BattleRide(Battle battle, int side, List<BattleSquad> riders)
    {
        (_battle, _side, _riders) = (battle, side, riders);
        BattleSquad[] enemies = [.. battle.Squads.Where(squad => squad.Side != side && squad.IsActive && Battle.CanSee(side, squad))];
        _archers = Array.FindAll(enemies, IsArcher);
        _wall = [.. enemies.Where(squad => !IsArcher(squad)).Select(squad => Seen(battle, side, squad))];
    }

    /// <summary>
    /// Null when the riders of a side fight like everybody else. Who came to the battle decides that, and not who is left. So a captain
    /// who takes over in the middle of it finds the same as one who has led it from the start.
    /// </summary>
    public static BattleRide? Of(Battle battle, int side, BattlePlan plan)
    {
        List<BattleSquad> riders = RidersWhoGo(battle, side, side, plan);
        return riders.Count > 0 ? new BattleRide(battle, side, riders) : null;
    }

    /// <summary>The enemies of whom a side has to expect such a ride, from what it sees of them. Nobody if it is no good idea for them.</summary>
    public static List<BattleSquad> ExpectedBy(Battle battle, int side, BattlePlan plan) => RidersWhoGo(battle, 1 - side, side, plan);

    /// <summary>Those of them who are on the way already: they left the line, and are far ahead of all the others.</summary>
    public static List<BattleSquad> UnderWay(Battle battle, int side, BattlePlan plan, List<BattleSquad> riders)
    {
        if (riders.Count == 0)
        {
            return riders;
        }

        int line = battle.Squads.Where(squad => squad.Side != side && squad.IsActive && !IsRider(squad) && !IsChampion(squad) && Battle.CanSee(side, squad))
            .Select(squad => Ahead(battle, squad)).DefaultIfEmpty(int.MinValue / 2).Max();
        return riders.FindAll(squad => squad.IsActive && Ahead(battle, squad) > line + plan.Ahead);
    }

    /// <summary>The riders of a side if it should send them around, or nobody.</summary>
    /// <param name="viewer">Only squads whom this side sees count.</param>
    private static List<BattleSquad> RidersWhoGo(Battle battle, int side, int viewer, BattlePlan plan)
    {
        if (plan.Riders == 0 || !battle.Squads.Any(squad => squad.Side == side && IsRider(squad)))
        {
            return [];
        }

        List<BattleSquad> riders = [];
        (long ours, long riding, int slowest) = (0, 0, int.MaxValue);
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side && !IsChampion(squad) && Battle.CanSee(viewer, squad)))
        {
            ours += squad.StrengthAtStart;
            if (IsRider(squad))
            {
                riders.Add(squad);
                (riding, slowest) = (riding + squad.StrengthAtStart, Math.Min(slowest, squad.Unit.Speed));
            }
        }

        (long theirs, long archers, long wall) = (0, 0, 0);
        foreach (BattleSquad enemy in battle.Squads.Where(squad => squad.Side != side && !IsChampion(squad) && Battle.CanSee(viewer, squad)))
        {
            bool shoots = enemy.Unit.Ranged is not null && !Battle.StrikesEverybody(enemy.Unit);
            if (!shoots && (long)enemy.Unit.Speed * BattleTargets.MuchFaster >= (long)slowest * FixedMath.Whole)
            {
                return [];
            }

            theirs += enemy.StrengthAtStart;
            archers += IsArcher(enemy) ? enemy.StrengthAtStart : 0;
            wall += shoots ? 0 : enemy.StrengthAtStart;
        }

        // Few archers are not worth the way, and without a wall there is nobody to go around.
        bool isWorthIt = archers > 0 && Math.Min(archers, wall) * FixedMath.Whole >= theirs * plan.Wall;
        return isWorthIt && riding * FixedMath.Whole <= ours * plan.Riders && !IsFarStronger(battle, side, viewer) ? riders : [];
    }

    /// <summary>Whoever is far stronger wins anyway, and loses less when everybody stays together. This counts champions, and those who are still to come.</summary>
    private static bool IsFarStronger(Battle battle, int side, int viewer)
    {
        long[] worth = [battle.StrengthInReserve(Battle.Attacker), battle.StrengthInReserve(Battle.Defender)];
        foreach (BattleSquad squad in battle.Squads.Where(squad => Battle.CanSee(viewer, squad)))
        {
            worth[squad.Side] += squad.StrengthAtStart;
        }

        return worth[side] * FixedMath.Whole >= worth[1 - side] * BattleAi.FarStronger;
    }

    /// <summary>What a squad does for the ride. Null for everybody who does not take part in it, and once no archers are left.</summary>
    public SquadOrder? OrderFor(BattleSquad squad)
    {
        if (_archers.Length == 0 || !IsRider(squad))
        {
            return null;
        }

        // Whoever has reached them stays there, and whoever rides at them already does not turn back.
        BattlePoint centre = squad.Centre;
        BattleSquad target = _archers.MinBy(enemy => enemy.Centre.SquaredDistanceTo(centre))!;
        SquadOrder strike = SquadOrder.AttackSquad(target.Index);
        if (_wall.Length == 0 || squad.Order == strike || IsAtArchers(squad))
        {
            return strike;
        }

        (int ahead, int aside) = Seen(_battle, _side, squad);
        (int targetAhead, int targetAside) = Seen(_battle, _side, target);

        // Whoever is beside them already needs no way around.
        if (ahead >= targetAhead - CloseEnough)
        {
            return strike;
        }

        // Half of them take each wing. First they go out to it, then past everybody, and then at the archers.
        bool isRight = _riders.IndexOf(squad) % 2 == 0;
        int wing = isRight ? Math.Max(targetAside, _wall.Max(stand => stand.Aside)) + Berth : Math.Min(targetAside, _wall.Min(stand => stand.Aside)) - Berth;
        bool isOutside = isRight ? aside >= wing - CloseEnough : aside <= wing + CloseEnough;
        int next = isOutside ? targetAhead + BattlePoint.Tile : Math.Max(ahead, Math.Min(targetAhead, _wall.Min(stand => stand.Ahead)) - Berth);
        BattlePoint goal = _battle.Arena.Clamp(_battle.Arena.Beside(_battle.Arena.Middle, _side, next, wing));

        // A place that has hardly changed is no news.
        bool isKnown = squad.Order.Kind == OrderKind.Move && squad.Order.TargetSquad < 0 && squad.Order.Destination.SquaredDistanceTo(goal) <= (long)CloseEnough * CloseEnough;
        return isKnown ? squad.Order : SquadOrder.MoveTo(goal);
    }

    /// <summary>Riders who fight hand to hand.</summary>
    private static bool IsRider(BattleSquad squad) => squad.Unit is { Role: UnitRole.Cavalry, Ranged: null };

    /// <summary>They stand behind everybody else. Whoever shoots from a horse is no goal for riders.</summary>
    private static bool IsArcher(BattleSquad squad) => squad.Unit.Role == UnitRole.Missile;

    /// <summary>They are a small part of an army, and go where they want.</summary>
    private static bool IsChampion(BattleSquad squad) => squad.Unit.Role == UnitRole.Champion;

    private bool IsAtArchers(BattleSquad squad) => squad.FigureList.Exists(figure => figure.IsAlive && figure.Victim >= 0 && IsArcher(_battle.SquadOf(figure.Victim)));

    /// <summary>How far ahead of the middle of the field somebody is, as a side sees it from its own end, and how far to one side.</summary>
    private static (int Ahead, int Aside) Seen(Battle battle, int side, BattleSquad squad)
    {
        (int ahead, int aside) = battle.Arena.FromMiddle(squad.Centre);
        return (side == Battle.Attacker ? ahead : -ahead, aside);
    }

    /// <summary>How far a squad has come from its own end.</summary>
    private static int Ahead(Battle battle, BattleSquad squad) => Seen(battle, squad.Side, squad).Ahead;
}
