using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// Finds mistakes in the colours that a culture names for the land around its homes, and colours with which nobody could read the map
/// any more. Everything about brightness still holds where the land of one home goes over into that of another one or into the usual
/// land, because a mixture of two colours lies between them. That is why a road always has to be brighter than the ground and a wood
/// always darker: if one people had it the other way round, there would be a strip in between where nobody sees either.
/// </summary>
internal static class LandChecks
{
    /// <summary>From 0 to 255. White signs, black lines and the colours of players have to show on all of it.</summary>
    private const int Darkest = 40;
    private const int Brightest = 180;
    private const int BrightestRoad = 210;

    /// <summary>How much brighter a road is than any ground beside it.</summary>
    private const int RoadOverGround = 20;

    /// <summary>How much darker a wood is than open ground.</summary>
    private const int WoodUnderGround = 24;

    /// <summary>How much brighter water is through which somebody can wade.</summary>
    private const int FordOverDeep = 40;

    /// <summary>Two colours that are less than this apart look like the same land. Red, green and blue count from 0 to 255.</summary>
    private const int LeastDistance = 30;

    /// <param name="land">Colours by the ids of terrains, or null for a culture that names none.</param>
    public static IEnumerable<string> Run(string id, IReadOnlyDictionary<string, string>? land, GameContent content)
    {
        if (land is null)
        {
            return [];
        }

        string[] mistakes = [.. land.OrderBy(own => own.Key, StringComparer.Ordinal).SelectMany(own => CheckEntry(id, own.Key, own.Value, content))];

        // A terrain whose usual colour is none is told of by itself, and there is nothing to compare with until that is right.
        bool isReadable = content.Terrains.Values.All(terrain => !ContentChecks.IsColor(terrain.Id, terrain.Color).Any());
        return mistakes.Length > 0 || !isReadable ? mistakes : CheckSight(id, land, content);
    }

    private static IEnumerable<string> CheckEntry(string id, string terrain, string? color, GameContent content) =>
        !content.Terrains.TryGetValue(terrain, out TerrainDef? known) ? [$"{id}: land names the unknown terrain '{terrain}'."]
        : known is { Shape: LandShape.Water, IsPassable: false } ? [$"{id}: land cannot change '{terrain}'. Nobody can enter that water, so it belongs to no home."]
        : color is null ? [$"{id}: land, '{terrain}': has no color. Null only takes back what a side has from its culture, or somebody who is like another one."]
        : ContentChecks.IsColor($"{id}: land, '{terrain}'", color);

    /// <summary>Compares every colour of its own with all others that are beside it: more of its own, and the usual ones.</summary>
    private static IEnumerable<string> CheckSight(string id, IReadOnlyDictionary<string, string> land, GameContent content)
    {
        (TerrainDef Terrain, Rgb Color)[] own = [.. ColorsOf(land.ContainsKey)];
        (TerrainDef Terrain, Rgb Color)[] usual = [.. ColorsOf(terrain => !land.ContainsKey(terrain))];
        return
        [
            .. own.SelectMany(one => CheckBrightness(id, one.Terrain, one.Color.Brightness)),
            .. own.SelectMany((one, number) => own.Skip(number + 1).Concat(usual).SelectMany(other => CheckPair(id, one, other))),
        ];

        IEnumerable<(TerrainDef Terrain, Rgb Color)> ColorsOf(Func<string, bool> isWanted) => content.Terrains.Values.Where(terrain => isWanted(terrain.Id))
            .OrderBy(terrain => terrain.Id, StringComparer.Ordinal).Select(terrain => (terrain, Rgb.Parse(land.GetValueOrDefault(terrain.Id, terrain.Color))));
    }

    private static IEnumerable<string> CheckBrightness(string id, TerrainDef terrain, int brightness)
    {
        int most = terrain.Shape == LandShape.Road ? BrightestRoad : Brightest;
        return brightness >= Darkest && brightness <= most ? []
            : [$"{id}: land, '{terrain.Id}': has a brightness of {brightness}. It needs from {Darkest} to {most} of 255, or names, ways and figures are hard to see on it."];
    }

    private static IEnumerable<string> CheckPair(string id, (TerrainDef Terrain, Rgb Color) one, (TerrainDef Terrain, Rgb Color) other)
    {
        string? why = IsRoad(one.Terrain) && IsDry(other.Terrain) ? Compare(one, other, RoadOverGround, "a road", "brighter than the ground")
            : IsRoad(other.Terrain) && IsDry(one.Terrain) ? Compare(other, one, RoadOverGround, "a road", "brighter than the ground")
            : IsOpen(one.Terrain) && other.Terrain.Shape == LandShape.Trees ? Compare(one, other, WoodUnderGround, "open ground", "brighter than a wood")
            : IsOpen(other.Terrain) && one.Terrain.Shape == LandShape.Trees ? Compare(other, one, WoodUnderGround, "open ground", "brighter than a wood")
            : IsFord(one.Terrain) && IsDeep(other.Terrain) ? Compare(one, other, FordOverDeep, "water that somebody can enter", "brighter than water that nobody can")
            : null;
        why ??= one.Color.SquaredDistanceTo(other.Color) >= LeastDistance * LeastDistance ? null
            : $"Their colors differ by {Sqrt(one.Color.SquaredDistanceTo(other.Color))}, and need {LeastDistance}.";
        return why is null ? [] : [$"{id}: land makes '{one.Terrain.Id}' and '{other.Terrain.Id}' hard to tell apart. {why}"];

        static int Sqrt(int square) => (int)Math.Sqrt(square);
    }

    /// <returns>Null if the first one is bright enough.</returns>
    private static string? Compare((TerrainDef Terrain, Rgb Color) bright, (TerrainDef Terrain, Rgb Color) dark, int least, string what, string than)
    {
        int more = bright.Color.Brightness - dark.Color.Brightness;
        return more >= least ? null : $"The brightness of '{bright.Terrain.Id}' is {bright.Color.Brightness} and that of '{dark.Terrain.Id}' {dark.Color.Brightness}, and {what} has to be {least} {than}.";
    }

    private static bool IsRoad(TerrainDef terrain) => terrain.Shape == LandShape.Road;

    private static bool IsDry(TerrainDef terrain) => terrain.Shape is not (LandShape.Road or LandShape.Water);

    /// <summary>Where nothing stands but grass.</summary>
    private static bool IsOpen(TerrainDef terrain) => terrain.Shape is LandShape.Plain or LandShape.Meadow;

    private static bool IsFord(TerrainDef terrain) => terrain is { Shape: LandShape.Water, IsPassable: true };

    private static bool IsDeep(TerrainDef terrain) => terrain is { Shape: LandShape.Water, IsPassable: false };
}
