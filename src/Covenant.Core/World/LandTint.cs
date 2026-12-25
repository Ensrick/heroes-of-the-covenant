using Covenant.Core.Definitions;

namespace Covenant.Core.World;

/// <summary>
/// How the colours of the land differ somewhere from the usual ones, because of those who live there. It is only for whoever draws the
/// land. No rule may ask for it.
/// </summary>
public sealed class LandTint
{
    /// <summary>The place of each terrain in the list of changes. Those of the shapes come after them.</summary>
    private readonly IReadOnlyDictionary<string, int> _places;
    private readonly Rgb[] _changes;

    private LandTint(IReadOnlyDictionary<string, int> places, Rgb[] changes)
    {
        (_places, _changes) = (places, changes);
    }

    /// <summary>What has to be added to the usual colour of a terrain.</summary>
    public Rgb For(TerrainDef terrain) => _places.TryGetValue(terrain.Id, out int place) ? _changes[place] : default;

    /// <summary>
    /// What has to be added to the colour of something that is no terrain but looks like one, for example the grass on a hill or a tree
    /// in a meadow. If a people names several terrains of this shape, the first one counts, in the order of their ids.
    /// </summary>
    public Rgb For(LandShape shape) => _changes[_places.Count + (int)shape];

    /// <param name="terrains">All kinds of land, with their usual colours.</param>
    /// <param name="land">Other colours for some of them, by their ids and as RRGGBB. Null for none.</param>
    /// <returns>Null where nothing differs.</returns>
    public static LandTint? Of(IEnumerable<TerrainDef> terrains, IReadOnlyDictionary<string, string>? land)
    {
        if (land is not { Count: > 0 })
        {
            return null;
        }

        TerrainDef[] all = [.. terrains.OrderBy(terrain => terrain.Id, StringComparer.Ordinal)];
        Rgb[] changes = new Rgb[all.Length + Enum.GetValues<LandShape>().Length];
        foreach ((int place, TerrainDef terrain) in all.Index().Reverse().Where(terrain => land.ContainsKey(terrain.Item.Id)))
        {
            // The last ones come first, so that the first one stays.
            changes[place] = changes[all.Length + (int)terrain.Shape] = Rgb.Parse(land[terrain.Id]) - Rgb.Parse(terrain.Color);
        }

        return new LandTint(all.Index().ToDictionary(terrain => terrain.Item.Id, terrain => terrain.Index, StringComparer.Ordinal), changes);
    }

    /// <summary>A mixture. It is made for thousands of tiles before the first picture of a world, so it has to be quick.</summary>
    /// <param name="tints">For the same kinds of land. Null for whoever has it as usual.</param>
    /// <param name="shares">How much there is of each. What is missing to the whole is as usual.</param>
    /// <returns>Null where nothing differs.</returns>
    internal static LandTint? Mix(ReadOnlySpan<LandTint?> tints, ReadOnlySpan<long> shares, long whole)
    {
        const int Fine = 16;
        LandTint? mixed = null;
        for (int number = 0; number < tints.Length; number++)
        {
            if (tints[number] is not { } tint || shares[number] == 0)
            {
                continue;
            }

            mixed ??= new LandTint(tint._places, new Rgb[tint._changes.Length]);
            int share = (int)((shares[number] << Fine) / whole);
            for (int place = 0; place < tint._changes.Length; place++)
            {
                Rgb change = tint._changes[place];
                mixed._changes[place] += new Rgb(share * change.Red, share * change.Green, share * change.Blue);
            }
        }

        foreach (ref Rgb sum in mixed is null ? [] : mixed._changes.AsSpan())
        {
            sum = new Rgb(Rounded(sum.Red), Rounded(sum.Green), Rounded(sum.Blue));
        }

        return mixed;

        static int Rounded(int sum) => (sum + (1 << (Fine - 1))) >> Fine;
    }
}
