using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content;

/// <param name="Size">Width and height in tiles, a multiple of 32.</param>
/// <param name="Factions">One start per faction.</param>
/// <param name="Landscape">What most of it looks like. Null leaves that to the seed.</param>
public sealed record MapSettings(int Size, IReadOnlyList<FactionDef> Factions, LandscapeDef? Landscape = null)
{
    internal const int Smallest = 64;
    internal const int Step = 32;

    /// <summary>So two players share a world of 192 tiles.</summary>
    private const int TilesPerPlayer = 16384;

    /// <summary>The size in which everyone has enough room.</summary>
    public static int SizeFor(int players)
    {
        int size = Smallest;
        while (size * size < players * TilesPerPlayer)
        {
            size += Step;
        }

        return size;
    }
}

/// <summary>
/// Makes random worlds. The result is an ordinary <see cref="MapFile"/>, complete in itself. The same
/// seed, settings and content always give the same map, on every machine.
/// </summary>
public static class MapGenerator
{
    private const int Attempts = 40;
    private const int MaximumUnfairnessPercent = 25;

    /// <summary>Where no fair world comes of a landscape this often, luck chooses another one. Whoever has chosen it keeps it.</summary>
    private const int AttemptsPerLandscape = 10;

    /// <summary>What comes after the first one that works is thrown away, so more are not better.</summary>
    private const int AttemptsAtOnce = 4;

    /// <summary>
    /// How far apart two players begin, in percent of the longest way that their world allows. For more of them there is only one
    /// distance that is fair to all.
    /// </summary>
    private const int ClosestStarts = 65;

    /// <summary>Places are at least this many tiles apart, so that each of them can be seen as one.</summary>
    private const int SiteSpacing = 6;

    /// <summary>Every start has a lair for this many tiles of land.</summary>
    private const int LandPerLair = 480;

    /// <summary>
    /// The castles of a start where a lord lives in peace, from the closest to the farthest, in movement points. A larger world has more of them, see
    /// <see cref="CastlesAtPeace"/>.
    /// </summary>
    private static readonly (int Nearest, int Farthest)[] CastlePlan = [(600, 1100), (900, 1600), (1300, 2100), (1600, 2600)];

    /// <summary>All castles of marauders are farther away from every start than this, in movement points.</summary>
    private const int NearestMarauders = 2000;

    /// <summary>There are about so many castles of marauders in a world, the same for each start.</summary>
    private const int CastlesOfMarauders = 16;

    /// <summary>Castles are at least this far apart, in movement points as the crow flies, so that each has land of its own.</summary>
    private const int CastleSpacing = 700;

    /// <summary>The lord of a castle at peace wants no more done than this, or nobody would ever get there.</summary>
    private const int MostWishes = 7;

    /// <summary>Lairs beyond the plan are no closer to a start than this, in movement points.</summary>
    private const int NearestLair = 500;

    /// <summary>The weakest places lie within this many movement points of every start, so that a first army has something to do.</summary>
    private const int FarthestEasyPlace = 1200;

    /// <summary>Share of every world that is shallow water around its sea, in percent.</summary>
    private const int Shallows = 5;

    /// <summary>One river can begin for so many tiles of the world.</summary>
    private const int LandPerRiver = 2000;

    /// <summary>Water that reaches the shore after fewer tiles is no river.</summary>
    private const int ShortestRiver = 10;

    /// <summary>The castles of random worlds are of this tier.</summary>
    private const int CastleTier = 3;

    /// <summary>So many tiles of open ground lie around a start in all directions.</summary>
    private const int StartClearing = 4;

    /// <summary>Places that each start receives in any case: what kind, the danger tier, and how far away in movement points. Everyone starts in the first one.</summary>
    private static readonly (PlaceKind Kind, int Tier, int Nearest, int Farthest)[] SitePlan =
    [
        (PlaceKind.Town, 1, 0, 0),
        (PlaceKind.Temple, 1, 300, 500),
        (PlaceKind.Village, 1, 400, 800),
        (PlaceKind.Village, 1, 800, 1400),
        (PlaceKind.Village, 1, 1200, 2000),
        (PlaceKind.Town, 2, 800, 1600),
        (PlaceKind.Lair, 1, 300, 700),
        (PlaceKind.Lair, 1, 400, 900),
        (PlaceKind.Lair, 2, 600, 1200),
        (PlaceKind.Lair, 2, 700, 1400),
        (PlaceKind.Lair, 3, 800, 1100),
        (PlaceKind.Lair, 3, 1200, 2200),
        (PlaceKind.Lair, 4, 1500, 2800),
    ];

    /// <summary>
    /// How far away the hamlets of each start are. They come last, on land that suits them, and where not every start has such land
    /// at that distance, nobody gets one.
    /// </summary>
    private static readonly (int Nearest, int Farthest)[] HamletPlan = [(300, 600), (400, 900), (600, 1200), (900, 1600), (1200, 2000)];

    /// <summary>Where every start has <see cref="LandForCastles"/>, it also finds these, so that the land between the castles is not empty.</summary>
    private static readonly (int Nearest, int Farthest)[] FarHamletPlan = [(1600, 2600), (2000, 3200), (2400, 3800)];

    /// <summary>The same for one more village.</summary>
    private static readonly (int Nearest, int Farthest) FarVillage = (1800, 3000);

    /// <summary>In smaller worlds there are no castles. A world of the usual size has more tiles than this for every start.</summary>
    private const int LandForCastles = 16000;

    /// <summary>What the content has to offer, so that random worlds are possible.</summary>
    internal static IEnumerable<(PlaceKind Kind, int Tier)> WantedPlaces => SitePlan.Select(plan => (plan.Kind, plan.Tier)).Distinct();

    /// <summary>How many castles at peace every start has in a world of this size.</summary>
    internal static int CastlesAtPeace(int size) => size < 224 ? 2 : size < 320 ? 3 : 4;

    /// <summary>How many castles of marauders every start has far away from it.</summary>
    internal static int CastlesOfMaraudersFor(int starts) => Math.Clamp(CastlesOfMarauders / starts, 2, 4);

    public static MapFile Generate(GameContent content, MapSettings settings, ulong seed)
    {
        if (settings.Size is < MapSettings.Smallest or > MapFile.LargestSize || settings.Size % MapSettings.Step != 0)
        {
            throw new ArgumentException(
                $"A random map cannot be {settings.Size} tiles wide. Use a multiple of {MapSettings.Step} from {MapSettings.Smallest} to {MapFile.LargestSize}.", nameof(settings));
        }

        string[] missing = [.. MapLegend.Default.Values.Where(terrain => !content.Terrains.ContainsKey(terrain)).Select(terrain => $"Random worlds need the terrain '{terrain}'.")];
        if (settings.Factions.Count < 2)
        {
            missing = [.. missing, "Random worlds need at least two factions."];
        }

        if (missing.Length > 0)
        {
            throw new ContentException(missing);
        }

        LandscapeDef[] landscapes = [.. content.Landscapes.Values.OrderBy(landscape => landscape.Id, StringComparer.Ordinal)];
        if (Try(0) is { } first)
        {
            return first;
        }

        // Many players need many attempts, each with dice of its own. So several can run at once, and the first of them that
        // works still gives the same world for a seed on every computer.
        for (int next = 1; next < Attempts; next += AttemptsAtOnce)
        {
            MapFile?[] maps = new MapFile?[Math.Min(AttemptsAtOnce, Attempts - next)];
            Parallel.For(0, maps.Length, number => maps[number] = Try(next + number));
            if (maps.FirstOrDefault(map => map is not null) is { } found)
            {
                return found;
            }
        }

        throw new InvalidOperationException($"No fair map was found for seed {seed} in {Attempts} attempts. Try a larger size or fewer players.");

        MapFile? Try(int attempt)
        {
            LandscapeDef landscape = settings.Landscape ?? landscapes[Rng.ForPurpose(seed, "landscape", attempt / AttemptsPerLandscape).Next(landscapes.Length)];
            MapFile? map = TryGenerate(content, settings, landscape, seed, Rng.ForPurpose(seed, "map", attempt), Rng.ForPurpose(seed, "rivers", attempt));
            return map?.Check(content).Count == 0 ? map : null;
        }
    }

    private static MapFile? TryGenerate(GameContent content, MapSettings settings, LandscapeDef landscape, ulong seed, Rng rng, Rng springs)
    {
        Torus grid = new(settings.Size, settings.Size);
        int[] height = Noise(grid, rng);
        char[] tiles = PaintTerrain(grid, landscape, height, rng);
        List<GridPoint> starts = PlaceStarts(grid, settings.Factions.Count, rng);
        foreach (GridPoint start in starts)
        {
            ClearAround(grid, tiles, start);
        }

        FillSpecks(grid, tiles);
        DigRivers(grid, tiles, height, starts, springs);
        if (!TryBuildRoads(content, grid, tiles, starts))
        {
            return null;
        }

        WorldMap world = Build(content, grid, tiles);
        List<int[]> costs = [.. starts.Select(start => Pathfinder.CostsFrom(world, start))];
        List<MapSite>? sites = PlaceSites(content, world, starts, costs, rng);
        foreach (MapSite site in sites ?? [])
        {
            Till(grid, tiles, new GridPoint(site.X, site.Y), content.Places[site.Place]);
        }

        return sites is null
            ? null
            : new MapFile(
                MapFile.CurrentVersion,
                $"random:{settings.Size}-{seed}",
                $"Random world {seed}: {landscape.Name}",
                MapLegend.Default,
                [.. Enumerable.Range(0, grid.Height).Select(y => new string(tiles, y * grid.Width, grid.Width))],
                [.. starts.Zip(settings.Factions, (start, faction) => new MapStart(
                    faction, start.X, start.Y, content.StartingArmyOf(faction)))],
                WithHomes(content, grid, starts, sites));
    }

    /// <summary>
    /// A theme with a home gives its name to one lair that its people can hold from the beginning: the one that is farthest from its closest
    /// start. So nobody meets the same famous place twice in a world. No dice are thrown for it, and nothing else about the world changes.
    /// </summary>
    private static List<MapSite> WithHomes(GameContent content, Torus grid, List<GridPoint> starts, List<MapSite> sites)
    {
        foreach (ThemeDef theme in content.Themes.Values.Where(theme => theme.Home is not null).OrderBy(theme => theme.Id, StringComparer.Ordinal))
        {
            if (sites.Exists(site => site.Name == theme.Home))
            {
                continue;
            }

            MapSite? home = sites
                .Where(site => content.Places[site.Place] is { Kind: PlaceKind.Lair } place && site.Name == place.Name && site.Guards.Count > 0
                    && Themes.Fitting(content, site.Place, theme.Home!, site.Guards[0].Unit).Contains(theme))
                .MaxBy(site => starts.Min(start => grid.Distance(start, new GridPoint(site.X, site.Y))));
            if (home is not null)
            {
                sites[sites.IndexOf(home)] = home with { Name = theme.Home! };
            }
        }

        return sites;
    }

    private static char[] PaintTerrain(Torus grid, LandscapeDef landscape, int[] height, Rng rng)
    {
        int[] moisture = Noise(grid, rng);
        int shore = landscape.Sea + Shallows;
        int sea = AtPercent(height, landscape.Sea);
        int shallows = AtPercent(height, shore);
        int lowland = AtPercent(height, shore + landscape.Marshes);
        int hills = AtPercent(height, 100 - landscape.Mountains - landscape.Hills);
        int mountains = AtPercent(height, 100 - landscape.Mountains);
        int wet = AtPercent(moisture, 100 - landscape.Woods);
        char[] tiles = new char[grid.Count];
        for (int index = 0; index < tiles.Length; index++)
        {
            tiles[index] = height[index] switch
            {
                int value when value < sea => MapLegend.Sea,
                int value when value < shallows => MapLegend.Shallows,
                int value when value >= mountains => MapLegend.Mountain,
                int value when value >= hills => MapLegend.Hills,
                int value when moisture[index] >= wet => value < lowland ? MapLegend.Marsh : MapLegend.Forest,
                _ => MapLegend.Grass,
            };
        }

        return tiles;
    }

    /// <summary>
    /// Value noise on lattices that divide the map size, so it continues across both seams. The coarse ones give the land its
    /// shape, and the finest one keeps coasts and woods from looking cut out along the tiles.
    /// </summary>
    private static int[] Noise(Torus grid, Rng rng)
    {
        int[] total = new int[grid.Count];
        foreach ((int cell, int weight) in ((int, int)[])[(32, 16), (16, 8), (8, 4), (4, 2), (2, 1)])
        {
            int columns = grid.Width / cell;
            int rows = grid.Height / cell;
            int[] lattice = [.. Enumerable.Range(0, columns * rows).Select(_ => rng.Next(1024))];
            for (int index = 0; index < total.Length; index++)
            {
                GridPoint point = grid.PointAt(index);
                int column = point.X / cell;
                int row = point.Y / cell;
                int x = Smooth(point.X % cell, cell);
                int y = Smooth(point.Y % cell, cell);
                int top = Mix(lattice[(row * columns) + column], lattice[(row * columns) + ((column + 1) % columns)], x);
                int nextRow = (row + 1) % rows;
                int bottom = Mix(lattice[(nextRow * columns) + column], lattice[(nextRow * columns) + ((column + 1) % columns)], x);
                total[index] += weight * Mix(top, bottom, y);
            }
        }

        return total;
    }

    /// <summary>The curve 3t² - 2t³, in 1024ths.</summary>
    private static int Smooth(int step, int cell)
    {
        long t = step * 1024L / cell;
        return (int)(t * t * (3072 - (2 * t)) / (1024 * 1024));
    }

    private static int Mix(int from, int to, int part) => from + ((to - from) * part / 1024);

    private static int AtPercent(int[] values, int percent)
    {
        int[] sorted = [.. values];
        Array.Sort(sorted);
        return sorted[Math.Min(sorted.Length - 1, sorted.Length * percent / 100)];
    }

    /// <summary>They begin anywhere. Then one after the other moves whenever it finds a tile that is farther from all the others.</summary>
    private static List<GridPoint> PlaceStarts(Torus grid, int count, Rng rng)
    {
        List<GridPoint> starts = [.. Enumerable.Range(0, count).Select(_ => grid.PointAt(rng.Next(grid.Count)))];
        for (int attempt = 0; attempt < 100 * count; attempt++)
        {
            int moving = attempt % count;
            GridPoint elsewhere = grid.PointAt(rng.Next(grid.Count));
            if (Solitude(elsewhere) > Solitude(starts[moving]))
            {
                starts[moving] = elsewhere;
            }

            int Solitude(GridPoint point) => starts.Where((_, other) => other != moving).Min(other => grid.Distance(point, other));
        }

        if (count == 2)
        {
            // Two of them have the same way to each other wherever they are, so in some worlds they meet much sooner.
            int wanted = grid.Distance(starts[0], starts[1]) * rng.Between(ClosestStarts, 100) / 100;
            starts[1] = Enumerable.Range(0, 100).Select(_ => grid.PointAt(rng.Next(grid.Count))).MinBy(point => Math.Abs(grid.Distance(starts[0], point) - wanted));
        }

        return starts;
    }

    /// <summary>For every tile the number of the start that gets there first, or -1 where nobody does, or several at the same time.</summary>
    private static int[] FirstToArrive(List<int[]> costs)
    {
        int[] first = new int[costs[0].Length];
        for (int tile = 0; tile < first.Length; tile++)
        {
            (int start, int least) = (-1, Pathfinder.Unreachable);
            for (int other = 0; other < costs.Count; other++)
            {
                int cost = costs[other][tile];
                (start, least) = cost < least ? (other, cost) : (cost == least ? -1 : start, least);
            }

            first[tile] = start;
        }

        return first;
    }

    private static void ClearAround(Torus grid, char[] tiles, GridPoint centre)
    {
        for (int y = -StartClearing; y <= StartClearing; y++)
        {
            for (int x = -StartClearing; x <= StartClearing; x++)
            {
                tiles[grid.IndexOf(new GridPoint(centre.X + x, centre.Y + y))] = MapLegend.Grass;
            }
        }
    }

    /// <summary>Ponds and islands of a single tile look like mistakes, so they become what lies around them.</summary>
    private static void FillSpecks(Torus grid, char[] tiles)
    {
        for (int index = 0; index < tiles.Length; index++)
        {
            GridPoint point = grid.PointAt(index);
            char[] around = [.. Torus.Directions.Where(direction => direction.X == 0 || direction.Y == 0).Select(direction => tiles[grid.IndexOf(grid.Offset(point, direction))])];
            if (Array.TrueForAll(around, other => IsWater(other) != IsWater(tiles[index])))
            {
                tiles[index] = around[0];
            }
        }
    }

    private static bool IsWater(char tile) => tile is MapLegend.Sea or MapLegend.Shallows;

    /// <summary>
    /// Shallow water one tile wide, from springs in the hills down to the next water. It costs as much to cross as any other. Its tiles
    /// follow each other along their edges, so nobody slips through between two of them.
    /// </summary>
    /// <param name="height">How high every tile lies. Water keeps to low ground.</param>
    /// <param name="rng">Dice of their own, so everything else falls as it would without rivers.</param>
    private static void DigRivers(Torus grid, char[] tiles, int[] height, List<GridPoint> starts, Rng rng)
    {
        int[] springs = [.. Enumerable.Range(0, tiles.Length).Where(tile => tiles[tile] is MapLegend.Hills or MapLegend.Mountain && !IsAtStart(tile))];
        for (int river = 0; river < grid.Count / LandPerRiver && springs.Length > 0; river++)
        {
            int spring = springs[rng.Next(springs.Length)];
            if (!IsWater(tiles[spring]) && CourseFrom(spring) is { Count: >= ShortestRiver } course)
            {
                course.ForEach(tile => tiles[tile] = MapLegend.Shallows);
            }
        }

        bool IsAtStart(int tile) => starts.Exists(start => grid.StepsBetween(start, grid.PointAt(tile)) <= StartClearing);

        // The easiest way down. It ends beside the first water that it meets, which can be another river.
        List<int> CourseFrom(int spring)
        {
            Dictionary<int, int> comesFrom = new() { [spring] = spring };
            Dictionary<int, int> costs = new() { [spring] = 0 };
            HashSet<int> done = [];
            PriorityQueue<int, (int Cost, int Tile)> open = new();
            open.Enqueue(spring, (0, spring));
            while (open.TryDequeue(out int tile, out (int Cost, int Tile) so))
            {
                if (!done.Add(tile))
                {
                    continue;
                }

                int[] beside = [.. Torus.Directions.Where(way => way.X == 0 || way.Y == 0).Select(way => grid.IndexOf(grid.Offset(grid.PointAt(tile), way)))];
                if (Array.Exists(beside, next => IsWater(tiles[next])))
                {
                    List<int> course = [tile];
                    while (course[^1] != spring)
                    {
                        course.Add(comesFrom[course[^1]]);
                    }

                    return course;
                }

                foreach (int next in beside.Where(next => !done.Contains(next) && !IsAtStart(next)))
                {
                    int high = height[next] / 512;
                    int cost = so.Cost + 1 + (high * high);
                    if (costs.TryGetValue(next, out int known) && known <= cost)
                    {
                        continue;
                    }

                    costs[next] = cost;
                    comesFrom[next] = tile;
                    open.Enqueue(next, (cost, next));
                }
            }

            return [];
        }
    }

    /// <summary>
    /// Joins all starts by road. Where a road must cross open sea it becomes a ford. Fails only when the
    /// content closes other ground than the sea, and that ground is in the way.
    /// </summary>
    private static bool TryBuildRoads(GameContent content, Torus grid, char[] tiles, List<GridPoint> starts)
    {
        // Sea is possible here, but so expensive that roads cross it only where nothing else leads on.
        WorldMap world = new(grid, [.. tiles.Select(tile => tile == MapLegend.Sea
            ? content.Terrains[MapLegend.Default[MapLegend.Sea.ToString()]] with { MoveCost = 1500 }
            : content.Terrains[MapLegend.Default[tile.ToString()]])]);

        // What stands at the starts is only known later. It is one of these, and nearly always there is only one.
        GridPoint[] gates = [.. content.Places.Values.Where(place => place is { Kind: PlaceKind.Town, Tier: 1 }).Select(place => place.Gate is { } side ? new GridPoint(side[0], side[1]) : default).Distinct()];
        GridPoint gate = gates.Length == 1 ? gates[0] : default;
        int reach = Math.Max(Math.Abs(gate.X), Math.Abs(gate.Y));
        HashSet<GridPoint> closed = [.. starts.SelectMany(start => Enumerable.Range(-reach, (2 * reach) + 1).SelectMany(y => Enumerable.Range(-reach, (2 * reach) + 1).Select(x => new GridPoint(x, y)))
            .Where(away => !IsOnTheWay(away)).Select(away => grid.Offset(start, away)))];
        for (int index = 1; index < starts.Count; index++)
        {
            GridPoint nearest = starts.Take(index).MinBy(start => grid.Distance(start, starts[index]));
            GridPoint previous = starts[index];
            if (Pathfinder.Find(world, starts[index], nearest, closed) is not { } road)
            {
                return false;
            }

            foreach (PathStep step in road.Steps)
            {
                // A diagonal step needs both corners dry too.
                Pave(step.Point, isRoad: true);
                Pave(previous with { X = step.Point.X }, isRoad: false);
                Pave(previous with { Y = step.Point.Y }, isRoad: false);
                previous = step.Point;
            }
        }

        return true;

        // Straight from the place to its gate.
        bool IsOnTheWay(GridPoint away) => (away.X, away.Y) == (0, 0) || (Math.Sign(away.X) == Math.Sign(gate.X) && Math.Sign(away.Y) == Math.Sign(gate.Y) && (away.X == 0 || away.Y == 0));

        void Pave(GridPoint point, bool isRoad)
        {
            int tile = grid.IndexOf(point);
            if (tiles[tile] == MapLegend.Sea)
            {
                tiles[tile] = MapLegend.Shallows;
            }
            else if (isRoad && tiles[tile] != MapLegend.Shallows)
            {
                tiles[tile] = MapLegend.Road;
            }
        }
    }

    /// <summary>All ground of a place that is not like the land it likes becomes so. For the farm of a village somebody has cut down the trees.</summary>
    private static void Till(Torus grid, char[] tiles, GridPoint at, PlaceDef place)
    {
        char[] liked = [.. MapLegend.Default.Where(land => place.Terrains?.Contains(land.Value) == true).OrderBy(land => place.Terrains!.ToList().IndexOf(land.Value)).Select(land => land.Key[0])];
        foreach (int tile in place.GroundAround.Select(away => grid.IndexOf(grid.Offset(at, away))).Where(tile => liked.Length > 0 && !liked.Contains(tiles[tile])))
        {
            tiles[tile] = liked[0];
        }
    }

    private static WorldMap Build(GameContent content, Torus grid, char[] tiles) =>
        new(grid, [.. tiles.Select(tile => content.Terrains[MapLegend.Default[tile.ToString()]])]);

    /// <summary>Gives every start the same kinds of sites at similar travel costs, or null when the land does not allow it.</summary>
    private static List<MapSite>? PlaceSites(GameContent content, WorldMap world, List<GridPoint> starts, List<int[]> costs, Rng rng)
    {
        // Their tiles, by the number of the start.
        ILookup<int, int> lands = FirstToArrive(costs).Select((owner, tile) => (owner, tile)).ToLookup(land => land.owner, land => land.tile);
        List<MapSite> sites = [];
        HashSet<string> used = [];
        List<GridPoint> taken = [];
        HashSet<GridPoint> kept = [];
        List<(GridPoint Seat, bool IsAtPeace)> castles = [];
        int reach = content.Places.Values.Where(place => place.Kind == PlaceKind.Castle).Select(place => place.Land).DefaultIfEmpty().Max();
        foreach ((PlaceKind kind, int tier, int nearest, int farthest) in SitePlan)
        {
            // The first start draws freely within the band. The others then look for the same distance.
            if (!TryPlace(kind, tier, rng.Between(nearest, farthest), isEmpty: false))
            {
                return null;
            }
        }

        bool hasCastles = world.Grid.Count / starts.Count >= LandForCastles && content.Places.Values.Any(place => place.Kind == PlaceKind.Castle);
        if (hasCastles && !TryPlace(PlaceKind.Village, 1, rng.Between(FarVillage.Nearest, FarVillage.Farthest), isEmpty: false))
        {
            return null;
        }

        // The rest of the land gets more lairs, the more dangerous the farther out. Where not everybody has room for one, nobody
        // gets it. Every second one is empty, so that there is not too much to fear at first.
        int[] ways = [.. lands[0].Select(tile => costs[0][tile]).Where(cost => cost >= NearestLair)];
        int wanted = costs[0].Count(cost => cost < Pathfinder.Unreachable) / starts.Count / LandPerLair;
        int lairs = SitePlan.Count(plan => plan.Kind == PlaceKind.Lair);
        for (int attempt = 0; attempt < 3 * wanted && lairs < wanted && ways.Length > 0; attempt++)
        {
            int way = ways[rng.Next(ways.Length)];
            if (TryPlace(PlaceKind.Lair, Math.Min(rng.Between(1 + (way / 1500), 1 + (way / 700)), PlaceDef.HighestTier), way, isEmpty: lairs % 2 == 1))
            {
                lairs++;
            }
        }

        bool isAnyClose = false;
        foreach ((int nearest, int farthest) in hasCastles ? [.. HamletPlan, .. FarHamletPlan] : HamletPlan)
        {
            isAnyClose |= TryAFewTimes(PlaceKind.Hamlet, nearest, farthest, times: 3) && farthest <= FarthestEasyPlace;
        }

        // In deep woods the only hamlet can be far away. Then a third weak lair is what a first army can begin with.
        if (!isAnyClose)
        {
            TryAFewTimes(PlaceKind.Lair, HamletPlan[0].Nearest, FarthestEasyPlace, times: 30);
        }

        return hasCastles && !TryBuildCastles() ? null : sites;

        // They come last, because a lord needs land with something on it. Those close to a start are at peace, and all others are full of marauders.
        bool TryBuildCastles()
        {
            foreach ((int nearest, int farthest) in CastlePlan.Take(CastlesAtPeace(world.Grid.Width)))
            {
                if (!Enumerable.Range(0, 20).Any(_ => TryPlace(PlaceKind.Castle, CastleTier, rng.Between(nearest, farthest), isEmpty: true, HasWishes)))
                {
                    return false;
                }
            }

            int[] far = [.. ways.Where(way => way >= NearestMarauders)];
            return far.Length > 0 && Enumerable.Range(0, CastlesOfMaraudersFor(starts.Count)).All(_ =>
                Enumerable.Range(0, 40).Any(_ => TryPlace(PlaceKind.Castle, CastleTier, far[rng.Next(far.Length)], isEmpty: false, LeavesEnough)));
        }

        // Whether a lord at this point would have something to ask for, but not too much, and all others at peace still do.
        bool HasWishes(GridPoint point) => WishesAt(point) is { Lairs: > 0, Holdings: > 0 } wishes && wishes.Lairs + wishes.Holdings <= MostWishes && LeavesEnough(point);

        (int Lairs, int Holdings) WishesAt(GridPoint seat)
        {
            (int lairs, int holdings) = (0, 0);
            foreach (MapSite site in sites)
            {
                PlaceDef place = content.Places[site.Place];
                GridPoint at = new(site.X, site.Y);
                int way = world.Grid.Distance(seat, at);
                if (way <= reach && !castles.Exists(castle => castle.Seat != seat && world.Grid.Distance(castle.Seat, at) <= way))
                {
                    lairs += place.Kind == PlaceKind.Lair && site.Guards.Count > 0 ? 1 : 0;
                    holdings += place.Kind is PlaceKind.Village or PlaceKind.Hamlet ? 1 : 0;
                }
            }

            return (lairs, holdings);
        }

        // The land of two castles ends halfway between them, so only those who are close can lose something.
        bool LeavesEnough(GridPoint point)
        {
            if (castles.Exists(castle => world.Grid.Distance(castle.Seat, point) < CastleSpacing))
            {
                return false;
            }

            castles.Add((point, IsAtPeace: false));
            bool isEnough = castles.TrueForAll(castle => !castle.IsAtPeace || world.Grid.Distance(castle.Seat, point) > 2 * reach || WishesAt(castle.Seat) is { Lairs: > 0, Holdings: > 0 });
            castles.RemoveAt(castles.Count - 1);
            return isEnough;
        }

        // One distance can suit nobody, so it looks at a few of them.
        bool TryAFewTimes(PlaceKind kind, int nearest, int farthest, int times) =>
            Enumerable.Range(0, times).Any(_ => TryPlace(kind, 1, rng.Between(nearest, farthest), isEmpty: false));

        bool TryPlace(PlaceKind kind, int tier, int way, bool isEmpty, Predicate<GridPoint>? isWanted = null)
        {
            // Everything has its turn before anything comes twice. So all starts get a village of every kind.
            List<PlaceDef> choices = [.. content.Places.Values.Where(place => place.Kind == kind && place.Tier == tier).OrderBy(place => place.Id, StringComparer.Ordinal)];
            if (kind == PlaceKind.Hamlet)
            {
                // Nobody grows wine on a beach.
                choices.RemoveAll(place => !Enumerable.Range(0, starts.Count).All(owner => lands[owner].Where(tile => IsRight(owner, tile)).Any(tile => IsFree(world, tile, taken) && Suits(world, tile, place) && IsDry(content, world, tile, place) && HasGround(world, tile, taken, kept, place))));
                if (choices.Count == 0)
                {
                    return false;
                }
            }

            if (choices.Exists(place => !used.Contains(place.Id)))
            {
                choices.RemoveAll(place => used.Contains(place.Id));
            }

            PlaceDef chosen = choices[rng.Next(choices.Count)];
            List<GridPoint> found = [];
            for (int owner = 0; owner < starts.Count; owner++)
            {
                if (FindPlace(content, world, lands[owner].Where(tile => IsRight(owner, tile)), [.. taken, .. found], [.. kept, .. found.SelectMany(GroundOf)], chosen, rng, isWanted) is not { } point)
                {
                    return false;
                }

                if (kind == PlaceKind.Castle && found.Exists(other => world.Grid.Distance(other, point) < CastleSpacing))
                {
                    return false;
                }

                found.Add(point);
            }

            int[] real = [.. found.Select((point, owner) => costs[owner][world.Grid.IndexOf(point)])];
            if ((real.Max() - real.Min()) * 100 > real.Min() * MaximumUnfairnessPercent)
            {
                return false;
            }

            // The same for every start. The village closest to it is held by fewer, so that everybody can take one early.
            Inhabitants inside = isEmpty ? new Inhabitants([], 0)
                : kind is PlaceKind.Lair or PlaceKind.Castle ? Inhabitants.Draw(content, chosen, found.Select((point, owner) => world.Grid.Distance(starts[owner], point)).Min(), turn: 0, rng)
                : new Inhabitants(chosen.DrawGuards(rng), rng.Between(chosen.LootMinimum, chosen.LootMaximum));
            if (kind == PlaceKind.Village && !sites.Exists(site => content.Places[site.Place].Kind == PlaceKind.Village))
            {
                inside = inside with { Squads = [.. inside.Squads.Take(Math.Max(1, inside.Squads.Count * 3 / 5))] };
            }

            used.Add(chosen.Id);
            taken.AddRange(found);
            kept.UnionWith(found.SelectMany(GroundOf));
            castles.AddRange(kind == PlaceKind.Castle ? found.Select(point => (point, isEmpty)) : []);
            foreach (GridPoint point in found)
            {
                sites.Add(new MapSite($"{chosen.Id.Split(':')[1]}-{sites.Count + 1}", chosen.Id, chosen.Name, point.X, point.Y, inside.Loot, inside.Squads));
            }

            return true;

            IEnumerable<GridPoint> GroundOf(GridPoint at) => chosen.GroundAround.Select(away => world.Grid.Offset(at, away));

            // A town belongs to the people of the closest start, so the shortest way has to be theirs, too.
            bool IsRight(int owner, int tile) => Math.Abs(costs[owner][tile] - way) <= way / 10
                && (kind != PlaceKind.Town || world.Grid.ClosestTo(world.Grid.PointAt(tile), starts) == owner);
        }
    }

    /// <summary>
    /// One of these tiles that is free, on land that the place likes if there is some. Nobody settles in water who does not belong there,
    /// or right beside it if there is room elsewhere, see <see cref="IsDry"/>.
    /// </summary>
    /// <param name="isWanted">What else a tile needs. Null for nothing.</param>
    private static GridPoint? FindPlace(
        GameContent content, WorldMap world, IEnumerable<int> tiles, List<GridPoint> taken, HashSet<GridPoint> kept, PlaceDef place, Rng rng, Predicate<GridPoint>? isWanted = null)
    {
        List<int> candidates = [.. tiles.Where(tile => IsFree(world, tile, taken) && HasGround(world, tile, taken, kept, place) && isWanted?.Invoke(world.Grid.PointAt(tile)) != false)];
        List<int> liked = candidates.FindAll(tile => Suits(world, tile, place));
        List<int> choices = liked.Count > 0 || place.Kind == PlaceKind.Hamlet ? liked : candidates.FindAll(tile => !IsWater(world, tile));
        List<int> dry = choices.FindAll(tile => IsDry(content, world, tile, place));
        choices = dry.Count > 0 || place.Kind == PlaceKind.Hamlet ? dry : choices;
        return choices.Count == 0 ? null : world.Grid.PointAt(choices[rng.Next(choices.Count)]);
    }

    private static bool IsWater(WorldMap world, int tile) => world.TerrainAt(world.Grid.PointAt(tile)).Shape == LandShape.Water;

    /// <summary>Whether no water is right beside a tile, or the place likes some. The others are larger than their tile and would seem to stand in it.</summary>
    private static bool IsDry(GameContent content, WorldMap world, int tile, PlaceDef place)
    {
        foreach (int neighbour in world.Grid.NeighboursOf(tile))
        {
            if (IsWater(world, neighbour))
            {
                return (place.Terrains ?? []).Concat(place.Beside ?? []).Any(terrain => content.Terrains[terrain].Shape == LandShape.Water);
            }
        }

        return true;
    }

    private static bool IsFree(WorldMap world, int tile, List<GridPoint> taken) =>
        taken.TrueForAll(other => world.Grid.StepsBetween(other, world.Grid.PointAt(tile)) >= SiteSpacing);

    /// <summary>Whether nobody else keeps this tile, and all ground that the place needs is dry, level, without a road and nobody else's.</summary>
    /// <param name="kept">The ground of the places in <paramref name="taken"/>.</param>
    private static bool HasGround(WorldMap world, int tile, List<GridPoint> taken, HashSet<GridPoint> kept, PlaceDef place)
    {
        GridPoint at = world.Grid.PointAt(tile);
        return !kept.Contains(at) && place.GroundAround.Select(away => world.Grid.Offset(at, away)).All(other =>
            world.TerrainAt(other).Shape is not (LandShape.Water or LandShape.Peaks or LandShape.Road) && !kept.Contains(other) && !taken.Contains(other));
    }

    /// <summary>Whether a place belongs on such land.</summary>
    private static bool Suits(WorldMap world, int tile, PlaceDef place)
    {
        if (place.Terrains is { } terrains ? !terrains.Contains(world.TerrainAt(world.Grid.PointAt(tile)).Id) : IsWater(world, tile))
        {
            return false;
        }

        if (place.Beside is null)
        {
            return true;
        }

        foreach (int neighbour in world.Grid.NeighboursOf(tile))
        {
            if (place.Beside.Contains(world.TerrainAt(world.Grid.PointAt(neighbour)).Id))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Characters used for the base terrains in generated maps.</summary>
public static class MapLegend
{
    public const char Road = '=';
    public const char Grass = '.';
    public const char Forest = 'f';
    public const char Hills = 'h';
    public const char Marsh = 'w';
    public const char Shallows = 's';
    public const char Mountain = 'm';
    public const char Sea = '~';

    public static IReadOnlyDictionary<string, string> Default { get; } = new SortedDictionary<string, string>(StringComparer.Ordinal)
    {
        [Road.ToString()] = "base:road",
        [Grass.ToString()] = "base:grass",
        [Forest.ToString()] = "base:forest",
        [Hills.ToString()] = "base:hills",
        [Marsh.ToString()] = "base:marsh",
        [Shallows.ToString()] = "base:shallows",
        [Mountain.ToString()] = "base:mountain",
        [Sea.ToString()] = "base:sea",
    };
}
