using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Mounts whose riders have died. They wander to the closest edge of the field without any hurry, and are gone once they are over it.
/// They are only a picture: the battle knows nothing of them, and neither does <see cref="Crowd"/>. So they walk through everybody,
/// nobody steps aside for them, no click finds them, and the view does not care where they are.
/// </summary>
/// <param name="size">Of the battlefield, in tiles as they are shown.</param>
/// <param name="rocks">The middles of the tiles on which nobody can stand.</param>
internal sealed class LooseMounts(Vector2 size, Vector2[] rocks)
{
    /// <summary>In tiles per second.</summary>
    private const float Speed = 1.5f;

    /// <summary>
    /// It never goes straight on. Two waves bend its way to both sides of the shortest one, a short one and a long one, so far and for
    /// about so many seconds. Together that is 60 degrees at the most, so at least half of every step leads to the edge.
    /// </summary>
    private const float ShortBend = Mathf.Pi * 35 / 180;
    private const float LongBend = Mathf.Pi * 25 / 180;
    private const float ShortSeconds = 5;
    private const float LongSeconds = 16;

    /// <summary>How far it turns in a second, at the most.</summary>
    private const float Turning = 2;

    /// <summary>So far over the edge it is gone.</summary>
    private const float Beyond = 0.5f;

    /// <summary>How far it stays away from the middle of a rock, and for how many seconds. After that it walks through, or a corner of rocks could hold it.</summary>
    private const float RockRadius = 0.9f;
    private const float Patience = 20;

    /// <summary>
    /// How fast it turns aside while a rock holds it up, and back once it does not. Without this it would tread on the spot in front of
    /// one until its way bends elsewhere, which can take seconds.
    /// </summary>
    private const float TurningAside = 3;
    private const float TurningBack = 1;

    /// <summary>However much time passes between two pictures, nobody walks farther than this at once, in seconds.</summary>
    private const float LongestStep = 0.1f;

    private readonly List<LooseMount> _all = [];

    /// <summary>All that can be seen now.</summary>
    public IReadOnlyList<LooseMount> All => _all;

    /// <summary>A mount goes on as it was when its rider died.</summary>
    /// <param name="at">Where that was, in tiles.</param>
    public void Add(BattleActor rider, Vector2 at) => _all.Add(new LooseMount(rider, at, WayOut(at)));

    /// <param name="seconds">Time that has passed in the battle, and after its end time of the player.</param>
    public void Move(float seconds)
    {
        while (seconds > 0)
        {
            float step = Math.Min(seconds, LongestStep);
            seconds -= step;
            foreach (LooseMount mount in _all)
            {
                Move(mount, step);
            }

            _all.RemoveAll(mount => !new Rect2(Vector2.Zero, size).Grow(Beyond).HasPoint(mount.At));
        }
    }

    private void Move(LooseMount mount, float seconds)
    {
        mount.Age += seconds;
        mount.Turn(mount.WayOut.Angle() + BendOf(mount) + mount.Aside, (mount.Aside == 0 ? Turning : TurningAside) * seconds);
        Vector2 at = mount.At + (Vector2.FromAngle(mount.Pose.Facing) * Speed * seconds);
        Vector2? obstacle = null;
        if (mount.Age < Patience)
        {
            foreach (Vector2 rock in rocks)
            {
                Vector2 apart = at - rock;
                if (apart.LengthSquared() < RockRadius * RockRadius && apart != Vector2.Zero)
                {
                    at = rock + (apart.Normalized() * RockRadius);
                    obstacle = rock;
                }
            }
        }

        if (obstacle is { } inTheWay && mount.At.DistanceTo(at) < Speed * seconds * 0.8f)
        {
            mount.TurnAside(inTheWay, TurningAside * seconds);
        }
        else
        {
            mount.Aside = Mathf.MoveToward(mount.Aside, 0, TurningBack * seconds);
        }

        mount.Walk(at, Speed, seconds);
    }

    /// <summary>
    /// How far it looks away from the shortest way now. The waves are a little longer or shorter for each of them, so that two who have
    /// lost their riders side by side do not walk like one. The number of the figure decides, so nobody rolls dice for it.
    /// </summary>
    private static float BendOf(LooseMount mount)
    {
        float own = Mathf.PosMod(mount.Figure * 0.618f, 1);
        return (ShortBend * MathF.Sin((mount.Age * Mathf.Tau / (ShortSeconds + (3 * own))) + (mount.Figure * 1.7f)))
            + (LongBend * MathF.Sin((mount.Age * Mathf.Tau / (LongSeconds - (5 * own))) + (mount.Figure * 2.9f)));
    }

    /// <summary>Straight to the edge that is closest.</summary>
    private Vector2 WayOut(Vector2 at)
    {
        (float Far, Vector2 Way)[] edges = [(at.X, Vector2.Left), (at.Y, Vector2.Up), (size.X - at.X, Vector2.Right), (size.Y - at.Y, Vector2.Down)];
        return edges.MinBy(edge => edge.Far).Way;
    }
}

/// <summary>One of <see cref="LooseMounts"/>.</summary>
/// <param name="rider">Whoever has just died on it.</param>
/// <param name="at">Where it is, in tiles.</param>
/// <param name="wayOut">Where the closest edge of the field is.</param>
internal sealed class LooseMount(BattleActor rider, Vector2 at, Vector2 wayOut)
{
    private FigurePose _pose = rider.Pose;

    /// <summary>The number of its rider.</summary>
    public int Figure { get; } = rider.Figure.Id;

    /// <summary>The side whose colours it wears.</summary>
    public int Side { get; } = rider.Squad.Side;

    /// <summary>That of its rider, and only the mount in it is drawn.</summary>
    public LookDef Look { get; } = rider.Look;

    /// <summary>How much room it takes up, in tiles.</summary>
    public float Radius { get; } = (float)rider.Squad.Unit.Radius / BattlePoint.Tile;

    public Vector2 WayOut => wayOut;

    /// <summary>Where it is drawn, in tiles.</summary>
    public Vector2 At { get; private set; } = at;

    public FigurePose Pose => _pose;

    /// <summary>Its pictures, or null if the game draws it.</summary>
    public MountSprite? Sprite { get; } = rider.Parted is { } parted ? new MountSprite(parted.Mount, rider.Pose.Facing, rider.Figure.Id) : null;

    /// <summary>For how long it has been alone, in seconds.</summary>
    public float Age { get; set; }

    /// <summary>How far it looks away from where it would go, as an angle, to get past a rock.</summary>
    public float Aside { get; set; }

    public void Turn(float facing, float most) => _pose.Facing = Mathf.RotateToward(_pose.Facing, facing, most);

    /// <summary>Turns away from a rock, to the side to which it takes less, and goes on to that side until it is past all of them.</summary>
    public void TurnAside(Vector2 rock, float angle)
    {
        bool isLeft = Aside == 0 ? Vector2.FromAngle(_pose.Facing).Cross(rock - At) > 0 : Aside < 0;
        Aside = Math.Clamp(Aside + (isLeft ? -angle : angle), -Mathf.Pi, Mathf.Pi);
    }

    public void Walk(Vector2 at, float speed, float seconds)
    {
        float way = At.DistanceTo(at);
        Sprite?.Walk(_pose.Facing, way);
        _pose.Stride = Mathf.PosMod(_pose.Stride + (way * Mathf.Tau / BattleActor.StrideOfAnimals), Mathf.Tau);
        _pose.Breath += seconds * 2.2f;
        At = at;

        // Whatever the rider was in the middle of is soon over.
        Approach(ref _pose.Pace, speed / BattleActor.PaceOfAnimals, 7);
        Approach(ref _pose.Strike, 0, 4);
        Approach(ref _pose.Reel, 0, 4);
        Approach(ref _pose.Fall, 0, 4);
        Approach(ref _pose.Flash, 0, 6);

        void Approach(ref float value, float goal, float perSecond) => value = Mathf.MoveToward(value, goal, perSecond * seconds);
    }
}

/// <summary>Finds the picture that shows a mount without its rider. All that it ever does is walk.</summary>
/// <param name="facing">Where it looks in the beginning, as an angle on the ground.</param>
/// <param name="number">Two mounts with different numbers do not put down their feet together.</param>
internal sealed class MountSprite(UnitPictures pictures, float facing, int number) : ISpriteState
{
    private float _rounds = Mathf.PosMod(number * 0.31f, 1);

    public SpriteDef Sprites => pictures.Sprites;

    public Vector2 Size { get; } = SpritePlayer.SizeOf(pictures);

    public SpriteMotion Motion { get; } = WalkOf(pictures.Sprites);

    public int Frame => Math.Min((int)(_rounds * Motion.Frames), Motion.Frames - 1);

    public int View { get; private set; } = SpritePlayer.ViewOf(facing);

    public (SpriteSheet Sheet, int Frame)? Shown { get; set; }

    public static SpriteMotion WalkOf(SpriteDef sprites) => sprites.Motions.First(motion => motion.Action == SpriteAction.Walk);

    /// <param name="facing">Where it looks now.</param>
    /// <param name="way">How far it has gone, in tiles.</param>
    public void Walk(float facing, float way)
    {
        View = SpritePlayer.ViewOf(facing, View);
        _rounds = Mathf.PosMod(_rounds + (way * 1000 / Motion.Stride / Size.Y), 1);
    }
}
