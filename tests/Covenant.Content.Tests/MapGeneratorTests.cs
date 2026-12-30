using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

public class MapGeneratorTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly MapSettings Settings = new(128, [Content.Factions["base:order"], Content.Factions["base:chaos"]]);

    [Fact]
    public void Every_seed_gives_a_valid_and_fair_map()
    {
        Parallel.For(0, 200, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            MapFile map = MapGenerator.Generate(Content, Settings, (ulong)seed);
            Assert.Empty(map.Check(Content));
            WorldMap world = map.BuildWorld(Content);
            List<int[]> costs = [.. map.Starts.Select(start => Pathfinder.CostsFrom(world, new GridPoint(start.X, start.Y)))];

            // Sites come in pairs, one for each start: the same guards and loot, at a similar distance. The capitals are first.
            Assert.Equal(map.Starts.Select(start => (start.X, start.Y)), map.Sites.Take(map.Starts.Count).Select(capital => (capital.X, capital.Y)));
            foreach (MapSite[] pair in map.Sites.Chunk(2).Skip(1))
            {
                Assert.Equal(pair[0].Place, pair[1].Place);
                Assert.Equal(pair[0].Loot, pair[1].Loot);
                Assert.Equal(pair[0].Guards, pair[1].Guards);
                int first = costs[0][world.Grid.IndexOf(new GridPoint(pair[0].X, pair[0].Y))];
                int second = costs[1][world.Grid.IndexOf(new GridPoint(pair[1].X, pair[1].Y))];
                Assert.InRange(first * 100 / second, 79, 126);
            }

            AssertEveryoneCanFreeATemple(map);

            // One village for each good.
            string[] kinds = [.. Content.Places.Values.Where(place => place.Kind == PlaceKind.Village).Select(place => place.Id).Order()];
            Assert.Equal(kinds.SelectMany(kind => Enumerable.Repeat(kind, map.Starts.Count)), map.Sites.Select(site => site.Place).Where(place => kinds.Contains(place)).Order());
        });
    }

    /// <summary>Whoever chooses a kind of land gets a fair world of it with nearly every seed, and can tell it from all others.</summary>
    [Fact]
    public void Every_landscape_gives_fair_worlds_that_look_like_it()
    {
        Dictionary<string, int[]> shares = [];
        foreach (LandscapeDef landscape in Content.Landscapes.Values)
        {
            MapFile[] worlds = [.. Enumerable.Range(0, 24).AsParallel().WithDegreeOfParallelism(4).Select(seed => MapGenerator.Generate(Content, Settings with { Landscape = landscape }, (ulong)seed))];
            Assert.All(worlds, world => Assert.Empty(world.Check(Content)));
            Assert.All(worlds, world => Assert.EndsWith($": {landscape.Name}", world.Name, StringComparison.Ordinal));
            shares[landscape.Id] = [.. "~hmfw.".Select(kind => worlds.Sum(world => world.Rows.Sum(row => row.Count(tile => tile == kind))) * 100 / (worlds.Length * 128 * 128))];
            Assert.InRange(shares[landscape.Id][0], landscape.Sea - 3, landscape.Sea + 1);
        }

        // At least one kind of ground takes up more than twice as much of the world, or five more tiles of a hundred than in any other.
        Assert.All(shares, one => Assert.All(shares.Where(other => other.Key != one.Key), other => Assert.True(
            one.Value.Zip(other.Value).Any(pair => Math.Abs(pair.First - pair.Second) >= 5), $"{one.Key} looks like {other.Key}: {string.Join(", ", one.Value)}")));
    }

    /// <summary>A river is water one tile wide. It costs more to cross than the land beside it, and no step leads through between two of its tiles.</summary>
    [Fact]
    public void Rivers_run_down_to_other_water_and_nobody_crosses_them_for_nothing()
    {
        Assert.True(Content.Terrains["base:shallows"].MoveCost > Content.Terrains["base:hills"].MoveCost);
        Torus grid = new(Settings.Size, Settings.Size);
        int[] rivers = [.. Enumerable.Range(0, 60).AsParallel().WithDegreeOfParallelism(4).Select(seed =>
        {
            MapFile map = MapGenerator.Generate(Content, Settings, (ulong)seed);
            bool IsWater(GridPoint at) => map.Rows[at.Y][at.X] is '~' or 's';
            HashSet<GridPoint> narrow = [.. Enumerable.Range(0, grid.Count).Select(grid.PointAt).Where(at => IsWater(at) && !IsInPond(at))];
            int found = 0;
            while (narrow.Count > 0)
            {
                // Along the edges only. A river that hangs together at a corner falls apart here.
                Queue<GridPoint> open = new([narrow.First()]);
                narrow.Remove(open.Peek());
                int length = 0;
                bool reachesOther = false;
                for (; open.TryDequeue(out GridPoint at); length++)
                {
                    foreach (GridPoint next in Torus.Directions.Where(way => way.X == 0 || way.Y == 0).Select(way => grid.Offset(at, way)))
                    {
                        reachesOther |= IsWater(next) && IsInPond(next);
                        if (narrow.Remove(next))
                        {
                            open.Enqueue(next);
                        }
                    }
                }

                found += length >= 10 && reachesOther ? 1 : 0;
            }

            return found;

            // Four tiles of water in a square are more than a river.
            bool IsInPond(GridPoint at) => new[] { (-1, -1), (0, -1), (-1, 0), (0, 0) }.Any(corner =>
                new[] { (0, 0), (1, 0), (0, 1), (1, 1) }.All(part => IsWater(grid.Offset(at, new GridPoint(corner.Item1 + part.Item1, corner.Item2 + part.Item2)))));
        })];
        Assert.True(rivers.Count(count => count >= 2) >= 54, $"rivers in every world: {string.Join(' ', rivers)}");
    }

    /// <summary>In some worlds two rivals are neighbours, and in others they need much longer to meet.</summary>
    [Fact]
    public void Two_players_do_not_always_begin_equally_far_apart()
    {
        Torus grid = new(128, 128);
        int[] distances = [.. Enumerable.Range(0, 60).AsParallel().WithDegreeOfParallelism(4).Select(seed => MapGenerator.Generate(Content, Settings, (ulong)seed))
            .Select(map => grid.Distance(new GridPoint(map.Starts[0].X, map.Starts[0].Y), new GridPoint(map.Starts[1].X, map.Starts[1].Y)) / Torus.StraightStep).Order()];
        Assert.True(distances[^6] >= distances[5] * 13 / 10, $"from {distances[5]} to {distances[^6]} tiles");
        Assert.True(distances[0] > 40, $"nobody begins in the arms of a rival, {distances[0]} tiles away");
    }

    /// <summary>There is something to find everywhere, but not everything is dangerous from the beginning.</summary>
    [Theory]
    [InlineData(128, 11)]
    [InlineData(192, 24)]
    public void The_whole_land_has_lairs_and_some_are_empty_at_first(int size, int least)
    {
        Parallel.For(0, 30, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            MapFile map = MapGenerator.Generate(Content, Settings with { Size = size }, (ulong)seed);
            MapSite[] lairs = [.. map.Sites.Where(site => Content.Places[site.Place].Kind == PlaceKind.Lair)];
            Assert.InRange(lairs.Length / map.Starts.Count, least, 4 * least);
            Assert.InRange(lairs.Count(lair => lair.Guards.Count == 0) * 100 / lairs.Length, 10, 50);
            Assert.All(lairs, lair => Assert.Equal(lair.Guards.Count > 0, lair.Loot > 0));
        });
    }

    /// <summary>A lair that no world ever has would be work for nothing, and so would guards whom nobody meets.</summary>
    [Fact]
    public void Random_worlds_have_every_lair_and_other_guards_every_time()
    {
        // The rarest group holds a village in eight of 100 worlds, and only a third of the worlds have a mine. So it takes many of them.
        MapFile[] worlds = [.. Enumerable.Range(0, 150).AsParallel().WithDegreeOfParallelism(4).Select(seed => MapGenerator.Generate(Content, Settings with { Size = MapSettings.SizeFor(2) }, (ulong)seed))];
        Assert.Empty(LairChecks.OfWorlds(Content, worlds));
        Assert.All(Content.Places.Values.Where(place => place.OtherGuards is not null), place =>
        {
            // The village closest to a start is held by the first of a group, so there are more ways to hold one than the content lists.
            string[] all = [.. LairChecks.GroupsOf(place).Select(TitleOf)];
            string[] there = [.. worlds.SelectMany(world => world.Sites).Where(site => site.Place == place.Id && site.Guards.Count > 0).Select(site => TitleOf(site.Guards)).Distinct()];
            Assert.Subset(there.ToHashSet(StringComparer.Ordinal), all.ToHashSet(StringComparer.Ordinal));
            Assert.Equal(place.Kind == PlaceKind.Village ? 2 * all.Length : all.Length, there.Length);
        });

        static string TitleOf(IReadOnlyList<SquadSpec> guards) => string.Join(", ", guards.Select(guard => guard.Unit).Order(StringComparer.Ordinal));
    }

    /// <summary>A farm that can grow keeps its fields from the beginning, and there are as many farms as without them.</summary>
    [Fact]
    public void Nobody_else_stands_on_the_ground_of_a_place_and_nothing_grows_there()
    {
        PlaceDef farm = Content.Places["base:fields"] with { Ground = [[-3, 1, 2], [-2, -1, 3], [-1, -3, 3], [0, -3, 3], [1, -3, 3], [2, -3, 1]] };
        GameContent large = Content with { Places = Content.Places.ToDictionary(place => place.Key, place => place.Key == farm.Id ? farm : place.Value).ToFrozenDictionary() };
        MapFile[] maps = [.. Enumerable.Range(0, 60).AsParallel().WithDegreeOfParallelism(4).Select(seed => MapGenerator.Generate(large, Settings, (ulong)seed))];
        Assert.Equal(33, farm.GroundAround.Count());
        Assert.All(maps, map =>
        {
            Assert.Empty(map.Check(large));
            WorldMap world = map.BuildWorld(large);
            GridPoint[] ground = [.. map.Sites.Where(site => site.Place == farm.Id).SelectMany(site => farm.GroundAround.Select(away => world.Grid.Offset(new GridPoint(site.X, site.Y), away)))];
            Assert.Equal(ground.Length, ground.Distinct().Count());
            Assert.All(ground, tile => Assert.Equal("base:grass", world.TerrainAt(tile).Id));
            Assert.All(map.Sites.Where(site => site.Place != farm.Id), site => Assert.DoesNotContain(new GridPoint(site.X, site.Y), ground));
        });

        int before = Enumerable.Range(0, 60).AsParallel().WithDegreeOfParallelism(4).Sum(seed => Farms(MapGenerator.Generate(Content, Settings, (ulong)seed)));
        int now = maps.Sum(Farms);
        Assert.True(now * 10 >= before * 9, $"{now} farms instead of {before}");

        int Farms(MapFile map) => map.Sites.Count(site => site.Place == farm.Id);
    }

    /// <summary>The picture of a walled town has one gate, so every road has to come to that side.</summary>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(-3, 0)]
    public void Roads_reach_a_start_by_its_gate_and_nowhere_else(int across, int down)
    {
        PlaceDef capital = Content.Places["base:capital"] with { Gate = [across, down] };
        GameContent gated = Content with { Places = Content.Places.ToDictionary(place => place.Key, place => place.Key == capital.Id ? capital : place.Value).ToFrozenDictionary() };
        int reach = Math.Max(Math.Abs(across), Math.Abs(down));
        GridPoint[] way = [.. Enumerable.Range(1, reach).Select(step => new GridPoint(across * step / reach, down * step / reach))];
        Assert.All(Enumerable.Range(0, 24).AsParallel().WithDegreeOfParallelism(4).Select(seed => MapGenerator.Generate(gated, Settings, (ulong)seed)), map =>
        {
            Assert.Empty(map.Check(gated));
            Torus grid = new(map.Rows[0].Length, map.Rows.Count);
            Assert.All(map.Starts, start =>
            {
                GridPoint[] roads = [.. Enumerable.Range(0, grid.Count).Select(grid.PointAt).Where(at => map.Rows[at.Y][at.X] == MapLegend.Road)
                    .Select(at => grid.Delta(new GridPoint(start.X, start.Y), at)).Where(away => away != default && Math.Max(Math.Abs(away.X), Math.Abs(away.Y)) <= reach)];
                Assert.Equal(way.Order(Comparer<GridPoint>.Create((a, b) => (a.X, a.Y).CompareTo((b.X, b.Y)))), roads.Order(Comparer<GridPoint>.Create((a, b) => (a.X, a.Y).CompareTo((b.X, b.Y)))));
            });
        });
    }

    /// <summary>In deep woods the only hamlet can lie far from the starts, and a pack can have none. A first army still finds somebody whom it can beat.</summary>
    [Fact]
    public void Where_no_hamlet_is_close_every_start_has_a_third_weak_lair()
    {
        GameContent without = Content with { Places = Content.Places.Where(place => place.Value.Kind != PlaceKind.Hamlet).ToFrozenDictionary() };
        MapFile woods = MapGenerator.Generate(Content, new MapSettings(MapSettings.SizeFor(players: 4), Factions.ForGame(Content, 4, seed: 395)), seed: 395);
        MapFile[] worlds = [.. LairChecks.Worlds(without, 6), woods];
        Assert.Empty(LairChecks.OfStarts(LairChecks.StartsOf(Content, worlds)));
        Assert.All(worlds, world => Assert.InRange(
            world.Sites.Count(site => Content.Places[site.Place] is { Kind: PlaceKind.Lair, Tier: 1 } && site.Guards.Count > 0), 3 * world.Starts.Count, int.MaxValue));
    }

    /// <summary>Everyone has as much room as in a duel, and finds the same things.</summary>
    [Theory]
    [InlineData(3, 224)]
    [InlineData(5, 288)]
    [InlineData(8, 384)]
    public void There_are_fair_worlds_for_any_number_of_players(int players, int size)
    {
        Assert.Equal(size, MapSettings.SizeFor(players));
        Parallel.For(0, 20, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            MapFile map = MapGenerator.Generate(Content, new MapSettings(size, Factions.ForGame(Content, players, (ulong)seed)), (ulong)seed);
            Assert.Empty(map.Check(Content));
            Assert.Equal(players, map.Starts.Count);
            Assert.All(map.Sites.Chunk(players), sites => Assert.Single(sites.Select(site => (site.Place, site.Loot, site.Guards.Count)).Distinct()));
            AssertEveryoneCanFreeATemple(map);

            // Nobody finds a town of other people where theirs should be.
            IEnumerable<string> homes = map.StartCampaign(Content, seed: 1, humanStart: null).State.Sites.Where(site => Content.Places[site.Place].Kind == PlaceKind.Town).Select(site => site.People?.Name).OfType<string>();
            Assert.All(homes.CountBy(name => name), towns => Assert.Equal(2, towns.Value));

            Torus grid = new(size, size);
            GridPoint[] starts = [.. map.Starts.Select(start => new GridPoint(start.X, start.Y))];
            Assert.All(starts.Index(), start => Assert.All(starts.Take(start.Index), other => Assert.True(grid.Distance(start.Item, other) > 50 * Torus.StraightStep)));
        });
    }

    /// <summary>The editor offers a random world in every size.</summary>
    [Fact]
    public void Every_size_of_a_new_map_can_be_generated()
    {
        Parallel.ForEach(
            MapEditor.Sizes.SelectMany(size => Enumerable.Range(0, 20).Select(seed => (size, seed))),
            new ParallelOptions { MaxDegreeOfParallelism = 4 },
            world =>
            {
                MapFile map = MapGenerator.Generate(Content, Settings with { Size = world.size }, (ulong)world.seed);
                Assert.Empty(map.Check(Content));
                AssertEveryoneCanFreeATemple(map);
            });
    }

    [Fact]
    public void Every_game_starts_in_a_capital_and_close_to_a_temple_that_can_be_freed_at_once()
    {
        foreach (MapFile map in MapFile.LoadAll(Content, Folders.BaseContent).Append(MapGenerator.Generate(Content, Settings, 1)))
        {
            AssertEveryoneCanFreeATemple(map);
            Campaign campaign = map.StartCampaign(Content, 1, humanStart: null);
            for (int player = 0; player < map.Starts.Count; player++)
            {
                Site capital = Assert.Single(campaign.State.Sites, site => site.Owner == player);
                Assert.Equal((campaign.ArmyOfLord(player)!.Position, PlaceKind.Town), (capital.Position, campaign.PlaceOf(capital).Kind));
                Assert.Equal(campaign.PlaceOf(capital).Garrison.Count, capital.Guards.Count);
                Assert.Contains(campaign.State.Sites, site => campaign.PlaceOf(site) is { Kind: PlaceKind.Town, Ceiling: > 0 } town && town.Ceiling < campaign.PlaceOf(capital).Ceiling);
            }
        }
    }

    /// <summary>A march of one turn away, and held by so few that even the computer dares it.</summary>
    private static void AssertEveryoneCanFreeATemple(MapFile map)
    {
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: null);
        foreach (Army army in campaign.State.Armies)
        {
            int[] costs = Pathfinder.CostsFrom(campaign.Map, army.Position);
            Site temple = campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Temple).MinBy(site => costs[campaign.Map.Grid.IndexOf(site.Position)])!;
            Assert.InRange(costs[campaign.Map.Grid.IndexOf(temple.Position)], 1, campaign.FullMovement(army.Squads));
            Assert.True(campaign.StrengthOf(army.Squads) * 10_000L >= campaign.StrengthOf(temple.Guards) * (long)Content.Rules.Opponent.SiteOdds);
        }
    }

    /// <summary>Drawings are larger than a tile, so a farm at a shore seems to stand in the water.</summary>
    [Fact]
    public void Only_those_who_belong_there_settle_in_water_or_at_a_shore()
    {
        int dry = 0;
        int atShore = 0;
        foreach (LandscapeDef landscape in Content.Landscapes.Values)
        {
            foreach (MapFile map in Enumerable.Range(0, 12).AsParallel().WithDegreeOfParallelism(4).Select(seed => MapGenerator.Generate(Content, Settings with { Landscape = landscape }, (ulong)seed)))
            {
                WorldMap world = map.BuildWorld(Content);
                foreach (MapSite site in map.Sites.Where(site => !LikesWater(Content.Places[site.Place])))
                {
                    GridPoint point = new(site.X, site.Y);
                    Assert.False(IsWater(world, point), $"{map.Name}: {site.Id} stands in water");
                    bool isAtShore = Torus.Directions.Any(direction => IsWater(world, world.Grid.Offset(point, direction)));
                    Assert.False(isAtShore && Content.Places[site.Place].Kind == PlaceKind.Hamlet, $"{map.Name}: {site.Id} lies at a shore");
                    dry++;
                    atShore += isAtShore ? 1 : 0;
                }
            }
        }

        // Now and then there is no other room as far from the start as from that of the others.
        Assert.InRange(atShore, 0, dry / 50);

        static bool LikesWater(PlaceDef place) => (place.Terrains ?? []).Concat(place.Beside ?? []).Any(terrain => Content.Terrains[terrain].Shape == LandShape.Water);

        static bool IsWater(WorldMap world, GridPoint point) => world.TerrainAt(point).Shape == LandShape.Water;
    }

    /// <summary>CI compares this on Windows and Linux. Replace the number when a change to the generator, the places or to map files is intended.</summary>
    [Fact]
    public void A_seed_gives_the_same_map_on_every_machine()
    {
        StateHash hash = new();
        hash.Add(MapGenerator.Generate(Content, Settings, 42).ToJson());
        Assert.Equal(13365786733799886617UL, hash.Value);
    }

    [Fact]
    public void Sea_and_land_continue_across_the_seams()
    {
        // Neighbours across a seam must differ no more often than neighbours elsewhere.
        int seam = 0;
        int inside = 0;
        for (ulong seed = 0; seed < 20; seed++)
        {
            MapFile map = MapGenerator.Generate(Content, Settings, seed);
            seam += map.Rows.Count(row => (row[0] == MapLegend.Sea) != (row[^1] == MapLegend.Sea));
            inside += map.Rows.Count(row => (row[63] == MapLegend.Sea) != (row[64] == MapLegend.Sea));
        }

        Assert.InRange(seam, 0, (inside * 2) + 20);
    }

    [Fact]
    public void No_pond_and_no_island_is_a_single_tile()
    {
        Parallel.For(0, 30, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            WorldMap world = MapGenerator.Generate(Content, Settings, (ulong)seed).BuildWorld(Content);
            Assert.DoesNotContain(Enumerable.Range(0, world.Grid.Count).Select(world.Grid.PointAt), point =>
                Torus.Directions.Where(direction => direction.X == 0 || direction.Y == 0).All(direction => IsWater(world.Grid.Offset(point, direction)) != IsWater(point)));

            bool IsWater(GridPoint point) => world.TerrainAt(point).Shape == LandShape.Water;
        });
    }

    [Fact]
    public void Impossible_wishes_are_refused()
    {
        Assert.Throws<ArgumentException>(() => MapGenerator.Generate(Content, Settings with { Size = 100 }, 1));
        Assert.Throws<ContentException>(() => MapGenerator.Generate(Content, Settings with { Factions = [Settings.Factions[0]] }, 1));
    }

    /// <summary>A pack may close or drop any terrain. The answer is a world or a reason, never a crash.</summary>
    [Fact]
    public void Changed_terrains_give_a_world_or_a_reason()
    {
        foreach (string id in MapLegend.Default.Values)
        {
            GameContent dropped = With(Content.Terrains.Values.Where(terrain => terrain.Id != id));
            Assert.Contains(id, Assert.Throws<ContentException>(() => MapGenerator.Generate(dropped, Settings, 1)).Message, StringComparison.Ordinal);

            GameContent closed = With(Content.Terrains.Values.Select(terrain => terrain.Id == id ? terrain with { MoveCost = 0 } : terrain));
            try
            {
                Assert.Empty(MapGenerator.Generate(closed, Settings, 1).Check(closed));
            }
            catch (InvalidOperationException error)
            {
                Assert.Contains("No fair map was found", error.Message, StringComparison.Ordinal);
            }
        }

        static GameContent With(IEnumerable<TerrainDef> terrains) =>
            Content with { Terrains = terrains.ToFrozenDictionary(terrain => terrain.Id) };
    }
}
