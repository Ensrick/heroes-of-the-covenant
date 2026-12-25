using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>Mounts that go on without their riders, until they have left the field.</content>
public partial class BattleView
{
    private LooseMounts _mounts = null!;

    internal IReadOnlyList<LooseMount> Mounts => _mounts.All;

    /// <summary>
    /// Parts a rider who has just died from the mount, if it goes on alone. What is seen decides as well: a champion can look like
    /// somebody who is one with their mount. Whoever has pictures falls together with it, because nothing shows the two apart.
    /// </summary>
    private void PartFromMount(FigureDied died)
    {
        BattleActor rider = _actors[died.Figure];
        if (died.MountLives && rider is { Look.LeavesMount: true, Sprite: null } && IsInSight(rider.Squad))
        {
            _mounts.Add(rider);
            rider.Dismount();
        }
    }

    /// <summary>A plain shadow without a ring, which tells it from everybody who fights.</summary>
    private void DrawUnder(LooseMount mount) => _brush.Disc(mount.At, mount.Radius, new Color(0, 0, 0, 0.32f));
}
