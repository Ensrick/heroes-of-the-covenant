using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Wide waves of lighter and darker land. The world has no edge, so they go on without a seam where its numbers begin again.
/// </summary>
internal sealed class LandWaves
{
    /// <summary>How many times each wave goes up and down on the way around the world, for a world of 100 tiles, and where it begins.</summary>
    private static readonly (float X, float Y, float From)[] Waves = [(5, 3, 0.4f), (-4, 7, 1.9f), (9, -2, 3.1f), (3, 11, 5.2f)];

    private readonly Torus _grid;
    private readonly float[] _heights;

    public LandWaves(Torus grid)
    {
        _grid = grid;
        _heights = new float[grid.Count];
        for (int index = 0; index < _heights.Length; index++)
        {
            float sum = 0;
            foreach ((float x, float y, float from) in Waves)
            {
                // Only a whole number of waves fits around the world.
                sum += MathF.Sin((Mathf.Tau * ((Fit(x, grid.Width) * (index % grid.Width) / grid.Width) + (Fit(y, grid.Height) * (index / grid.Width) / grid.Height))) + from);
            }

            _heights[index] = Math.Clamp(sum / 2.4f, -1, 1);
        }

        static float Fit(float waves, int size) => MathF.Round(waves * size / 100);
    }

    /// <summary>From -1 to 1.</summary>
    public float At(GridPoint tile) => _heights[(tile.Y * _grid.Width) + tile.X];

    /// <summary>Whether they belong to a world of this size.</summary>
    public bool Fits(Torus grid) => grid.Width == _grid.Width && grid.Height == _grid.Height;
}
