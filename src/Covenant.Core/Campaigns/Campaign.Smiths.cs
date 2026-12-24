using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>How workshops equip the army that stands at their place.</summary>
public sealed partial class Campaign
{
    private string? Forge(ForgeKit order) => Improve(order.Site, order.Squad, (squad, site) => SmithOfferFor(squad, site, order.Grip, order.Kinds), (offer, site) =>
    {
        Kit? before = offer.Squad.Kit;
        offer.Squad.Kit = offer.IsDrawn ? Drawn(offer.Squad, offer.Then!) : offer.Then;
        return new KitImproved(site.Owner, site.Id, offer.Squad.Id, offer.Squad.Kit!, before);
    });

    /// <summary>Whoever works for a squad at a place of its owner is paid at once, and the squad stays there for the rest of the turn.</summary>
    /// <param name="offerFor">What they can do for it.</param>
    /// <param name="work">Does it.</param>
    private string? Improve(string place, int id, Func<Squad, Site, KitOffer> offerFor, Func<KitOffer, Site, CampaignEvent> work)
    {
        if (OwnPlace(place) is not { } site)
        {
            return "refusal.not-your-place";
        }

        if (ArmyFor(site) is not { } army || army.Squads.Find(squad => squad.Id == id) is not { } squad)
        {
            return "refusal.no-army-here";
        }

        KitOffer offer = offerFor(squad, site);
        if (offer.Refusal is not null)
        {
            return offer.Refusal;
        }

        Player player = State.Players[site.Owner];
        if (player.Gold < offer.Price)
        {
            return "refusal.no-gold";
        }

        player.Gold -= offer.Price;
        (squad.Movement, squad.StaysToday) = (0, true);
        _events.Add(work(offer, site));

        // What it has found in this turn may still be of use to somebody else.
        if (player.NewSets.Find(set => set.Squad == squad.Id) is { } found && GainFrom(found.Set, squad) == 0)
        {
            player.NewSets.Remove(found);
            Offer(found.Set, army);
        }

        return null;
    }

    /// <summary>
    /// The kit of a squad with its new weapons. The smiths draw one of the families that its race and its type can use, all with the same
    /// chance, and then one of the weapons in it. The draw is another one in every turn, and no player knows its dice. Whoever only has
    /// one kind of weapon gets a better one of the same.
    /// </summary>
    private Kit Drawn(Squad squad, Kit kit)
    {
        UnitDef unit = Content.Units[squad.Unit];
        if (unit.Arms is not { Hands: true })
        {
            return kit;
        }

        Rng dice = Rng.ForPurpose(State.Seed, $"forge-{squad.Id}", State.Turn);
        IReadOnlyList<IReadOnlyList<WeaponShape>> families = Content.FamiliesOf(unit);
        IReadOnlyList<WeaponShape>? family = families.Count == 0 ? null : families[dice.Next(families.Count)];
        return kit with { Weapon = family?[dice.Next(family.Count)] };
    }
}
