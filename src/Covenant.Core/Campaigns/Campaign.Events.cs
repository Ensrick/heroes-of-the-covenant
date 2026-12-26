using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>What the maker of the map has planned, and what becomes of it.</summary>
public sealed partial class Campaign
{
    /// <summary>Everything that is due happens to the player whose turn it is. One thing can set off another.</summary>
    /// <returns>Whether the player has noticed anything that is a reason to stop. An explanation is none.</returns>
    private bool FollowPlan()
    {
        bool isNoticed = false;
        int player = State.ActivePlayer;
        while (State is { Winner: null, Pending: null } && player != Player.Nobody && !State.Players[player].IsDefeated
            && State.Events.Find(planned => IsDue(planned, player)) is { } next)
        {
            Happen(next, player);
            LookAround();
            isNoticed |= next.Then.IsNoticed && !next.IsLesson;
        }

        return isNoticed;
    }

    private bool IsDue(MapEvent planned, int player)
    {
        EventCause when = planned.When;
        return State.Turn >= when.Turn
            && (when.Player ?? player) == player
            && (!planned.IsLesson || IsHuman(player))
            && !HasHappened(planned, player)
            && (when.Within is not { } steps || State.Armies.Exists(army => army.Owner == player && Map.Grid.StepsBetween(army.Position, planned.Position) <= steps))
            && (when.Holds is not { } place || State.Sites.Exists(site => site.Id == place && site.Owner == player))
            && (when.HoldsAny is not { } kind || State.Sites.Exists(site => site.Owner == player && PlaceOf(site).Kind == kind))
            && (when.Fallen is not { } rival || State.Players[rival].HasLostLord)
            && (when.After is not { } earlier || State.Events.Exists(other => other.Id == earlier && HasHappened(other, player)))
            && ArmiesOf(planned.Then) <= FreeTilesAt(planned.Position).Count;
    }

    /// <summary>What happens only once counts for everyone, whoever it happened to.</summary>
    private bool HasHappened(MapEvent planned, int player) =>
        State.Players.Where((_, other) => other == player || planned.IsUnique).Any(other => other.Journal.Exists(entry => entry.Event == planned.Id));

    private static int ArmiesOf(EventEffect then) => (then.Troops is { Count: > 0 } ? 1 : 0) + (then.Creatures is { Count: > 0 } ? 1 : 0);

    /// <summary>Where an army can appear: on the tile itself, or one step away from it.</summary>
    private List<GridPoint> FreeTilesAt(GridPoint point) =>
        [.. Torus.Directions.Where(direction => Map.CanStep(point, direction)).Select(direction => Map.Grid.Offset(point, direction)).Prepend(point)
            .Where(tile => ArmyAt(tile) is null && SiteAt(tile) is null)];

    private void Happen(MapEvent planned, int player)
    {
        EventEffect then = planned.Then;
        Player who = State.Players[player];
        who.Journal.Add(new JournalEntry(State.Turn, planned.Id));
        _events.Add(new EventHappened(player, planned.Id));

        Earn(player, then.Gold, GoldReason.Event, to: null);
        List<GridPoint> free = FreeTilesAt(planned.Position);
        if (then.Troops is { Count: > 0 } troops)
        {
            Appear(player, free[0], troops.Select(squad => squad with { Unit = Content.VersionFor(who.Faction, squad.Unit) }));
        }

        if (then.Creatures is { Count: > 0 } creatures)
        {
            Army band = Appear(Player.Nobody, free[^1], creatures);
            _events.Add(new BandSetOut(band.Id, band.Position, [.. band.Squads.Select(squad => squad.Unit)]));
        }

        if (then.Reveals > 0)
        {
            int distance = then.Reveals * Torus.StraightStep;
            Explore(player, planned.Position, distance);
            foreach (Site site in State.Sites.Where(site => site.Owner != player && Map.Grid.Distance(site.Position, planned.Position) <= distance))
            {
                who.Knowledge.Remember(State.Turn, site);
            }
        }

        if (then.Ending == EventEnding.Victory)
        {
            End(player);
        }
        else if (then.Ending == EventEnding.Defeat)
        {
            Defeat(player);
            EndWithoutRivals();
        }
    }

    private Army Appear(int owner, GridPoint position, IEnumerable<SquadSpec> squads)
    {
        Army army = new()
        {
            Id = State.TakeId(),
            Owner = owner,
            Position = position,
            Squads = [.. squads.Select(squad => Squad.Fresh(Content, State.TakeId(), squad.Unit, squad.Level))],
        };
        State.Armies.Add(army);
        return army;
    }
}
