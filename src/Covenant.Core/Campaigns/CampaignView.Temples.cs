using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <content>What a temple does for weapons and armour, for whom and for how much, and what it and the workshops do together.</content>
public partial class CampaignView
{
    /// <summary>Whatever comes first is what a player has to know who gets nothing from workshops and temple, if the two have different reasons.</summary>
    private static readonly string[] Reasons =
        ["refusal.damaged", "refusal.too-tired", "refusal.has-new-set", "refusal.nothing-better", "refusal.not-for-them", "refusal.takes-no-gear", "refusal.no-smith", "refusal.no-temple"];

    /// <summary>
    /// How often weapons and armour can be consecrated at a place, once for every building of the temple there. Those of other places do
    /// not count. 0 where there is none. While somebody has damaged the place, it consecrates nothing, see <see cref="Site.IsResting"/>.
    /// </summary>
    public int BlessingAt(Site site) =>
        Content.Rules.Equipment.Blessing is null ? 0 : Math.Min(Content.Rules.Equipment.Best, site.Buildings.Sum(building => Content.Buildings[building].Blessing));

    /// <summary>
    /// What the temple of a place can do for a squad: weapons and armour consecrated as often as there. It does not matter how well
    /// they are made. Every step has its price.
    /// </summary>
    public KitOffer TempleOfferFor(Squad squad, Site site)
    {
        int blessing = BlessingAt(site);
        int steps = blessing - (squad.Kit?.Blessing ?? 0);
        string? refusal = blessing == 0 ? "refusal.no-temple"
            : site.IsResting ? "refusal.damaged"
            : RefusalFor(squad, Content.Units[squad.Unit], steps, NewSetsOf(site.Owner).Any(set => set.Squad == squad.Id && set.Set.Blessing >= blessing));
        int price = refusal is null ? steps * BlessingPriceOf(squad) : 0;
        return new KitOffer(squad, price, refusal, price, refusal is null ? (squad.Kit ?? new Kit(0)) with { Blessing = blessing } : null);
    }

    /// <summary>What a squad pays a temple for each step.</summary>
    public int BlessingPriceOf(Squad squad) => Math.Max(1, FixedMath.ApplyBasisPoints(WorthOf(squad), Content.Rules.Equipment.Blessing?.Price ?? 0));

    /// <summary>What the temple of a place can do for every squad of the army that stands there, in the order of the army.</summary>
    public IReadOnlyList<KitOffer> TempleOffersAt(Site site) => [.. (ArmyFor(site)?.Squads ?? []).Select(squad => TempleOfferFor(squad, site))];

    /// <summary>What workshops and temple can do together for every squad of the army that stands at their place, in the order of the army.</summary>
    /// <param name="grip">See <see cref="SmithOffersAt"/>.</param>
    /// <param name="kinds">See <see cref="SmithOffersAt"/>.</param>
    public IReadOnlyList<KitOffer> EquipOffersAt(Site site, Grip? grip = null, GearKinds kinds = GearKinds.All) =>
        [.. SmithOffersAt(site, grip, kinds).Zip(TempleOffersAt(site), (smiths, temple) => new KitOffer(
            smiths.Squad,
            smiths.Price + temple.Price,
            smiths.Refusal is null || temple.Refusal is null ? null : Reasons.First(reason => reason == smiths.Refusal || reason == temple.Refusal),
            temple.Price,
            smiths.Then is { } made && temple.Then is { } blessed ? made with { Blessing = blessed.Blessing } : smiths.Then ?? temple.Then,
            smiths.IsDrawn))];
}
