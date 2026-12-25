using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>Whom of its dead a computer player brings back in a temple, and when it builds one for that.</summary>
internal static class TempleLots
{
    /// <summary>
    /// The champion whose return makes the leading army the strongest for the gold, if that is not much more than squads of the same
    /// strength would cost. They come back in the closest temple that is not damaged and where the leading army is not kept from
    /// marching on.
    /// </summary>
    /// <param name="leading">The leading army of the player. Null for none.</param>
    /// <returns>Null for nobody.</returns>
    public static BringBackHero? ChooseReturn(CampaignView campaign, int player, Army? leading)
    {
        List<FallenHero> fallen = campaign.State.Players[player].Fallen;
        if (fallen.Count == 0 || (leading?.Position ?? campaign.State.Sites.Find(site => site.Owner == player)?.Position) is not { } from)
        {
            return null;
        }

        return fallen.Select(entry => (entry.Hero, Place: FindTemple(entry.Hero))).Where(offer => offer.Place is not null)
            .Select(offer => (offer.Hero, offer.Place, Price: campaign.PriceOfReturn(offer.Hero), Worth: campaign.WorthOfReturn(player, offer.Hero, leading)))
            .Where(offer => offer.Price <= FixedMath.ApplyBasisPoints(offer.Worth, campaign.Content.Rules.Opponent.HeroPremium)
                && CampaignAi.CanAfford(campaign, player, offer.Price, campaign.NetIncomeOnTheMarch(player, offer.Hero)))
            .OrderByDescending(offer => (long)offer.Worth * FixedMath.Whole / offer.Price).ThenBy(offer => offer.Hero.Id)
            .Select(offer => new BringBackHero(offer.Place!.Id, offer.Hero.Id)).FirstOrDefault();

        Site? FindTemple(Squad hero) => campaign.TemplesFor(player, hero, from)
            .FirstOrDefault(site => !site.IsResting && (campaign.ArmyFor(site) is not { } host || host != leading || CampaignView.MovementLeft(host.Squads) == 0));
    }

    /// <summary>
    /// The next building on the way to a temple, if somebody has fallen who had learned something and nowhere in the realm could they come
    /// back. For whoever has lost nobody a temple is a building like any other: it comes when it pays.
    /// </summary>
    /// <param name="builds">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <returns>Null for nothing.</returns>
    public static ConstructBuilding? ChooseBuilding(CampaignView campaign, int player, Predicate<BuildingDef>? builds)
    {
        CampaignState state = campaign.State;
        if (state.Players[player].Fallen.Where(entry => entry.Hero.Level >= campaign.Content.Rules.Opponent.TempleAfter).MaxBy(entry => entry.Hero.Level) is not { Hero: { } hero }
            || state.Sites.Exists(site => site.Owner == player && campaign.BringsBack(site, hero)))
        {
            return null;
        }

        (Site Site, IReadOnlyList<BuildingDef> Way)[] ways = [.. campaign.TemplesToBuild(player, hero)];
        if (Array.Exists(ways, way => way.Site.UnderWay.Exists(work => work.Building is { } building && way.Way.Any(step => step.Id == building))))
        {
            return null;
        }

        return ways.Where(way => way.Way.All(step => builds?.Invoke(step) != false) && campaign.OffersAt(way.Site).Contains(way.Way[0])
                && CampaignAi.CanAfford(campaign, player, way.Way[0].Price, Math.Min(campaign.NetIncomeOf(player), campaign.NetIncomeOnceBuilt(way.Site, way.Way[0]))))
            .Select(way => new ConstructBuilding(way.Site.Id, way.Way[0].Id)).FirstOrDefault();
    }
}
