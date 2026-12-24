using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>When a computer player builds healers, and what it has them do.</summary>
internal static class HealerLots
{
    /// <summary>
    /// An army of the player whom healers should heal now. That costs it the rest of its march, so it only wants it once a good part of
    /// it is wounded, or if it stays anyway. It is worth more than anything else, because the same strength in recruits would cost ten
    /// times as much. So it only has to leave enough gold for the next turn.
    /// </summary>
    /// <returns>Null for none.</returns>
    public static HealArmy? ChooseHealing(CampaignView campaign, int player)
    {
        int gold = campaign.State.Players[player].Gold;
        return campaign.HealersOf(player)
            .Where(site => campaign.ArmyFor(site) is { } army && (IsWounded(campaign, army) || CampaignView.MovementLeft(army.Squads) == 0)
                && campaign.HealingOfferAt(site) is { Refusal: null } offer && gold - offer.Price + Math.Min(0, campaign.NetIncomeOf(player)) >= 0)
            .Select(site => new HealArmy(site.Id)).FirstOrDefault();
    }

    /// <summary>
    /// The champion whose return makes the leading army the strongest for the gold, if that is not much more than squads of the same
    /// strength would cost. They come back where the leading army is not kept from marching on.
    /// </summary>
    /// <param name="leading">The leading army of the player. Null for none.</param>
    /// <returns>Null for nobody.</returns>
    public static BringBackHero? ChooseReturn(CampaignView campaign, int player, Army? leading)
    {
        List<FallenHero> fallen = campaign.State.Players[player].Fallen;
        if (fallen.Count == 0 || campaign.HealersOf(player).FirstOrDefault(site => !site.IsResting && (campaign.ArmyFor(site) is not { } host || host != leading || CampaignView.MovementLeft(host.Squads) == 0)) is not { } place)
        {
            return null;
        }

        return fallen.Select(entry => (entry.Hero, Price: campaign.PriceOfReturn(entry.Hero), Worth: campaign.WorthOfReturn(player, entry.Hero, leading)))
            .Where(offer => offer.Price <= FixedMath.ApplyBasisPoints(offer.Worth, campaign.Content.Rules.Opponent.HeroPremium)
                && CampaignAi.CanAfford(campaign, player, offer.Price, campaign.NetIncomeOnTheMarch(player, offer.Hero)))
            .OrderByDescending(offer => (long)offer.Worth * FixedMath.Whole / offer.Price).ThenBy(offer => offer.Hero.Id)
            .Select(offer => new BringBackHero(place.Id, offer.Hero.Id)).FirstOrDefault();
    }

    /// <summary>
    /// The next building on the way to healers, if the player has none and somebody has fallen who had learned something. Whoever has lost
    /// nobody only builds the healers themselves, where everything else stands that they need, and with gold to spare: enough for the
    /// dearest recruit as well, and an army that has enough squads. Otherwise every player would begin with the same tower.
    /// </summary>
    /// <param name="home">The town where the player builds what helps the whole realm.</param>
    /// <param name="needsSquads">Whether other squads come first for now.</param>
    /// <param name="builds">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <returns>Null for nothing.</returns>
    public static ConstructBuilding? ChooseBuilding(CampaignView campaign, int player, Site home, bool needsSquads, Predicate<BuildingDef>? builds)
    {
        CampaignState state = campaign.State;
        GameContent content = campaign.Content;
        bool isUrgent = state.Players[player].Fallen.Exists(entry => entry.Hero.Level >= content.Rules.Opponent.HealersAfter);
        if ((needsSquads && !isUrgent) || state.Sites.Exists(site => site.Owner == player && (campaign.HealingAt(site) > 0 || site.UnderWay.Exists(work => work.Building is { } building && content.Buildings[building].Healing > 0))))
        {
            return null;
        }

        BuildingDef? next = content.Buildings.Values.Where(building => building.Healing > 0 && builds?.Invoke(building) != false && campaign.PlaceOf(home).HasRoomFor(building))
            .Select(building => content.NeededFor(building, home.Buildings)).OrderBy(way => way.Sum(step => step.Price)).ThenBy(way => way[^1].Id, StringComparer.Ordinal)
            .FirstOrDefault()?[0];
        if (next is null || (next.Healing == 0 && !isUrgent) || builds?.Invoke(next) == false || !campaign.OffersAt(home).Contains(next))
        {
            return null;
        }

        int spared = isUrgent ? 0
            : state.Sites.Where(site => site.Owner == player).SelectMany(site => campaign.TroopsReadyAt(site).Select(unit => campaign.PriceAt(site, unit))).DefaultIfEmpty().Max();
        int perTurn = Math.Min(campaign.NetIncomeOf(player), campaign.NetIncomeOnceBuilt(home, next));
        return CampaignAi.CanAfford(campaign, player, next.Price + spared, perTurn) ? new ConstructBuilding(home.Id, next.Id) : null;
    }

    /// <summary>
    /// The place of the player where healers could heal an army today that is badly wounded. Like for smiths, it never goes farther for
    /// them than it can march in this turn.
    /// </summary>
    /// <param name="costs">What it costs the army to go anywhere.</param>
    /// <returns>Null for none.</returns>
    public static Site? FindHealers(CampaignView campaign, Army army, TravelField costs) => !IsWounded(campaign, army) ? null
        : campaign.HealersOf(army.Owner).Where(site => !site.IsResting && site.Position != army.Position && costs.IsWithin(site.Position, CampaignView.MovementLeft(army.Squads) - 1))
            .MinBy(site => costs.CostOf(site.Position));

    private static bool IsWounded(CampaignView campaign, Army army)
    {
        int whole = army.Squads.Sum(campaign.WorthOf);
        return whole - campaign.WorthLeftOf(army.Squads) >= FixedMath.ApplyBasisPoints(whole, campaign.Content.Rules.Opponent.HealAt);
    }
}
