using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>
/// What a computer player does for those who cast. Only some champions do, and all others have no use for libraries and for artifacts
/// that only give mana. So it buys none of that before it has somebody who casts, and calls somebody once its realm lends mana.
/// </summary>
internal static class CasterLots
{
    /// <summary>
    /// Whether nobody but a caster has any use for a building. What its district begins with is for everybody, because it brings those
    /// who cast.
    /// </summary>
    public static bool IsForCasters(GameContent content, BuildingDef building) =>
        (building.Mana > 0 || content.Spells.Values.Any(spell => spell.Building == building.Id)) && content.FirstOf(building.District) != building
            && !building.Pays && building.Room == 0 && !content.Units.Values.Any(unit => unit.Building == building.Id);

    /// <summary>Whether an artifact does nothing for somebody without mana.</summary>
    public static bool IsForCasters(ArtifactDef artifact) =>
        artifact is { Mana: > 0, Army: null, Bearer: null, March: 0, Sight: 0, Healing: 0, Loot: 0 };

    /// <summary>
    /// A champion who casts, as close as possible to the leading army and where that costs least. Nobody else would use the mana that a
    /// building lends and that has to be paid for.
    /// </summary>
    /// <param name="places">Where squads could join, the closest to the leading army first.</param>
    /// <param name="joins">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <returns>Null while somebody casts already, while no building lends mana, and when nobody who casts can come, or for too much gold.</returns>
    public static CampaignCommand? Hire(CampaignView campaign, int player, IEnumerable<Site> places, Predicate<UnitDef>? joins)
    {
        if (campaign.HasCaster(player) || !campaign.LendsMana(player))
        {
            return null;
        }

        return places.Where(site => campaign.RecruitsLeftAt(site) > 0)
            .SelectMany(site => campaign.TroopsReadyAt(site).Where(unit => unit.Mana > 0 && joins?.Invoke(unit) != false), (site, unit) => (Site: site, Unit: unit, Price: campaign.PriceAt(site, unit)))
            .Where(offer => CampaignAi.CanAfford(campaign, player, offer.Price, campaign.NetIncomeOnTheMarch(offer.Site, offer.Unit)))
            .OrderBy(offer => offer.Price)
            .Select(offer => new RecruitSquad(offer.Site.Id, offer.Unit.Id))
            .FirstOrDefault();
    }
}
