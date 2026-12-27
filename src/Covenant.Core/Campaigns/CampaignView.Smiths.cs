using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What the workshops or the Enchanter of a place can do for one squad of the army that stands there, or all of them together.</summary>
/// <param name="Price">Gold that they ask for it. 0 if they can do nothing.</param>
/// <param name="Refusal">Why they can do nothing, as the key of a text. Null if they can.</param>
/// <param name="ForEnchanter">How much of the price is for the Enchanter. 0 if it does nothing.</param>
/// <param name="Then">What the squad carries afterwards. Null if they can do nothing.</param>
/// <param name="IsDrawn">Whether it gets other weapons, which are drawn by lot. Until then <paramref name="Then"/> does not say which. Whoever has only one kind of weapons never does.</param>
public sealed record KitOffer(Squad Squad, int Price, string? Refusal, int ForEnchanter = 0, Kit? Then = null, bool IsDrawn = false)
{
    /// <summary>The rest of it. 0 if the workshops do nothing.</summary>
    public int ForSmiths => Price - ForEnchanter;
}

/// <content>What workshops make, for whom and for how much. The rules, the windows and the computer all ask here.</content>
public partial class CampaignView
{
    /// <summary>
    /// How well things of one kind are made at a place: the steps above plain ones, from every building there that makes them. Those of
    /// other places do not count. 0 where nobody makes them. While somebody has damaged the place, nobody there works for anybody, see
    /// <see cref="Site.IsResting"/>.
    /// </summary>
    public int CraftAt(Site site, GearKind kind) => Math.Min(Content.Rules.Equipment.Best, site.Buildings.Sum(building => Content.Buildings[building].Crafts?.Of(kind) ?? 0));

    /// <summary>Which kinds of better things are made at a place at all.</summary>
    public GearKinds MadeAt(Site site) => Kit.Kinds.Where(kind => CraftAt(site, kind) > 0).Together();

    /// <summary>The army of the owner that stands at a place, which its workshops can equip. Null for none.</summary>
    public Army? ArmyFor(Site site) => ArmyAt(site.Position) is { } army && army.Owner == site.Owner ? army : null;

    /// <summary>What the workshops of a place can do for every squad of the army that stands there, in the order of the army.</summary>
    /// <param name="grip">What the infantry shall fight with, or null for what everybody does already.</param>
    /// <param name="kinds">What they shall make better. Others count as if nobody made them there.</param>
    public IReadOnlyList<KitOffer> SmithOffersAt(Site site, Grip? grip = null, GearKinds kinds = GearKinds.All) =>
        [.. (ArmyFor(site)?.Squads ?? []).Select(squad => SmithOfferFor(squad, site, grip, kinds))];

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
    /// What the workshops of a place can do for a squad: things of every kind that it uses, as good as they can make them, and another
    /// way to fight for infantry, if anybody makes weapons there. Every step has its price, and who only wants to fight in another way
    /// pays for one step of weapons.
    /// </summary>
    /// <param name="grip">See <see cref="SmithOffersAt"/>.</param>
    /// <param name="kinds">See <see cref="SmithOffersAt"/>.</param>
    public KitOffer SmithOfferFor(Squad squad, Site site, Grip? grip = null, GearKinds kinds = GearKinds.All)
    {
        UnitDef unit = Content.Units[squad.Unit];
        GearWork work = WorkFor(squad, site, kinds, kind => CraftAt(site, kind), kit => kit.Workmanship);
        bool changesGrip = work.Open.Contains(GearKind.Weapon) && ChangesGrip(squad, site.Owner, grip);
        (GearKind Kind, int Steps)[] better = [.. work.Open.Select(kind => (kind, StepsFor(squad, site, kind, changesGrip ? grip : null)))];
        if (RefusalFor(squad, site, work, Math.Max(better.Sum(kind => kind.Steps), changesGrip ? 1 : 0)) is { } refusal)
        {
            return new KitOffer(squad, 0, refusal);
        }

        // Every step of weapons makes new ones, and so does another way to fight. Whoever has no choice gets the same kind again.
        bool isDrawn = changesGrip || (unit.Arms!.Hands && better.Any(kind => kind is { Kind: GearKind.Weapon, Steps: > 0 }));
        Kit then = better.Aggregate(squad.Kit ?? new Kit(0), (kit, kind) => kit.With(kind.Kind, kit.StepsOf(kind.Kind) + kind.Steps));
        then = !isDrawn ? then : then with { Weapon = null, Grip = grip ?? unit.GripFor(State.Players[site.Owner].Faction, squad.Kit) };
        int price = better.Sum(kind => Math.Max(kind.Steps, changesGrip && kind.Kind == GearKind.Weapon ? 1 : 0) * StepPriceOf(squad, kind.Kind));
        return new KitOffer(squad, price, Refusal: null, Then: GameContent.WornBy(unit, then), IsDrawn: isDrawn);
    }

    /// <summary>On which kinds of things somebody at a place would work for a squad, which is the same question for workshops and Enchanter.</summary>
    /// <param name="Made">Those that they work on at all, among those for which somebody has asked.</param>
    /// <param name="Used">Those of them for which the squad has any use.</param>
    /// <param name="Open">Those of them that it does not put on as good at the end of this turn anyway, because it has found them.</param>
    private sealed record GearWork(IReadOnlyList<GearKind> Made, IReadOnlyList<GearKind> Used, IReadOnlyList<GearKind> Open);

    /// <param name="steps">How good they can make things of a kind.</param>
    /// <param name="levels">What they change about a kit: how well it is made, or how often it is enchanted.</param>
    private GearWork WorkFor(Squad squad, Site site, GearKinds kinds, Func<GearKind, int> steps, Func<Kit, GearLevels> levels)
    {
        GearKind[] made = [.. Kit.Kinds.Where(kind => kinds.Include(kind) && steps(kind) > 0)];
        GearKind[] used = [.. made.Where(kind => GameContent.Uses(Content.Units[squad.Unit], kind))];
        return new GearWork(made, used, [.. used.Where(kind => !NewSetsOf(site.Owner).Any(set => set.Squad == squad.Id && levels(set.Set).Of(kind) >= steps(kind)))]);
    }

    /// <param name="better">How many steps better it would get something.</param>
    private string? RefusalFor(Squad squad, Site site, GearWork work, int better) =>
        work.Made.Count == 0 ? "refusal.no-smith"
            : site.IsResting ? "refusal.damaged"
            : Content.Units[squad.Unit].Arms is null ? "refusal.takes-no-gear"
            : work.Used.Count == 0 ? "refusal.not-for-them"
            : work.Open.Count == 0 ? "refusal.has-new-set"
            : better <= 0 ? "refusal.nothing-better"

            // Whoever stays for one of them has time for the others as well.
            : squad.Movement <= 0 && !squad.StaysToday ? "refusal.too-tired"
            : null;

    /// <summary>What a squad pays for each step of one kind, whoever makes it. Better troops need more of everything.</summary>
    public int StepPriceOf(Squad squad, GearKind kind) => PriceOfStep(squad, Content.Rules.Equipment.Steps?.Of(kind)?.Price ?? 0);

    /// <param name="share">Of what the squad is worth, in basis points.</param>
    private int PriceOfStep(Squad squad, int share) => Math.Max(1, FixedMath.ApplyBasisPoints(WorthOf(squad), share));

    /// <summary>
    /// How many steps of one kind a squad would get at a place. Nobody pays for armour that would not help: once somebody has as much
    /// as there can be, with their shield and with what their people have by themselves, no step is left for them.
    /// </summary>
    private int StepsFor(Squad squad, Site site, GearKind kind, Grip? grip)
    {
        int craft = CraftAt(site, kind);
        int most = kind == GearKind.Armour ? MostArmourSteps(squad, State.Players[site.Owner].Faction, grip) : craft;
        return Math.Max(0, Math.Min(craft, most) - (squad.Kit?.StepsOf(kind) ?? 0));
    }

    /// <summary>The first step of armour with which a squad has all the armour that anybody can have. Without a limit in reach it is the best there is.</summary>
    /// <param name="grip">What it is going to fight with, or null for what it does already.</param>
    private int MostArmourSteps(Squad squad, FactionDef owner, Grip? grip)
    {
        EquipmentRules rules = Content.Rules.Equipment;
        UnitDef unit = Content.Units[squad.Unit];
        int step = rules.Steps?.Armour?.Change.Armour ?? 0;
        if (step <= 0)
        {
            return rules.Best;
        }

        Grip? then = unit.Arms is { Hands: true } ? grip ?? unit.GripFor(owner, squad.Kit) : null;
        int armour = unit.Armour + Content.ChangesOf(owner, unit).Sum(change => change.Armour) + (then == Grip.Shield ? rules.Shield?.Armour ?? 0 : 0);
        return Math.Clamp((Combat.MostArmour - armour + step - 1) / step, 0, rules.Best);
    }

    /// <summary>Whether a squad would fight in another way than now. It never does if it has no choice.</summary>
    /// <param name="grip">The way, or null for the same as now.</param>
    private bool ChangesGrip(Squad squad, int owner, Grip? grip)
    {
        UnitDef unit = Content.Units[squad.Unit];
        return grip is not null && unit.Arms is { Hands: true } && unit.GripFor(State.Players[owner].Faction, squad.Kit) != grip;
    }
}
