using System.Numerics;

namespace Covenant.Core.World;

/// <summary>
/// The tiles that a search has yet to look at, the cheapest first. Whoever comes in never costs more than the last one that
/// went out and the most expensive step together. So there is one list for every cost up to that, and nothing to be sorted.
/// </summary>
internal sealed class OpenTiles
{
    /// <summary>Every tile that came in, with the number of the one before it that cost as much.</summary>
    private readonly List<(int Tile, int Before)> _tiles = [];

    /// <summary>For every cost the number of the tile that came in last, or -1. They are used in turns, like the hours of a clock.</summary>
    private readonly int[] _newest;

    private int _cost;
    private int _left;

    public OpenTiles(int mostExpensiveStep)
    {
        _newest = new int[BitOperations.RoundUpToPowerOf2((uint)mostExpensiveStep + 1)];
        Array.Fill(_newest, -1);
    }

    public void Add(int tile, int cost)
    {
        ref int newest = ref NewestAt(cost);
        _tiles.Add((tile, newest));
        newest = _tiles.Count - 1;
        _left++;
    }

    public bool TryTake(out int tile, out int cost)
    {
        while (_left > 0 && NewestAt(_cost) < 0)
        {
            _cost++;
        }

        cost = _cost;
        if (_left == 0)
        {
            tile = -1;
            return false;
        }

        ref int newest = ref NewestAt(_cost);
        (tile, newest) = _tiles[newest];
        _left--;
        return true;
    }

    private ref int NewestAt(int cost) => ref _newest[cost & (_newest.Length - 1)];
}
