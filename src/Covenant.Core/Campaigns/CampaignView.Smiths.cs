using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What the smiths of a place can do for one squad of the army that stands there.</summary>
/// <param name="Price">Gold that they ask for it. 0 if they can do nothing.</param>
/// <param name="Refusal">Why they can do nothing, as the key of a text. Null if they can.</param>
public sealed record SmithOffer(Squad Squad, int Price, string? Refusal);

/// <content>What smiths make, for whom and for how much. The rules, the windows and the computer all ask here.</content>
public partial class CampaignView
{
    /// <summary>
    /// How well weapons and armour are made at a place: the steps above plain things, one for every building of the smiths there.
    /// Those of other places do not count. 0 where no smith works.
    /// </summary>
    public int CraftAt(Site site) => Math.Min(Content.Rules.Equipment.Best, site.Buildings.Sum(building => Content.Buildings[building].Craft));

    /// <summary>The army of the owner that stands at a place, which its smiths can equip. Null for none.</summary>
    public Army? ArmyFor(Site site) => ArmyAt(site.Position) is { } army && army.Owner == site.Owner ? army : null;

    /// <summary>What the smiths of a place can do for every squad of the army that stands there, in the order of the army.</summary>
    /// <param name="grip">What the infantry shall fight with, or null for what everybody does already.</param>
    public IReadOnlyList<SmithOffer> SmithOffersAt(Site site, Grip? grip = null) => [.. (ArmyFor(site)?.Squads ?? []).Select(squad => SmithOfferFor(squad, site, grip))];

    /// <summary>
    /// Whom so much gold is enough for, one after the other. Whoever is too dear for what is left of it is left out, and the
    /// gold goes to those behind them.
    /// </summary>
    public static IReadOnlyList<SmithOffer> Affordable(IEnumerable<SmithOffer> offers, int gold)
    {
        List<SmithOffer> chosen = [];
        foreach (SmithOffer offer in offers)
        {
            if (offer.Refusal is null && offer.Price <= gold)
            {
                gold -= offer.Price;
                chosen.Add(offer);
            }
        }

        return chosen;
    }

    /// <summary>
    /// What the smiths of a place can do for a squad: weapons and armour as good as they can make them, and another way to fight
    /// for infantry. Every step has its price, and who only wants to fight in another way pays for one.
    /// </summary>
    public SmithOffer SmithOfferFor(Squad squad, Site site, Grip? grip = null)
    {
        UnitDef unit = Content.Units[squad.Unit];
        int craft = CraftAt(site);
        int steps = Math.Max(craft - (squad.Kit?.Craft ?? 0), ChangesGrip(squad, site.Owner, grip) ? 1 : 0);
        string? refusal = craft == 0 ? "refusal.no-smith"
            : unit.Arms is null ? "refusal.takes-no-gear"
            : NewSetsOf(site.Owner).Any(set => set.Squad == squad.Id && set.Set.Craft >= craft) ? "refusal.has-new-set"
            : steps <= 0 ? "refusal.nothing-better"
            : squad.Movement <= 0 ? "refusal.too-tired"
            : null;
        return new SmithOffer(squad, refusal is null ? steps * StepPriceOf(squad) : 0, refusal);
    }

    /// <summary>What a squad pays for each step, whoever makes it. Better troops need more of everything.</summary>
    public int StepPriceOf(Squad squad) => Math.Max(1, FixedMath.ApplyBasisPoints(WorthOf(squad), Content.Rules.Equipment.StepPrice));

    /// <summary>Whether a squad would fight in another way than now. It never does if it has no choice.</summary>
    /// <param name="grip">The way, or null for the same as now.</param>
    private bool ChangesGrip(Squad squad, int owner, Grip? grip)
    {
        UnitDef unit = Content.Units[squad.Unit];
        return grip is not null && unit.Arms is { Hands: true } && unit.GripFor(State.Players[owner].Faction, squad.Kit) != grip;
    }
}
