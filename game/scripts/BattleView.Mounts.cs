using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>Mounts that go on without their riders, until they have left the field.</content>
public partial class BattleView
{
    private LooseMounts _mounts = null!;

    internal IReadOnlyList<LooseMount> Mounts => _mounts.All;

    /// <summary>How many mounts have outlived their riders so far, whether anything shows that or not.</summary>
    internal int MountsAlive { get; private set; }

    /// <summary>
    /// Parts a rider who has just died from the mount, if it goes on alone. What is seen decides as well: a champion can look like
    /// somebody who is one with their mount. Whoever has pictures falls together with it, if a pack has none that show the two apart, or
    /// if those are not there yet. The game never draws its own animal beside a picture.
    /// </summary>
    private void PartFromMount(FigureDied died)
    {
        BattleActor rider = _actors[died.Figure];
        if (!died.MountLives || !rider.Look.LeavesMount || !IsInSight(rider.Squad))
        {
            return;
        }

        MountsAlive++;
        if (rider.Sprite is null || (rider.Parted is { } parted && _sprites?.CanPart(parted.Mount, parted.Body, SpritePlayer.ViewOf(rider.Pose.Facing)) == true))
        {
            _mounts.Add(rider, rider.At);
            rider.Dismount();
        }
    }

    /// <summary>Loads what a pack shows of riders and mounts who are parted, after everything that is needed at once.</summary>
    private void PrepareToPart(IEnumerable<BattleActor> actors)
    {
        foreach (BattleActor actor in actors.DistinctBy(actor => actor.Squad))
        {
            if (actor.Parted is { } parted)
            {
                _sprites?.Prepare(parted.Mount, parted.Body);
            }
        }
    }

    private void DrawMount(FigureModel model, LooseMount mount)
    {
        Color color = ColorOf(mount.Side);
        if (mount.Sprite is not { } sprite)
        {
            model.DrawMount(mount.Look, mount.Pose, mount.At, color);
            return;
        }

        // As for everybody with pictures: what the brush has painted so far lies behind it.
        _brush.DrawOn(_field);
        _brush.Clear();
        _sprites?.Draw(_field, sprite, Ground.ToView(mount.At.X, mount.At.Y), color, light: 1);
    }

    /// <summary>A plain shadow without a ring, which tells it from everybody who fights.</summary>
    private void DrawUnder(LooseMount mount) => _brush.Disc(mount.At, mount.Radius, new Color(0, 0, 0, 0.32f));
}
