using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <content>Which temples bring back champions who have fallen. The rules, the windows and the computer all ask here.</content>
public partial class CampaignView
{
    /// <summary>The faith of the people of a place, which is that of its temples. Where nobody but the owner has a say, it is theirs.</summary>
    public string FaithAt(Site site) => PeopleOf(site).Faith;

    /// <summary>The faith of a squad of a player: its own, or that of whom it follows.</summary>
    public string FaithOf(int player, Squad squad) => squad.Faith ?? State.Players[player].Faction.Faith;

    /// <summary>Whether anybody who has fallen can come back at a place. For whom that is, see <see cref="BringsBack"/>.</summary>
    public bool HasTemple(Site site) => PlaceOf(site).BringsBack || site.Buildings.Exists(building => Content.Buildings[building].BringsBack);

    /// <summary>
    /// Whether a champion of the owner who has fallen can come back at this place: a temple stands here, and they share the faith of the
    /// place. A temple of another faith only takes them in as long as their player has no place at all where one of their own could
    /// stand. So nobody is ever lost for good because of their faith.
    /// </summary>
    public bool BringsBack(Site site, Squad hero) => HasTemple(site) && TakesIn(site, hero);

    /// <summary>
    /// The places of a player where a champion who has fallen can come back, those closest to a tile first, and those last where nobody
    /// does today because somebody has damaged the place, see <see cref="Site.IsResting"/>.
    /// </summary>
    public IReadOnlyList<Site> TemplesFor(int player, Squad hero, GridPoint from) =>
        [.. State.Sites.Where(site => site.Owner == player && BringsBack(site, hero)).OrderBy(site => site.IsResting).ThenBy(site => Map.Grid.Distance(site.Position, from))
            .ThenBy(site => site.Id, StringComparer.Ordinal)];

    /// <summary>
    /// The places of a player where a temple could be built that brings back a champion who has fallen, or is being built already, with
    /// everything that is missing there before it stands. The cheapest way comes first.
    /// </summary>
    public IReadOnlyList<(Site Site, IReadOnlyList<BuildingDef> Way)> TemplesToBuild(int player, Squad hero) =>
        [.. State.Sites.Where(site => site.Owner == player && !HasTemple(site) && TakesIn(site, hero))
            .SelectMany(site => TemplesOf(site), (site, temple) => (Site: site, Way: Content.NeededFor(temple, site.Buildings.Concat(UnderWayAt(site).Select(building => building.Id)).Except([temple.Id]))))
            .OrderByDescending(offer => offer.Site.UnderWay.Exists(work => work.Building == offer.Way[^1].Id)).ThenBy(offer => offer.Way.Sum(building => building.Price))
            .ThenBy(offer => offer.Site.Id, StringComparer.Ordinal).ThenBy(offer => offer.Way[^1].Id, StringComparer.Ordinal)];

    private bool TakesIn(Site site, Squad hero)
    {
        string faith = FaithOf(site.Owner, hero);
        return FaithAt(site) == faith || !State.Sites.Exists(other => other.Owner == site.Owner && FaithAt(other) == faith && (HasTemple(other) || TemplesOf(other).Any()));
    }

    /// <summary>The buildings that would bring somebody back and that have room at a place.</summary>
    private IEnumerable<BuildingDef> TemplesOf(Site site) => Content.Buildings.Values.Where(building => building.BringsBack && PlaceOf(site).HasRoomFor(building));
}
