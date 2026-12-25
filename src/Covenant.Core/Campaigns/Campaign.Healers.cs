using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>How healers heal the army at their place, and how temples bring back champions who have fallen.</summary>
public sealed partial class Campaign
{
    private string? Heal(HealArmy order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        HealingOffer offer = HealingOfferAt(site);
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
        foreach (Squad squad in offer.Squads)
        {
            Heal(squad, HealingAt(site));
            (squad.Movement, squad.StaysToday, squad.HealedToday) = (0, true, true);
        }

        _events.Add(new ArmyHealed(site.Owner, site.Id, ArmyFor(site)!.Id, offer.Squads.Count));
        return null;
    }

    /// <summary>
    /// Whoever comes back is a champion like any other from now on. Only the player can make them the lord again, if there is none. They
    /// still have what they carried, unless somebody has taken it from the field.
    /// </summary>
    private string? BringBack(BringBackHero order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        if (!HasTemple(site))
        {
            return "refusal.nobody-returns";
        }

        if (site.IsResting)
        {
            return Damaged;
        }

        Player player = State.Players[site.Owner];
        if (player.Fallen.Find(fallen => fallen.Hero.Id == order.Hero) is not { Hero: { } hero } remembered)
        {
            return "refusal.nobody-fallen";
        }

        if (!BringsBack(site, hero))
        {
            return "refusal.other-faith";
        }

        int price = PriceOfReturn(hero);
        if (player.Gold < price)
        {
            return "refusal.no-gold";
        }

        player.Gold -= price;
        player.Fallen.Remove(remembered);

        // They have no strength left for anything else today.
        hero.FigureHealth.Add(1);
        (hero.Movement, hero.StaysToday, hero.HealedToday, hero.Mana) = (0, true, true, 0);
        Army army = Gather(site, hero);
        _events.Add(new HeroReturned(site.Owner, site.Id, army.Id, army.Position, hero.Id, hero.Unit, hero.Level));
        return null;
    }

    /// <param name="share">Part of the squad's full health, in basis points.</param>
    private void Heal(Squad squad, int share)
    {
        List<int> health = HealthWith(squad, share);
        squad.FigureHealth.Clear();
        squad.FigureHealth.AddRange(health);
    }
}
