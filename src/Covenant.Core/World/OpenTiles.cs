using System.Numerics;

namespace Covenant.Core.World;

/// <summary>
/// The tiles that a search has yet to look at, the cheapest first. Whoever comes in never costs more than the last one that
/// went out and the most expensive step together. So there is a list for every cost up to that, and nothing to be sorted.
/// </summary>
internal sealed class OpenTiles
{
    private const int None = -1;

    /// <summary>For every cost the first tile of its list. They are used in turns, like the hours of a clock.</summary>
    private readonly int[] _first;

    private readonly int[] _next;
    private readonly int[] _previous;
    private int _cost;
    private int _count;

    /// <param name="tiles">How many tiles the map has.</param>
    public OpenTiles(int tiles, int mostExpensiveStep)
    {
        _first = new int[BitOperations.RoundUpToPowerOf2((uint)mostExpensiveStep + 1)];
        Array.Fill(_first, None);
        _next = GC.AllocateUninitializedArray<int>(tiles);
        _previous = GC.AllocateUninitializedArray<int>(tiles);
    }

    public void Add(int tile, int cost)
    {
        ref int first = ref FirstAt(cost);
        (_next[tile], _previous[tile]) = (first, None);
        if (first != None)
        {
            _previous[first] = tile;
        }

        first = tile;
        _count++;
    }

    /// <param name="cost">The one with which the tile came in.</param>
    public void Remove(int tile, int cost)
    {
        (int next, int previous) = (_next[tile], _previous[tile]);
        if (next != None)
        {
            _previous[next] = previous;
        }

        (previous == None ? ref FirstAt(cost) : ref _next[previous]) = next;
        _count--;
    }

    public bool TryTake(out int tile)
    {
        tile = None;
        if (_count == 0)
        {
            return false;
        }

        while (FirstAt(_cost) == None)
        {
            _cost++;
        }

        tile = FirstAt(_cost);
        Remove(tile, _cost);
        return true;
    }

    private ref int FirstAt(int cost) => ref _first[cost & (_first.Length - 1)];
}
