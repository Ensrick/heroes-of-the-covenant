using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

/// <summary>What a figure is doing at one moment. Everything but the angles goes from 0 to 1.</summary>
internal struct FigurePose
{
    /// <summary>Where it looks, as an angle on the ground.</summary>
    public float Facing;

    /// <summary>Where it is in its stride, as an angle.</summary>
    public float Stride;

    /// <summary>How fast it walks. Whoever stands does not move the legs.</summary>
    public float Pace;

    /// <summary>From -1, with the weapon drawn back, over 0 at rest to 1, where the blow lands.</summary>
    public float Strike;

    /// <summary>1 right after a blow, and 0 once the way of the weapon cannot be seen any more.</summary>
    public float Swing;

    /// <summary>How far a bow is drawn or a javelin raised.</summary>
    public float Aim;

    /// <summary>Whether it holds what it shoots with, and not what it fights with.</summary>
    public bool Shoots;

    /// <summary>A spear or lance lowered against others.</summary>
    public float Lowered;

    /// <summary>Arms raised for a spell.</summary>
    public float Cast;

    /// <summary>How far it has been knocked back on its heels.</summary>
    public float Reel;

    /// <summary>1 lies on the ground.</summary>
    public float Fall;

    /// <summary>Lights up for a moment when it is hit.</summary>
    public float Flash;

    /// <summary>Grows dark on whoever has died.</summary>
    public float Shade;

    /// <summary>Slow movement of whoever stands around, as an angle.</summary>
    public float Breath;
}

/// <summary>A part of a body where it is drawn: everything as close as this to a line.</summary>
/// <param name="From">In tiles, like the rest.</param>
internal readonly record struct BodyPart(Vector3 From, Vector3 To, float Radius);

/// <summary>
/// Draws placeholder figures: simple bodies made of balls, turned to where they look and seen from the angle of the
/// <see cref="Ground"/>. Any direction and movement works without a single picture. Real art will replace it.
/// </summary>
internal sealed class FigureModel(Brush brush)
{
    /// <summary>How high a grown human stands, in tiles.</summary>
    public const float Height = 1.5f;

    private static readonly Color Metal = new("a9b0b8");
    private static readonly Color Wood = new("6e5034");
    private static readonly Color Leather = new("4a3829");
    private static readonly Color Bowstring = new("d9d4c4");
    private static readonly Color Line = new("1c1814");

    private readonly List<Ball> _balls = [];
    private readonly List<(int First, int Count, Color Color, int Corners)> _hulls = [];
    private readonly List<(float Nearness, int First, int Count)> _parts = [];
    private FigurePose _pose;
    private Vector2 _at;
    private Vector2 _ahead;
    private float _size;
    private float _girth;
    private float _lift;
    private float _lean;
    private float _tilt;
    private bool _fallsAside;
    private int _firstHull;

    /// <summary>Width of the dark lines around everything, in points of the view.</summary>
    public float Outline { get; set; } = 1.5f;

    /// <summary>How high a figure reaches above the ground, in tiles.</summary>
    public static float HeightOf(LookDef look)
    {
        float size = Share(look.Size);
        return look.Mount is { } mount ? BackOf(mount) + (Height * 0.62f * size) : look.Body == BodyShape.Person ? Height * size
            : look.Body == BodyShape.Horse ? 1.3f * size : 0.85f * size;
    }

    /// <param name="at">Where it stands, in tiles.</param>
    /// <param name="cloth">Colour of its side.</param>
    public void Draw(LookDef look, in FigurePose pose, Vector2 at, Color cloth)
    {
        Stand(look, pose, at);
        Color own = look.Cloth is { } dyed ? new Color(dyed) : cloth;
        if (look.Mount is { } mount)
        {
            // Mounts are as large as they are, whoever rides them.
            (_size, _girth) = (1, 1);
            Animal(mount, new Color(look.Hide), hasHorn: false, hasMane: mount == BodyShape.Horse, look.Armoured, cloth);
            Mount(look, mount);
            Person(look, own, cloth, isRiding: true);
        }
        else if (look.Body == BodyShape.Person)
        {
            Person(look, own, cloth, isRiding: false);
        }
        else
        {
            Animal(look.Body, new Color(look.Skin), look.Horn, look.Mane, isArmoured: false, cloth);
        }

        Paint();
        if (pose.Swing > 0 && look is { Body: BodyShape.Person, Weapon: not (WeaponShape.None or WeaponShape.Bow) } && pose.Fall <= 0)
        {
            Trail(look.Weapon, look.Mount is not null);
        }
    }

    /// <summary>Pale light where the weapon has just gone: a crescent behind a blade, and a streak along a thrust.</summary>
    private void Trail(WeaponShape weapon, bool isRiding)
    {
        ((Vector3 Hand, Vector3 Along) drawn, (Vector3 Hand, Vector3 Along) landed) = Blow(weapon, isRiding);
        if (IsThrust(weapon))
        {
            Vector3 tip = landed.Hand + (landed.Along * (weapon == WeaponShape.Lance ? 1.4f : 0.95f));
            Vector3 half = new(0, 0, 0.045f);
            Vector2 tail = View(tip - (landed.Along * 0.95f));
            brush.Quad(tail, tail, View(tip + half), View(tip - half), Pale(0), Pale(1));
            return;
        }

        const int Steps = 10;
        (float inner, float outer) = weapon switch
        {
            WeaponShape.Dagger => (0.1f, 0.38f),
            WeaponShape.Axe => (0.28f, 0.62f),
            _ => (0.2f, 0.68f),
        };

        // The blade turns evenly, from above the head to where it has landed.
        float first = MathF.Atan2(drawn.Along.Z, drawn.Along.X);
        float last = MathF.Atan2(landed.Along.Z, landed.Along.X);
        (Vector2 low, Vector2 high) = (default, default);
        for (int step = 0; step <= Steps; step++)
        {
            float part = (float)step / Steps;
            (float up, float ahead) = MathF.SinCos(Mathf.Lerp(first, last, part));
            Vector3 along = new Vector3(ahead, landed.Along.Y * part, up).Normalized();
            Vector3 hand = drawn.Hand.Lerp(landed.Hand, part);
            (Vector2 nextLow, Vector2 nextHigh) = (View(hand + (along * Mathf.Lerp(outer, inner, part))), View(hand + (along * outer)));
            if (step > 0)
            {
                brush.Quad(low, high, nextHigh, nextLow, Pale(part - (1f / Steps)), Pale(part));
            }

            (low, high) = (nextLow, nextHigh);
        }

        Color Pale(float part) => new(1, 0.98f, 0.9f, 0.85f * _pose.Swing * part);

        Vector2 View(Vector3 at) => Ground.ToView(Place(at));
    }

    /// <summary>Where the parts of a body are, so that a click on what is drawn finds it, also when it lies on the ground.</summary>
    public BodyPart[] PartsOf(LookDef look, in FigurePose pose, Vector2 at)
    {
        Stand(look, pose, at);
        if (!_fallsAside)
        {
            return OfPerson(0);
        }

        BodyShape shape = look.Mount ?? look.Body;
        if (look.Mount is not null)
        {
            (_size, _girth) = (1, 1);
        }

        (float back, float half) = BuildOf(shape);
        Vector3 nose = shape == BodyShape.Horse ? new Vector3(half + 0.44f, 0, back + 0.25f)
            : shape == BodyShape.Cat ? new Vector3(half + 0.32f, 0, back + 0.12f) : new Vector3(half + 0.39f, 0, back + 0.09f);
        BodyPart[] animal = [Between(new Vector3(-half, 0, back), new Vector3(half, 0, back), 0.2f), Between(new Vector3(half, 0, back), nose, 0.14f), Between(Vector3.Zero, new Vector3(0, 0, back), half)];
        if (look.Mount is not { } mount)
        {
            return animal;
        }

        Mount(look, mount);
        return [.. animal, .. OfPerson(0.6f)];

        BodyPart[] OfPerson(float from)
        {
            BodyPart body = Between(new Vector3(0, 0, from), new Vector3(0.02f, 0, 1.32f), 0.26f);
            return look.Shield == ShieldShape.None ? [body] : [body, Between(new Vector3(0.25f, -0.22f, 0.88f), new Vector3(0.25f, -0.22f, 0.88f), 0.25f)];
        }

        BodyPart Between(Vector3 one, Vector3 other, float radius) => new(Place(one), Place(other), radius * _size * MathF.Sqrt(_girth));
    }

    private void Stand(LookDef look, in FigurePose pose, Vector2 at)
    {
        _pose = pose;
        _at = at;
        _ahead = Vector2.FromAngle(pose.Facing);
        _tilt = pose.Fall * Mathf.Pi / 2;
        (_size, _girth, _lift, _lean) = (Share(look.Size), Share(look.Girth), 0, 0);
        _fallsAside = look.Mount is not null || look.Body != BodyShape.Person;
    }

    /// <summary>What follows is the rider, who sits on the back of the animal.</summary>
    private void Mount(LookDef look, BodyShape mount)
    {
        (_size, _girth) = (Share(look.Size), Share(look.Girth));
        _lift = BackOf(mount) - (0.6f * _size) + (0.03f * _pose.Pace * MathF.Abs(MathF.Sin(_pose.Stride)));
    }

    private static float Share(int points) => (float)points / FixedMath.Whole;

    /// <summary>Height of the saddle.</summary>
    private static float BackOf(BodyShape mount) => mount == BodyShape.Horse ? 0.86f : 0.6f;

    /// <summary>How high the back of an animal is, and half the way from its hind legs to its fore legs.</summary>
    private static (float Back, float Half) BuildOf(BodyShape animal) => animal switch
    {
        BodyShape.Horse => (0.74f, 0.36f),
        BodyShape.Cat => (0.55f, 0.38f),
        _ => (0.5f, 0.34f),
    };

    private void Person(LookDef look, Color own, Color side, bool isRiding)
    {
        Color skin = new(look.Skin);
        Color sleeve = look.Armoured ? Metal : own.Darkened(0.12f);
        Color trousers = look.Armoured ? Metal.Darkened(0.25f) : own.Darkened(0.45f);
        float swing = _pose.Pace * MathF.Sin(_pose.Stride);
        float bob = isRiding ? 0 : 0.03f * _pose.Pace * MathF.Abs(MathF.Cos(_pose.Stride));
        _lean = (0.14f * Math.Max(0, _pose.Strike)) - (0.06f * Math.Max(0, -_pose.Strike)) - (0.22f * _pose.Reel) + (isRiding ? 0.08f * _pose.Lowered : 0.05f * _pose.Pace);
        for (int leg = -1; leg <= 1; leg += 2)
        {
            Vector3 hip = new(0, 0.085f * leg, 0.68f + bob);
            Vector3 foot;
            Vector3 knee;
            if (isRiding)
            {
                (knee, foot) = (new Vector3(0.2f, 0.27f * leg, 0.5f), new Vector3(0.1f, 0.3f * leg, 0.2f));
            }
            else
            {
                float step = swing * leg;
                float raised = 0.12f * _pose.Pace * Math.Max(0, MathF.Cos(_pose.Stride) * leg);
                foot = new Vector3((0.3f * step) + (0.06f * Math.Abs(_pose.Strike) * leg), 0.1f * leg, 0.06f + raised);
                knee = ((hip + foot) / 2) + new Vector3(0.05f + raised, 0.02f * leg, 0.02f);
            }

            Part(knee, () =>
            {
                Add(trousers, 8, Body(hip, 0.085f), Body(knee, 0.072f));
                Add(look.Armoured ? Metal : Leather, 8, Body(knee, 0.07f), Body(foot, 0.055f));
                Add(Leather, 8, Body(foot, 0.055f), Body(foot + new Vector3(0.1f, 0, -0.01f), 0.045f));
            });
        }

        float breath = 0.008f * MathF.Sin(_pose.Breath);
        float chest = 1.02f + bob + breath;
        Part(new Vector3(0, 0, 0.88f), () =>
        {
            Add(own.Darkened(0.12f), 14, Body(new Vector3(0, -0.08f, 0.62f + bob), 0.105f), Body(new Vector3(0, 0.08f, 0.62f + bob), 0.105f),
                Body(new Vector3(0, -0.06f, 0.76f + bob), 0.1f), Body(new Vector3(0, 0.06f, 0.76f + bob), 0.1f));
            Add(Leather, 14, Body(new Vector3(0, -0.075f, 0.75f + bob), 0.1f), Body(new Vector3(0, 0.075f, 0.75f + bob), 0.1f));
            Add(own, 14, Body(new Vector3(0, -0.06f, 0.82f + bob), 0.1f), Body(new Vector3(0, 0.06f, 0.82f + bob), 0.1f),
                Body(new Vector3(0, -0.12f, chest), 0.12f), Body(new Vector3(0, 0.12f, chest), 0.12f));
        });
        if (look.Cape)
        {
            float flutter = 0.12f + (0.22f * _pose.Pace) + (0.02f * MathF.Sin(_pose.Breath * 1.7f));
            Color cape = look.Cloth is null ? side.Darkened(0.35f) : side;
            Part(new Vector3(-0.16f, 0, 0.7f), () => Add(
                cape, 12, Body(new Vector3(-0.12f, -0.13f, chest + 0.06f), 0.05f), Body(new Vector3(-0.12f, 0.13f, chest + 0.06f), 0.05f),
                Body(new Vector3(-0.1f - flutter, -0.17f, isRiding ? 0.62f : 0.3f), 0.05f), Body(new Vector3(-0.1f - flutter, 0.17f, isRiding ? 0.62f : 0.3f), 0.05f)));
        }

        Head(look, skin, chest);
        Arms(look, skin, sleeve, own, side, chest, swing, isRiding);
    }

    private void Head(LookDef look, Color skin, float chest)
    {
        Color hair = new(look.Hair);
        Vector3 head = new(0.02f, 0, chest + 0.28f);
        Part(head, () =>
        {
            Add(skin, 8, Body(head - new Vector3(0.01f, 0, 0.14f), 0.055f), Body(head, 0.055f));
            Add(skin, 14, Still(head, 0.125f));
        });
        if (look.Mane)
        {
            Vector3 chin = head + new Vector3(0.09f, 0, -0.08f);
            Part(chin + new Vector3(0.03f, 0, 0), () => Add(hair, 10, Still(chin, 0.075f), Still(chin + new Vector3(0.03f, 0, -0.13f), 0.04f)));
        }

        // A crest of hair or metal covers the top and the back, and leaves the face free.
        Vector3 crown = head + new Vector3(-0.055f, 0, 0.05f);
        Part(crown - new Vector3(0.02f, 0, 0), () => Add(look.Helmet ? Metal : hair, 14, Still(crown, look.Helmet ? 0.13f : 0.115f)));
        if (look.Horn)
        {
            for (int horn = -1; horn <= 1; horn += 2)
            {
                Vector3 root = crown + new Vector3(0, 0.11f * horn, 0.04f);
                Part(root, () => Add(Bowstring, 6, Still(root, 0.035f), Still(root + new Vector3(0, 0.1f * horn, 0.13f), 0.01f)));
            }
        }
    }

    private void Arms(LookDef look, Color skin, Color sleeve, Color own, Color side, float chest, float swing, bool isRiding)
    {
        bool shoots = _pose.Shoots && look.Shot != WeaponShape.None;
        WeaponShape weapon = shoots ? look.Shot : look.Weapon;
        bool hasShield = look.Shield != ShieldShape.None;

        // Every arm swings against the leg on its side.
        (Vector3 right, Vector3 along) = Grip(weapon, isRiding);
        Vector3 left = weapon == WeaponShape.Bow ? new Vector3(0.1f, -0.25f, 0.76f).Lerp(new Vector3(0.45f, -0.06f, 1.08f), _pose.Aim)
            : hasShield ? new Vector3(0.2f + (0.05f * _pose.Lowered), -0.2f, 0.88f)
            : isRiding ? new Vector3(0.28f, -0.08f, 0.78f)
            : new Vector3(0.06f + (0.16f * swing), -0.25f, 0.72f);
        if (weapon != WeaponShape.None && weapon != WeaponShape.Bow)
        {
            right -= new Vector3(0.12f * swing * (1 - Math.Min(1, Math.Abs(_pose.Strike) + _pose.Lowered)), 0, 0);
        }
        else if (weapon == WeaponShape.None)
        {
            right -= new Vector3(0.16f * swing, 0, 0);
        }

        right = right.Lerp(new Vector3(0.22f, 0.2f, 1.42f), _pose.Cast);
        left = left.Lerp(new Vector3(0.22f, -0.2f, 1.42f), _pose.Cast);
        Arm(new Vector3(0, 0.2f, chest + 0.03f), right, 1);
        Arm(new Vector3(0, -0.2f, chest + 0.03f), left, -1);
        Weapon(weapon, right, along, left);
        if (hasShield && !(shoots && weapon == WeaponShape.Bow))
        {
            Shield(look.Shield, left + new Vector3(0.07f, -0.03f, 0), side);
        }

        void Arm(Vector3 shoulder, Vector3 hand, int outward)
        {
            Vector3 elbow = ((shoulder + hand) / 2) + new Vector3(-0.06f, 0.05f * outward, -0.05f);
            Part(elbow, () =>
            {
                Add(sleeve, 8, Body(shoulder, 0.07f), Body(elbow, 0.055f));
                Add(sleeve, 8, Body(elbow, 0.055f), Body(hand, 0.045f));
                Add(skin, 8, Still(hand, 0.05f));
            });
            if (look.Armoured)
            {
                Part(shoulder + new Vector3(0, 0.02f * outward, 0.05f), () => Add(Metal, 10, Body(shoulder + new Vector3(0, 0.01f * outward, 0.02f), 0.095f)));
            }
            else
            {
                Part(shoulder, () => Add(own, 10, Body(shoulder, 0.078f)));
            }
        }
    }

    private static bool IsThrust(WeaponShape weapon) => weapon is WeaponShape.Spear or WeaponShape.Lance;

    /// <summary>How a weapon is held when it is drawn back for a blow, and when the blow lands.</summary>
    private static ((Vector3 Hand, Vector3 Along) Drawn, (Vector3 Hand, Vector3 Along) Landed) Blow(WeaponShape weapon, bool isRiding) => IsThrust(weapon)
        ? ((new Vector3(-0.12f, 0.25f, 0.98f), new Vector3(1, -0.05f, 0.05f)), (new Vector3(0.42f, 0.18f, 0.98f), new Vector3(1, -0.08f, -0.05f)))
        : ((new Vector3(-0.08f, 0.24f, 1.32f), new Vector3(-0.45f, 0, 0.89f)), (new Vector3(0.4f, 0.05f, isRiding ? 0.7f : 0.86f), new Vector3(0.9f, -0.3f, -0.3f)));

    /// <summary>Where the right hand is, and where the weapon in it points.</summary>
    private (Vector3 Hand, Vector3 Along) Grip(WeaponShape weapon, bool isRiding)
    {
        float back = Math.Max(0, -_pose.Strike);
        float forth = Math.Max(0, _pose.Strike);
        (Vector3 Hand, Vector3 Along) rest = weapon switch
        {
            WeaponShape.Spear or WeaponShape.Staff => (new Vector3(0.16f, 0.25f, 0.85f), new Vector3(0.08f, 0, 1)),
            WeaponShape.Lance => (new Vector3(0.18f, 0.25f, 0.8f), new Vector3(0.3f, 0.05f, 0.95f)),
            WeaponShape.Bow => (new Vector3(0.05f, 0.25f, 0.72f), Vector3.Right),
            WeaponShape.Javelin => (new Vector3(0.1f, 0.25f, 0.9f), new Vector3(0.5f, 0, 0.87f)),
            _ => (new Vector3(0.18f, 0.24f, 0.78f), new Vector3(0.55f, 0.05f, 0.83f)),
        };
        bool thrusts = IsThrust(weapon);
        ((Vector3 Hand, Vector3 Along) drawn, (Vector3 Hand, Vector3 Along) landed) = Blow(weapon, isRiding);
        (Vector3 hand, Vector3 along) = rest;
        hand = hand.Lerp(thrusts ? new Vector3(0.12f, 0.24f, 0.86f) : hand, _pose.Lowered);
        along = along.Lerp(thrusts ? new Vector3(1, -0.04f, isRiding ? -0.06f : 0.28f) : along, _pose.Lowered);
        (hand, along) = (hand.Lerp(drawn.Hand, back), along.Lerp(drawn.Along, back));
        (hand, along) = (hand.Lerp(landed.Hand, forth), along.Lerp(landed.Along, forth));
        if (weapon == WeaponShape.Bow)
        {
            hand = hand.Lerp(new Vector3(0.02f, 0.1f, 1.12f), _pose.Aim);
        }
        else if (weapon == WeaponShape.Javelin)
        {
            (hand, along) = (hand.Lerp(new Vector3(-0.1f, 0.24f, 1.36f), _pose.Aim), along.Lerp(new Vector3(1, -0.03f, 0.12f), _pose.Aim));
        }

        return (hand, along.Normalized());
    }

    private void Weapon(WeaponShape weapon, Vector3 hand, Vector3 along, Vector3 other)
    {
        switch (weapon)
        {
            case WeaponShape.Sword:
                Blade(0.62f, 0.03f);
                break;
            case WeaponShape.Dagger:
                Blade(0.34f, 0.024f);
                break;
            case WeaponShape.Spear:
                Pole(-0.7f, 0.9f, Metal, 0.17f, 0.035f);
                break;
            case WeaponShape.Lance:
                Pole(-0.45f, 1.35f, Metal, 0.18f, 0.035f);
                break;
            case WeaponShape.Javelin:
                Pole(-0.4f, 0.6f, Metal, 0.14f, 0.03f);
                break;
            case WeaponShape.Staff:
                Pole(-0.75f, 0.62f, null, 0, 0);
                Vector3 top = hand + (along * 0.66f);
                Part(top, () => Add(new Color("8fd0ff").Lightened(0.5f * _pose.Cast), 12, Body(top, 0.075f + (0.05f * _pose.Cast))));
                break;
            case WeaponShape.Axe:
                Pole(-0.2f, 0.52f, null, 0, 0);
                Vector3 edge = new Vector3(along.Z, 0, -along.X).Normalized();
                Vector3 neck = hand + (along * 0.43f);
                Part(neck, () => Add(
                    Metal, 8, Body(neck, 0.03f), Body(neck + (edge * 0.17f) + (along * 0.12f), 0.018f), Body(neck + (edge * 0.17f) - (along * 0.12f), 0.018f)));
                break;
            case WeaponShape.Club:
                Part(hand + (along * 0.35f), () => Add(Wood, 10, Body(hand - (along * 0.12f), 0.035f), Body(hand + (along * 0.62f), 0.085f)));
                break;
            case WeaponShape.Bow:
                Bow(other, hand);
                break;
            default:
                break;
        }

        void Blade(float length, float width) => Part(hand + (along * length / 2), () =>
        {
            Vector3 across = new Vector3(along.Z, 0, -along.X).Normalized() * 0.075f;
            Add(Leather, 6, Body(hand - (along * 0.1f), 0.025f), Body(hand, 0.025f));
            Add(Metal.Lightened(0.35f), 6, Body(hand + (along * 0.06f), width), Body(hand + (along * length), 0.012f));
            Add(Metal.Darkened(0.3f), 6, Body(hand + (along * 0.05f) - across, 0.018f), Body(hand + (along * 0.05f) + across, 0.018f));
        });

        void Pole(float from, float to, Color? tip, float tipLength, float tipWidth) => Part(hand + (along * (from + to) / 2), () =>
        {
            Add(Wood, 6, Body(hand + (along * from), 0.02f), Body(hand + (along * to), 0.02f));
            if (tip is { } color)
            {
                Add(color, 6, Body(hand + (along * to), tipWidth), Body(hand + (along * (to + tipLength)), 0.006f));
            }
        });
    }

    /// <summary>The bow is in the left hand, and the right one draws the string.</summary>
    private void Bow(Vector3 grip, Vector3 fingers)
    {
        float bend = 0.1f + (0.1f * _pose.Aim);
        Vector3 up = new(0.1f * (1 - _pose.Aim), 0, 1);
        Vector3 top = grip + (up * 0.44f) - new Vector3(bend, 0, 0);
        Vector3 bottom = grip - (up * 0.44f) - new Vector3(bend, 0, 0);
        Vector3 upper = grip + (up * 0.24f) - new Vector3(bend * 0.25f, 0, 0);
        Vector3 lower = grip - (up * 0.24f) - new Vector3(bend * 0.25f, 0, 0);
        Vector3 nock = ((top + bottom) / 2).Lerp(fingers, _pose.Aim);
        Part(grip + new Vector3(0.05f, 0, 0), () =>
        {
            Add(Bowstring, 4, Body(top, 0.006f), Body(nock, 0.006f));
            Add(Bowstring, 4, Body(nock, 0.006f), Body(bottom, 0.006f));
            Add(Wood, 6, Body(top, 0.014f), Body(upper, 0.022f));
            Add(Wood, 6, Body(upper, 0.022f), Body(lower, 0.022f));
            Add(Wood, 6, Body(lower, 0.022f), Body(bottom, 0.014f));
            if (_pose.Aim > 0.3f)
            {
                Add(Bowstring, 4, Body(nock, 0.01f), Body(grip + new Vector3(0.2f, 0, 0.02f), 0.01f));
            }
        });
    }

    private void Shield(ShieldShape shape, Vector3 centre, Color color)
    {
        // It looks ahead and a little to the left.
        Vector3 across = new(-0.35f, -0.94f, 0);
        Vector3 up = Vector3.Back;
        Part(centre + new Vector3(0.1f, -0.05f, 0), () =>
        {
            if (shape == ShieldShape.Round)
            {
                Plate(0.27f, 0.27f, 0, Metal.Darkened(0.15f));
                Plate(0.225f, 0.225f, 0.02f, color);
                Add(Metal, 10, Body(centre + (Ahead() * 0.05f), 0.06f));
            }
            else
            {
                Tall(0.24f, 0.36f, 0, Metal.Darkened(0.15f));
                Tall(0.195f, 0.315f, 0.02f, color);
            }
        });

        Vector3 Ahead() => new(0.94f, -0.35f, 0);

        void Plate(float width, float height, float before, Color fill)
        {
            Ball[] rim = new Ball[12];
            for (int corner = 0; corner < rim.Length; corner++)
            {
                (float sin, float cos) = MathF.SinCos(corner * Mathf.Tau / rim.Length);
                rim[corner] = Body(centre + (Ahead() * before) + (across * width * cos) + (up * height * sin), 0.012f);
            }

            Add(fill, 14, rim);
        }

        // Straight above and pointed below.
        void Tall(float width, float height, float before, Color fill)
        {
            Vector3 middle = centre + (Ahead() * before);
            Add(
                fill, 14, Body(middle - (across * width) + (up * height), 0.012f), Body(middle + (across * width) + (up * height), 0.012f),
                Body(middle - (across * width) - (up * height * 0.25f), 0.012f), Body(middle + (across * width) - (up * height * 0.25f), 0.012f),
                Body(middle - (up * height * 1.15f), 0.012f));
        }
    }

    private void Animal(BodyShape shape, Color hide, bool hasHorn, bool hasMane, bool isArmoured, Color side)
    {
        bool isHorse = shape == BodyShape.Horse;
        bool isCat = shape == BodyShape.Cat;
        (float back, float half) = BuildOf(shape);
        float thick = isHorse ? 0.17f : isCat ? 0.15f : 0.125f;
        float gallop = _pose.Pace;
        float bob = 0.05f * gallop * MathF.Sin(_pose.Stride);
        float lunge = (0.18f * Math.Max(0, _pose.Strike)) - (0.1f * Math.Max(0, -_pose.Strike)) - (0.12f * _pose.Reel);
        _lean = 0;
        Color dark = hide.Darkened(0.45f);
        for (int end = -1; end <= 1; end += 2)
        {
            for (int leg = -1; leg <= 1; leg += 2)
            {
                // The legs of a gallop: both hind ones nearly together, then both fore ones.
                float phase = _pose.Stride + (end > 0 ? 0 : 2.4f) + (leg * 0.35f);
                float step = gallop * MathF.Sin(phase);
                float raised = 0.14f * gallop * Math.Max(0, MathF.Cos(phase));
                Vector3 hip = new((half * end) + (0.02f * end) + lunge, 0.09f * leg, back - 0.05f + (bob * end));
                Vector3 foot = new((half * end) + (0.3f * step) + (0.3f * lunge), 0.1f * leg, 0.04f + raised);
                Vector3 knee = ((hip + foot) / 2) + new Vector3(isHorse && end > 0 ? 0.05f * gallop : -0.05f * end, 0, raised * 0.4f);
                Part(knee, () =>
                {
                    Add(hide, 8, Body(hip, thick * 0.55f), Body(knee, thick * 0.33f));
                    Add(hide, 8, Body(knee, thick * 0.32f), Body(foot, thick * 0.26f));
                    Add(isHorse ? dark : hide, 6, Body(foot, thick * 0.3f), Body(foot + new Vector3(0.04f, 0, -0.01f), thick * 0.26f));
                });
            }
        }

        Vector3 rump = new(-half + lunge, 0, back - bob);
        Vector3 chest = new(half + lunge, 0, back + 0.02f + bob);
        Part(new Vector3(0, 0, back), () => Add(hide, 16, Body(rump, thick), Body(chest, thick * 1.05f)));
        Vector3 tailRoot = rump + new Vector3(-thick, 0, 0.06f);
        Vector3 tailEnd = tailRoot + (isHorse ? new Vector3(-0.12f - (0.18f * gallop), 0, -0.38f + (0.2f * gallop))
            : isCat ? new Vector3(-0.32f, 0.05f * MathF.Sin(_pose.Breath), -0.1f) : new Vector3(-0.25f, 0, -0.14f + (0.14f * gallop)));
        Part(tailRoot.Lerp(tailEnd, 0.5f), () => Add(isHorse ? dark : hide, 8, Body(tailRoot, isCat ? 0.025f : 0.04f), Body(tailEnd, isHorse ? 0.05f : isCat ? 0.03f : 0.035f)));

        float reach = 0.1f * Math.Max(0, _pose.Strike);
        Vector3 nape = chest + (isHorse ? new Vector3(0.24f + reach, 0, 0.4f - reach) : isCat ? new Vector3(0.2f + reach, 0, 0.14f - (reach / 2)) : new Vector3(0.21f + reach, 0, 0.13f - (reach / 2)));
        Vector3 nose = nape + (isHorse ? new Vector3(0.2f, 0, -0.17f) : isCat ? new Vector3(0.12f, 0, -0.045f) : new Vector3(0.18f, 0, -0.06f));
        float head = isHorse ? 0.085f : isCat ? 0.115f : 0.09f;
        Part(chest.Lerp(nape, 0.5f), () => Add(hide, 10, Body(chest + new Vector3(0.02f, 0, 0.04f), thick * 0.75f), Body(nape, head * 0.95f)));
        if (hasMane && isCat)
        {
            Part(nape - new Vector3(0.05f, 0, 0.02f), () => Add(hide.Darkened(0.45f), 14, Body(nape - new Vector3(0.06f, 0, 0.03f), 0.2f)));
        }
        else if (hasMane)
        {
            Color mane = hasHorn ? hide.Lightened(0.5f) : dark;
            Part(chest.Lerp(nape, 0.6f) + new Vector3(-0.05f, 0, 0.08f), () => Add(mane, 8, Body(chest + new Vector3(-0.08f, 0, 0.17f), 0.035f), Body(nape + new Vector3(-0.04f, 0, 0.08f), 0.045f)));
        }

        Part(nape.Lerp(nose, 0.5f) + new Vector3(0.05f, 0, 0), () =>
        {
            Add(isArmoured ? Metal : hide, 12, Body(nape, head), Body(nose, head * (isHorse ? 0.68f : isCat ? 0.7f : 0.45f)));
            for (int ear = -1; ear <= 1; ear += 2)
            {
                Vector3 root = nape + new Vector3(-0.02f, head * 0.6f * ear, head * 0.8f);
                Add(hide, 6, Body(root, 0.03f), Body(root + new Vector3(0, 0.01f * ear, isCat ? 0.04f : 0.08f), 0.012f));
            }

            Add(dark, 6, Body(nose + new Vector3(head * 0.5f, 0, 0), 0.025f));
            if (hasHorn)
            {
                Add(new Color("f3e2a0"), 6, Body(nape + new Vector3(0.08f, 0, 0.05f), 0.025f), Body(nape + new Vector3(0.3f, 0, 0.3f), 0.006f));
            }
        });

        // A blanket in the colours of its side, so that everybody can tell whose animal it is.
        Part(new Vector3(0, 0, back + 0.02f), () => Add(
            side, 12, Body(new Vector3(-0.1f + lunge, -thick * 0.55f, back + (thick * 0.62f)), thick * 0.4f), Body(new Vector3(0.1f + lunge, -thick * 0.55f, back + (thick * 0.62f)), thick * 0.4f),
            Body(new Vector3(-0.1f + lunge, thick * 0.55f, back + (thick * 0.62f)), thick * 0.4f), Body(new Vector3(0.1f + lunge, thick * 0.55f, back + (thick * 0.62f)), thick * 0.4f)));
    }

    /// <summary>A ball that grows with the girth of the figure.</summary>
    private Ball Body(Vector3 at, float radius) => new(Place(at), radius * _size * MathF.Sqrt(_girth));

    /// <summary>A ball that does not, like a head.</summary>
    private Ball Still(Vector3 at, float radius) => new(Place(at), radius * _size);

    /// <summary>
    /// From the figure to the field: it leans, falls backwards from its heels, or on its side if it has four legs, turns and
    /// stands where it is.
    /// </summary>
    private Vector3 Place(Vector3 at)
    {
        float up = at.Z + (_lift / _size);
        float x = (at.X + (_lean * at.Z)) * _size;
        float y = at.Y * _girth * _size;
        float z = up * _size;
        if (_tilt > 0 && _fallsAside)
        {
            (float sin, float cos) = MathF.SinCos(_tilt);
            (y, z) = ((y * cos) - (z * sin) + (0.3f * sin), (z * cos) + ((y + 0.15f) * sin * 0.6f));
        }
        else if (_tilt > 0)
        {
            (float sin, float cos) = MathF.SinCos(_tilt);
            (x, z) = ((x * cos) - (z * sin), (z * cos) + (Math.Abs(x) * sin * 0.4f));
        }

        return new Vector3(_at.X + (x * _ahead.X) - (y * _ahead.Y), _at.Y + (x * _ahead.Y) + (y * _ahead.X), Math.Max(z, 0.02f));
    }

    /// <summary>Hulls that belong together. Nearer parts cover those behind them, and the lines around a part lie below all of it.</summary>
    /// <param name="middle">Decides how near it is.</param>
    private void Part(Vector3 middle, Action add)
    {
        _firstHull = _hulls.Count;
        add();
        _parts.Add((Ground.Nearness(Place(middle)), _firstHull, _hulls.Count - _firstHull));
    }

    private void Add(Color color, int corners, params ReadOnlySpan<Ball> balls)
    {
        _hulls.Add((_balls.Count, balls.Length, color.Darkened(0.4f * _pose.Shade).Lerp(Colors.White, 0.2f * _pose.Flash), corners));
        _balls.AddRange(balls);
    }

    private void Paint()
    {
        _parts.Sort((one, other) => one.Nearness.CompareTo(other.Nearness));
        ReadOnlySpan<Ball> balls = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_balls);
        foreach ((_, int first, int count) in _parts)
        {
            for (int hull = first; hull < first + count; hull++)
            {
                (int start, int length, _, int corners) = _hulls[hull];
                brush.Hull(balls.Slice(start, length), Line, Outline, corners, isFlat: true);
            }

            for (int hull = first; hull < first + count; hull++)
            {
                (int start, int length, Color color, int corners) = _hulls[hull];
                brush.Hull(balls.Slice(start, length), color, 0, corners);
            }
        }

        _parts.Clear();
        _hulls.Clear();
        _balls.Clear();
    }
}
