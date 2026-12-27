using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>The next step of a workshop in a town, or of the Enchanter, and what it would be good for.</summary>
/// <param name="Kind">What it makes better. Null for the Enchanter, who works on every kind for which there is a workshop.</param>
/// <param name="Building">The workshop itself, or the Enchanter.</param>
/// <param name="Way">Everything that is still missing before it, in the order in which it can be built, and then the workshop.</param>
/// <param name="Value">Gold that its things are worth to the squads for which somebody has asked, after what they pay for them.</param>
/// <param name="Cost">Gold that it takes: its price, its goods for some turns, and a share of everything that has to stand before it.</param>
public sealed record WorkshopPlan(GearKind? Kind, BuildingDef Building, IReadOnlyList<BuildingDef> Way, long Value, long Cost)
{
    /// <summary>What is left of its value.</summary>
    public long Gain => Value - Cost;

    /// <summary>What decides between two that are worth the same: the order of the kinds, and the Enchanter after all of them.</summary>
    internal int Rank => (int?)Kind ?? Kit.Kinds.Count;
}

/// <content>Which workshop would help an army the most. A player reads it as a proposal, and the computer builds by it.</content>
public partial class CampaignView
{
    /// <summary>
    /// The share of the price of a larger hall that counts for one workshop, in basis points. Half of a hall comes back as followers,
    /// and the workshops of a guild share the rest.
    /// </summary>
    private const int ShareOfHall = 2500;

    /// <summary>
    /// The next workshop for every kind of things in a town, and the next step of its Enchanter once it has a workshop, whichever helps
    /// these squads the most first. One is left out while something of it is under way, or anything that it needs. Nothing here
    /// asks whether there is enough gold.
    /// </summary>
    /// <param name="growsTo">So many squads the army is going to have. As long as it has fewer, half of those who are missing count as well.</param>
    public IReadOnlyList<WorkshopPlan> WorkshopPlansFor(Site town, IReadOnlyCollection<Squad> squads, int growsTo = 0)
    {
        int income = NetIncomeOnceBuilt(town.Owner);
        return [.. WorkshopsWithoutGoods(town, squads, growsTo).Select(plan => WithGoods(town, plan, income)).OrderByDescending(plan => plan.Gain).ThenBy(plan => plan.Rank)];
    }

    /// <summary>
    /// The first of <see cref="WorkshopPlansFor"/> that somebody is willing to build, or null if none of them is worth what it costs.
    /// What a workshop does to the income takes by far the longest to work out, so this only asks for those that could still be the best.
    /// </summary>
    internal WorkshopPlan? BestWorkshopFor(Site town, IReadOnlyCollection<Squad> squads, int growsTo, Predicate<BuildingDef>? builds)
    {
        WorkshopPlan? best = null;
        int? income = null;
        foreach (WorkshopPlan plan in WorkshopsWithoutGoods(town, squads, growsTo).Where(plan => plan.Gain >= 0 && plan.Way.All(step => builds?.Invoke(step) != false)).OrderByDescending(plan => plan.Gain))
        {
            if (best is not null && plan.Gain < best.Gain)
            {
                break;
            }

            WorkshopPlan whole = WithGoods(town, plan, income ??= NetIncomeOnceBuilt(town.Owner));
            if (whole.Gain >= 0 && (best is null || whole.Gain > best.Gain || (whole.Gain == best.Gain && whole.Rank < best.Rank)))
            {
                best = whole;
            }
        }

        return best;
    }

    /// <param name="income">What the owner has every turn without it.</param>
    private WorkshopPlan WithGoods(Site town, WorkshopPlan plan, int income) => plan with
    {
        // Halls use up nothing, but the tower for which an Enchanter waits does.
        Cost = plan.Cost + (plan.Way.Where(step => step == plan.Building || step.Needs != default).Sum(step => Math.Max(0L, income - NetIncomeOnceBuilt(town, step))) * Content.Rules.Opponent.WorkshopTurns),
    };

    /// <summary>The next workshop for every kind of things in a town, and the next step of its Enchanter, as if none of them used up any goods.</summary>
    private IEnumerable<WorkshopPlan> WorkshopsWithoutGoods(Site town, IReadOnlyCollection<Squad> squads, int growsTo)
    {
        // Which buildings are of use takes long to find out, and is the same for every kind.
        BuildingDef[] missing = squads.Count == 0 ? [] : [.. BuildingsFor(town).Where(building => building.WorksForSquads && !town.Buildings.Contains(building.Id))];
        HashSet<string> underWay = [.. UnderWayAt(town).Select(building => building.Id)];
        (int best, int enchanter) = (Content.Rules.Equipment.Best, EnchanterAt(town));
        return ((WorkshopPlan?[])[.. Kit.Kinds.Select(PlanFor), PlanForEnchanter()]).OfType<WorkshopPlan>();

        WorkshopPlan? PlanFor(GearKind kind)
        {
            int craft = CraftAt(town, kind);
            return craft >= best ? null : PlanOf(kind, building => building.Crafts?.Of(kind) ?? 0, (squad, adds) =>
            {
                int made = Math.Min(best, craft + adds);
                return GainOf(squad, kind, kit => kit.Workmanship, (kit, levels) => kit.Made(levels), craft, made, Content.Rules.Equipment.Steps?.Of(kind)?.Price ?? 0, Content.Rules.Opponent.WorkshopWorth)
                    + ValueOfEnchanting(squad, kind, Math.Min(enchanter, craft), Math.Min(enchanter, made));
            });
        }

        // Without any workshop there is nothing on which an Enchanter could work.
        WorkshopPlan? PlanForEnchanter() => enchanter >= best || MadeAt(town) == GearKinds.None ? null : PlanOf(kind: null, building => building.Enchants, (squad, adds) =>
            Kit.Kinds.Sum(kind => CraftAt(town, kind) is var craft ? ValueOfEnchanting(squad, kind, Math.Min(enchanter, craft), Math.Min(Math.Min(best, enchanter + adds), craft)) : 0));

        WorkshopPlan? PlanOf(GearKind? kind, Func<BuildingDef, int> steps, Func<Squad, int, long> valueOf)
        {
            IReadOnlyList<BuildingDef>? way = missing.Where(building => steps(building) > 0)
                .Select(building => Content.NeededFor(building, town.Buildings)).OrderBy(needed => needed.Count).ThenBy(needed => needed.Sum(step => step.Price))
                .ThenBy(needed => needed[^1].Id, StringComparer.Ordinal).FirstOrDefault();
            if (way is null || way.Any(step => underWay.Contains(step.Id)))
            {
                return null;
            }

            BuildingDef workshop = way[^1];
            long value = squads.Sum(squad => valueOf(squad, steps(workshop))) / FixedMath.Whole * Math.Max(squads.Count, (squads.Count + growsTo) / 2) / squads.Count;
            return new WorkshopPlan(kind, workshop, way, value, workshop.Price + FixedMath.ApplyBasisPoints(way.SkipLast(1).Sum(step => step.Price), ShareOfHall));
        }

        long ValueOfEnchanting(Squad squad, GearKind kind, int before, int after) => Content.Rules.Equipment.Blessing?.Of(kind) is not { } enchanted ? 0
            : GainOf(squad, kind, kit => kit.Enchantment, (kit, levels) => kit.Enchanted(levels), before, after, enchanted.Price,
                (int)Math.Min(int.MaxValue, (long)Content.Rules.Opponent.WorkshopWorth * Content.Rules.Opponent.EnchantingWorth / FixedMath.Whole));

        // Whoever has better things already, from anywhere, only gains what is still better than those. It is in basis points of a piece of
        // gold, because a step of enchantment is worth so little to a single squad that whole gold would lose half of it.
        long GainOf(Squad squad, GearKind kind, Func<Kit, GearLevels> levels, Func<Kit, GearLevels, Kit> with, int before, int after, int price, int wanted)
        {
            UnitDef unit = Content.Units[squad.Unit];
            Kit now = squad.Kit ?? new Kit(0);
            int has = Math.Max(before, levels(now).Of(kind));
            if (!GameContent.Uses(unit, kind) || has >= after)
            {
                return 0;
            }

            long gain = (long)(GainFromKit(unit, With(after)) - GainFromKit(unit, With(has))) * wanted / FixedMath.Whole;
            return WorthOf(squad) * Math.Max(0, gain - ((after - has) * price));

            Kit With(int steps) => with(now, levels(now).With(kind, steps));
        }
    }
}
