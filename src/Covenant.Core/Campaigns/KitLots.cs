using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>How a computer player buys better weapons and armour, and has them enchanted.</summary>
internal static class KitLots
{
    /// <summary>
    /// A set of a merchant may cost this much more than what it makes of the squad that takes it, in basis points. Better squads
    /// need no more followers and no more goods, and nobody has to stay anywhere for a set.
    /// </summary>
    private const int DearestSet = 15_000;

    /// <summary>
    /// What the leading army of the player should buy next where it stands, at a place or on the road. Merchants come first,
    /// because whoever takes their sets can march on.
    /// </summary>
    /// <returns>Null for nothing.</returns>
    public static CampaignCommand? Choose(CampaignView campaign, int player, Army leading) =>
        ChooseSet(campaign, player, campaign.SetOffersFor(leading)) is { } met ? new BuySetOnTheRoad(leading.Id, met.Number)
            : campaign.SiteAt(leading.Position) is not { } site || site.Owner != player ? null
            : ChooseSet(campaign, player, campaign.SetOffersAt(site)) is { } found ? new BuySet(site.Id, found.Number)
            : ChooseGear(campaign, player, leading, site);

    /// <summary>
    /// The set of a merchant that makes the most of a squad there. The gold has to last, and it must not cost much more than what
    /// it is good for.
    /// </summary>
    /// <returns>Null for none.</returns>
    private static SetOffer? ChooseSet(CampaignView campaign, int player, IReadOnlyList<SetOffer> offers)
    {
        if (offers.Count == 0)
        {
            return null;
        }

        int perTurn = campaign.NetIncomeOf(player);
        return offers
            .Where(offer => offer is { Refusal: null, Taker: { } taker } && offer.Price <= FixedMath.ApplyBasisPoints(campaign.GainFrom(offer.Set, taker), DearestSet)
                && CampaignAi.CanAfford(campaign, player, offer.Price, perTurn))
            .OrderByDescending(offer => campaign.GainFrom(offer.Set, offer.Taker!)).ThenBy(offer => offer.Price).ThenBy(offer => offer.Number)
            .FirstOrDefault();
    }

    /// <summary>
    /// The squad that the workshops equip next, the dearest first, while the leading army of the player stands where they are, and
    /// after all of them the one for which the Enchanter works next. Everybody goes on fighting as they do, and gets only what
    /// is worth its price for them, kind by kind. It costs the army the rest of its march, so it only begins with it when the gold is enough for at
    /// least half of those who could get something better. If somebody has to stay anyway, every single one is worth it.
    /// </summary>
    /// <returns>Null when nobody can be equipped, or it is not worth the time.</returns>
    private static CampaignCommand? ChooseGear(CampaignView campaign, int player, Army leading, Site site)
    {
        bool staysAnyway = CampaignView.MovementLeft(leading.Squads) == 0;
        return campaign.MadeAt(site) != GearKinds.None && NextOf(campaign, player, leading.Squads.Select(squad => OfferFor(campaign, squad, site)), staysAnyway) is { } next
                ? new ForgeKit(site.Id, next.Squad.Id, Kinds: KindsFor(campaign, next.Squad, site))
            : campaign.EnchanterAt(site) > 0 && NextOf(campaign, player, leading.Squads.Select(squad => EnchantingFor(campaign, squad, site)), staysAnyway) is { } enchanted
                ? new EnchantKit(site.Id, enchanted.Squad.Id, campaign.KindsWorthEnchanting(enchanted.Squad, site))
            : null;
    }

    /// <summary>
    /// A squad of any other army that gets better things before it sets out, because leading armies are seldom at home. It costs
    /// them one day, so nobody waits as long as the leading army needs them soon. An army with somebody who could march and would
    /// get nothing sets out at once: otherwise it would wait for ever, as long as somebody new joins it every day.
    /// </summary>
    /// <returns>Null for nobody.</returns>
    public static CampaignCommand? ChooseAtHome(CampaignView campaign, int player, Army leading)
    {
        if (leading.Squads.Count < campaign.Content.Rules.Opponent.Reserve)
        {
            return null;
        }

        int? perTurn = null;
        return campaign.State.Armies.Where(army => army.Owner == player && army != leading).Select(NextIn).FirstOrDefault(order => order is not null);

        CampaignCommand? NextIn(Army army)
        {
            if (campaign.SiteAt(army.Position) is not { } site || site.Owner != player || campaign.MadeAt(site) == GearKinds.None)
            {
                return null;
            }

            (KitOffer Forged, KitOffer Enchanted)[] offers = [.. army.Squads.Select(squad => IsRested(squad) ? (OfferFor(campaign, squad, site), EnchantingFor(campaign, squad, site))
                : (new KitOffer(squad, 0, "refusal.too-tired"), new KitOffer(squad, 0, "refusal.too-tired")))];
            return Array.Exists(offers, offer => offer.Forged.Squad.Movement > 0 && !IsWanted(offer.Forged) && !IsWanted(offer.Enchanted)) ? null
                : Array.Find(offers, offer => IsWanted(offer.Forged)) is { Forged: { } forged } ? new ForgeKit(site.Id, forged.Squad.Id, Kinds: KindsFor(campaign, forged.Squad, site))
                : Array.Find(offers, offer => IsWanted(offer.Enchanted)) is { Enchanted: { } enchanted } ? new EnchantKit(site.Id, enchanted.Squad.Id, campaign.KindsWorthEnchanting(enchanted.Squad, site))
                : null;
        }

        // Whoever stays today has time for the Enchanter as well.
        bool IsRested(Squad squad) => squad.StaysToday || squad.Movement >= campaign.Content.Units[squad.Unit].March;

        bool IsWanted(KitOffer offer) => offer.Refusal is null && CampaignAi.CanAfford(campaign, player, offer.Price, perTurn ??= campaign.NetIncomeOf(player));
    }

    /// <summary>What the workshops of a place can do for a squad, without anything that is not worth its price for it.</summary>
    private static KitOffer OfferFor(CampaignView campaign, Squad squad, Site site) => campaign.SmithOfferFor(squad, site, kinds: KindsFor(campaign, squad, site));

    /// <summary>The same for the Enchanter there.</summary>
    private static KitOffer EnchantingFor(CampaignView campaign, Squad squad, Site site) => campaign.EnchantOfferFor(squad, site, campaign.KindsWorthEnchanting(squad, site));

    /// <summary>The kinds of better things that make more of a squad than they cost.</summary>
    private static GearKinds KindsFor(CampaignView campaign, Squad squad, Site site) =>
        Kit.Kinds.Where(kind => campaign.SmithOfferFor(squad, site, kinds: Enumerable.Repeat(kind, 1).Together()) is { Then: { } then } offer
            && campaign.GainFrom(then, squad) >= offer.Price).Together();

    /// <summary>
    /// The place of the player where workshops and Enchanter could equip most of the leading army today, for gold that is there. Armies that win
    /// are seldom at home, so without this hardly anybody would ever have better weapons. It never goes farther for them than
    /// it can march in this turn, and never for a few newcomers.
    /// </summary>
    /// <param name="costs">What it costs the army to go anywhere.</param>
    /// <returns>Null for none.</returns>
    public static Site? FindSmiths(CampaignView campaign, Army leading, TravelField costs)
    {
        if (leading.Squads.Count < campaign.Content.Rules.Opponent.GearAfter)
        {
            return null;
        }

        // Whoever arrives without any march left could only be equipped in the next turn.
        int march = CampaignView.MovementLeft(leading.Squads);
        int couldWear = leading.Squads.Count(squad => campaign.Content.Units[squad.Unit].Arms is not null);
        return campaign.State.Sites
            .Where(site => site.Owner == leading.Owner && site.Position != leading.Position && campaign.MadeAt(site) != GearKinds.None && costs.IsWithin(site.Position, march - 1))
            .Select(site => (Site: site, Offers: (KitOffer[])[.. leading.Squads.Select(squad => CampaignView.Both(OfferFor(campaign, squad, site), EnchantingFor(campaign, squad, site))).Where(offer => offer.Refusal is null)]))
            .Where(place => 2 * place.Offers.Length >= couldWear && NextOf(campaign, leading.Owner, place.Offers, staysAnyway: false) is not null)
            .OrderByDescending(place => place.Offers.Sum(offer => campaign.GainFrom(offer.Then!, offer.Squad))).ThenBy(place => costs.CostOf(place.Site.Position)).ThenBy(place => place.Site.Id, StringComparer.Ordinal)
            .Select(place => place.Site).FirstOrDefault();
    }

    /// <summary>The dearest squad that the gold is enough for, if it is also enough for half of all.</summary>
    /// <param name="staysAnyway">Whether the army cannot go anywhere today, so that every single squad is worth it.</param>
    private static KitOffer? NextOf(CampaignView campaign, int player, IEnumerable<KitOffer> all, bool staysAnyway)
    {
        KitOffer[] offers = [.. all.Where(offer => offer.Refusal is null).OrderByDescending(offer => offer.Price).ThenBy(offer => offer.Squad.Id)];
        int perTurn = campaign.NetIncomeOf(player);
        return staysAnyway || 2 * CampaignView.Affordable(offers, campaign.GoldOf(player)).Count >= offers.Length
            ? Array.Find(offers, offer => CampaignAi.CanAfford(campaign, player, offer.Price, perTurn)) : null;
    }
}
