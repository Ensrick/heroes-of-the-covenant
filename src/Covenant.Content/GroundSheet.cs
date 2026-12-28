using System.Text.Json;
using Covenant.Core.World;

namespace Covenant.Content;

/// <summary>An optional atlas of dry surfaces. Each faith names its usual ground, secondary ground and occasional patches.</summary>
public sealed record GroundSheet(int Columns, int Rows, int Padding, string[] Materials, Dictionary<string, string[]> Climates)
{
    public const string Name = "ground.json";
    public const string Picture = "ground.png";

    public static (GroundSheet Sheet, byte[] Image)? Read(string folder)
    {
        string path = Path.Combine(folder, Name);
        if (!File.Exists(path))
        {
            return null;
        }

        GroundSheet sheet = JsonSerializer.Deserialize<GroundSheet>(File.ReadAllBytes(path), ContentJson.Options)
            ?? throw new JsonException("Missing ground sheet.");
        byte[] image = File.ReadAllBytes(Path.Combine(folder, Picture));
        if (sheet.ProblemOf(image) is { } problem)
        {
            throw new InvalidDataException(problem);
        }

        return (sheet, image);
    }

    public string? ProblemOf(ReadOnlySpan<byte> image)
    {
        if (Materials.Length is < 1 or > 32 || Columns < 1 || Rows < 1 || (long)Columns * Rows != Materials.Length
            || Materials.Any(string.IsNullOrWhiteSpace) || Materials.Distinct(StringComparer.Ordinal).Count() != Materials.Length)
        {
            return "Give each cell a different name, up to 32 cells.";
        }

        if (TitleFile.ProblemOf(image) is { } problem)
        {
            return $"{Picture} {problem}";
        }

        var size = SheetFile.SizeOfPng(image)!.Value;
        if (Padding < 0 || Math.Min(size.Width / Columns, size.Height / Rows) - (2L * Padding) < 8)
        {
            return "Leave at least eight pixels per side inside the padding.";
        }

        foreach ((string faith, string[] names) in Climates)
        {
            if (string.IsNullOrWhiteSpace(faith) || names is not { Length: 3 } || names.Any(name => !Materials.Contains(name, StringComparer.Ordinal)))
            {
                return $"Give '{faith}' three surfaces from the atlas.";
            }
        }

        return null;
    }
}

/// <summary>Paint follows the original starts, even after a town falls. This never draws from the campaign's random stream.</summary>
public sealed class GroundPattern
{
    private readonly Torus _grid;
    private readonly GridPoint[] _homes;
    private readonly int[][] _surfaces;
    private readonly int[] _cache;
    private readonly double _phase;

    public GroundPattern(GroundSheet sheet, MapFile map, Torus grid)
    {
        _grid = grid;
        _homes = [.. map.Starts.Select(start => new GridPoint(start.X, start.Y))];
        _surfaces = [.. map.Starts.Select(start => sheet.Climates.TryGetValue(start.Faction.Faith, out string[]? names)
            ? names.Select(name => Array.IndexOf(sheet.Materials, name)).ToArray() : Array.Empty<int>())];
        _cache = new int[grid.Count];
        Array.Fill(_cache, -2);
        uint hash = 2166136261;
        foreach (char letter in map.Id)
        {
            hash = unchecked((hash ^ letter) * 16777619);
        }

        _phase = (hash % 65521) * (Math.Tau / 65521);
    }

    /// <summary>Row-major atlas index, or -1 for the ordinary untextured ground.</summary>
    public int At(int x, int y)
    {
        GridPoint tile = _grid.Wrap(x, y);
        ref int entry = ref _cache[_grid.IndexOf(tile)];
        if (entry == -2)
        {
            int home = _grid.ClosestTo(tile, _homes);
            entry = home < 0 || _surfaces[home].Length == 0 ? -1 : _surfaces[home][Band(tile, _homes[home])];
        }

        return entry;
    }

    private int Band(GridPoint tile, GridPoint home)
    {
        if (_grid.StepsBetween(tile, home) <= 3)
        {
            return 0;
        }

        // Whole periods fit across both seams, even on a rectangular hand-made map.
        double x = Math.Tau * tile.X / _grid.Width;
        double y = Math.Tau * tile.Y / _grid.Height;
        double u = (x * Math.Max(1, _grid.Width / 24)) + _phase;
        double v = (y * Math.Max(1, _grid.Height / 20)) - (3 * _phase);
        double wave = Math.Sin(u + Math.Sin(v + x)) + Math.Cos(v + Math.Cos(u - y))
            + (0.48 * Math.Sin((2 * u) + v + y)) + (0.28 * Math.Cos((3 * v) - (2 * u) + x));
        return wave > 1.1 ? 2 : wave < -0.72 ? 1 : 0;
    }
}
