using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>Finds out where an army should go to discover something.</summary>
internal static class Scout
{
    /// <summary>Land that nobody has seen yet is worth as much as land where nobody has looked for this many turns.</summary>
    private const int NeverSeen = 100;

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

        // A square that lies within the sight of an army. Whatever counts here is really seen from there, so the army never
        // stays around for the sake of something that it cannot see.
        int reach = campaign.Content.Rules.Sight.Army / Torus.DiagonalStep;
        int[] news = SumAlong(SumAlong(ages, grid.Width, 1, reach), grid.Height, grid.Width, reach);
        int most = news.Max();
        (int Tile, long Worth) best = (0, 0);
        foreach ((int tile, int cost) in costs.Outwards().Where(tile => tile.Cost > 0 && avoided?.Contains(grid.PointAt(tile.Tile)) != true))
        {
            if (most * 1_000_000L / cost < best.Worth)
            {
                // Nothing further away can be worth more.
                break;
            }

            long worth = news[tile] * 1_000_000L / cost;
            if (worth > best.Worth || (worth == best.Worth && tile < best.Tile))
            {
                best = (tile, worth);
            }
        }

        return best.Worth > 0 ? grid.PointAt(best.Tile) : null;
    }

    /// <summary>
    /// The tile from which an army would see the most land that nobody has seen yet and that is close to what it knows of its rivals,
    /// for its way there. Where a rival has a hamlet, a town cannot be far. Null when nothing is known of anybody.
    /// </summary>
    public static GridPoint? FindRivals(CampaignView campaign, int player, TravelField costs)
    {
        Torus grid = campaign.Map.Grid;
        List<GridPoint> known = [
            .. campaign.State.Sites.Where(site => site.Owner != player && site.Owner != Player.Nobody).Select(site => site.Position),
            .. campaign.State.Armies.Where(army => army.Owner != player && army.Owner != Player.Nobody).Select(army => army.Position)];
        if (known.Count == 0)
        {
            return null;
        }

        int[] worths = new int[grid.Count];
        for (int tile = 0; tile < worths.Length; tile++)
        {
            GridPoint point = grid.PointAt(tile);
            worths[tile] = campaign.SeenOn(tile) > 0 ? 0 : 1_000_000 / (300 + known.Min(place => grid.Distance(place, point)));
        }

        int reach = campaign.Content.Rules.Sight.Army / Torus.DiagonalStep;
        int[] news = SumAlong(SumAlong(worths, grid.Width, 1, reach), grid.Height, grid.Width, reach);
        long most = news.Max();
        (int Tile, long Worth) best = (0, 0);
        foreach ((int tile, int cost) in costs.Outwards().Where(tile => tile.Cost > 0))
        {
            // Whoever has to march for a day anyway can look a little further.
            if (most * 1_000L / (300 + cost) < best.Worth)
            {
                break;
            }

            long worth = news[tile] * 1_000L / (300 + cost);
            if (worth > best.Worth || (worth == best.Worth && tile < best.Tile))
            {
                best = (tile, worth);
            }
        }

        return best.Worth > 0 ? grid.PointAt(best.Tile) : null;
    }

    /// <summary>
    /// The tile from which an army would learn the most about where a rival has a town, for its way there: from which it sees towns that belonged to nobody when somebody
    /// last looked, or the most land that nobody has seen yet, both rather close to what it knows of its rivals. Whoever is not alone only looks where no other of them is closer.
    /// </summary>
    /// <param name="others">Where all others are who look for the same.</param>
    public static GridPoint? FindTowns(CampaignView campaign, Army army, TravelField costs, IReadOnlyList<GridPoint> others)
    {
        const int Old = 5;
        const int WorthOfTown = 100;
        const int Somewhere = 1500;
        Torus grid = campaign.Map.Grid;
        List<GridPoint> known = [
            .. campaign.State.Sites.Where(site => site.Owner != army.Owner && site.Owner != Player.Nobody).Select(site => site.Position),
            .. campaign.State.Armies.Where(other => other.Owner != army.Owner && other.Owner != Player.Nobody).Select(other => other.Position)];
        HashSet<int> towns = [.. campaign.State.Sites.Where(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Town
            && campaign.State.Turn - campaign.SeenOn(site.Position) > Old).Select(site => grid.IndexOf(site.Position))];
        int[] worths = new int[grid.Count];
        for (int tile = 0; tile < worths.Length; tile++)
        {
            int share = towns.Contains(tile) ? WorthOfTown : campaign.SeenOn(tile) > 0 ? 0 : 1;
            GridPoint point = grid.PointAt(tile);
            worths[tile] = share == 0 ? 0 : share * (1_000_000 / (300 + (known.Count == 0 ? Somewhere : known.Min(place => grid.Distance(place, point)))));
        }

        int reach = campaign.Content.Rules.Sight.Army / Torus.DiagonalStep;
        int[] news = SumAlong(SumAlong(worths, grid.Width, 1, reach), grid.Height, grid.Width, reach);
        long most = news.Max();
        (int Tile, long Worth) best = (0, 0);
        foreach ((int tile, int cost) in costs.Outwards().Where(tile => tile.Cost > 0))
        {
            if (most * 1_000L / (300 + cost) < best.Worth)
            {
                break;
            }

            long worth = news[tile] * 1_000L / (300 + cost);
            if ((worth > best.Worth || (worth == best.Worth && tile < best.Tile)) && IsClosest(grid.PointAt(tile)))
            {
                best = (tile, worth);
            }
        }

        return best.Worth > 0 ? grid.PointAt(best.Tile) : null;

        bool IsClosest(GridPoint point)
        {
            int ours = grid.Distance(army.Position, point);
            return !others.Any(other => grid.Distance(other, point) < ours);
        }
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
