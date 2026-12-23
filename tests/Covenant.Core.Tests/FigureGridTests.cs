using Covenant.Core.Battles;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

public class FigureGridTests
{
    /// <summary>
    /// Nobody in reach may be missed, or a battle would go another way. The grid is used again for one crowd after another, as it
    /// is in every step of a battle, and some of them stand on the same tile or right at the edge.
    /// </summary>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(40, 26)]
    [InlineData(7, 60)]
    public void Everybody_in_reach_is_found_once(int width, int height)
    {
        (int right, int bottom) = ((width * BattlePoint.Tile) - 1, (height * BattlePoint.Tile) - 1);
        FigureGrid grid = new(width, height);
        Rng rng = new(5);
        int found = 0;
        for (int crowd = 0; crowd < 60; crowd++)
        {
            (int Side, BattlePoint At)[] figures = [.. Enumerable.Range(0, rng.Next(120)).Select(_ => (rng.Next(2), Somewhere()))];
            grid.Clear(figures.Length);
            foreach ((int id, (int side, BattlePoint at)) in figures.Index())
            {
                grid.Add(id, side, at);
            }

            for (int look = 0; look < 40; look++)
            {
                BattlePoint from = look < figures.Length ? figures[look].At : Somewhere();
                int within = rng.Next(5) == 0 ? 0 : rng.Next(12 * BattlePoint.Tile);
                foreach (int? side in (int?[])[null, 0, 1])
                {
                    int[] near = grid.Near(from, within, side).ToArray();
                    Assert.Equal(near.Length, near.Distinct().Count());
                    int[] inReach = [.. figures.Index()
                        .Where(figure => (side is null || figure.Item.Side == side) && figure.Item.At.SquaredDistanceTo(from) <= (long)within * within)
                        .Select(figure => figure.Index)];
                    Assert.Empty(inReach.Except(near));
                    found += inReach.Length;

                    // Whoever is found besides them stands on a tile that is in reach, too, and on the side that was asked for.
                    Assert.All(near, id => Assert.True(
                        (side is null || figures[id].Side == side) && Math.Abs(figures[id].At.X - from.X) < within + BattlePoint.Tile
                            && Math.Abs(figures[id].At.Y - from.Y) < within + BattlePoint.Tile,
                        $"{figures[id]} from {from} within {within}"));
                }
            }
        }

        Assert.True(found > 1000, $"Only {found} were in reach of anybody.");

        BattlePoint Somewhere() => rng.Next(4) switch
        {
            0 => new BattlePoint(rng.Next(2) * right, rng.Next(bottom + 1)),
            1 => new BattlePoint(rng.Next(right + 1), rng.Next(2) * bottom),
            2 => BattlePoint.CentreOf(new GridPoint(width / 2, height / 2)),
            _ => new BattlePoint(rng.Next(right + 1), rng.Next(bottom + 1)),
        };
    }
}
