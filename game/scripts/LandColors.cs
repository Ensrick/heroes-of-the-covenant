using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The colours of the land of one world, for everything that shows it: the map, the small map, a town and the field of a battle. Around
/// a home it can have those that its people name. It belongs to one game or one map, so nothing of another one is ever left in it.
/// </summary>
internal sealed class LandColors(Homelands homes, Torus grid)
{
    private readonly Dictionary<TerrainDef, Color> _usual = new(ReferenceEqualityComparer.Instance);

    /// <summary>What has been asked before, by the tile. Null in a world whose land is as usual everywhere.</summary>
    private readonly (TerrainDef? Terrain, Color Color, LandTint? Tint)[]? _known = homes.AreAsUsual ? null : new (TerrainDef?, Color, LandTint?)[grid.Count];

    /// <summary>What the land looks like on a tile. What nobody has seen gives nothing away.</summary>
    /// <param name="terrain">What is there, as far as whoever looks at it knows.</param>
    /// <returns>Its colour, and what else there is to change on it.</returns>
    public (Color Color, LandTint? Tint) Of(TerrainDef terrain, GridPoint tile)
    {
        if (_known is null || terrain == PlayerView.Unexplored)
        {
            return (UsualOf(terrain), null);
        }

        ref (TerrainDef? Terrain, Color Color, LandTint? Tint) known = ref _known[grid.IndexOf(tile)];
        if (!ReferenceEquals(known.Terrain, terrain))
        {
            LandTint? tint = homes.At(tile);
            known = (terrain, tint is null ? UsualOf(terrain) : Changed(UsualOf(terrain), tint.For(terrain)), tint);
        }

        return (known.Color, known.Tint);
    }

    /// <summary>How the land differs around a tile, for a picture that shows it from close by.</summary>
    public LandTint? TintAt(GridPoint tile) => homes.At(tile);

    /// <summary>The colour of something that belongs to a kind of land, like a tree or a tuft of grass, where the land differs like that.</summary>
    /// <param name="usual">What it is elsewhere.</param>
    public static Color Fit(Color usual, LandTint? tint, LandShape shape) => tint is null ? usual : Changed(usual, tint.For(shape));

    /// <param name="change">What there is to add, in parts from 0 to 255.</param>
    public static Color Changed(Color usual, Rgb change) => change == default ? usual : new Color(
        Math.Clamp(usual.R + (change.Red / 255f), 0, 1), Math.Clamp(usual.G + (change.Green / 255f), 0, 1), Math.Clamp(usual.B + (change.Blue / 255f), 0, 1), usual.A);

    private Color UsualOf(TerrainDef terrain) => _usual.TryGetValue(terrain, out Color color) ? color : _usual[terrain] = new Color(terrain.Color);
}
