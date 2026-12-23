using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <summary>Builds a field for two armies, with a few rocks between and beside them.</summary>
public static class ArenaFactory
{
    /// <summary>A field with so many tiles has between the least and the most groups of rocks. Others have as many for each tile.</summary>
    private const int UsualTiles = 1_040;
    private const int LeastGroups = 3;
    private const int MostGroups = 7;
    private const int LargestGroup = 4;

    /// <param name="squads">In the larger one of both armies.</param>
    public static Arena Create(Rng rng, int squads, FieldLayout layout = FieldLayout.Sides, int gap = Formation.UsualGap)
    {
        GridPoint size = Formation.SizeFor(squads, layout, gap);
        Arena open = new(size.X, size.Y, layout: layout, gap: gap);
        GridPoint[] free = [.. Enumerable.Range(0, size.X * size.Y).Select(open.CellAt).Where(IsFree)];
        List<GridPoint>[] groups = new List<GridPoint>[FixedMath.MulDiv(size.X * size.Y, rng.Between(LeastGroups * 100, MostGroups * 100), UsualTiles * 100)];
        for (int group = 0; group < groups.Length; group++)
        {
            GridPoint cell = free[rng.Next(free.Length)];
            groups[group] = [cell];
            for (int rock = rng.Between(1, LargestGroup); rock > 1; rock--)
            {
                GridPoint direction = Torus.Directions[rng.Next(Torus.StraightDirections)];
                GridPoint next = new(cell.X + direction.X, cell.Y + direction.Y);
                cell = open.Contains(next) && IsFree(next) ? next : cell;
                groups[group].Add(cell);
            }
        }

        // Very rarely rocks wall off a part of the field. Then the last ones are left out until nobody can be shut in.
        for (int count = groups.Length; ; count--)
        {
            Arena arena = new(size.X, size.Y, groups.Take(count).SelectMany(group => group), layout, gap);
            if (arena.IsWhole())
            {
                return arena;
            }
        }

        bool IsFree(GridPoint cell) => !Formation.IsForLines(open, BattlePoint.CentreOf(cell), squads);
    }
}
