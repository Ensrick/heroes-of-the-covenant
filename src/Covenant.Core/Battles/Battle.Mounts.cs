using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>Which mounts outlive their riders. Only whoever watches learns of it: nothing here changes a number or another roll.</content>
public sealed partial class Battle
{
    /// <summary>
    /// Whether the mount of a rider who dies now goes on alone. It falls together with whoever is killed by a large creature or by a
    /// breath, which burns both, lies on the ground or is in the air, or would have been thrown by the very hit that kills them. Of all
    /// others it lives with a chance.
    /// Its dice come from the seed of the battle and the number of the figure alone, so they change no others.
    /// </summary>
    /// <param name="isStruck">Whether the hit has struck this rider. What carries over from somebody else has no force.</param>
    private bool MountLives(PendingHit hit, BattleFigure rider, bool isStruck)
    {
        BattleSquad squad = _squadOfFigure[rider.Id];
        if (!(squad.Unit.Look ?? LookDef.Of(squad.Unit.Role)).LeavesMount || StrikesEverybody(_squadOfFigure[hit.By].Unit) || hit.Kind == HitKind.Breath
            || rider.DownMs > 0 || rider.Thrown != default || (isStruck && AverageOf(hit, squad).Stagger >= Stagger.ThrownBack))
        {
            return false;
        }

        return Rng.ForPurpose(_seed, "mount", rider.Id).Chance(_rules.MountsLive);
    }
}
