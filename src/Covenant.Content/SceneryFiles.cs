using System.Text.Json;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content;

/// <summary>Pictures for places belong to the map alone. Neither the rules nor saves need to know about them.</summary>
public static class SceneryFiles
{
    private const int Largest = 4096;
    private const int MostParts = 16;
    private const float Finest = 1000;

    /// <summary>How close a terrain has to be to count for the picture of a place: two tiles, in any direction.</summary>
    private const int Close = 2 * Torus.DiagonalStep;

    /// <summary>
    /// The last usable picture of each place, for one culture or for all, and for one terrain or for all. The game can draw any place without one.
    /// </summary>
    public static IReadOnlyDictionary<(string Place, string? Culture, string? Terrain), SceneryDef> In(IReadOnlyList<string> packFolders) => Read(packFolders, []);

    /// <summary>
    /// The picture that fits a place best: one of the culture that has built it comes before one for everybody, and then one for a terrain before one
    /// for all of them. Null if there is none.
    /// </summary>
    /// <param name="terrains">The first of them with a picture counts. See <see cref="TerrainsAround"/>.</param>
    public static SceneryDef? For(
        this IReadOnlyDictionary<(string Place, string? Culture, string? Terrain), SceneryDef> pictures, string place, string? culture,
        IReadOnlyList<string> terrains)
    {
        return Of(culture) ?? (culture is null ? null : Of(null));

        SceneryDef? Of(string? builder) =>
            terrains.Select(terrain => pictures.GetValueOrDefault((place, builder, terrain))).FirstOrDefault(picture => picture is not null)
            ?? pictures.GetValueOrDefault((place, builder, null));
    }

    /// <summary>The terrain of a tile and then those close to it, the closest first.</summary>
    public static IReadOnlyList<string> TerrainsAround(Torus grid, GridPoint tile, Func<GridPoint, TerrainDef> terrainAt) =>
        [.. grid.TilesWithin(tile, Close).OrderBy(other => grid.Distance(tile, other)).Select(other => terrainAt(other).Id).Distinct()];

    /// <summary>Whether a picture still has the measures of its manifest when the game opens it.</summary>
    public static bool Fits(ReadOnlySpan<byte> file, int width, int height) => SheetFile.SizeOfPng(file) == (width, height);

    internal static void Check(
        IReadOnlyList<string> packFolders, IReadOnlyDictionary<string, PlaceDef> places, IReadOnlyDictionary<string, CultureDef> cultures,
        IReadOnlyDictionary<string, BuildingDef> buildings, IReadOnlyDictionary<string, TerrainDef> terrains, List<string> problems)
    {
        IReadOnlyCollection<SceneryDef> pictures = [.. Read(packFolders, problems).Values.Distinct()];
        problems.AddRange(pictures.Select(picture => picture.Place).Except(places.Keys).Select(place => $"scenery: unknown place '{place}'."));
        problems.AddRange(pictures.Select(picture => picture.Culture).OfType<string>().Except(cultures.Keys).Select(culture => $"scenery: unknown culture '{culture}'."));
        problems.AddRange(pictures.SelectMany(picture => picture.GrownBy ?? []).Except(buildings.Keys).Select(building => $"scenery: unknown building '{building}'."));
        problems.AddRange(pictures.SelectMany(picture => picture.Terrains ?? []).Except(terrains.Keys).Select(terrain => $"scenery: unknown terrain '{terrain}'."));
    }

    private static Dictionary<(string Place, string? Culture, string? Terrain), SceneryDef> Read(IReadOnlyList<string> packFolders, List<string> problems)
    {
        Dictionary<(string Place, string? Culture, string? Terrain), SceneryDef> pictures = [];
        foreach (string pack in packFolders)
        {
            string root = Path.Combine(pack, "scenery");
            if (!Directory.Exists(root))
            {
                continue;
            }

            string[] folders;
            try
            {
                folders = Directory.GetDirectories(root);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                problems.Add($"scenery: {error.Message}");
                continue;
            }

            HashSet<(string Place, string? Culture, string? Terrain)> seen = [];
            foreach (string folder in folders.Order(StringComparer.Ordinal))
            {
                string name = $"scenery/{Path.GetFileName(folder)}/manifest.json";
                try
                {
                    PackFiles files = new(folder);
                    if (files.Find("manifest.json", ".json") is not { } manifest)
                    {
                        continue;
                    }

                    SceneryDef picture = ContentLoader.Parse<SceneryDef>(manifest.Path, version: null);
                    string?[] terrains = picture.Terrains is null ? [null] : [.. picture.Terrains];
                    if (terrains.Count(terrain => seen.Add((picture.Place, picture.Culture, terrain))) < terrains.Length)
                    {
                        problems.Add($"{name}: '{picture.Place}' appears twice in this pack.");
                    }
                    else if (Resolve(name, picture, files, problems) is { } resolved)
                    {
                        foreach (string? terrain in terrains)
                        {
                            pictures[(picture.Place, picture.Culture, terrain)] = resolved;
                        }
                    }
                }
                catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
                {
                    problems.Add($"{name}: {error.Message}");
                }
            }
        }

        return pictures;
    }

    private static SceneryDef? Resolve(string name, SceneryDef picture, PackFiles files, List<string> problems)
    {
        int before = problems.Count;
        IReadOnlyList<SceneryPart> parts = picture.Parts ?? [];
        if (!ContentLoader.IsValidId(picture.Place))
        {
            problems.Add($"{name}: place must be an id like 'pack:name'.");
        }

        if (picture.Terrains is { Count: 0 })
        {
            problems.Add($"{name}: terrains must name at least one, or be left out.");
        }

        if (!Inside(picture.Pivot, picture.Canvas))
        {
            problems.Add($"{name}: canvas needs a width and height from 1 to {Largest} and a pivot inside it.");
        }
        else if (picture.WidthPixels is { } width)
        {
            problems.AddRange(ContentChecks.InRange(name, "widthPixels", width, 1, picture.Canvas[0]));
        }

        if (picture.Road is { } road && !Inside(road, picture.Canvas))
        {
            problems.Add($"{name}: road must be a point on the canvas.");
        }

        if (picture.PixelsPerMetre is { } fine && !(fine >= 1 && fine <= Finest))
        {
            problems.Add($"{name}: pixelsPerMetre must be from 1 to {Finest}.");
        }

        if (picture.Atlas is not { } atlas)
        {
            if (parts.Count > 0 || picture.Fps != 0)
            {
                problems.Add($"{name}: parts and fps need an atlas.");
            }
        }
        else if (!Inside(atlas.Pivot, atlas.Cell) || atlas.Columns < 1 || atlas.Rows < 1 || (long)atlas.Columns * atlas.Cell[0] > Largest || (long)atlas.Rows * atlas.Cell[1] > Largest
            || atlas.Frames < 2 || atlas.Frames > (long)atlas.Columns * atlas.Rows)
        {
            problems.Add($"{name}: the atlas needs at least two frames, room for all of them, a pivot inside each cell and at most {Largest} pixels each way.");
        }

        if (!picture.Tiers.ContainsKey(1) || picture.Tiers.Keys.Any(tier => tier is < 1 or > PlaceDef.HighestTier))
        {
            problems.Add($"{name}: tiers must include 1 and be from 1 to {PlaceDef.HighestTier}.");
        }

        if (picture.GrownBy is { } grownBy && (grownBy.Count >= PlaceDef.HighestTier || grownBy.Distinct(StringComparer.Ordinal).Count() < grownBy.Count))
        {
            problems.Add($"{name}: grownBy can name up to {PlaceDef.HighestTier - 1} different buildings.");
        }

        if (picture.Atlas is not null)
        {
            problems.AddRange(ContentChecks.InRange(name, "fps", picture.Fps, 1, 120));
            if (parts.Count > MostParts || !parts.Any(part => part.FromTier == 1))
            {
                problems.Add($"{name}: at least one part must move at tier 1 and there can be at most {MostParts} parts.");
            }
        }

        if (problems.Count > before)
        {
            return null;
        }

        // A whole number of turns between samples always shows the starting frame.
        int frames = picture.Atlas?.Frames ?? 0;
        long turnPerStep = (long)picture.Fps * frames;
        foreach ((int index, SceneryPart part) in parts.Index())
        {
            if (!picture.Tiers.ContainsKey(part.FromTier) || !Inside(part.Centre, picture.Canvas) || part.InitialCell < 0 || part.InitialCell >= frames
                || part.CellsPerSecond <= 0 || part.CellsPerSecond % turnPerStep == 0 || !(part.SizePixels > 0 && part.SizePixels <= Largest))
            {
                problems.Add($"{name}: parts[{index}] needs a tier, a centre on the canvas, a starting frame on the sheet, a positive size and a positive speed that changes the frame.");
            }
        }

        if (problems.Count > before)
        {
            return null;
        }

        SceneryAtlas? sheet = picture.Atlas is { } used ? used with { File = Picture(used.File, used.Columns * used.Cell[0], used.Rows * used.Cell[1]) } : null;
        Dictionary<int, string> tiers = picture.Tiers.ToDictionary(pair => pair.Key, pair => Picture(pair.Value, picture.Canvas[0], picture.Canvas[1]));
        return problems.Count == before ? picture with { Atlas = sheet, Tiers = tiers } : null;

        string Picture(string file, int width, int height)
        {
            if (string.IsNullOrEmpty(file) || file.Contains('/') || file.Contains('\\') || files.Find(file, ".png") is not { } found)
            {
                problems.Add($"{name}: '{file}' must be a .png file beside the manifest.");
                return string.Empty;
            }

            using FileStream stream = File.OpenRead(found.Path);
            Span<byte> start = stackalloc byte[SheetFile.Header];
            int read = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
            if (!Fits(start[..read], width, height))
            {
                problems.Add($"{name}: '{file}' must be a .png of {width} x {height} pixels.");
            }

            return found.Path;
        }
    }

    private static bool Inside(IReadOnlyList<float> point, IReadOnlyList<int> size) =>
        size is [> 0 and <= Largest, > 0 and <= Largest] && point is [>= 0, >= 0] && point[0] <= size[0] && point[1] <= size[1];
}
