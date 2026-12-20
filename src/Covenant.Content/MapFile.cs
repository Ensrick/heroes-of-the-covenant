using System.Text.Json;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content;

/// <summary>
/// A world as plain text. Random and hand-made maps use this same format, and nothing that reads it
/// can tell them apart.
/// </summary>
/// <param name="Legend">One character per terrain id.</param>
/// <param name="Rows">The terrain, one character per tile, top row first.</param>
public sealed record MapFile(
    int FormatVersion,
    string Id,
    string Name,
    IReadOnlyDictionary<string, string> Legend,
    IReadOnlyList<string> Rows,
    IReadOnlyList<MapStart> Starts,
    IReadOnlyList<MapSite> Sites)
{
    public const int CurrentVersion = 1;

    public static MapFile Load(string file, GameContent content)
    {
        List<string> problems = [];
        if (ContentLoader.Read<MapFile>(file, problems) is not { } map)
        {
            throw new ContentException(problems);
        }

        problems.AddRange(map.Check(content).Select(problem => $"{Path.GetFileName(file)}: {problem}"));
        return problems.Count == 0 ? map : throw new ContentException(problems);
    }

    public string ToJson() => JsonSerializer.Serialize(this, ContentJson.Options) + "\n";

    /// <summary>Everything that would stop this map from being playable. Empty when it is fine.</summary>
    public IReadOnlyList<string> Check(GameContent content)
    {
        if (FormatVersion != CurrentVersion)
        {
            return [$"format version {FormatVersion} is not supported, this game reads {CurrentVersion}."];
        }

        List<string> problems = [];
        if (Rows.Count is < 16 or > 256 || Rows[0].Length is < 16 or > 256)
        {
            return ["a map must be 16 to 256 tiles wide and high."];
        }

        for (int y = 0; y < Rows.Count; y++)
        {
            if (Rows[y].Length != Rows[0].Length)
            {
                problems.Add($"row {y} has {Rows[y].Length} tiles, the first row has {Rows[0].Length}.");
            }

            foreach (char tile in Rows[y].Distinct().Where(tile => !Legend.ContainsKey(tile.ToString())))
            {
                problems.Add($"row {y} uses '{tile}', which is not in the legend.");
            }
        }

        problems.AddRange(Legend.Values.Where(id => !content.Terrains.ContainsKey(id)).Select(id => $"unknown terrain '{id}'."));
        problems.AddRange(Starts.Where(start => !content.Faiths.ContainsKey(start.Faith)).Select(start => $"unknown faith '{start.Faith}'."));
        problems.AddRange(Starts.GroupBy(start => start.Faith).Where(group => group.Count() > 1).Select(group => $"faith '{group.Key}' starts twice."));
        problems.AddRange(Sites.GroupBy(site => site.Id).Where(group => group.Count() > 1).Select(group => $"site id '{group.Key}' is used twice."));
        IEnumerable<MapSquad> squads = Starts.SelectMany(start => start.Squads).Concat(Sites.SelectMany(site => site.Guards));
        foreach (MapSquad squad in squads)
        {
            if (!content.Units.TryGetValue(squad.Unit, out UnitDef? unit))
            {
                problems.Add($"unknown unit '{squad.Unit}'.");
            }
            else if (squad.Level < 1 || squad.Level > Combat.MaximumLevel(content.Rules, unit))
            {
                problems.Add($"'{squad.Unit}' cannot be level {squad.Level}.");
            }
        }

        if (Starts.Count < 2)
        {
            problems.Add("a map needs at least two starts.");
        }

        foreach (MapStart start in Starts.Where(start => start.Squads.Count is 0 || start.Squads.Count > content.Rules.ArmyMaximumSquads))
        {
            problems.Add($"'{start.Faith}' starts with {start.Squads.Count} squads, outside 1 to {content.Rules.ArmyMaximumSquads}.");
        }

        if (problems.Count == 0)
        {
            problems.AddRange(CheckPlaces(content));
        }

        return problems;
    }

    public WorldMap BuildWorld(GameContent content)
    {
        Torus grid = new(Rows[0].Length, Rows.Count);
        return new WorldMap(grid, [.. Rows.SelectMany(row => row).Select(tile => content.Terrains[Legend[tile.ToString()]])]);
    }

    /// <summary>Starts a new campaign on this map.</summary>
    /// <param name="humanFaith">Faith played by the human, or null to let the computer play everyone.</param>
    public Campaign StartCampaign(GameContent content, ulong seed, string? humanFaith)
    {
        CampaignState state = new()
        {
            Seed = seed,
            Players = [.. Starts.Select(start => new Player { Faith = start.Faith, IsHuman = start.Faith == humanFaith })],
            Armies = [],
            Sites = [],
        };
        for (int owner = 0; owner < Starts.Count; owner++)
        {
            MapStart start = Starts[owner];
            state.Armies.Add(new Army
            {
                Id = state.TakeId(),
                Owner = owner,
                Position = new GridPoint(start.X, start.Y),
                Squads = CreateSquads(content, state, start.Squads),
            });
        }

        foreach (MapSite site in Sites)
        {
            state.Sites.Add(new Site
            {
                Id = site.Id,
                Name = site.Name,
                Position = new GridPoint(site.X, site.Y),
                Loot = site.Loot,
                Guards = CreateSquads(content, state, site.Guards),
            });
        }

        Campaign campaign = new(content, BuildWorld(content), state);
        foreach (Army army in state.Armies)
        {
            army.Movement = campaign.FullMovement(army);
        }

        return campaign;
    }

    private static List<Squad> CreateSquads(GameContent content, CampaignState state, IReadOnlyList<MapSquad> squads) =>
        [.. squads.Select(squad => Squad.Fresh(content, state.TakeId(), squad.Unit, squad.Level))];

    /// <summary>Every start and site must be on its own dry tile and reachable from the first start.</summary>
    private IEnumerable<string> CheckPlaces(GameContent content)
    {
        WorldMap world = BuildWorld(content);
        List<(string Name, GridPoint Point)> places =
        [
            .. Starts.Select(start => ($"start of '{start.Faith}'", new GridPoint(start.X, start.Y))),
            .. Sites.Select(site => ($"site '{site.Id}'", new GridPoint(site.X, site.Y))),
        ];
        HashSet<GridPoint> taken = [];
        HashSet<GridPoint> reachable = world.ReachableFrom(world.Grid.Wrap(places[0].Point));
        foreach ((string name, GridPoint point) in places)
        {
            if (world.Grid.Wrap(point) != point)
            {
                yield return $"{name} is outside the map.";
            }
            else if (!taken.Add(point))
            {
                yield return $"{name} shares its tile with something else.";
            }
            else if (!reachable.Contains(point))
            {
                yield return $"{name} at {point} cannot be reached.";
            }
        }
    }
}

public sealed record MapStart(string Faith, int X, int Y, IReadOnlyList<MapSquad> Squads);

public sealed record MapSite(string Id, string Name, int X, int Y, int Loot, IReadOnlyList<MapSquad> Guards);

public sealed record MapSquad(string Unit, int Level = 1);
