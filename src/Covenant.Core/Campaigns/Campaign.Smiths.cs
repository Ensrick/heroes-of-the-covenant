using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>How smiths equip the army that stands at their place.</summary>
public sealed partial class Campaign
{
    private string? Forge(ForgeKit order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        if (ArmyFor(site) is not { } army || army.Squads.Find(squad => squad.Id == order.Squad) is not { } squad)
        {
            return "refusal.no-army-here";
        }

        SmithOffer offer = SmithOfferFor(squad, site, order.Grip);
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
        squad.Kit = Forged(squad, site, order.Grip);
        squad.Movement = 0;
        _events.Add(new KitImproved(site.Owner, site.Id, squad.Id, squad.Kit));

        // What it has found in this turn may still be of use to somebody else.
        if (player.NewSets.Find(set => set.Squad == squad.Id) is { } found && GainFrom(found.Set, squad) == 0)
        {
            player.NewSets.Remove(found);
            Offer(found.Set, army);
        }

        return null;
    }

    /// <summary>
    /// What a squad gets. Its smiths draw one of the families that its race and its type can use, all with the same chance, and
    /// then one of the weapons in it. The draw is another one in every turn, and no player knows its dice.
    /// </summary>
    private Kit Forged(Squad squad, Site site, Grip? grip)
    {
        UnitDef unit = Content.Units[squad.Unit];
        int craft = Math.Max(CraftAt(site), squad.Kit?.Craft ?? 0);
        if (unit.Arms is not { Hands: true })
        {
            return new Kit(craft);
        }

        Rng dice = Rng.ForPurpose(State.Seed, $"forge-{squad.Id}", State.Turn);
        IReadOnlyList<IReadOnlyList<WeaponShape>> families = Content.FamiliesOf(unit);
        IReadOnlyList<WeaponShape>? family = families.Count == 0 ? null : families[dice.Next(families.Count)];
        return new Kit(craft, family?[dice.Next(family.Count)], grip ?? unit.GripFor(State.Players[site.Owner].Faction, squad.Kit));
    }
}
