using Covenant.Core.Definitions;

namespace Covenant.Core.World;

/// <summary>
/// How the colours of the land differ somewhere from the usual ones, because of those who live there. It is only for whoever draws the
/// land. No rule may ask for it.
/// </summary>
public sealed class LandTint
{
    private readonly Dictionary<string, Rgb> _terrains = new(StringComparer.Ordinal);
    private readonly Dictionary<LandShape, Rgb> _shapes = [];

    private LandTint()
    {
    }

    /// <summary>What has to be added to the usual colour of a terrain.</summary>
    public Rgb For(TerrainDef terrain) => _terrains.GetValueOrDefault(terrain.Id);

    /// <summary>
    /// What has to be added to the colour of something that is no terrain but looks like one, for example the grass on a hill or a tree
    /// in a meadow. If a people names several terrains of this shape, the first one counts, in the order of their ids.
    /// </summary>
    public Rgb For(LandShape shape) => _shapes.GetValueOrDefault(shape);

    /// <param name="terrains">All kinds of land, with their usual colours.</param>
    /// <param name="land">Other colours for some of them, by their ids and as RRGGBB. Null for none.</param>
    /// <returns>Null where nothing differs.</returns>
    public static LandTint? Of(IEnumerable<TerrainDef> terrains, IReadOnlyDictionary<string, string>? land)
    {
        if (land is not { Count: > 0 })
        {
            return null;
        }

        LandTint tint = new();
        foreach (TerrainDef terrain in terrains.Where(terrain => land.ContainsKey(terrain.Id)).OrderBy(terrain => terrain.Id, StringComparer.Ordinal))
        {
            Rgb change = Rgb.Parse(land[terrain.Id]) - Rgb.Parse(terrain.Color);
            tint._terrains[terrain.Id] = change;
            tint._shapes.TryAdd(terrain.Shape, change);
        }

        return tint;
    }

    /// <param name="parts">Whose land it is, and how much of it. What is missing to the whole is as usual.</param>
    internal static LandTint Mix(IReadOnlyList<(LandTint Tint, long Share)> parts, long whole)
    {
        LandTint mixed = new();
        foreach (string terrain in parts.SelectMany(part => part.Tint._terrains.Keys).Distinct())
        {
            mixed._terrains[terrain] = Sum(tint => tint._terrains.GetValueOrDefault(terrain));
        }

        foreach (LandShape shape in parts.SelectMany(part => part.Tint._shapes.Keys).Distinct())
        {
            mixed._shapes[shape] = Sum(tint => tint._shapes.GetValueOrDefault(shape));
        }

        return mixed;

        Rgb Sum(Func<LandTint, Rgb> changeOf)
        {
            (long red, long green, long blue) = (0, 0, 0);
            foreach ((LandTint tint, long share) in parts)
            {
                Rgb change = changeOf(tint);
                (red, green, blue) = (red + (share * change.Red), green + (share * change.Green), blue + (share * change.Blue));
            }

            return new Rgb(Rounded(red), Rounded(green), Rounded(blue));
        }

        int Rounded(long sum) => (int)((sum + (sum < 0 ? -whole / 2 : whole / 2)) / whole);
    }
}
