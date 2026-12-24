using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>
/// How a computer player lets its champions steal from places of others and damage them. It never sends its lord, and only does what
/// mostly works. Whoever does it cannot march on in that turn. A place that nobody guards is there to be taken, not to be robbed.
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
            && (offer.Army.Squads.Count > 1 ? haveMarched : !threats.IsDangerous(offer.Army.Position, offer.Army)))
        .OrderByDescending(offer => WorthOf(campaign, offer)).ThenBy(offer => offer.Site.Id, StringComparer.Ordinal).ThenBy(offer => offer.Ability.Id, StringComparer.Ordinal).ThenBy(offer => offer.Squad.Id)
        .Select(offer => new DoDeed(offer.Army.Id, offer.Squad.Id, offer.Ability.Id, offer.Site.Id)).FirstOrDefault();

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
        return IsAboutToFall(campaign, offer.Site, offer.Army.Owner) ? 2 * made : made / 2;
    }

    /// <summary>Whether an army of a player that is stronger than all who defend a place could be there within two turns.</summary>
    private static bool IsAboutToFall(CampaignView campaign, Site site, int player)
    {
        int theirs = campaign.StrengthOf(campaign.DefendersAt(site.Position));
        return campaign.State.Armies.Where(army => army.Owner == player && campaign.StrengthOf(army.Squads) > theirs)
            .Any(army => campaign.TravelCosts(army).IsWithin(site.Position, 2 * campaign.FullMovement(army.Squads)));
    }
}
