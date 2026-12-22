using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// Followers guard the places of their side, one squad each, as far as there is room. The guilds of a town decide whom its
/// followers guard as, and places without a guild get their guards from the towns. Nobody pays for calling them up.
/// </summary>
public sealed partial class Campaign
{
    /// <summary>
    /// At the end of a player's turn, guards rise to the level that their guilds give, and followers who have nothing to do go
    /// where guards are wanted: those of a town first to its own free room, then what the towns have left to the defence of
    /// other towns, and last to that of other places, from the closest town. Everyone takes a turn at least to stand guard.
    /// Whoever the player has sent somewhere stays there, and a player who sends all followers on their own has them go nowhere.
    /// </summary>
    private void Station(int player)
    {
        Site[] places = [.. State.Sites.Where(site => site.Owner == player)];
        foreach (Site place in places)
        {
            foreach (Squad guard in place.Guards)
            {
                RaiseTo(guard, LevelOfGuards(place, Content.Units[guard.Unit]));
            }
        }

        if (State.Players[player].DirectsFollowers)
        {
            return;
        }

        // Whoever leaves had nothing to do, so nobody else begins or stops to work because of it.
        IReadOnlyList<UnitDef>[] guilds = [.. places.Select(GuardsFrom)];
        int[] idle = [.. places.Select((place, number) => guilds[number].Count > 0 ? FreeToGoFrom(place) : 0)];
        for (int town = 0; town < places.Length; town++)
        {
            for (int going = Math.Min(idle[town], FreeRoomAt(places[town])); going > 0; going--)
            {
                SendGuard(places[town], guilds[town], (places[town], 0));
                idle[town]--;
            }
        }

        // Only towns whose own room is full give followers away.
        int[] givers = [.. Enumerable.Range(0, places.Length).Where(town => idle[town] > 0 && FreeRoomAt(places[town]) == 0)];
        int[] wanting = [.. Enumerable.Range(0, places.Length).Where(place => FreeRoomAt(places[place]) > 0).OrderBy(place => IsTown(places[place]) ? 0 : 1)];
        if (givers.Length == 0 || wanting.Length == 0)
        {
            return;
        }

        TravelField[] costs = [.. givers.Select(town => new TravelField(Map, places[town].Position))];
        foreach (int place in wanting)
        {
            for (int free = FreeRoomAt(places[place]); free > 0; free--)
            {
                (int Town, int Cost)? closest = null;
                for (int giver = 0; giver < givers.Length; giver++)
                {
                    int cost = costs[giver].CostOf(places[place].Position);
                    if (idle[givers[giver]] > 0 && cost != Pathfinder.Unreachable && (closest is null || cost < closest.Value.Cost))
                    {
                        closest = (givers[giver], cost);
                    }
                }

                if (closest is not { } nearest)
                {
                    break;
                }

                // A town with guilds of its own trains whoever comes to guard it.
                SendGuard(places[nearest.Town], guilds[place].Count > 0 ? guilds[place] : guilds[nearest.Town], (places[place], nearest.Cost));
                idle[nearest.Town]--;
            }
        }
    }

    /// <summary>One follower of a town sets out to stand guard somewhere, as whom the guilds choose.</summary>
    private void SendGuard(Site town, IReadOnlyList<UnitDef> guilds, (Site Site, int Cost) goal)
    {
        TakeFollowers(town, 1);
        SetOut(town.Owner, 1, town.Id, goal, ChooseGuard(guilds, goal.Site).Id);
    }

    /// <summary>
    /// A guard leaves their place for the army there, or forms a new one, like a recruit of the place and for the same price.
    /// They keep their level and health, and their follower comes along, so nobody else has to.
    /// </summary>
    private string? Enlist(EnlistGuard order)
    {
        int player = State.ActivePlayer;
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != player || player == Player.Nobody)
        {
            return "refusal.not-your-place";
        }

        if (site.Guards.Find(squad => squad.Id == order.Squad) is not { } guard)
        {
            return "refusal.not-a-guard";
        }

        if (RecruitsLeftAt(site) == 0)
        {
            return "refusal.no-recruits";
        }

        Player owner = State.Players[player];
        int price = PriceOf(player, guard);
        if (owner.Gold < price)
        {
            return "refusal.no-gold";
        }

        Army? host = HostAt(site);
        if (GatheringPoint(site, host) is not { } position)
        {
            return "refusal.army-full";
        }

        owner.Gold -= price;
        site.Recruited++;
        site.Guards.Remove(guard);

        // Guards never march, so they set out as rested as a recruit.
        guard.Movement = Content.Units[guard.Unit].March;
        Army army = Gather(site, host, position, guard);
        _events.Add(new GuardEnlisted(player, site.Id, army.Id, army.Position, guard.Id));
        return null;
    }

    /// <summary>
    /// The unit as whom the next follower guards a place: one who fights hand to hand and one who shoots in turn, counting those
    /// who stand there and those on the way, and the best of each that the guilds offer. Prices are measured in battles, so the
    /// best is the dearest. Whoever comes first among the recruits wins a tie.
    /// </summary>
    private UnitDef ChooseGuard(IReadOnlyList<UnitDef> offered, Site place)
    {
        string[] guards = [.. place.Guards.Select(squad => squad.Unit), .. GuardsComingTo(place)];
        int shooters = guards.Count(unit => Content.Units[unit].Ranged is not null);
        bool wantsShooter = shooters < guards.Length - shooters;
        UnitDef[] wanted = [.. offered.Where(unit => (unit.Ranged is not null) == wantsShooter)];
        return (wanted.Length > 0 ? wanted : offered).MaxBy(unit => unit.Price)!;
    }

    /// <summary>
    /// Guards have the level that recruits of the same unit would have at their place, and rise with it: when its guilds train
    /// better, and while a hero of their guild teaches there. They never fall back.
    /// </summary>
    private int LevelOfGuards(Site place, UnitDef unit) => Math.Min(Combat.MaximumLevel, LevelOfRecruits(place, unit));

    /// <summary>
    /// A follower who arrives to guard a place becomes a squad there, at the level of its guards. They belong to the people whose
    /// guilds trained them, those of the place itself or of the town that they come from, and may have another faith than their
    /// ruler, like recruits.
    /// </summary>
    private void StandGuard(Site place, UnitDef unit, Site origin)
    {
        string? faith = (GuardsFrom(place).Contains(unit) ? place : origin).People?.Faith;
        place.Guards.Add(Squad.Fresh(Content, State.TakeId(), unit.Id, LevelOfGuards(place, unit), faith == State.Players[place.Owner].Faction.Faith ? null : faith));
    }
}
