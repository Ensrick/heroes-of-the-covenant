using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// Fame brings new followers to the villages, and from there they travel to the towns. When a side loses a place, some of
/// its followers flee. Every squad and hero that is recruited takes one, see <see cref="CampaignView.HasFollowerFor"/>.
/// Players can also send followers themselves, even away to others. A side hears of its own followers on the way, see
/// <see cref="FollowerEvent"/>.
/// </summary>
public sealed partial class Campaign
{
    /// <summary>
    /// At the beginning of a player's turn travellers arrive, fame brings new followers to the villages, and whoever a village
    /// does not keep sets out for work elsewhere, or else for a town.
    /// </summary>
    private void MoveFollowers(int player)
    {
        ArriveAll(player);
        Site[] villages = [.. State.Sites.Where(site => site.Owner == player && PlaceOf(site).Kind == PlaceKind.Village)];
        Attract(player, villages);
        SendToWork(player, villages);
        foreach (Site village in villages)
        {
            SendToTown(village);
        }
    }

    /// <summary>
    /// Fame turns into new followers at the villages, spread evenly over them: those that are left over go to the villages that
    /// are to grow, and then to those with the fewest followers. What is left of the fame counts again in the next turn. New followers do not simply appear
    /// in a town, so whoever has no village gets nobody.
    /// </summary>
    private void Attract(int player, Site[] villages)
    {
        if (villages.Length == 0)
        {
            return;
        }

        Player owner = State.Players[player];
        (int newcomers, owner.FameLeftOver) = Math.DivRem(owner.FameLeftOver + FameOf(player), Content.Rules.Followers.Fame);
        (int each, int rest) = Math.DivRem(newcomers, villages.Length);
        Site[] first = [.. villages.OrderBy(village => village.KeepsEveryone ? 0 : 1).ThenBy(village => village.Followers).Take(rest)];
        foreach (Site village in villages)
        {
            village.Followers += each + (first.Contains(village) ? 1 : 0);
        }
    }

    /// <summary>
    /// Followers with nothing to do set out for work at other places of their side, see <see cref="CampaignView.WaysToWork"/>.
    /// They only stay there for as long as they work.
    /// </summary>
    /// <param name="places">Where they come from.</param>
    private void SendToWork(int player, IEnumerable<Site> places)
    {
        foreach ((Site from, Site to, int cost, int followers) in WaysToWork(player, places))
        {
            TakeFollowers(from, followers);
            SetOut(player, followers, from.Id, (to, cost));
        }
    }

    /// <summary>
    /// A village keeps a few followers, those whom its owner has sent there, and everyone who works there. All others set out for
    /// the closest town of its owner, if there is one, unless the owner lets the village grow.
    /// </summary>
    private void SendToTown(Site village)
    {
        int leaving = FreeToGoFrom(village);
        if (leaving > 0 && ClosestPlace(village.Owner, village.Position, IsTown) is { } town)
        {
            TakeFollowers(village, leaving);
            SetOut(village.Owner, leaving, village.Id, town);
        }
    }

    /// <summary>Followers of a side who have reached their goal by now arrive there, those who set out first before the others.</summary>
    /// <param name="side">A player, or <see cref="Player.Nobody"/> for those who were sent away.</param>
    private void ArriveAll(int side)
    {
        foreach (Journey journey in State.Journeys.FindAll(journey => journey.Owner == side && journey.Arrives <= State.Turn))
        {
            Arrive(journey);
        }
    }

    /// <summary>
    /// Travellers join the place that they went to if it is still theirs, and stand guard there if they came for that and there
    /// is room. Otherwise they go on to the closest town of their side, or back to the place that they came from. With neither
    /// of them left, they are lost. Those who were sent away have no side, so they join the place for whoever holds it now.
    /// Their side hears of all of it, and nobody hears of those who have none.
    /// </summary>
    private void Arrive(Journey journey)
    {
        State.Journeys.Remove(journey);
        Site goal = State.Sites.Single(site => site.Id == journey.To);
        if (goal.Owner == journey.Owner || journey.Owner == Player.Nobody)
        {
            string? guard = journey.Guard is { } unit && goal.Guards.Count < RoomAt(goal) ? unit : null;
            if (guard is not null)
            {
                StandGuard(goal, Content.Units[guard], State.Sites.Single(site => site.Id == journey.From));
            }
            else
            {
                goal.Followers += journey.Followers;
                goal.Settled += journey.Settles ? journey.Followers : 0;
            }

            if (journey.Owner != Player.Nobody)
            {
                _events.Add(new FollowersArrived(journey.Owner, goal.Id, journey.From, journey.Followers, guard));
            }

            return;
        }

        if ((ClosestPlace(journey.Owner, goal.Position, IsTown) ?? ClosestPlace(journey.Owner, goal.Position, site => site.Id == journey.From)) is { } next)
        {
            Journey onward = SetOut(journey.Owner, journey.Followers, journey.From, next);
            _events.Add(new FollowersWentOn(journey.Owner, goal.Id, next.Site.Id, journey.Followers, onward.Arrives));
        }
        else
        {
            _events.Add(new FollowersLost(journey.Owner, journey.From, goal.Id, journey.Followers));
        }
    }

    /// <summary>
    /// When a side loses a place, chance decides how many of its followers flee. They set out for the closest town or village
    /// that their side still has, or are lost if there is none, and their side hears of it. The others stay with the new owner.
    /// Whoever frees a place from creatures or bandits finds everyone still there, because nobody had a side to flee to.
    /// </summary>
    private void Scatter(Site site, int loser)
    {
        if (loser == Player.Nobody || site.Followers <= 0)
        {
            return;
        }

        FollowerRules rules = Content.Rules.Followers;
        Rng dice = Rng.ForPurpose(State.Seed, $"flight-{site.Id}", State.Turn);
        int fleeing = FixedMath.ApplyBasisPoints(site.Followers, dice.Between(rules.FleeLeast, rules.FleeMost));
        TakeFollowers(site, fleeing);
        if (fleeing == 0)
        {
            return;
        }

        Journey? flight = ClosestPlace(loser, site.Position, IsRefuge) is { } refuge ? SetOut(loser, fleeing, site.Id, refuge) : null;
        _events.Add(new FollowersFled(loser, site.Id, flight?.To, fleeing, flight?.Arrives));
    }

    /// <summary>
    /// Followers set out because their player has sent them, those with nothing to do first. Each of those who come to guard is a journey of
    /// their own, because each of them becomes a squad. Those who go to a place of others leave their side at once, so they
    /// belong to nobody on the way. Whatever is refused changes nothing.
    /// </summary>
    private string? Send(SendFollowers order)
    {
        int player = State.ActivePlayer;
        if (State.Sites.Find(site => site.Id == order.From) is not { } from || from.Owner != player || player == Player.Nobody)
        {
            return "refusal.not-your-place";
        }

        // Whether followers keep their faith when they move is still open, so those who would not join do not go either.
        if (AttitudeAt(from, player) == Attitude.Hostile)
        {
            return "refusal.hostile";
        }

        if (State.Sites.Find(site => site.Id == order.To) is not { } to
            || (to.Owner != player && !State.Players[player].Knowledge.Sites.Exists(seen => seen.Site.Id == to.Id)))
        {
            return "refusal.unknown-place";
        }

        // A hamlet has room for guards, but followers who live there would have nothing to do.
        if (!PlaceOf(to).IsSettled && (order.Guard is null || PlaceOf(to).Kind == PlaceKind.Lair))
        {
            return "refusal.nobody-lives-there";
        }

        bool isOurs = to.Owner == player;
        if (order.Guard is not null && !isOurs)
        {
            return "refusal.not-your-place";
        }

        if (order.Guard is null && to == from)
        {
            return "refusal.already-there";
        }

        if (order.Followers < 1 || order.Followers > from.Followers)
        {
            return "refusal.not-enough-followers";
        }

        if (order.Guard is { } unit && !GuardsOffered(from, to).Any(offered => offered.Id == unit))
        {
            return "refusal.cannot-guard";
        }

        if (order.Guard is not null && FreeRoomAt(to) < order.Followers)
        {
            return "refusal.no-room";
        }

        int cost = new TravelField(Map, from.Position).CostOf(to.Position);
        if (cost == Pathfinder.Unreachable)
        {
            return "refusal.no-path";
        }

        TakeFollowers(from, order.Followers);
        if (order.Guard is null)
        {
            SetOut(isOurs ? player : Player.Nobody, order.Followers, from.Id, (to, cost), settles: isOurs);
        }
        else
        {
            for (int guard = 0; guard < order.Followers; guard++)
            {
                SetOut(player, 1, from.Id, (to, cost), order.Guard, settles: true);
            }
        }

        _events.Add(new FollowersSent(player, from.Id, to.Id, order.Followers, order.Guard, State.Turn + JourneyTurns(cost)));
        return null;
    }

    /// <summary>
    /// The player decides on their own where followers work and stand guard, or lets them go by themselves again. Nobody stops
    /// working because of it: how many work in each district now is what the player has decided then.
    /// </summary>
    private string? Direct(DirectFollowers order)
    {
        if (State.ActivePlayer == Player.Nobody)
        {
            return "refusal.not-your-place";
        }

        Player player = State.Players[State.ActivePlayer];
        if (player.DirectsFollowers == order.ByHand)
        {
            return null;
        }

        IReadOnlyList<Industry> industries = WorkOf(State.ActivePlayer);
        player.DirectsFollowers = order.ByHand;
        foreach (Industry industry in industries)
        {
            if (!order.ByHand)
            {
                industry.Site.Work.Clear();
            }
            else if (industry.Wanted is null)
            {
                industry.Site.Work.Add(new WorkOrder(industry.District, industry.Workers));
            }
        }

        return null;
    }

    private string? Assign(AssignWorkers order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != State.ActivePlayer || site.Owner == Player.Nobody)
        {
            return "refusal.not-your-place";
        }

        if (WorkAt(site).FirstOrDefault(industry => industry.District == order.District) is not { } industry)
        {
            return "refusal.no-work";
        }

        if (order.Workers is { } workers && (workers < 0 || workers > industry.Places))
        {
            return "refusal.no-workplace";
        }

        site.Work.RemoveAll(other => other.District == order.District);
        if (order.Workers is { } wanted)
        {
            site.Work.Add(new WorkOrder(order.District, wanted));
        }

        return null;
    }

    /// <summary>Followers leave a place. Those whom the owner has sent there are the last to go, because nothing else sends them on.</summary>
    private static void TakeFollowers(Site site, int leaving)
    {
        site.Followers -= leaving;
        site.Settled = Math.Min(site.Settled, site.Followers);
    }

    /// <summary>A journey takes as many turns as the way is long, and at least one.</summary>
    /// <param name="from">See <see cref="Journey.From"/>.</param>
    /// <param name="guard">See <see cref="Journey.Guard"/>.</param>
    /// <param name="settles">See <see cref="Journey.Settles"/>.</param>
    private Journey SetOut(int owner, int followers, string from, (Site Site, int Cost) goal, string? guard = null, bool settles = false)
    {
        Journey journey = new()
        {
            Owner = owner,
            Followers = followers,
            From = from,
            To = goal.Site.Id,
            Arrives = State.Turn + JourneyTurns(goal.Cost),
            Guard = guard,
            Settles = settles,
        };
        State.Journeys.Add(journey);
        return journey;
    }

    /// <summary>The place of a player that followers reach first from here, and what the way costs. Nobody stops them on the way.</summary>
    /// <returns>Null when the player has no such place that can be reached.</returns>
    private (Site Site, int Cost)? ClosestPlace(int player, GridPoint from, Func<Site, bool> isWanted)
    {
        Site[] wanted = [.. State.Sites.Where(site => site.Owner == player && isWanted(site))];
        return wanted.Length == 0 ? null
            : new TravelField(Map, from).Closest(wanted, site => site.Position).Select(place => ((Site, int)?)place).FirstOrDefault();
    }

    private bool IsTown(Site site) => PlaceOf(site).Kind == PlaceKind.Town;

    /// <summary>Where followers who flee can go.</summary>
    private bool IsRefuge(Site site) => PlaceOf(site).Kind is PlaceKind.Town or PlaceKind.Village;
}
