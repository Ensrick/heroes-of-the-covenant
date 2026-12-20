using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <summary>Builds a field with a few rocks between the armies.</summary>
public static class ArenaFactory
{
    private const int Width = 40;
    private const int Height = 26;
    private const int ClearFlank = 12;

    public static Arena Create(Rng rng)
    {
        HashSet<GridPoint> rocks = [];
        int groups = rng.Between(3, 7);
        for (int group = 0; group < groups; group++)
        {
            GridPoint cell = new(rng.Between(ClearFlank, Width - 1 - ClearFlank), rng.Next(Height));
            int size = rng.Between(1, 4);
            for (int rock = 0; rock < size; rock++)
            {
                rocks.Add(cell);
                GridPoint direction = Torus.Directions[rng.Next(4)];
                cell = new GridPoint(
                    Math.Clamp(cell.X + direction.X, ClearFlank, Width - 1 - ClearFlank),
                    Math.Clamp(cell.Y + direction.Y, 0, Height - 1));
            }
        }

        // At most 28 rocks can, very rarely, wall off the field. An open field is better than that.
        Arena arena = new(Width, Height, rocks);
        bool isConnected = arena.DistancesTo([new GridPoint(0, 0)])[arena.IndexOf(new GridPoint(Width - 1, 0))] != int.MaxValue;
        return isConnected ? arena : new Arena(Width, Height);
    }
}
