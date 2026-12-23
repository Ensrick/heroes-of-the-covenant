using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>Weapons and armour for a whole squad that a merchant sells at a place.</summary>
/// <param name="Number">Which of all sets at that place it is, counted from 0.</param>
/// <param name="Taker">Who in the army that stands there would take it. Null if there is nobody.</param>
/// <param name="Refusal">Why nobody can buy it, however much gold they have, as the key of a text. Null if somebody can.</param>
public sealed record SetOffer(int Number, Kit Set, int Price, Squad? Taker, string? Refusal);

/// <content>The sets that merchants sell, for how much, and for whom they would be.</content>
public partial class CampaignView
{
    /// <summary>
    /// The sets that merchants at a place sell. They have no use for whoever is not there, so an army of the owner has to stand
    /// at the place, and somebody in it has to be better off with them. That is the same squad as if they had found it.
    /// </summary>
    public IReadOnlyList<SetOffer> SetOffersAt(Site site) => SetOffers(MerchantsAt(site), ArmyFor(site));

    /// <summary>The same for merchants on the road with whom an army stands.</summary>
    public IReadOnlyList<SetOffer> SetOffersFor(Army army) => SetOffers(MerchantsWith(army), army);

    private SetOffer[] SetOffers(IReadOnlyList<Traveller> merchants, Army? army)
    {
        return [.. merchants.SelectMany(merchant => merchant.Sets).Select((set, number) => Offer(set, number, army is null ? null : TakerOf(set, army)))];

        SetOffer Offer(Kit set, int number, Squad? taker) => new(
            number, set, (set.Craft * Content.Rules.Travellers.SetPrice) + (set.Blessing * Content.Rules.Travellers.BlessingPrice), taker, army is null ? "refusal.no-army-here" : taker is null ? "refusal.nobody-better-off" : null);
    }
}
