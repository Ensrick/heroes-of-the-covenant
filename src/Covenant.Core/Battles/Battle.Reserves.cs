using Covenant.Core.Balance;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <content>Those who wait beside a field on which only so many squads fight at once, and how they come in.</content>
public sealed partial class Battle
{
    /// <summary>The next squad comes in this much later than somebody has left their slot.</summary>
    public const int ArrivalTicks = 3 * TicksPerSecond / 2;

    /// <summary>How far whoever comes in keeps from the squads of the own side, if there is room.</summary>
    private const int RoomToComeIn = 3 * BattlePoint.Tile;

    /// <summary>In the order of their army. Whoever comes in leaves the list.</summary>
    private readonly List<SquadSetup>[] _waiting = [[], []];

    /// <summary>For each slot that somebody has left, the tick on which the next one comes in.</summary>
    private readonly Queue<int>[] _arrivals = [new(), new()];

    /// <summary>Whether everybody of a side was leaving when it last had somebody on the field.</summary>
    private readonly bool[] _wasCalledOff = new bool[2];

    /// <summary>How many squads of each side fight at once. Null where there is room for everybody.</summary>
    public int? Slots { get; }

    /// <summary>
    /// Those of a side who have never been on the field, in the order in which they come in. All others are in <see cref="Squads"/>.
    /// </summary>
    public IReadOnlyList<SquadSetup> Waiting(int side) => _waiting[side];

    /// <summary>
    /// Whether nobody else of a side comes in, because everybody whom it has on the field is about to leave. That ends as soon as one
    /// of them is told something else.
    /// </summary>
    public bool IsCalledOff(int side)
    {
        bool isAnybodyThere = false;
        foreach (BattleSquad squad in _squads)
        {
            if (squad.Side == side && squad.IsActive)
            {
                if (squad.Order.Kind != OrderKind.Retreat)
                {
                    return false;
                }

                isAnybodyThere = true;
            }
        }

        return isAnybodyThere || _wasCalledOff[side];
    }

    /// <summary>Whether somebody who waits is still going to come in.</summary>
    public bool HasReserve(int side) => _waiting[side].Count > 0 && !IsCalledOff(side);

    /// <summary>What those who are still going to come in are worth, see <see cref="Combat.StrengthOf"/>.</summary>
    internal long StrengthInReserve(int side) =>
        HasReserve(side) ? _waiting[side].Sum(squad => (long)Combat.StrengthOf(_rules, squad.Unit, squad.Level, squad.FigureHealth.Sum())) : 0;

    /// <summary>Orders only change between two ticks. So whoever falls or leaves in this one was told so before.</summary>
    private void NoteWhoIsCalledOff()
    {
        for (int side = 0; side < _wasCalledOff.Length; side++)
        {
            _wasCalledOff[side] = _waiting[side].Count > 0 && IsCalledOff(side);
        }
    }

    private void FillSlots()
    {
        for (int side = 0; side < _waiting.Length; side++)
        {
            if (!HasReserve(side))
            {
                continue;
            }

            int free = Slots!.Value - _squads.Count(squad => squad.Side == side && squad.IsActive);
            while (_arrivals[side].Count < Math.Min(free, _waiting[side].Count))
            {
                _arrivals[side].Enqueue(Tick + ArrivalTicks);
            }

            if (_arrivals[side].TryPeek(out int due) && due <= Tick)
            {
                _arrivals[side].Dequeue();
                BringIn(side);
            }
        }
    }

    private void BringIn(int side)
    {
        SquadSetup setup = _waiting[side][0];
        _waiting[side].RemoveAt(0);
        BattlePoint place = PlaceToComeIn(side);
        AddSquad(side, setup, place);
        Array.Resize(ref _stands, _figures.Count);
        Array.Resize(ref _fights, _figures.Count);

        BattleSquad squad = _squads[^1];
        SendToFriends(squad);
        _events.Add(new SquadArrived(squad.Index));
    }

    /// <summary>
    /// Until somebody tells it otherwise, a new squad goes where its friends fight, or at least where they are, and takes on whoever is
    /// in the way. If it is alone it waits at the edge for the next one, because alone it would only die.
    /// </summary>
    private void SendToFriends(BattleSquad squad)
    {
        bool[] fights = InMelee();
        if (_squads.Where(friend => friend != squad && StaysWith(friend, squad.Side))
            .OrderByDescending(friend => fights[friend.Index]).ThenBy(friend => friend.Centre.SquaredDistanceTo(squad.Centre)).FirstOrDefault() is not { } closest)
        {
            return;
        }

        bool isOnTheWay = squad.Order.Kind == OrderKind.Advance && squad.Order.Destination.SquaredDistanceTo(closest.Centre) <= (long)RoomToComeIn * RoomToComeIn;
        if (!isOnTheWay)
        {
            Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.AdvanceTo(closest.Centre)));
            squad.IsJoining = true;
        }
    }

    /// <summary>The friends of a new squad do not wait for it. So it follows them until it has caught up, or somebody tells it something else.</summary>
    private void LeadTheNew()
    {
        if (Slots is null || Tick % FieldRefreshTicks != 0)
        {
            return;
        }

        foreach (BattleSquad squad in _squads.Where(squad => squad is { IsJoining: true, IsActive: true }))
        {
            squad.IsJoining = squad.Order.Kind == OrderKind.Advance;
            if (squad.IsJoining)
            {
                SendToFriends(squad);
            }
        }
    }

    /// <summary>
    /// Where the first rank of a new squad stands: on the edge of its own side, away from every enemy, not on top of somebody else, and
    /// there as close as possible to those who fight. If enemies are everywhere, it is as far away from them as possible.
    /// </summary>
    private BattlePoint PlaceToComeIn(int side)
    {
        BattleSquad[] friends = [.. _squads.Where(squad => squad.Side == side && squad.IsActive)];
        BattleSquad[] enemies = [.. _squads.Where(squad => squad.Side != side && squad.IsActive)];
        BattleSquad[] fighting = [.. friends.Where(squad => StaysWith(squad, side))];
        BattlePoint goal = fighting.Length == 0
            ? Arena.Clamp(Arena.Beside(Arena.Middle, side, -Arena.HalfLength, 0))
            : new BattlePoint((int)(fighting.Sum(squad => (long)squad.Centre.X) / fighting.Length), (int)(fighting.Sum(squad => (long)squad.Centre.Y) / fighting.Length));
        GridPoint found = Arena.EdgeOf(side).Where(Arena.IsOpen).Select(BattlePoint.CentreOf)
            .OrderBy(place => !IsSafe(place) ? 2 : IsFree(place) ? 0 : 1)
            .ThenBy(place => IsSafe(place) ? place.SquaredDistanceTo(goal) : -Closest(enemies, place))
            .Select(place => place.Cell).FirstOrDefault(Arena.NearestOpen(goal.Cell));

        // The second rank stands on the edge itself.
        return Arena.Clamp(Arena.Beside(BattlePoint.CentreOf(found), side, FormationSpacing, 0));

        bool IsSafe(BattlePoint place) => Closest(enemies, place) >= (long)NearRadius * NearRadius;

        bool IsFree(BattlePoint place) => Closest(friends, place) >= (long)RoomToComeIn * RoomToComeIn;

        static long Closest(BattleSquad[] squads, BattlePoint place) =>
            squads.Select(squad => squad.Centre.SquaredDistanceTo(place)).DefaultIfEmpty(long.MaxValue).Min();
    }

    private static bool StaysWith(BattleSquad squad, int side) => squad.Side == side && squad.IsActive && squad.Order.Kind != OrderKind.Retreat;

    private void AddReserve(StateHash hash)
    {
        for (int side = 0; side < _waiting.Length; side++)
        {
            hash.Add(_wasCalledOff[side] ? 1 : 0);
            hash.Add(_arrivals[side].Count);
            foreach (int due in _arrivals[side])
            {
                hash.Add(due);
            }

            hash.Add(_waiting[side].Count);
            _waiting[side].ForEach(squad => hash.Add(squad.SquadId));
        }

        _squads.ForEach(squad => hash.Add(squad.IsJoining ? 1 : 0));
    }
}
