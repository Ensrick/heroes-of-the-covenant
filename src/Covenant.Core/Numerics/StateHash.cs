namespace Covenant.Core.Numerics;

/// <summary>FNV-1a over integers. Two machines that agree on this value agree on the game state.</summary>
public sealed class StateHash
{
    public ulong Value { get; private set; } = 14695981039346656037UL;

    public void Add(long number)
    {
        for (int shift = 0; shift < 64; shift += 8)
        {
            Value = unchecked((Value ^ (byte)(number >> shift)) * 1099511628211UL);
        }
    }

    public void Add(string text)
    {
        Add(text.Length);
        foreach (char letter in text)
        {
            Add((long)letter);
        }
    }
}
