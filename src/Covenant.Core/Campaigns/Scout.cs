using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>Finds out where an army should go to discover something.</summary>
internal static class Scout
{
    /// <summary>Land that nobody has seen yet is worth as much as land where nobody has looked for this many turns.</summary>
    private const int NeverSeen = 100;

    /// <summary>A town that belonged to nobody says as much about where a rival lives as this many unseen tiles.</summary>
    private const int TownWorth = 100;

    /// <summary>After so many turns without a look at it, a town that belonged to nobody may belong to somebody.</summary>
    private const int TownAge = 5;

    /// <summary>
    /// Added to every distance in a search for towns: to that from all that is known of a rival, and to the way there. Otherwise a tile next to one of
    /// them would be worth more than everything else.
    /// </summary>
    private const int SearchWay = 150;

    /// <summary>
    /// The tile from which an army would learn the most for its way. All land in sight of it counts for as long as nobody
    /// has looked there. Null when everything is in sight already.
    /// </summary>
    /// <param name="costs">What it costs the army to get anywhere.</param>
    /// <param name="isOnlyForNewLand">Whether land that somebody has seen before is worth nothing any more, however long ago that was.</param>
    /// <param name="avoided">Tiles where nobody should go just to look around. Null when there are none.</param>
    public static GridPoint? FindLookout(CampaignView campaign, TravelField costs, bool isOnlyForNewLand = false, IReadOnlySet<GridPoint>? avoided = null)
    {
        Torus grid = campaign.Map.Grid;
        int[] ages = new int[grid.Count];
        for (int tile = 0; tile < ages.Length; tile++)
        {
            int seen = campaign.SeenOn(tile);
            ages[tile] = seen == 0 ? NeverSeen : isOnlyForNewLand ? 0 : campaign.State.Turn - seen;
        }

        return FindBest(campaign, costs, SeenFrom(campaign, ages), 0, avoided);
    }

    /// <summary>
    /// The tile from which an army would most likely see a town of a rival, for its way: from where it sees much land that nobody has seen yet, or towns that
    /// belonged to nobody when somebody last looked, close to what the player knows of others.
    /// </summary>
    /// <param name="costs">What it costs the army to get anywhere.</param>
    /// <returns>Null when nothing is left to find.</returns>
    public static GridPoint? FindTowns(CampaignView campaign, int player, TravelField costs)
    {
        Torus grid = campaign.Map.Grid;
        GridPoint[] known = [
            .. campaign.State.Sites.Where(site => IsOfRival(site.Owner)).Select(site => site.Position),
            .. campaign.State.Armies.Where(other => IsOfRival(other.Owner)).Select(other => other.Position)];
        HashSet<int> towns = [.. campaign.State.Sites
            .Where(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Town && campaign.State.Turn - campaign.SeenOn(site.Position) > TownAge)
            .Select(site => grid.IndexOf(site.Position))];
        return FindBest(campaign, costs, campaign.Findings.HopesFor(campaign.Map, known, towns, () => SeenFrom(campaign, WorthsOf(campaign, known, towns))), SearchWay);

        bool IsOfRival(int owner) => owner != player && owner != Player.Nobody;
    }

    /// <summary>What each tile promises to somebody who looks for towns of rivals.</summary>
    private static int[] WorthsOf(CampaignView campaign, GridPoint[] known, HashSet<int> towns)
    {
        Torus grid = campaign.Map.Grid;
        int[] worths = new int[grid.Count];
        for (int tile = 0; tile < worths.Length; tile++)
        {
            int news = towns.Contains(tile) ? TownWorth : campaign.SeenOn(tile) == 0 ? 1 : 0;
            if (news > 0)
            {
                // When nothing is known of any rival, all land is worth the same.
                GridPoint point = grid.PointAt(tile);
                int away = known.Length == 0 ? 0 : known.Min(place => grid.Distance(place, point));
                worths[tile] = news * (1_000_000 / (SearchWay + away));
            }
        }

        return worths;
    }

    /// <summary>What an army sees from each tile, all together.</summary>
    /// <param name="worths">What it is worth to see each tile.</param>
    private static int[] SeenFrom(CampaignView campaign, int[] worths)
    {
        // A square that lies within the sight of an army. Whatever counts here is really seen from there, so the army never
        // stays around for the sake of something that it cannot see.
        Torus grid = campaign.Map.Grid;
        int reach = campaign.Content.Rules.Sight.Army / Torus.DiagonalStep;
        return SumAlong(SumAlong(worths, grid.Width, 1, reach), grid.Height, grid.Width, reach);
    }

    /// <summary>The tile from which an army sees the most, for its way.</summary>
    /// <param name="news">What it sees from each tile, see <see cref="SeenFrom"/>.</param>
    /// <param name="delay">Added to every way, so that the first steps do not count for everything.</param>
    /// <param name="avoided">Tiles where nobody should go for that. Null when there are none.</param>
    /// <returns>Null when nothing is worth anything.</returns>
    private static GridPoint? FindBest(CampaignView campaign, TravelField costs, int[] news, int delay, IReadOnlySet<GridPoint>? avoided = null)
    {
        Torus grid = campaign.Map.Grid;
        int most = news.Max();
        (int Tile, long Worth) best = (0, 0);
        foreach ((int tile, int cost) in costs.Outwards().Where(tile => tile.Cost > 0 && avoided?.Contains(grid.PointAt(tile.Tile)) != true))
        {
            if (most * 1_000_000L / (delay + cost) < best.Worth)
            {
                // Nothing further away can be worth more.
                break;
            }

            long worth = news[tile] * 1_000_000L / (delay + cost);
            if (worth > best.Worth || (worth == best.Worth && tile < best.Tile))
            {
                best = (tile, worth);
            }
        }

        return best.Worth > 0 ? grid.PointAt(best.Tile) : null;
    }

    /// <summary>For every tile the sum of all values on its line that are no further away than this many tiles.</summary>
    /// <param name="length">How many tiles a line has before it comes back to its beginning.</param>
    /// <param name="step">From one tile of a line to the next: 1 along the rows of the world, and its width along the columns.</param>
    private static int[] SumAlong(int[] values, int length, int step, int reach)
    {
        int[] sums = new int[values.Length];
        for (int line = 0; line < values.Length / length; line++)
        {
            int start = step == 1 ? line * length : line;
            int sum = 0;
            for (int away = -reach; away <= reach; away++)
            {
                sum += values[TileAt(away)];
            }

            // From one tile of a line to the next, one value drops out on the one side and another comes in on the other.
            int end = start + (length * step);
            int leaving = TileAt(-reach);
            int coming = TileAt(reach + 1);
            for (int tile = start; tile < end; tile += step)
            {
                sums[tile] = sum;
                sum += values[coming] - values[leaving];
                leaving = leaving + step == end ? start : leaving + step;
                coming = coming + step == end ? start : coming + step;
            }

            int TileAt(int place) => start + (((place % length) + length) % length * step);
        }

        return sums;
    }
}
