using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>The weapons and armour for whole squads that merchants bring with them.</summary>
public sealed partial class Campaign
{
    /// <summary>
    /// What a merchant who sets out now has to sell. The later in the game, the better it is. Shields and great weapons take
    /// turns, so that among two sets there is always one for each way to fight. The dice are others than those for the journey,
    /// so where travellers go and what else they bring does not depend on it.
    /// </summary>
    private IEnumerable<Kit> DrawWares(Traveller merchant)
    {
        TravellerRules rules = Content.Rules.Travellers;
        int craft = Math.Min(Content.Rules.Equipment.Best, 1 + (State.Turn / rules.SetTurns));
        if (craft == 0)
        {
            return [];
        }

        Rng dice = Rng.ForPurpose(State.Seed, $"wares-{State.Travellers.IndexOf(merchant)}", State.Turn);
        Grip first = DrawGrip(dice);
        Grip second = first == Grip.Shield ? Grip.BothHands : Grip.Shield;
        Kit[] sets = [.. Enumerable.Range(0, rules.Sets).Select(number => MakeSet(craft, number % 2 == 0 ? first : second, dice))];
        return [.. sets.Select(set => Bless(set, dice))];
    }

    /// <summary>Now and then somebody has consecrated a set, as many steps as it is well made. This takes the last of the dice.</summary>
    private Kit Bless(Kit set, Rng dice) => Content.Rules.Equipment.Blessing is { } blessing && dice.Chance(blessing.Odds) ? set with { Blessing = set.Craft } : set;

    private static Grip DrawGrip(Rng dice) => dice.Next(2) == 0 ? Grip.Shield : Grip.BothHands;

    /// <summary>Some people have made it, whoever carries it later. So the weapon is one of theirs.</summary>
    private Kit MakeSet(int craft, Grip grip, Rng dice)
    {
        RaceWeapons[] makers = [.. Content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal).Select(race => race.Weapons).OfType<RaceWeapons>()];
        if (makers.Length == 0)
        {
            return new Kit(craft, Grip: grip);
        }

        IReadOnlyList<IReadOnlyList<WeaponShape>> families = makers[dice.Next(makers.Length)].Blows;
        IReadOnlyList<WeaponShape> family = families[dice.Next(families.Count)];
        return new Kit(craft, family[dice.Next(family.Count)], grip);
    }

    /// <summary>Whoever gains the most takes it, like a set out of a lair: they put it on when the turn ends, and until then the player can give it to others.</summary>
    private string? Buy(BuySet order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        return Buy(MerchantsAt(site), SetOffersAt(site), order.Number, ArmyFor(site), site.Id);
    }

    /// <param name="offers">All sets of these merchants.</param>
    /// <param name="army">Who would take it.</param>
    /// <param name="site">The place where the merchants stay, or null on the road.</param>
    private string? Buy(IReadOnlyList<Traveller> merchants, IReadOnlyList<SetOffer> offers, int chosen, Army? army, string? site)
    {
        if (offers.FirstOrDefault(offer => offer.Number == chosen) is not { } wanted)
        {
            return "refusal.not-for-sale";
        }

        if (army is null || wanted.Refusal is not null)
        {
            return wanted.Refusal;
        }

        Player player = State.Players[army.Owner];
        if (player.Gold < wanted.Price)
        {
            return "refusal.no-gold";
        }

        player.Gold -= wanted.Price;
        (Traveller seller, int number) = merchants.SelectMany(merchant => Enumerable.Range(0, merchant.Sets.Count).Select(number => (merchant, number))).ElementAt(chosen);
        seller.Sets.RemoveAt(number);
        _events.Add(new SetBought(army.Owner, site, Offer(wanted.Set, army)!.Id, wanted.Set));
        return null;
    }
}
