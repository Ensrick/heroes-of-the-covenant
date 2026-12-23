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

    /// <summary>No change makes a map larger or smaller.</summary>
    private readonly Torus _grid = new(map.Rows[0].Length, map.Rows.Count);

    /// <summary>Whether the next change still belongs to the last step.</summary>
    private bool _isInStep;

    public MapFile Map { get; private set; } = map;

    public bool CanUndo => _earlier.Count > 0;

    public bool CanRedo => _undone.Count > 0;

    /// <summary>How many tiles wide and high a new map can be.</summary>
    public static IReadOnlyList<int> Sizes { get; } = [64, 96, 128, 192, 256];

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
        foreach (IGrouping<int, GridPoint> brush in _grid.TilesWithin(centre, reach).GroupBy(tile => tile.Y))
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

    /// <summary>Puts a place on a tile, with its usual guards and loot. Whatever was there goes, except for those who can start at such a place.</summary>
    public void PutPlace(GridPoint point, PlaceDef place)
    {
        string id = NewId(place.Id[(place.Id.IndexOf(':') + 1)..], [.. Map.Sites.Select(site => site.Id), .. Map.Events.Select(planned => planned.When.Holds)]);
        MapSite site = new(id, place.Id, place.Name, point.X, point.Y, place.UsualLoot, place.Guards);
        MapFile others = Without(point, start: place.Kind == PlaceKind.Lair);
        BeginStep();
        Change(others with { Sites = [.. others.Sites, site] });
    }

    /// <summary>
    /// Lets a people start on a tile. They start only once, so this moves them if they are on the map already. A town, a
    /// village or a temple on this tile will be theirs.
    /// </summary>
    public void PutStart(GridPoint point, FactionDef faction)
    {
        if (StartAt(point) is { } there && IsTheirs(there))
        {
            if (there.Faction.Grip != faction.Grip)
            {
                BeginStep();
                Change(Map with { Starts = [.. Map.Starts.Select(start => IsTheirs(start) ? Moved(start) : start)] });
            }

            return;
        }

        MapFile others = Without(point, place: SiteAt(point) is { } site && content.Places[site.Place].Kind == PlaceKind.Lair);
        BeginStep();

        // Those who move keep their number, because events speak of it.
        Change(others with
        {
            Starts = others.Starts.Any(IsTheirs)
                ? [.. others.Starts.Select(start => IsTheirs(start) ? Moved(start) : start)]
                : [.. others.Starts, new MapStart(faction, point.X, point.Y, content.StartingArmyOf(faction))],
        });

        // The same people can carry other things now.
        MapStart Moved(MapStart start) => start with { X = point.X, Y = point.Y, Faction = start.Faction with { Grip = faction.Grip } };

        // A start can still name the race that another one stands in for.
        bool IsTheirs(MapStart start) => content.AsPlayed(start.Faction).IsSamePeopleAs(content.AsPlayed(faction));
    }

    /// <summary>Something to plan, which happens when an army comes close to a tile. The map does not have it before it is <see cref="Set(MapEvent)">set</see>.</summary>
    public MapEvent NewEventAt(GridPoint point)
    {
        string id = NewId("event", [.. Map.Events.Select(planned => planned.Id), .. Map.Events.Select(planned => planned.When.After)]);
        return new MapEvent(id, "Event", point.X, point.Y, new EventCause(Within: 2), new EventEffect());
    }

    public MapEvent? EventAt(GridPoint point) => Map.Events.FirstOrDefault(planned => planned.Position == point);

    /// <summary>Changes the event that has the same id, or adds a new one. Nothing else may stand on its tile.</summary>
    public void Set(MapEvent planned)
    {
        bool isNew = Map.Events.All(other => other.Id != planned.Id);
        BeginStep();
        Change(Map with { Events = isNew ? [.. Map.Events, planned] : [.. Map.Events.Select(other => other.Id == planned.Id ? planned : other)] });
    }

    /// <summary>Whether nothing stands on a tile.</summary>
    public bool IsFree(GridPoint point) => SiteAt(point) is null && StartAt(point) is null && EventAt(point) is null;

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

    /// <summary>Takes away the start, the place or the event on a tile, if there is one. Whoever starts in a town goes before the town does.</summary>
    public void Clear(GridPoint point)
    {
        if (!IsFree(point))
        {
            BeginStep();
            Change(Without(point, place: StartAt(point) is null));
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

    /// <param name="start">Whether a start goes, too.</param>
    /// <param name="place">Whether a place goes, too.</param>
    private MapFile Without(GridPoint point, bool start = true, bool place = true)
    {
        MapStart? gone = start ? StartAt(point) : null;
        int number = Map.Starts.TakeWhile(other => other != gone).Count();
        return Map with
        {
            Starts = [.. Map.Starts.Where(other => other != gone)],
            Sites = [.. Map.Sites.Where(site => !place || new GridPoint(site.X, site.Y) != point)],
            Events = [.. Map.Events.Where(planned => planned.Position != point)
                .Select(planned => planned with { When = planned.When with { Player = Renumber(planned.When.Player), Fallen = Renumber(planned.When.Fallen) } })],
        };

        // Events speak of starts by their number. An event that loses its start waits for the maker to choose another one.
        int? Renumber(int? other) => other == number ? -1 : other > number ? other - 1 : other;
    }

    /// <summary>The first id with this name that nothing on the map has or speaks of.</summary>
    private static string NewId(string name, IReadOnlyCollection<string?> taken) =>
        Enumerable.Range(1, taken.Count + 1).Select(number => $"{name}-{number}").First(id => !taken.Contains(id));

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
