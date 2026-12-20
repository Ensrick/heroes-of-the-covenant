namespace Covenant.Core.World;

public readonly record struct GridPoint(int X, int Y)
{
    public override string ToString() => $"({X}, {Y})";
}
