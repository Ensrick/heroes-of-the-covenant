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

    /// <summary>How many tiles wide and high a new map can be.</summary>
    public static IReadOnlyList<int> Sizes { get; } = [32, 48, 64, 96, 128];

    /// <summary>Open grass and nothing else.</summary>
    public static MapFile Blank(string name, int size) =>
        new MapFile(MapFile.CurrentVersion, string.Empty, name, MapLegend.Default, [.. Enumerable.Repeat(new string(MapLegend.Grass, size), size)], [], []).WithName(name);

    /// <summary>Everything that is painted from now on is undone together.</summary>
    public void BeginStep() => _isInStep = false;

    /// <param name="reach">How far the brush goes around the tile, as <see cref="Torus.Distance"/> measures it. 0 paints one tile.</param>
    public void Paint(GridPoint centre, int reach, string terrain)
    {
        (IReadOnlyDictionary<string, string> legend, char sign) = SignFor(terrain);
        string[] rows = [.. Map.Rows];
        foreach (IGrouping<int, GridPoint> brush in Grid.TilesWithin(centre, reach).GroupBy(tile => tile.Y))
        {
            char[] row = rows[brush.Key].ToCharArray();
            foreach (GridPoint tile in brush)
            {
                row[tile.X] = sign;
            }

            rows[brush.Key] = new string(row);
        }

        if (!rows.SequenceEqual(Map.Rows))
        {
            Change(Map with { Legend = legend, Rows = rows });
        }
    }

    /// <summary>Puts a place on a tile, with its usual guards and loot. Whatever was there goes.</summary>
    public void PutPlace(GridPoint point, PlaceDef place)
    {
        string name = place.Id[(place.Id.IndexOf(':') + 1)..];
        int number = Enumerable.Range(1, Map.Sites.Count + 1).First(number => Map.Sites.All(site => site.Id != $"{name}-{number}"));
        MapSite site = new($"{name}-{number}", place.Id, place.Name, point.X, point.Y, place.UsualLoot, place.Guards);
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

    public MapSite? SiteAt(GridPoint point) => Map.Sites.FirstOrDefault(site => new GridPoint(site.X, site.Y) == point);

    public MapStart? StartAt(GridPoint point) => Map.Starts.FirstOrDefault(start => new GridPoint(start.X, start.Y) == point);

    /// <summary>Changes the place that has the same id.</summary>
    public void Set(MapSite site)
    {
        BeginStep();
        Change(Map with { Sites = [.. Map.Sites.Select(other => other.Id == site.Id ? site : other)] });
    }

    /// <summary>Changes the start on the same tile.</summary>
    public void Set(MapStart start)
    {
        BeginStep();
        Change(Map with { Starts = [.. Map.Starts.Select(other => (other.X, other.Y) == (start.X, start.Y) ? start : other)] });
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
    public void Rename(string name) => Map = Map.WithName(name);

    public void Undo() => Go(_earlier, _undone);

    public void Redo() => Go(_undone, _earlier);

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
        if (Map.Legend.FirstOrDefault(entry => entry.Value == terrain && entry.Key.Length == 1).Key is { } known)
        {
            return (Map.Legend, known[0]);
        }

        char sign = Signs.First(sign => !Map.Legend.ContainsKey(sign.ToString()));
        return (new SortedDictionary<string, string>(Map.Legend.ToDictionary(), StringComparer.Ordinal) { [sign.ToString()] = terrain }, sign);
    }
}
