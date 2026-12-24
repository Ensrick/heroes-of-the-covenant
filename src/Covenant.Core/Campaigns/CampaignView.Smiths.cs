using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What the smiths or the temple of a place can do for one squad of the army that stands there, or both of them together.</summary>
/// <param name="Price">Gold that they ask for it. 0 if they can do nothing.</param>
/// <param name="Refusal">Why they can do nothing, as the key of a text. Null if they can.</param>
/// <param name="ForTemple">How much of the price is for the temple. 0 if it does nothing.</param>
public sealed record KitOffer(Squad Squad, int Price, string? Refusal, int ForTemple = 0)
{
    /// <summary>The rest of it. 0 if the smiths do nothing.</summary>
    public int ForSmiths => Price - ForTemple;
}

/// <content>What smiths make, for whom and for how much. The rules, the windows and the computer all ask here.</content>
public partial class CampaignView
{
    /// <summary>
    /// How well weapons and armour are made at a place: the steps above plain things, one for every building of the smiths there.
    /// Those of other places do not count. 0 where no smith works.
    /// </summary>
    public int CraftAt(Site site) => Math.Min(Content.Rules.Equipment.Best, site.Buildings.Sum(building => Content.Buildings[building].Craft));

    /// <summary>The same for one kind of things. Whoever makes any of them makes all of them equally well.</summary>
    public int CraftAt(Site site, GearKind kind) => Enum.IsDefined(kind) ? CraftAt(site) : 0;

    /// <summary>The army of the owner that stands at a place, which its smiths can equip. Null for none.</summary>
    public Army? ArmyFor(Site site) => ArmyAt(site.Position) is { } army && army.Owner == site.Owner ? army : null;

    /// <summary>What the smiths of a place can do for every squad of the army that stands there, in the order of the army.</summary>
    /// <param name="grip">What the infantry shall fight with, or null for what everybody does already.</param>
    public IReadOnlyList<KitOffer> SmithOffersAt(Site site, Grip? grip = null) => [.. (ArmyFor(site)?.Squads ?? []).Select(squad => SmithOfferFor(squad, site, grip))];

    /// <summary>
    /// Whom so much gold is enough for, one after the other. Whoever is too dear for what is left of it is left out, and the
    /// gold goes to those behind them.
    /// </summary>
    public static IReadOnlyList<KitOffer> Affordable(IEnumerable<KitOffer> offers, int gold)
    {
        List<KitOffer> chosen = [];
        foreach (KitOffer offer in offers)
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
    public KitOffer SmithOfferFor(Squad squad, Site site, Grip? grip = null)
    {
        UnitDef unit = Content.Units[squad.Unit];
        int craft = CraftAt(site);
        int better = GameContent.NumbersOf(unit, squad.Kit).Select(own => CraftAt(site, own.Kind) - own.Steps).DefaultIfEmpty(craft).Max();
        int steps = Math.Max(better, ChangesGrip(squad, site.Owner, grip) ? 1 : 0);
        bool hasNewSet = NewSetsOf(site.Owner).Any(set => set.Squad == squad.Id && Kit.Kinds.All(kind => set.Set.StepsOf(kind) >= CraftAt(site, kind)));
        string? refusal = craft == 0 ? "refusal.no-smith" : RefusalFor(squad, unit, steps, hasNewSet);
        return new KitOffer(squad, refusal is null ? steps * StepPriceOf(squad) : 0, refusal);
    }

    /// <param name="steps">How many steps better it would get something.</param>
    /// <param name="hasNewSet">Whether it puts on something as good at the end of this turn.</param>
    private static string? RefusalFor(Squad squad, UnitDef unit, int steps, bool hasNewSet) =>
        unit.Arms is null ? "refusal.takes-no-gear"
            : hasNewSet ? "refusal.has-new-set"
            : steps <= 0 ? "refusal.nothing-better"

            // Whoever stays for one of the two has time for the other as well.
            : squad.Movement <= 0 && !squad.StaysToday ? "refusal.too-tired"
            : null;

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
