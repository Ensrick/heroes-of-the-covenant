using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content;

/// <summary>
/// A map while somebody works on it. Every step makes a new map, so undoing is going back to an earlier one. The map can be
/// unfinished at any time, and <see cref="MapFile.Check"/> tells what it still needs.
/// </summary>
public sealed class MapEditor(GameContent content, MapFile map)
{
    private const string Signs = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    private readonly Stack<MapFile> _earlier = new();
    private readonly Stack<MapFile> _undone = new();

    /// <summary>Whether the next change still belongs to the last step.</summary>
    private bool _isInStep;

    public MapFile Map { get; private set; } = map;

    public bool CanUndo => _earlier.Count > 0;

    public bool CanRedo => _undone.Count > 0;

    private Torus Grid => new(Map.Rows[0].Length, Map.Rows.Count);

    /// <summary>Open grass and nothing else.</summary>
    public static MapFile Blank(string name, int size) => new(
        MapFile.CurrentVersion, IdOf(name), name, MapLegend.Default, [.. Enumerable.Repeat(new string(MapLegend.Grass, size), size)], [], []);

    /// <summary>Everything that is painted from now on is undone together.</summary>
    public void BeginStep() => _isInStep = false;

    /// <param name="reach">How far the brush goes around the tile, as <see cref="Torus.Distance"/> measures it. 0 paints one tile.</param>
    public void Paint(GridPoint centre, int reach, string terrain)
    {
        (IReadOnlyDictionary<string, string> legend, char sign) = SignFor(terrain);
        char[][] rows = [.. Map.Rows.Select(row => row.ToCharArray())];
        bool isNew = false;
        foreach (GridPoint tile in Grid.TilesWithin(centre, reach))
        {
            isNew |= rows[tile.Y][tile.X] != sign;
            rows[tile.Y][tile.X] = sign;
        }

        if (isNew)
        {
            Change(Map with { Legend = legend, Rows = [.. rows.Select(row => new string(row))] });
        }
    }

    /// <summary>Puts a place on a tile, with its usual guards and the middle of its usual loot. Whatever was there goes.</summary>
    public void PutPlace(GridPoint point, PlaceDef place)
    {
        string name = place.Id[(place.Id.IndexOf(':') + 1)..];
        int number = Enumerable.Range(1, Map.Sites.Count + 1).First(number => Map.Sites.All(site => site.Id != $"{name}-{number}"));
        MapSite site = new($"{name}-{number}", place.Id, place.Name, point.X, point.Y, (place.LootMinimum + place.LootMaximum) / 2, place.Guards);
        MapFile others = Without(point);
        BeginStep();
        Change(others with { Sites = [.. others.Sites, site] });
    }

    /// <summary>Lets a people start on a tile. They start only once, so this moves them if they are on the map already.</summary>
    public void PutStart(GridPoint point, FactionDef faction)
    {
        IReadOnlyList<SquadSpec> squads = Map.Starts.FirstOrDefault(IsTheirs)?.Squads ?? content.StartingArmyOf(faction);
        MapFile others = Without(point);
        BeginStep();
        Change(others with { Starts = [.. others.Starts.Where(start => !IsTheirs(start)), new MapStart(faction, point.X, point.Y, squads)] });

        bool IsTheirs(MapStart start) => start.Faction.IsSamePeopleAs(faction);
    }

    /// <summary>Takes away the place or the start on a tile, if there is one.</summary>
    public void Clear(GridPoint point)
    {
        MapFile others = Without(point);
        if (others.Sites.Count + others.Starts.Count < Map.Sites.Count + Map.Starts.Count)
        {
            BeginStep();
            Change(others);
        }
    }

    /// <summary>The name is not a step. Undoing never changes it back.</summary>
    public void Rename(string name) => Map = Map with { Id = IdOf(name), Name = name };

    public void Undo() => Go(_earlier, _undone);

    public void Redo() => Go(_undone, _earlier);

    /// <summary>The id of a map that a player makes. Two names can have the same one, and then they are the same map.</summary>
    private static string IdOf(string name)
    {
        string letters = string.Concat(name.ToLowerInvariant().Select(letter => char.IsAsciiLetterOrDigit(letter) ? letter : ' '));
        string id = string.Join('-', letters.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return $"own:{(id.Length > 0 ? id : "map")}";
    }

    private void Go(Stack<MapFile> from, Stack<MapFile> to)
    {
        if (from.TryPop(out MapFile? map))
        {
            to.Push(Map);
            Map = map with { Id = Map.Id, Name = Map.Name };
            BeginStep();
        }
    }

    private void Change(MapFile next)
    {
        if (!_isInStep)
        {
            _earlier.Push(Map);
            _isInStep = true;
        }

        Map = next;
        _undone.Clear();
    }

    private MapFile Without(GridPoint point) => Map with
    {
        Starts = [.. Map.Starts.Where(start => new GridPoint(start.X, start.Y) != point)],
        Sites = [.. Map.Sites.Where(site => new GridPoint(site.X, site.Y) != point)],
    };

    /// <summary>The character that stands for a terrain. A map gets a new one for a terrain that it does not have yet.</summary>
    private (IReadOnlyDictionary<string, string> Legend, char Sign) SignFor(string terrain)
    {
        if (Map.Legend.FirstOrDefault(entry => entry.Value == terrain).Key is { } known)
        {
            return (Map.Legend, known[0]);
        }

        char sign = Signs.First(sign => !Map.Legend.ContainsKey(sign.ToString()));
        return (new SortedDictionary<string, string>(Map.Legend.ToDictionary(), StringComparer.Ordinal) { [sign.ToString()] = terrain }, sign);
    }
}
