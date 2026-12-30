using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <content>How those who protect the land of a castle ride out, come home, and stand up again when some have fallen.</content>
public sealed partial class Campaign
{
    private string? Send(RideOut order)
    {
        if (State.ActivePlayer != Player.Nobody || State.Sites.Find(site => site.Id == order.Castle) is not { Riders.Count: > 0 } castle
            || castle.Owner == Player.Nobody || RidersOutside(castle) is not null)
        {
            return "refusal.riders";
        }

        // Until they have taken their first step, they share the tile with whoever is at the castle.
        Army riders = new() { Id = State.TakeId(), Owner = castle.Owner, Position = castle.Position, Castle = castle.Id, Squads = [.. castle.Riders] };
        castle.Riders.Clear();
        State.Armies.Add(riders);
        string? refusal = Move(new MoveArmy(riders.Id, order.To));
        if (refusal is not null)
        {
            GoInside(riders, castle);
        }

        return refusal;
    }

    /// <summary>Riders who have reached their castle go inside, at the end of every command.</summary>
    private void ComeHome()
    {
        if (State.Pending is not null)
        {
            return;
        }

        foreach (Army riders in State.Armies.FindAll(army => army.Castle is not null))
        {
            if (State.Sites.Find(site => site.Id == riders.Castle) is { } castle && castle.Position == riders.Position)
            {
                GoInside(riders, castle);
                _events.Add(new ArmyDestroyed(riders.Id));
            }
        }
    }

    /// <summary>Raiders are home when they get there as well. What they bring lies in the castle, for whoever takes it.</summary>
    private void GoInside(Army riders, Site castle)
    {
        castle.Loot += riders.Booty;
        castle.Riders.AddRange(riders.Owner == Player.Nobody ? [] : riders.Squads);
        State.Armies.Remove(riders);
    }

    /// <summary>Riders at a place where somebody forms an army step aside for them, or go home if there is no room beside it.</summary>
    private void MakeRoom(Army riders)
    {
        if (FreeTileBeside(riders.Position, riders.Position) is { } beside)
        {
            _events.Add(new ArmyMoved(riders.Id, riders.Position, beside));
            riders.Position = beside;
        }
        else
        {
            GoInside(riders, State.Sites.Single(site => site.Id == riders.Castle));
            _events.Add(new ArmyDestroyed(riders.Id));
        }
    }

    /// <summary>Everybody who is missing stands up at once.</summary>
    private void CallUpRiders(Site castle)
    {
        foreach (string unit in MissingRiders(castle))
        {
            StandUpToRide(castle, unit);
        }

        castle.RidersBack = 0;
    }

    private void StandUpToRide(Site castle, string unit)
    {
        Squad squad = Newcomer(unit, LevelOfHome(castle, Content.Units[unit]), castle.Owner, castle.People);
        Adopt(squad, castle.Owner, castle);
        castle.Riders.Add(squad);
    }

    /// <summary>The same as for home defence: those at the castle rise to its level, and those who are missing come back one after the other.</summary>
    private void ReturnRiders(Site castle)
    {
        foreach (Squad squad in castle.Riders)
        {
            Strengthen(squad, LevelOfHome(castle, Content.Units[squad.Unit]));
        }

        if (MissingRiders(castle) is not [string next, ..])
        {
            castle.RidersBack = 0;
        }
        else if (castle.RidersBack == 0)
        {
            castle.RidersBack = State.Turn + Content.Rules.Garrisons.HomeTurns;
        }
        else if (State.Turn >= castle.RidersBack)
        {
            StandUpToRide(castle, next);
            castle.RidersBack = State.Turn + Content.Rules.Garrisons.HomeTurns;
        }
    }

    /// <summary>Whoever rode for the last owner is gone, wherever they are, and so are raiders without a home. Others come to the new one later.</summary>
    private void LoseRiders(Site castle)
    {
        castle.Riders.Clear();
        if (RidersOutside(castle) is { } riders)
        {
            State.Armies.Remove(riders);
            _events.Add(new ArmyDestroyed(riders.Id));
        }

        castle.RidersBack = castle.RidersBack is null ? null : State.Turn + Content.Rules.Garrisons.HomeNewOwner;
    }
}
