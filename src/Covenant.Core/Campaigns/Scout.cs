using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>Finds out where an army of the computer should go to discover something.</summary>
internal static class Scout
{
    /// <summary>Land that nobody has seen yet is worth as much as land where nobody has looked for this many turns.</summary>
    private const int NeverSeen = 100;

    /// <summary>
    /// The tile from which an army would learn the most for its way. All land in sight of it counts for as long as nobody
    /// has looked there. Nothing when everything is in sight already.
    /// </summary>
    /// <param name="costs">What it costs the army to get to every tile.</param>
    public static IEnumerable<GridPoint> Lookouts(CampaignView campaign, int[] costs)
    {
        Torus grid = campaign.Map.Grid;
        int[] ages = [.. Enumerable.Range(0, grid.Count).Select(grid.PointAt)
            .Select(tile => campaign.IsExplored(tile) ? campaign.State.Turn - campaign.SeenOn(tile) : NeverSeen)];

        // A square that lies within the sight of an army. Whatever counts here is really seen from there, so the army never
        // stays around for the sake of something that it cannot see.
        int[] news = SumAround(grid, ages, campaign.Content.Rules.Sight.Army / Torus.DiagonalStep);
        int best = Enumerable.Range(0, grid.Count).MaxBy(tile => costs[tile] is > 0 and < Pathfinder.Unreachable ? news[tile] * 1_000_000L / costs[tile] : 0);
        if (news[best] > 0 && costs[best] is > 0 and < Pathfinder.Unreachable)
        {
            yield return grid.PointAt(best);
        }
    }

    /// <summary>For every tile the sum of a square around it, which reaches this many tiles in all directions.</summary>
    private static int[] SumAround(Torus grid, int[] values, int reach)
    {
        return SumAlong(SumAlong(values, new GridPoint(1, 0)), new GridPoint(0, 1));

        int[] SumAlong(int[] from, GridPoint step)
        {
            int[] sums = new int[from.Length];
            for (int tile = 0; tile < sums.Length; tile++)
            {
                // From one tile of a line to the next, one value drops out on the one side and another comes in on the other.
                GridPoint centre = grid.PointAt(tile);
                bool isFirst = (centre.X * step.X) + (centre.Y * step.Y) == 0;
                sums[tile] = isFirst ? 0 : sums[tile - grid.IndexOf(step)] - ValueAt(-reach - 1);
                for (int away = isFirst ? -reach : reach; away <= reach; away++)
                {
                    sums[tile] += ValueAt(away);
                }

                int ValueAt(int away) => from[grid.IndexOf(new GridPoint(centre.X + (away * step.X), centre.Y + (away * step.Y)))];
            }

            return sums;
        }
    }
}
