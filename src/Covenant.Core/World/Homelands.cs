using Covenant.Core.Definitions;

namespace Covenant.Core.World;

/// <summary>
/// What the land looks like around the homes in a world. A people may name colours for some kinds of land, see
/// <see cref="CultureStyle.Land"/>, and then the land around its home has them. All of it comes from where everybody began and who they
/// are, so nothing has to be saved, and the land stays as it is when a player is out or a home has another owner. It is only for
/// whoever draws the land. No rule may ask for it.
/// </summary>
public sealed class Homelands
{
    /// <summary>Up to this distance the land is all like its home. Like the others it is in movement points, as <see cref="Torus.Distance"/> counts them.</summary>
    public const int Near = 24 * Torus.StraightStep;

    /// <summary>From here on the land is as usual, so the middle of a large world is nobody's. In between it changes slowly.</summary>
    public const int Far = 48 * Torus.StraightStep;

    /// <summary>Where the second home is less than this farther away than the closest one, the land has something of both. That is a strip twelve tiles wide.</summary>
    public const int Border = 12 * Torus.StraightStep;

    private readonly Torus _grid;
    private readonly GridPoint[] _homes;
    private readonly LandTint?[] _tints;

    /// <summary>What a home still gives beyond <see cref="Near"/>, by the home and then by the distance. A ring of tiles has the same.</summary>
    private readonly LandTint?[] _fading;

    /// <param name="homes">Where each people began, and how the land differs there. There may be none.</param>
    public Homelands(Torus grid, IReadOnlyList<(GridPoint At, LandTint? Tint)> homes)
    {
        _grid = grid;
        _homes = [.. homes.Select(home => home.At)];
        _tints = [.. homes.Select(home => home.Tint)];
        AreAsUsual = Array.TrueForAll(_tints, tint => tint is null);
        _fading = new LandTint?[AreAsUsual ? 0 : homes.Count * (Far - Near)];
    }

    /// <summary>Whether nobody names any colours, so that no tile is worth a question.</summary>
    public bool AreAsUsual { get; }

    /// <summary>
    /// How the land differs on a tile, whoever has built there: it is like the closest home, as <see cref="Torus.ClosestTo"/> finds it,
    /// and near the border between two of them something of each. The same object wherever only one home counts. Whoever draws a world
    /// remembers the answers.
    /// </summary>
    /// <returns>Null where the land is as usual.</returns>
    public LandTint? At(GridPoint tile)
    {
        if (AreAsUsual)
        {
            return null;
        }

        int closest = _grid.ClosestTo(tile, _homes);
        int nearest = _grid.Distance(_homes[closest], tile);
        if (nearest >= Far)
        {
            return null;
        }

        Span<int> distances = stackalloc int[_homes.Length];
        bool isAlone = true;
        for (int home = 0; home < distances.Length; home++)
        {
            distances[home] = _grid.Distance(_homes[home], tile);
            isAlone &= home == closest || distances[home] - nearest >= Border;
        }

        if (isAlone)
        {
            return nearest <= Near ? _tints[closest] : _fading[(closest * (Far - Near)) + nearest - Near] ??= LandTint.Mix([_tints[closest]], [Far - nearest], Far - Near);
        }

        Span<long> shares = stackalloc long[_homes.Length];
        long whole = 0;
        for (int home = 0; home < distances.Length; home++)
        {
            long weight = WeightOf(home, distances);
            whole += weight * (Far - Near);
            shares[home] = weight * Math.Clamp(Far - distances[home], 0, Far - Near);
        }

        return LandTint.Mix(_tints, shares, whole);
    }

    /// <summary>
    /// How much a home counts. Between two of them it goes from nothing to all of it in even steps, and where three or more meet
    /// each comparison counts.
    /// </summary>
    private static long WeightOf(int home, ReadOnlySpan<int> distances)
    {
        const int All = 1 << 16;
        long weight = All;
        for (int other = 0; other < distances.Length; other++)
        {
            weight = other == home ? weight : weight * Math.Clamp(Border + distances[other] - distances[home], 0, 2 * Border) / (2 * Border);
        }

        return weight;
    }
}
