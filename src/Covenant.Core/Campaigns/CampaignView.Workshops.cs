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
    /// <param name="onlyWorthIt">
    /// Leaves out what costs more than its things are worth. That is much quicker, because most of them cost too much by their price
    /// alone, and nobody has to work out what they would do to the income.
    /// </param>
    public IReadOnlyList<WorkshopPlan> WorkshopPlansFor(Site town, IReadOnlyCollection<Squad> squads, int growsTo = 0, bool onlyWorthIt = false)
    {
        OpponentRules rules = Content.Rules.Opponent;
        Lazy<int> income = new(() => NetIncomeOnceBuilt(town.Owner));
        HashSet<string> underWay = [.. UnderWayAt(town).Select(building => building.Id)];
        return [.. Kit.Kinds.Select(PlanFor).OfType<WorkshopPlan>().OrderByDescending(plan => plan.Gain).ThenBy(plan => plan.Kind)];

        WorkshopPlan? PlanFor(GearKind kind)
        {
            int craft = CraftAt(town, kind);
            if (squads.Count == 0 || craft >= Content.Rules.Equipment.Best)
            {
                return null;
            }

            IReadOnlyList<BuildingDef>? way = BuildingsFor(town).Where(building => building.Crafts?.Of(kind) > 0 && !town.Buildings.Contains(building.Id))
                .Select(building => Content.NeededFor(building, town.Buildings)).OrderBy(steps => steps.Count).ThenBy(steps => steps.Sum(step => step.Price))
                .ThenBy(steps => steps[^1].Id, StringComparer.Ordinal).FirstOrDefault();
            if (way is null || way.Any(step => underWay.Contains(step.Id)))
            {
                return null;
            }

            BuildingDef workshop = way[^1];
            int made = Math.Min(Content.Rules.Equipment.Best, craft + workshop.Crafts!.Of(kind));
            long value = squads.Sum(squad => ValueOf(squad, kind, craft, made)) * Math.Max(squads.Count, (squads.Count + growsTo) / 2) / squads.Count;
            long price = workshop.Price + FixedMath.ApplyBasisPoints(way.SkipLast(1).Sum(step => step.Price), ShareOfHall);
            if (onlyWorthIt && value < price)
            {
                return null;
            }

            long cost = price + ((long)(income.Value - NetIncomeOnceBuilt(town, workshop)) * rules.WorkshopTurns);
            return onlyWorthIt && value < cost ? null : new WorkshopPlan(kind, workshop, way, value, cost);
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
            long worth = FixedMath.ApplyBasisPoints(FixedMath.ApplyBasisPoints(WorthOf(squad), gain), rules.WorkshopWorth);
            return Math.Max(0, worth - ((after - has) * StepPriceOf(squad, kind)));
        }
    }
}
