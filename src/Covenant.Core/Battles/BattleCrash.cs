using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>How far a figure is with breaking out of a crowd. Only those have one who can do that, see <see cref="Definitions.CrashDef"/>.</summary>
public sealed class BattleCrash
{
    /// <summary>Time until it can do it again.</summary>
    public int PauseMs { get; internal set; }

    /// <summary>For how long so many enemies have been around it that it wants to get out.</summary>
    internal int HemmedMs { get; set; }

    /// <summary>How long it still leans into it before it runs.</summary>
    public int LeanMs { get; internal set; }

    /// <summary>How far it still runs, in milli-tiles. 0 for whoever does not lean or run.</summary>
    public int Left { get; internal set; }

    /// <summary>Whether it gathers itself at the moment.</summary>
    public bool IsLeaning => Left > 0 && LeanMs > 0;

    public bool IsRunning => Left > 0 && LeanMs <= 0;

    internal void AddTo(StateHash hash)
    {
        hash.Add(PauseMs);
        hash.Add(HemmedMs);
        hash.Add(LeanMs);
        hash.Add(Left);
    }
}
