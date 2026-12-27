using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>
/// What a computer player does for those who cast. Only some champions do, and all others have no use for libraries and for artifacts
/// that only give mana. So it buys none of that before it has somebody who casts, and calls somebody once a town of its own lends mana.
/// </summary>
internal static class CasterLots
{
    /// <summary>
    /// Whether nobody but a caster has any use for a building. What its district begins with is for everybody, because it brings those
    /// who cast.
    /// </summary>
    public static bool IsForCasters(GameContent content, BuildingDef building) =>
        content.Teaches(building) && content.FirstOf(building.District) != building
            && !building.Pays && building.Room == 0 && !content.Units.Values.Any(unit => unit.Building == building.Id);

    /// <summary>Whether an artifact does nothing for somebody without mana.</summary>
    public static bool IsForCasters(ArtifactDef artifact) =>
        artifact is { Mana: > 0, Army: null, Bearer: null, March: 0, Sight: 0, Healing: 0, Loot: 0 };

    /// <summary>
    /// The one town of a player whose libraries and towers are for those who cast, because nobody learns anything from those of another
    /// town: the one that teaches the most already, then the one that most of them come from, then the one that is building something
    /// for them, and at last the one that gets everything else.
    /// </summary>
    /// <param name="home">The town that gets what helps the whole realm.</param>
    /// <returns>Without a town in which somebody who casts could join it is that one.</returns>
    public static Site? SchoolOf(CampaignView campaign, int player, Site? home) =>
        campaign.State.Sites.Where(site => site.Owner == player && BringsCasters(campaign, site))
            .OrderByDescending(town => campaign.LessonsAt(town).Count())
            .ThenByDescending(town => campaign.CastersFrom(town))
            .ThenByDescending(town => campaign.UnderWayAt(town).Count(campaign.Content.Teaches))
            .ThenBy(town => town == home ? 0 : 1)
            .FirstOrDefault() ?? home;

    /// <summary>Whether somebody casts who learns what is built in a town.</summary>
    public static bool TeachesAnybody(CampaignView campaign, Site? school) => school is not null && campaign.CastersFrom(school) > 0;

    /// <summary>
    /// A champion who casts, from the town that teaches them. Nobody else would use the mana that a building there lends and that has to
    /// be paid for.
    /// </summary>
    /// <param name="school">See <see cref="SchoolOf"/>.</param>
    /// <param name="joins">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <returns>Null while somebody casts who comes from there, while no building there lends mana, and when nobody who casts can come, or for too much gold.</returns>
    public static CampaignCommand? Hire(CampaignView campaign, int player, Site school, Predicate<UnitDef>? joins)
    {
        if (TeachesAnybody(campaign, school) || campaign.RecruitsLeftAt(school) == 0 || !campaign.BuildingsAt(school).Any(building => building.Mana > 0))
        {
            return null;
        }

        return campaign.TroopsReadyAt(school).Where(unit => unit.Mana > 0 && joins?.Invoke(unit) != false).Select(unit => (Unit: unit, Price: campaign.PriceAt(school, unit)))
            .Where(offer => CampaignAi.CanAfford(campaign, player, offer.Price, campaign.NetIncomeOnTheMarch(school, offer.Unit)))
            .OrderBy(offer => offer.Price)
            .Select(offer => new RecruitSquad(school.Id, offer.Unit.Id))
            .FirstOrDefault();
    }

    /// <summary>Whether somebody who casts can join in a town one day, and learn there.</summary>
    private static bool BringsCasters(CampaignView campaign, Site site) => campaign.PlaceOf(site).HasGuilds && campaign.RecruitsAt(site).Any(unit => unit.Mana > 0);
}
