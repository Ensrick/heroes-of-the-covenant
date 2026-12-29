using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// Leads one champion who does nothing but steal, as a player could: always to the lair or the place of a rival that brings the most
/// gold for each day until then, as far as the player knows any. The champion rests while another failure would be too much, and
/// does not look out for enemies.
/// </summary>
internal sealed class ThiefByHand(Campaign campaign, Squad champion)
{
    /// <summary>What is farther away than so many days is not worth the way.</summary>
    private const int MostDays = 6;

    private readonly AbilityDef _steal = campaign.AbilitiesOf(champion).First(ability => ability.Deed == DeedKind.Steal);

    /// <summary>Gives the orders of one turn, before anybody else of that player gets any.</summary>
    /// <returns>Whether the champion is still there, and all that has happened.</returns>
    public (bool IsAlive, IReadOnlyList<CampaignEvent> Events) PlayTurn()
    {
        if (campaign.State.Armies.Find(army => army.Squads.Contains(champion)) is not { } army)
        {
            return (false, []);
        }

        List<CampaignEvent> events = [];
        if (FindGoal(army) is var (site, tile))
        {
            if (tile != army.Position)
            {
                events.AddRange(campaign.Execute(new MoveArmy(army.Id, tile)).Events);
            }

            events.AddRange(campaign.Execute(new DoDeed(army.Id, champion.Id, _steal.Id, site.Id)).Events);
        }

        // Otherwise the computer, who leads everybody else, would lead them too.
        champion.Movement = 0;
        return (true, events);
    }

    /// <summary>The best place, and the closest tile from which they could steal there.</summary>
    private (Site Site, GridPoint Tile)? FindGoal(Army army)
    {
        DeedRules rules = campaign.Content.Rules.Deeds!;
        PlayerView view = campaign.ViewOf(army.Owner);
        int day = view.FullMovement([champion]);
        TravelField costs = view.TravelCosts(army, MostDays * day);
        return view.State.Sites
            .Select(site => (Site: site, Tile: view.Map.Grid.TilesWithin(site.Position, rules.Reach)
                .Where(tile => tile == army.Position || (view.SiteAt(tile) is null && view.ArmyAt(tile) is null && costs.IsWithin(tile, MostDays * day)))
                .OrderBy(costs.CostOf).Select(tile => (GridPoint?)tile).FirstOrDefault()))
            .Where(way => way.Tile is not null)
            .Select(way => (way.Site, Tile: way.Tile!.Value, Offer: view.DeedAt(new Army { Id = army.Id, Owner = army.Owner, Position = way.Tile.Value, Squads = [champion] }, champion, _steal, way.Site)))
            .Where(way => way.Offer.Refusal is null)
            .OrderByDescending(way => GoldOf(way.Offer) * (way.Offer.Odds / 10_000d) / Math.Max(1, Math.Ceiling((costs.CostOf(way.Tile) + rules.Movement) / (double)day)))
            .Select(way => ((Site, GridPoint)?)(way.Site, way.Tile)).FirstOrDefault();

        // Nobody sees from outside how much gold is in a lair, but everybody knows what there is in others like it.
        int GoldOf(DeedOffer offer) => offer.Gold ?? rules.FromLairWith(view.PlaceOf(offer.Site).UsualLoot, offer.Ability.Better);
    }
}
