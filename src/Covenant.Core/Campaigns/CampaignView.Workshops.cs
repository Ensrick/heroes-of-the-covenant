using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>The next step of a workshop in a town, and what it would be good for.</summary>
/// <param name="Kind">What it makes better.</param>
/// <param name="Building">The workshop itself.</param>
/// <param name="Way">Everything that is still missing before it, in the order in which it can be built, and then the workshop.</param>
/// <param name="Value">Gold that its things are worth to the squads for which somebody has asked, after what they pay for them.</param>
/// <param name="Cost">Gold that it takes: its price, its goods for some turns, and a share of everything that has to stand before it.</param>
public sealed record WorkshopPlan(GearKind Kind, BuildingDef Building, IReadOnlyList<BuildingDef> Way, long Value, long Cost)
{
    /// <summary>What is left of its value.</summary>
    public long Gain => Value - Cost;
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
    /// The next workshop for every kind of things in a town, whichever helps these squads the most first. A kind is left out while
    /// something of it is under way, or anything that it needs. Nothing here asks whether there is enough gold.
    /// </summary>
    /// <param name="growsTo">So many squads the army is going to have. As long as it has fewer, half of those who are missing count as well.</param>
    public IReadOnlyList<WorkshopPlan> WorkshopPlansFor(Site town, IReadOnlyCollection<Squad> squads, int growsTo = 0)
    {
        int income = NetIncomeOnceBuilt(town.Owner);
        return [.. WorkshopsWithoutGoods(town, squads, growsTo).Select(plan => WithGoods(town, plan, income)).OrderByDescending(plan => plan.Gain).ThenBy(plan => plan.Kind)];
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
            if (whole.Gain >= 0 && (best is null || whole.Gain > best.Gain || (whole.Gain == best.Gain && whole.Kind < best.Kind)))
            {
                best = whole;
            }
        }

        return best;
    }

    /// <param name="income">What the owner has every turn without it.</param>
    private WorkshopPlan WithGoods(Site town, WorkshopPlan plan, int income) =>
        plan with { Cost = plan.Cost + (Math.Max(0L, income - NetIncomeOnceBuilt(town, plan.Building)) * Content.Rules.Opponent.WorkshopTurns) };

    /// <summary>The next workshop for every kind of things in a town, as if none of them used up any goods.</summary>
    private IEnumerable<WorkshopPlan> WorkshopsWithoutGoods(Site town, IReadOnlyCollection<Squad> squads, int growsTo)
    {
        // Which buildings are of use takes long to find out, and is the same for every kind.
        BuildingDef[] missing = squads.Count == 0 ? [] : [.. BuildingsFor(town).Where(building => building.Crafts is not null && !town.Buildings.Contains(building.Id))];
        HashSet<string> underWay = [.. UnderWayAt(town).Select(building => building.Id)];
        return Kit.Kinds.Select(PlanFor).OfType<WorkshopPlan>();

        WorkshopPlan? PlanFor(GearKind kind)
        {
            int craft = CraftAt(town, kind);
            if (craft >= Content.Rules.Equipment.Best)
            {
                return null;
            }

            IReadOnlyList<BuildingDef>? way = missing.Where(building => building.Crafts!.Of(kind) > 0)
                .Select(building => Content.NeededFor(building, town.Buildings)).OrderBy(steps => steps.Count).ThenBy(steps => steps.Sum(step => step.Price))
                .ThenBy(steps => steps[^1].Id, StringComparer.Ordinal).FirstOrDefault();
            if (way is null || way.Any(step => underWay.Contains(step.Id)))
            {
                return null;
            }

            BuildingDef workshop = way[^1];
            int made = Math.Min(Content.Rules.Equipment.Best, craft + workshop.Crafts!.Of(kind));
            long value = squads.Sum(squad => ValueOf(squad, kind, craft, made)) * Math.Max(squads.Count, (squads.Count + growsTo) / 2) / squads.Count;
            return new WorkshopPlan(kind, workshop, way, value, workshop.Price + FixedMath.ApplyBasisPoints(way.SkipLast(1).Sum(step => step.Price), ShareOfHall));
        }

        // Whoever has better things already, from anywhere, only gains what is still better than those.
        long ValueOf(Squad squad, GearKind kind, int before, int after)
        {
            UnitDef unit = Content.Units[squad.Unit];
            Kit now = squad.Kit ?? new Kit(0);
            int has = Math.Max(before, now.StepsOf(kind));
            if (!GameContent.Uses(unit, kind) || has >= after)
            {
                return 0;
            }

            int gain = GainFromKit(unit, now.With(kind, after)) - GainFromKit(unit, now.With(kind, has));
            long worth = FixedMath.ApplyBasisPoints(FixedMath.ApplyBasisPoints(WorthOf(squad), gain), Content.Rules.Opponent.WorkshopWorth);
            return Math.Max(0, worth - ((after - has) * StepPriceOf(squad, kind)));
        }
    }
}
