using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>
/// The plots of a district in the picture of a town. A building that is another one made larger stands where that one stands, so all steps
/// of a branch share a plot. The list beside the picture still has a card for each of them.
/// </summary>
internal sealed class TownPlots
{
    /// <summary>What can stand on each plot, the first step first.</summary>
    private readonly List<List<BuildingDef>> _plots = [];

    /// <param name="buildings">Everything that can stand in the district. The plots have the order of their first buildings.</param>
    public TownPlots(GameContent content, IReadOnlyList<BuildingDef> buildings)
    {
        foreach (BuildingDef building in buildings.OrderBy(building => content.WayTo(building).Count(step => step.Rebuilds)))
        {
            if (building.Rebuilds && PlotOf(building.After!) is >= 0 and int plot)
            {
                _plots[plot].Add(building);
            }
            else
            {
                _plots.Add([building]);
            }
        }
    }

    public int Count => _plots.Count;

    /// <summary>The number of the plot on which a building stands or would stand, or -1.</summary>
    /// <param name="building">Its id.</param>
    public int PlotOf(string building) => _plots.FindIndex(steps => steps.Exists(step => step.Id == building));

    /// <summary>The first building of a plot. All others are this one made larger.</summary>
    public BuildingDef FirstOn(int plot) => _plots[plot][0];

    /// <summary>
    /// What a plot looks like: the largest that stands there, and before anything does the first one. Whatever stands goes on as it is
    /// while it is made larger.
    /// </summary>
    public BuildingDef StandsOn(Site town, int plot) => LargestOn(town, plot) ?? _plots[plot][0];

    /// <summary>What a click on a plot is about: what is being built there, and otherwise what can come next, or the last step once all of them stand.</summary>
    public BuildingDef SpeaksOf(Site town, int plot) =>
        _plots[plot].Find(step => town.UnderWay.Exists(work => work.Building == step.Id)) ?? _plots[plot].Find(step => !town.Buildings.Contains(step.Id)) ?? _plots[plot][^1];

    /// <summary>What stands on a plot already while a click is about something larger. Null if that is the same, or if nothing stands there.</summary>
    public BuildingDef? StandsBefore(Site town, int plot) => LargestOn(town, plot) is { } largest && largest != SpeaksOf(town, plot) ? largest : null;

    private BuildingDef? LargestOn(Site town, int plot) => _plots[plot].FindLast(step => town.Buildings.Contains(step.Id));
}
