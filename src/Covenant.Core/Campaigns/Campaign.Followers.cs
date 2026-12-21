using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// Fame brings new followers to the villages, and from there they travel to the towns. When a side loses a place, some of
/// its followers flee. Every squad and hero that is recruited takes one, see <see cref="CampaignView.HasFollowerFor"/>.
/// </summary>
public sealed partial class Campaign
{
    /// <summary>
    /// At the beginning of a player's turn travellers arrive, fame brings new followers to the villages, and whoever a village
    /// does not keep sets out for a town.
    /// </summary>
    private void MoveFollowers(int player)
    {
        foreach (Journey journey in State.Journeys.FindAll(journey => journey.Owner == player && journey.Arrives <= State.Turn))
        {
            Arrive(journey);
        }

        Site[] villages = [.. State.Sites.Where(site => site.Owner == player && PlaceOf(site).Kind == PlaceKind.Village)];
        Attract(player, villages);
        foreach (Site village in villages)
        {
            SendToTown(village);
        }
    }

    /// <summary>
    /// Fame turns into new followers at the villages, spread evenly over them: those that are left over go to the villages
    /// with the fewest followers. What is left of the fame counts again in the next turn. New followers do not simply appear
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
        Site[] fewest = [.. villages.OrderBy(village => village.Followers).Take(rest)];
        foreach (Site village in villages)
        {
            village.Followers += each + (fewest.Contains(village) ? 1 : 0);
        }
    }

    /// <summary>A village keeps a few followers. All others set out for the closest town of its owner, if there is one.</summary>
    private void SendToTown(Site village)
    {
        int leaving = village.Followers - Content.Rules.Followers.VillageKeeps;
        if (leaving > 0 && ClosestPlace(village.Owner, village.Position, IsTown) is { } town)
        {
            village.Followers -= leaving;
            SetOut(village.Owner, leaving, village.Id, town);
        }
    }

    /// <summary>
    /// Travellers join the place that they went to if it is still theirs, and stand guard there if they came for that and there
    /// is room. Otherwise they go on to the closest town of their side, or back to the place that they came from. With neither
    /// of them left, they are lost.
    /// </summary>
    private void Arrive(Journey journey)
    {
        State.Journeys.Remove(journey);
        Site goal = State.Sites.Single(site => site.Id == journey.To);
        if (goal.Owner == journey.Owner)
        {
            if (journey.Guard is { } guard && goal.Guards.Count < RoomAt(goal))
            {
                StandGuard(goal, Content.Units[guard], State.Sites.Single(site => site.Id == journey.From));
            }
            else
            {
                goal.Followers += journey.Followers;
            }

            return;
        }

        if ((ClosestPlace(journey.Owner, goal.Position, IsTown) ?? ClosestPlace(journey.Owner, goal.Position, site => site.Id == journey.From)) is { } next)
        {
            SetOut(journey.Owner, journey.Followers, journey.From, next);
        }
    }

    /// <summary>
    /// When a side loses a place, chance decides how many of its followers flee. They set out for the closest town or village
    /// that their side still has, or are lost if there is none. The others stay with the new owner. Whoever frees a place from
    /// creatures or bandits finds everyone still there, because nobody had a side to flee to.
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
        site.Followers -= fleeing;
        if (fleeing > 0 && ClosestPlace(loser, site.Position, IsRefuge) is { } refuge)
        {
            SetOut(loser, fleeing, site.Id, refuge);
        }
    }

    /// <summary>A journey takes as many turns as the way is long, and at least one.</summary>
    /// <param name="from">See <see cref="Journey.From"/>.</param>
    /// <param name="guard">See <see cref="Journey.Guard"/>.</param>
    private void SetOut(int owner, int followers, string from, (Site Site, int Cost) goal, string? guard = null)
    {
        int march = Content.Rules.Followers.March;
        int turns = Math.Max(1, (goal.Cost + march - 1) / march);
        State.Journeys.Add(new Journey { Owner = owner, Followers = followers, From = from, To = goal.Site.Id, Arrives = State.Turn + turns, Guard = guard });
    }

    /// <summary>The place of a player that followers reach first from here, and what the way costs. Nobody stops them on the way.</summary>
    /// <returns>Null when the player has no such place that can be reached.</returns>
    private (Site Site, int Cost)? ClosestPlace(int player, GridPoint from, Func<Site, bool> isWanted)
    {
        Site[] wanted = [.. State.Sites.Where(site => site.Owner == player && isWanted(site))];
        if (wanted.Length == 0)
        {
            return null;
        }

        int[] costs = Pathfinder.CostsFrom(Map, from);
        (Site Site, int Cost)? closest = null;
        foreach (Site site in wanted)
        {
            int cost = costs[Map.Grid.IndexOf(site.Position)];
            if (cost != Pathfinder.Unreachable && (closest is null || cost < closest.Value.Cost))
            {
                closest = (site, cost);
            }
        }

        return closest;
    }

    private bool IsTown(Site site) => PlaceOf(site).Kind == PlaceKind.Town;

    /// <summary>Where followers who flee can go.</summary>
    private bool IsRefuge(Site site) => PlaceOf(site).Kind is PlaceKind.Town or PlaceKind.Village;
}
