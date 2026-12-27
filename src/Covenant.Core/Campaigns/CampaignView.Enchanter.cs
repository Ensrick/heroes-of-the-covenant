using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <content>What the Enchanter does for weapons, armour, bows and arrows, for whom and for how much, and what it and the workshops do together.</content>
public partial class CampaignView
{
    /// <summary>Whatever comes first is what a player has to know who gets nothing from workshops and Enchanter, if the two have different reasons.</summary>
    private static readonly string[] Reasons =
        ["refusal.damaged", "refusal.too-tired", "refusal.has-new-set", "refusal.nothing-better", "refusal.not-for-them", "refusal.takes-no-gear", "refusal.no-smith", "refusal.no-enchanter"];

    /// <summary>
    /// How many steps the Enchanter of a place has, whatever the workshops there can do. Those of other places do not count. 0 where
    /// there is none.
    /// </summary>
    public int EnchanterAt(Site site) =>
        Content.Rules.Equipment.Blessing is null ? 0 : Math.Min(Content.Rules.Equipment.Best, site.Buildings.Sum(building => Content.Buildings[building].Enchants));

    /// <summary>
    /// How often things of one kind can be enchanted at a place: as often as its Enchanter has steps, but never more often than the
    /// workshop for that kind in the same town has steps. 0 if one of the two is missing. The things themselves may be plain, or
    /// come from anywhere. While somebody has damaged the place, nobody there works for anybody, see <see cref="Site.IsResting"/>.
    /// </summary>
    public int EnchantmentAt(Site site, GearKind kind) => Content.Rules.Equipment.Blessing?.Of(kind) is null ? 0 : Math.Min(EnchanterAt(site), CraftAt(site, kind));

    /// <summary>Which kinds of things can be enchanted at a place at all.</summary>
    public GearKinds EnchantedAt(Site site) => Kit.Kinds.Where(kind => EnchantmentAt(site, kind) > 0).Together();

    /// <summary>
    /// What the Enchanter of a place can do for a squad: things of every kind that it uses, enchanted as often as there. It does not
    /// matter how well they are made. Every step of every kind has its price.
    /// </summary>
    /// <param name="kinds">What it shall enchant. Others count as if nobody could do it there.</param>
    public KitOffer EnchantOfferFor(Squad squad, Site site, GearKinds kinds = GearKinds.All)
    {
        if (EnchanterAt(site) == 0)
        {
            return new KitOffer(squad, 0, "refusal.no-enchanter");
        }

        GearWork work = WorkFor(squad, site, kinds, kind => EnchantmentAt(site, kind), kit => kit.Enchantment);
        Kit now = squad.Kit ?? new Kit(0);
        (GearKind Kind, int Steps)[] better = [.. StepsToEnchant(squad, site, work.Open)];
        if (RefusalFor(squad, site, work, better.Sum(kind => kind.Steps)) is { } refusal)
        {
            return new KitOffer(squad, 0, refusal);
        }

        int price = PriceToEnchant(squad, better);
        Kit then = better.Aggregate(now, (kit, kind) => kit.WithEnchanted(kind.Kind, kit.EnchantmentOf(kind.Kind) + kind.Steps));
        return new KitOffer(squad, price, Refusal: null, ForEnchanter: price, Then: GameContent.WornBy(Content.Units[squad.Unit], then));
    }

    /// <summary>
    /// What a squad pays the Enchanter of a place once it has time for all that it could have enchanted there. Whoever has marched too far
    /// today can ask so what tomorrow costs. 0 if there is nothing for it.
    /// </summary>
    public int EnchantPriceOf(Squad squad, Site site) =>
        StepsToEnchant(squad, site, Kit.Kinds.Where(kind => GameContent.Uses(Content.Units[squad.Unit], kind))).ToArray() is var steps && steps.Any(kind => kind.Steps > 0) ? PriceToEnchant(squad, steps) : 0;

    /// <summary>It is one piece of work, so its price is rounded only once. A step of one kind can cost less than a piece of gold.</summary>
    private int PriceToEnchant(Squad squad, IEnumerable<(GearKind Kind, int Steps)> steps) =>
        PriceOfStep(squad, steps.Sum(kind => kind.Steps == 0 ? 0 : kind.Steps * Content.Rules.Equipment.Blessing!.Of(kind.Kind)!.Price));

    /// <summary>How many steps more often than now things of these kinds could be enchanted at a place.</summary>
    private IEnumerable<(GearKind Kind, int Steps)> StepsToEnchant(Squad squad, Site site, IEnumerable<GearKind> kinds) =>
        kinds.Select(kind => (kind, Math.Max(0, EnchantmentAt(site, kind) - (squad.Kit?.EnchantmentOf(kind) ?? 0))));

    /// <summary>
    /// The kinds of things of a squad that the Enchanter of a place can enchant more often, and that are worth more to it then than it
    /// costs. Prices are so low that whole gold would hide it, so this compares shares of what the squad is worth. Only computer players
    /// ask for it.
    /// </summary>
    internal GearKinds KindsWorthEnchanting(Squad squad, Site site)
    {
        UnitDef unit = Content.Units[squad.Unit];
        Kit now = squad.Kit ?? new Kit(0);
        return Kit.Kinds.Where(kind => GameContent.Uses(unit, kind) && EnchantmentAt(site, kind) is var there && there - now.EnchantmentOf(kind) is > 0 and var steps
            && (long)(GainFromKit(unit, now.WithEnchanted(kind, there)) - GainFromKit(unit, now)) * Content.Rules.Opponent.EnchantingWorth / FixedMath.Whole
                >= steps * Content.Rules.Equipment.Blessing!.Of(kind)!.Price).Together();
    }

    /// <summary>What the Enchanter of a place can do for every squad of the army that stands there, in the order of the army.</summary>
    /// <param name="kinds">See <see cref="EnchantOfferFor"/>.</param>
    public IReadOnlyList<KitOffer> EnchantOffersAt(Site site, GearKinds kinds = GearKinds.All) =>
        [.. (ArmyFor(site)?.Squads ?? []).Select(squad => EnchantOfferFor(squad, site, kinds))];

    /// <summary>
    /// What workshops and Enchanter can do together for every squad of the army that stands at their place, in the order of the army. The
    /// Enchanter works on everything that it can, whatever the workshops shall make better.
    /// </summary>
    /// <param name="grip">See <see cref="SmithOffersAt"/>.</param>
    /// <param name="kinds">See <see cref="SmithOffersAt"/>.</param>
    public IReadOnlyList<KitOffer> EquipOffersAt(Site site, Grip? grip = null, GearKinds kinds = GearKinds.All) =>
        [.. SmithOffersAt(site, grip, kinds).Zip(EnchantOffersAt(site), Both)];

    /// <summary>What both of them can do for the same squad on the same day.</summary>
    internal static KitOffer Both(KitOffer smiths, KitOffer enchanter) => new(
        smiths.Squad,
        smiths.Price + enchanter.Price,
        smiths.Refusal is null || enchanter.Refusal is null ? null : Reasons.First(reason => reason == smiths.Refusal || reason == enchanter.Refusal),
        enchanter.Price,
        smiths.Then is { } made && enchanter.Then is { } enchanted ? made.Enchanted(enchanted.Enchantment) : smiths.Then ?? enchanter.Then,
        smiths.IsDrawn);
}
