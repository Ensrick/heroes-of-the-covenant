using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>An army of a rival that the spies of a town warn of.</summary>
/// <param name="Town">Id of the town that it could reach.</param>
/// <param name="Owner">Whose army it is.</param>
/// <param name="Position">Where it stands.</param>
/// <param name="Turns">In how many turns of its owner it could be there: 1 for the next one.</param>
/// <param name="Strength">How strong it will be then, about. Null where the spies cannot tell.</param>
public sealed record SpyWarning(string Town, int Owner, GridPoint Position, int Turns, int? Strength);

/// <content>What a tavern does for its owner, and what spies find out. The rules, the windows and the computer all ask here.</content>
public partial class CampaignView
{
    /// <summary>
    /// What a place offers to mercenaries and merchants, all its buildings together. Null where there is no tavern, and while somebody has
    /// damaged the place, see <see cref="DamagedFor"/>.
    /// </summary>
    public HostDef? HostsAt(Site site)
    {
        HostDef[] hosts = [.. site.Buildings.Select(building => Content.Buildings[building].Hosts).OfType<HostDef>()];
        return hosts.Length == 0 || DamagedFor(site) > 0 ? null : new HostDef(hosts.Sum(host => host.Turns), hosts.Sum(host => host.Squads));
    }

    /// <summary>What the spies of a place look for, those of all its buildings together. Null where there are none, and while somebody has damaged the place.</summary>
    public SpyDef? SpiesAt(Site site)
    {
        SpyDef[] spies = [.. site.Buildings.Select(building => Content.Buildings[building].Spies).OfType<SpyDef>()];
        return spies.Length == 0 || DamagedFor(site) > 0 ? null
            : new SpyDef(Array.Exists(spies, spy => spy.Armies), Array.Exists(spies, spy => spy.Strength), Array.Exists(spies, spy => spy.Places));
    }

    /// <summary>
    /// The tavern to which mercenaries and merchants go who visit a player. Of several it is the one with the most steps, then the one
    /// where the most people live, and then the one that comes first in the world, so everybody can tell which one it will be.
    /// </summary>
    /// <param name="from">Where they are. They only go where they can walk to. Null if they come from anywhere.</param>
    /// <returns>Null if the player has none for them.</returns>
    public Site? TavernFor(int player, GridPoint? from = null) =>
        State.Sites.Where(site => site.Owner == player && HostsAt(site) is not null)
            .OrderByDescending(site => site.Buildings.Count(building => Content.Buildings[building].Hosts is not null)).ThenByDescending(site => site.Followers)
            .FirstOrDefault(site => from is not { } start || start == site.Position || Pathfinder.Find(Map, start, site.Position) is not null);

    /// <summary>
    /// Whether an army keeps out of sight, so that no spy ever tells of it: one of nobody but stealthy squads, or one that somebody leads
    /// quietly. Whoever sees it from close by does so all the same, see <see cref="VisibilityOf"/>.
    /// </summary>
    public bool Hides(IReadOnlyCollection<Squad> squads) => squads.All(squad => Content.Units[squad.Unit].Stealthy) || QuietestOf(squads) is not null;

    /// <summary>
    /// The armies of rivals of which the spies of a player warn: all those close enough to one of their towns that could be there in time,
    /// for every such town the closest first. Of whoever hides they only tell while somebody of the player sees them.
    /// </summary>
    public virtual IReadOnlyList<SpyWarning> WarningsFor(int player)
    {
        SpyRules rules = Content.Rules.Spies;
        (Site Town, SpyDef Spies)[] towns = [.. State.Sites.Where(site => site.Owner == player).Select(site => (Town: site, Spies: SpiesAt(site)!)).Where(town => town.Spies is { Armies: true })];
        if (towns.Length == 0)
        {
            return [];
        }

        Lookout lookout = new(this, player);
        List<(SpyWarning Warning, int Cost)> found = [];
        foreach (Army army in State.Armies.Where(army => army.Owner != player && army.Owner != Player.Nobody && (!Hides(army.Squads) || lookout.Sees(army))))
        {
            int march = FullMovement(army.Squads);
            Lazy<TravelField> costs = new(() => TravelCosts(army, rules.Turns * march));
            foreach ((Site town, SpyDef spies) in towns.Where(town => Map.Grid.Distance(town.Town.Position, army.Position) <= rules.Reach))
            {
                // Nobody needs more than a step for a neighbour, however much it costs.
                int cost = Map.Grid.AreAdjacent(army.Position, town.Position) ? 0 : costs.Value.CostOf(town.Position);
                if (cost != Pathfinder.Unreachable)
                {
                    found.Add((new SpyWarning(town.Id, army.Owner, army.Position, Math.Max(1, ((cost - 1) / march) + 1), spies.Strength ? Guess(StrengthWhenRested(army)) : null), cost));
                }
            }
        }

        return [.. found.OrderBy(entry => entry.Cost).Select(entry => entry.Warning)];

        int Guess(int strength) => Math.Max(1, (strength + (rules.Guess / 2)) / rules.Guess) * rules.Guess;
    }

    /// <summary>The places of others of which the spies of a player know what stands there.</summary>
    public IReadOnlyList<Site> SpiedPlaces(int player)
    {
        Site[] towns = [.. State.Sites.Where(site => site.Owner == player && SpiesAt(site) is { Places: true })];
        return towns.Length == 0 ? [] : [.. State.Sites.Where(site => site.Owner != player && Array.Exists(towns, town => Map.Grid.Distance(town.Position, site.Position) <= Content.Rules.Spies.Reach))];
    }
}
