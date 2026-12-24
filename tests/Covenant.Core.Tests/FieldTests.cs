using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

public class FieldTests
{
    public static TheoryData<FieldLayout, int> Armies()
    {
        TheoryData<FieldLayout, int> armies = [];
        foreach (FieldLayout layout in Enum.GetValues<FieldLayout>())
        {
            foreach (int squads in (int[])[1, 2, 3, 5, 6, 7, 8, 12, 13, 20, 40, 100])
            {
                armies.Add(layout, squads);
            }
        }

        return armies;
    }

    /// <summary>However many of them shoot, there is room for all of them, and nobody starts on a rock or among others.</summary>
    [Theory]
    [MemberData(nameof(Armies))]
    public void Everybody_lines_up_with_room_to_spare(FieldLayout layout, int squads)
    {
        foreach (int archers in new[] { 0, 1, squads / 3, squads / 2, squads - 1, squads }.Distinct())
        {
            Battle battle = Begin(layout, squads, archers, squads);
            Arena arena = battle.Arena;
            foreach (BattleSquad squad in battle.Squads)
            {
                (int ahead, int aside) = Seen(battle, squad.Side, squad.Centre);
                Assert.InRange(ahead, (-arena.HalfLength) + (3 * BattlePoint.Tile), (-Formation.UsualGap / 2) + BattlePoint.Tile);
                Assert.InRange(Math.Abs(aside), 0, (arena.WidthAt(-ahead) / 2) - BattlePoint.Tile);
                Assert.All(squad.Figures, figure => Assert.True(arena.IsOpen(figure.Position)));
            }

            (BattlePoint Place, int Radius)[] all = [.. battle.Squads.SelectMany(squad => squad.Figures.Select(figure => (figure.Position, squad.Unit.Radius)))];
            Assert.All(all.Index(), one => Assert.All(all.Skip(one.Index + 1), other =>
            {
                long apart = one.Item.Radius + other.Radius;
                Assert.True(one.Item.Place.SquaredDistanceTo(other.Place) >= apart * apart);
            }));
        }
    }

    /// <summary>However large they are, the first lines are equally far from each other, and riders find room beside them.</summary>
    [Theory]
    [MemberData(nameof(Armies))]
    public void Armies_begin_close_to_each_other(FieldLayout layout, int squads)
    {
        Battle battle = Begin(layout, squads, 0, squads);
        (int Ahead, int Aside)[] places = [.. battle.Squads.Take(squads).SelectMany(squad => squad.Figures).Select(figure => Seen(battle, Battle.Attacker, figure.Position))];
        int first = places.Max(place => place.Ahead);
        Assert.InRange(first, (-Formation.UsualGap / 2) - 2, (-Formation.UsualGap / 2) + 2);
        int widest = places.Where(place => place.Ahead > first - BattlePoint.Tile).Max(place => Math.Abs(place.Aside));
        Assert.InRange((battle.Arena.WidthAt(Formation.UsualGap / 2) / 2) - widest, 4 * BattlePoint.Tile, 9 * BattlePoint.Tile);
    }

    /// <summary>What one side sees before it is what the other one sees, but in a mirror.</summary>
    [Theory]
    [MemberData(nameof(Armies))]
    public void Both_sides_begin_alike(FieldLayout layout, int squads)
    {
        Battle battle = Begin(layout, squads, squads / 3, squads);
        BattleFigure[][] sides = [.. battle.Squads.GroupBy(squad => squad.Side).OrderBy(side => side.Key).Select(side => side.SelectMany(squad => squad.Figures).ToArray())];
        foreach ((BattleFigure figure, BattleFigure other) in sides[Battle.Attacker].Zip(sides[Battle.Defender]))
        {
            (int ahead, int aside) = Seen(battle, Battle.Attacker, figure.Position);
            (int theirs, int beside) = Seen(battle, Battle.Defender, other.Position);
            Assert.InRange(theirs - ahead, -2, 2);
            Assert.InRange(beside - aside, -2, 2);
        }
    }

    [Theory]
    [InlineData(FieldLayout.Sides)]
    [InlineData(FieldLayout.Corners)]
    public void The_larger_army_decides_how_large_the_field_is(FieldLayout layout)
    {
        Assert.Equal(Size(3, 8), Size(8, 3));
        Assert.Equal(Size(8, 8), Size(8, 3));
        int[] tiles = [.. ((int[])[1, 3, 6, 20, 50, 100, 200]).Select(squads => Size(squads, 1).X * Size(squads, 1).Y)];
        Assert.All(tiles.Zip(tiles.Skip(1)), pair => Assert.True(pair.First < pair.Second));
        Assert.True(tiles[0] < 650 && tiles[5] > 3500, $"{tiles[0]} and {tiles[5]}");

        GridPoint Size(int attackers, int defenders)
        {
            Arena arena = Begin(layout, attackers, 0, defenders).Arena;
            return new GridPoint(arena.Width, arena.Height);
        }
    }

    /// <summary>Rocks lie where nobody lines up, and they never shut anybody in. There are about as many for each tile of any field.</summary>
    [Theory]
    [MemberData(nameof(Armies))]
    public void Rocks_are_in_nobodys_way(FieldLayout layout, int squads)
    {
        const int Fields = 60;
        int rocks = 0;
        int tiles = 0;
        for (int seed = 0; seed < Fields; seed++)
        {
            Arena arena = ArenaFactory.Create(new Rng((ulong)seed), squads, layout);
            GridPoint[] cells = [.. Enumerable.Range(0, arena.Width * arena.Height).Select(arena.CellAt)];
            GridPoint[] blocked = [.. cells.Where(cell => !arena.IsOpen(cell))];
            int[] walks = arena.DistancesTo([new GridPoint(arena.Width / 2, arena.Height / 2), .. cells.Where(arena.IsOpen).Take(1)]);
            Assert.All(cells.Where(arena.IsOpen), cell => Assert.NotEqual(int.MaxValue, walks[arena.IndexOf(cell)]));
            Assert.All(blocked, cell => Assert.False(Formation.IsForLines(arena, BattlePoint.CentreOf(cell), squads)));
            rocks += blocked.Length;
            tiles += cells.Length;
        }

        Assert.InRange(rocks * 1000 / tiles, 7, 14);
    }

    /// <summary>The way back leads to the side, or to the corner, that somebody came from.</summary>
    [Theory]
    [InlineData(FieldLayout.Sides)]
    [InlineData(FieldLayout.Corners)]
    public void Whoever_retreats_leaves_over_the_own_edge(FieldLayout layout)
    {
        for (int number = 0; number < 40; number++)
        {
            Battle battle = Begin(layout, 8, 2, 8, number);
            foreach (BattleSquad squad in battle.Squads)
            {
                Assert.True(battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.Retreat)));
            }

            HashSet<int> gone = [];
            while (!battle.IsOver)
            {
                foreach (SquadEscaped escaped in battle.Step().OfType<SquadEscaped>())
                {
                    BattleSquad squad = battle.Squads[escaped.Squad];
                    HashSet<GridPoint> edge = [.. battle.Arena.EdgeOf(squad.Side)];

                    // Others can push somebody back by a little on the last step.
                    Assert.All(squad.Figures, figure => Assert.Contains(edge, cell => Math.Abs(cell.X - figure.Position.Cell.X) <= 1 && Math.Abs(cell.Y - figure.Position.Cell.Y) <= 1));
                    gone.Add(escaped.Squad);
                }
            }

            Assert.True(battle.Tick < 20 * Battle.TicksPerSecond);
            Assert.True(gone.Count > 8);
        }
    }

    [Fact]
    public void Each_side_has_its_own_edge()
    {
        Arena sides = new(20, 16);
        Assert.All(sides.EdgeOf(Battle.Attacker), cell => Assert.Equal(0, cell.X));
        Assert.All(sides.EdgeOf(Battle.Defender), cell => Assert.Equal(19, cell.X));
        Arena corners = new(20, 20, layout: FieldLayout.Corners);
        Assert.Equal(39, corners.EdgeOf(Battle.Attacker).Count());
        Assert.All(corners.EdgeOf(Battle.Attacker), cell => Assert.True(cell.X == 0 || cell.Y == 0));
        Assert.All(corners.EdgeOf(Battle.Defender), cell => Assert.True(cell.X == 19 || cell.Y == 19));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Arena(20, 16, layout: FieldLayout.Corners));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Arena(16, 20, layout: FieldLayout.Corners));
    }

    /// <summary>Where nobody could step back far enough, both first lines stand closer to each other, and nobody leaves the field.</summary>
    [Theory]
    [InlineData(FieldLayout.Sides)]
    [InlineData(FieldLayout.Corners)]
    public void A_field_that_is_too_small_holds_everybody_too(FieldLayout layout)
    {
        List<SquadSetup> army = Army(24, 6);
        Battle battle = new(BattleTests.Rules, new Arena(22, 22, layout: layout), army, army, new Rng(1));
        Assert.All(battle.Squads, squad => Assert.True(Seen(battle, squad.Side, squad.Centre).Ahead < 0));
        Assert.All(battle.Figures, figure => Assert.True(battle.Arena.IsOpen(figure.Position)));
    }

    /// <summary>The same as on the field that <see cref="BattleTests"/> uses, on every kind of field and with its rocks.</summary>
    [Theory]
    [InlineData(FieldLayout.Sides)]
    [InlineData(FieldLayout.Corners)]
    public void No_field_helps_one_side(FieldLayout layout)
    {
        const int Battles = 400;
        List<SquadSetup> army = Army(5, 1);
        Encounter encounter = new(BattleTests.Rules, army, army, layout);
        int attackerWins = 0;
        for (int number = 0; number < Battles; number++)
        {
            Battle battle = encounter.Begin(1, number);
            BattleAi.PlayOut(battle);

            // Nobody waits for the other side until it is over. Only when the last of both fall at the same moment has nobody won.
            Assert.True(battle.Outcome != BattleOutcome.Stalemate || !battle.Squads.Any(squad => squad.IsActive));
            attackerWins += battle.Outcome == BattleOutcome.AttackerWins ? 1 : 0;
        }

        // Four standard deviations of a fair coin.
        Assert.InRange(attackerWins, (Battles / 2) - 40, (Battles / 2) + 40);
    }

    private static Battle Begin(FieldLayout layout, int attackers, int archers, int defenders, int number = 1) =>
        new Encounter(BattleTests.Rules, Army(attackers, archers), Army(defenders, Math.Min(archers, defenders)), layout).Begin(1, number);

    /// <summary>Some archers, and otherwise spearmen and riders by turns.</summary>
    private static List<SquadSetup> Army(int squads, int archers) => BattleTests.Setups([.. Enumerable.Range(0, squads).Select(number =>
        number < archers ? BattleTests.Archers : number % 2 == 0 ? BattleTests.Spears : BattleTests.Riders)]);

    /// <summary>How far a point is from the middle of the field, for somebody who looks towards the enemy.</summary>
    private static (int Ahead, int Aside) Seen(Battle battle, int side, BattlePoint point)
    {
        (int ahead, int aside) = battle.Arena.FromMiddle(point);
        return (side == Battle.Attacker ? ahead : -ahead, aside);
    }
}
