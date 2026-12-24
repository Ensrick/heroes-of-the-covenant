using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// How a computer player lets its champions steal from places of others and damage them. It never sends its lord, and only does what
/// mostly works. Whoever does it cannot march on in that turn. A place that nobody guards is there to be taken, not to be robbed, and
/// so is a lair that an army of its own can clear soon, because then all the gold is there for it.
/// </summary>
internal static class DeedLots
{
    /// <summary>With worse odds it waits for a better day, in basis points.</summary>
    private const int GoodOdds = 7500;

    /// <summary>The best deed in reach.</summary>
    /// <param name="haveMarched">
    /// Whether nobody marches any more in this turn. Before that only champions who are alone do anything, because a whole army would
    /// have to wait for them.
    /// </param>
    /// <returns>Null when nobody can do anything, or whoever could would better run.</returns>
    public static DoDeed? Choose(CampaignView campaign, int player, Threats threats, bool haveMarched) => campaign.State.Sites
        .SelectMany(site => campaign.DeedsAt(site, player))
        .Where(offer => offer.Refusal is null && offer.Odds >= GoodOdds && offer.Squad.Id != campaign.State.Players[player].Lord && campaign.DefendersAt(offer.Site.Position).Count > 0
            && (offer.Army.Squads.Count > 1 ? haveMarched : !threats.IsDangerous(offer.Army.Position, offer.Army)) && !IsOursSoon(campaign, offer))
        .OrderByDescending(offer => WorthOf(campaign, offer)).ThenBy(offer => offer.Site.Id, StringComparer.Ordinal).ThenBy(offer => offer.Ability.Id, StringComparer.Ordinal).ThenBy(offer => offer.Squad.Id)
        .Select(offer => new DoDeed(offer.Army.Id, offer.Squad.Id, offer.Ability.Id, offer.Site.Id)).FirstOrDefault();

    /// <summary>
    /// Sends a champion ahead, alone, who can still do something at a place today once they are there, or at a place of a rival
    /// tomorrow. Afterwards they come back to the others like everybody who is alone.
    /// </summary>
    /// <param name="isBusy">Whether an army needs everybody today.</param>
    /// <returns>Null when nothing is close enough, or somebody could attack them where they would stand then.</returns>
    public static MoveArmy? GoThere(CampaignView campaign, int player, Threats threats, Predicate<Army> isBusy)
    {
        if (campaign.Content.Rules.Deeds is not { } rules)
        {
            return null;
        }

        Torus grid = campaign.Map.Grid;
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner == player))
        {
            foreach (Squad champion in army.Squads.Where(squad => squad.Id != campaign.State.Players[player].Lord && squad.Movement > rules.Movement))
            {
                AbilityDef[] deeds = [.. campaign.AbilitiesOf(champion).Where(ability => ability.Deed is not null)];
                if (deeds.Length == 0)
                {
                    continue;
                }

                int today = champion.Movement - rules.Movement;
                int tomorrow = today + campaign.FullMovement([champion]);
                Army alone = AloneAt(army, champion, army.Position);
                TravelField costs = campaign.TravelCosts(alone, tomorrow);
                (DeedOffer Offer, GridPoint Tile)? best = campaign.State.Sites
                    .Where(site => !campaign.IsOnWatch(site) && grid.Distance(army.Position, site.Position) <= MarchTo(site) + rules.Reach && campaign.DefendersAt(site.Position).Count > 0)
                    .Select(site => (Site: site, Tile: ClosestTo(site, costs, MarchTo(site))))
                    .Where(way => way.Tile is { } tile && (costs.CostOf(tile) <= today || CanRestOnTheWay(alone, tile, costs)))
                    .SelectMany(way => deeds, (way, deed) => (Offer: campaign.DeedAt(AloneAt(army, champion, way.Tile!.Value), champion, deed, way.Site), Tile: way.Tile!.Value))
                    .Where(way => way.Offer.Refusal is null && way.Offer.Odds >= GoodOdds && !threats.IsDangerous(way.Tile, way.Offer.Army) && !IsOursSoon(campaign, way.Offer))
                    .OrderBy(way => costs.CostOf(way.Tile) > today).ThenByDescending(way => WorthOf(campaign, way.Offer)).ThenBy(way => way.Offer.Site.Id, StringComparer.Ordinal)
                    .Select(way => ((DeedOffer, GridPoint)?)way).FirstOrDefault();
                if (best is { } goal && !isBusy(army))
                {
                    return new MoveArmy(army.Id, goal.Tile, [champion.Id]);
                }

                int MarchTo(Site site) => site.Owner == Player.Nobody ? today : tomorrow;
            }
        }

        return null;

        // The free tile from which they can reach the place and that costs the least of their march.
        GridPoint? ClosestTo(Site site, TravelField costs, int march) => grid.TilesWithin(site.Position, rules.Reach)
            .Where(tile => campaign.SiteAt(tile) is null && campaign.ArmyAt(tile) is null && costs.CostOf(tile) <= march)
            .OrderBy(costs.CostOf).ThenBy(grid.IndexOf).Select(tile => (GridPoint?)tile).FirstOrDefault();

        bool CanRestOnTheWay(Army alone, GridPoint tile, TravelField costs) => campaign.PlanTravel(alone, tile, costs: costs) is { ReachableSteps: > 0 and int steps } plan
            && plan.Path.Steps[steps - 1].Point is var rest && campaign.SiteAt(rest) is null && !threats.IsDangerous(rest, alone);

        static Army AloneAt(Army army, Squad champion, GridPoint tile) => new() { Id = army.Id, Owner = army.Owner, Position = tile, Squads = [champion] };
    }

    /// <summary>
    /// Gold that a deed is worth, more or less. Somebody who loses what a place makes is as far behind as if it had been stolen, but
    /// the gold is better in the own hands. Before an attack it is the other way round, because nobody joins the guards there.
    /// </summary>
    private static int WorthOf(CampaignView campaign, DeedOffer offer)
    {
        PlaceDef place = campaign.PlaceOf(offer.Site);
        if (offer.Ability.Deed == DeedKind.Steal)
        {
            // Nobody sees from outside how much gold is in a lair, but everybody knows what there is in others like it.
            int gold = offer.Gold ?? FixedMath.ApplyBasisPoints(place.UsualLoot, campaign.Content.Rules.Deeds!.LairShare);
            return FixedMath.ApplyBasisPoints(gold, offer.Odds);
        }

        int made = FixedMath.ApplyBasisPoints(campaign.StealableAt(offer.Site), offer.Odds);
        return IsAboutToFall(campaign, offer) ? 2 * made : made / 2;
    }

    private static bool IsOursSoon(CampaignView campaign, DeedOffer offer) => offer.Site.Owner == Player.Nobody && IsAboutToFall(campaign, offer);

    /// <summary>
    /// Whether an army of the same player that dares to attack the place could be there within two turns. Whoever is alone goes back to
    /// the others instead of taking it.
    /// </summary>
    private static bool IsAboutToFall(CampaignView campaign, DeedOffer offer)
    {
        OpponentRules rules = campaign.Content.Rules.Opponent;
        int player = offer.Army.Owner;
        long needed = campaign.StrengthOf(campaign.DefendersAt(offer.Site.Position)) * (long)(offer.Site.Owner == Player.Nobody ? rules.SiteOdds : campaign.State.Players[player].RivalOdds ?? rules.RivalOdds);
        return campaign.State.Armies
            .Where(army => army.Owner == player && (army.Squads.Count > 1 || army.Squads[0].Id != offer.Squad.Id) && campaign.StrengthOf(army.Squads) * (long)FixedMath.Whole >= needed)
            .Any(army => campaign.TravelCosts(army).IsWithin(offer.Site.Position, 2 * campaign.FullMovement(army.Squads)));
    }
}
