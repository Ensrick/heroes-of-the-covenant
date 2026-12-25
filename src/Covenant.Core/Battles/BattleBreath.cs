using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>
/// How far a figure is with its breath. Only those have one who can do that, see <see cref="Definitions.BreathDef"/>. It goes in the
/// direction of <see cref="BattleFigure.Heading"/>, and whoever dies meanwhile breathes no more, whatever is left here.
/// </summary>
public sealed class BattleBreath
{
    /// <summary>Time until it can do it again.</summary>
    public int PauseMs { get; internal set; }

    /// <summary>How long it still draws breath before anybody is hurt.</summary>
    public int WindUpMs { get; internal set; }

    /// <summary>How long it still breathes. 0 for whoever does nothing of that kind.</summary>
    public int LastsMs { get; internal set; }

    /// <summary>Everybody whom this breath has hurt already.</summary>
    internal List<int> Burnt { get; } = [];

    /// <summary>Whether it gathers itself at the moment.</summary>
    public bool IsDrawing => WindUpMs > 0;

    /// <summary>Whether everybody in front of it is hurt at the moment.</summary>
    public bool IsBurning => WindUpMs <= 0 && LastsMs > 0;

    internal void AddTo(StateHash hash)
    {
        hash.Add(PauseMs);
        hash.Add(WindUpMs);
        hash.Add(LastsMs);
        hash.Add(Burnt.Count);
        Burnt.ForEach(burnt => hash.Add(burnt));
    }
}
