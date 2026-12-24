using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <summary>
/// How an army lines up, and how much room two of them need. Both sides do it in the same way. Nobody but this class knows how large
/// a field has to be for so many squads.
/// </summary>
public static class Formation
{
    /// <summary>
    /// From one first line to the other. It takes both of them a few seconds to meet, archers shoot a few times before that, and
    /// riders have more than the run that they need.
    /// </summary>
    public const int UsualGap = 21 * BattlePoint.Tile;

    /// <summary>From one squad to the next in the same line, and from one line to the next.</summary>
    private const int Beside = 4 * BattlePoint.Tile;
    private const int Behind = 3 * BattlePoint.Tile;

    /// <summary>What an army has at least on both wings of its first line for its riders, and behind its last one. Both from the middle of the last squad.</summary>
    private const int Wing = 6 * BattlePoint.Tile;
    private const int Rear = 4 * BattlePoint.Tile;

    /// <summary>Nobody lines up closer to the edge than this, also where there is hardly any room.</summary>
    private const int Margin = BattlePoint.Tile;

    /// <summary>Where the field is too short, the first line stands closer to the enemy, but at least this far from the middle.</summary>
    private const int LeastWay = 2 * BattlePoint.Tile;

    /// <summary>Before so many stand side by side, nobody stands behind them.</summary>
    private const int LeastAbreast = 6;

    /// <summary>In a large army about this many times as many stand side by side as one behind the other.</summary>
    private const int Broadness = 3;

    /// <summary>How many squads of such an army stand side by side in one line, if there is room.</summary>
    public static int Abreast(int squads)
    {
        int wanted = (int)FixedMath.Sqrt(Broadness * squads);
        return Math.Max(LeastAbreast, wanted * wanted < Broadness * squads ? wanted + 1 : wanted);
    }

    /// <summary>The smallest field on which two armies of so many squads line up with room to spare, whoever is in them. Its sides are odd numbers, so it has a tile in the middle.</summary>
    public static GridPoint SizeFor(int squads, FieldLayout layout, int gap = UsualGap)
    {
        int abreast = Abreast(squads);
        int across = ((Math.Min(squads, abreast) - 1) * Beside / 2) + Wing;

        // Shooters and all others never share a line, so all but one of the places in a line can stay empty.
        int places = squads + abreast - 1;
        if (layout == FieldLayout.Sides)
        {
            int lines = (places + abreast - 1) / abreast;
            return new GridPoint(OddTiles(gap + (2 * (((lines - 1) * Behind) + Rear))), OddTiles(2 * across));
        }

        // Towards the corners there is less and less room.
        int half = (gap / 2) + across;
        while (!HasRoom(half))
        {
            half += BattlePoint.Tile;
        }

        int side = OddTiles(Arena.Slant(2 * half));
        return new GridPoint(side, side);

        bool HasRoom(int half)
        {
            int left = places;
            for (int way = gap / 2; way + Rear <= half; way += Behind)
            {
                left -= Math.Min(abreast, ((2 * (half - way)) - (2 * Margin)) / Beside);
                if (left <= 0)
                {
                    return true;
                }
            }

            return false;
        }

        static int OddTiles(int length) => (((length + BattlePoint.Tile - 1) / BattlePoint.Tile) / 2 * 2) + 1;
    }

    /// <summary>Whether somebody in an army of so many squads may stand there before the battle, on either side.</summary>
    public static bool IsForLines(Arena arena, BattlePoint point, int squads)
    {
        (int ahead, int aside) = arena.FromMiddle(point);
        return Math.Abs(ahead) >= (arena.Gap / 2) - (2 * BattlePoint.Tile) && Math.Abs(aside) <= ((Math.Min(squads, Abreast(squads)) - 1) * Beside / 2) + (Beside * 3 / 4);
    }

    /// <summary>
    /// Where the middle of each squad stands, in the order of the army. Archers stand behind everyone else. In each line the slowest
    /// squads take the middle and the fastest the wings.
    /// </summary>
    internal static BattlePoint[] PlacesOf(Arena arena, int side, IReadOnlyList<UnitDef> units)
    {
        int last = arena.HalfLength - Margin;
        int first = arena.Gap / 2;
        List<(int Way, int[] Squads)> lines = LinesFrom(arena, first, units);
        while (lines.Count > 0 && lines[^1].Way > last && first - BattlePoint.Tile >= LeastWay)
        {
            first -= BattlePoint.Tile;
            lines = LinesFrom(arena, first, units);
        }

        BattlePoint[] places = new BattlePoint[units.Count];
        foreach ((int way, int[] squads) in lines)
        {
            IEnumerable<int> fromTheMiddle = Enumerable.Range(0, squads.Length).Select(place => (2 * place) - squads.Length + 1).OrderBy(Math.Abs);
            foreach ((int number, int steps) in squads.OrderBy(number => units[number].Speed).Zip(fromTheMiddle))
            {
                places[number] = arena.Beside(arena.Middle, side, -Math.Min(way, last), steps * Beside / 2);
            }
        }

        return places;
    }

    /// <summary>Who stands in each line, and how far it is from the middle of the field.</summary>
    private static List<(int Way, int[] Squads)> LinesFrom(Arena arena, int first, IReadOnlyList<UnitDef> units)
    {
        List<(int, int[])> lines = [];
        int way = first;
        foreach (IGrouping<bool, int> kind in Enumerable.Range(0, units.Count).GroupBy(number => units[number].Role == UnitRole.Missile).OrderBy(kind => kind.Key))
        {
            int[] left = [.. kind];
            while (left.Length > 0)
            {
                int room = Math.Clamp((arena.WidthAt(way) - (2 * Margin)) / Beside, 1, Abreast(units.Count));
                lines.Add((way, left[..Math.Min(room, left.Length)]));
                left = left[Math.Min(room, left.Length)..];
                way += Behind;
            }
        }

        return lines;
    }
}
