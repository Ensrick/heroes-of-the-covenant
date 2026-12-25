using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>
/// What figures carry. All of it is larger than in life, and whoever looks on sees the broad side of every blade and head.
/// Otherwise an axe would be a stick at the size of a battle, and nobody could tell who has shields and who fights with both hands.
/// </content>
internal sealed partial class FigureModel
{
    /// <summary>Where the middle of a shield is while nobody strikes.</summary>
    private static readonly Vector3 ShieldAt = new(0.27f, -0.29f, 0.88f);

    private static readonly Color Steel = new("d3d9df");
    private static readonly Color Brass = new("c99b3f");
    private static readonly Color Gilt = new("f0c04a");

    /// <summary>For the rim of a shield, which may be yellow itself.</summary>
    private static readonly Color OldGold = new("b9821f");

    /// <summary>One sees by the edges of a weapon and by the rim of a shield that both are finely made, and by the helmet, too, that nobody has better ones.</summary>
    private const int FinelyMade = 2;
    private const int MasterlyMade = 3;

    private int _craft;

    /// <summary>The colour of the element in which consecrated weapons shine, or null for all others.</summary>
    private Color? _glow;

    private Color Edge => Shining(_craft >= FinelyMade ? Gilt : Steel);

    /// <summary>
    /// The part of a weapon that shines once it is consecrated: the edge, the head or the ends of a bow. It is a stand-in until somebody
    /// has decided what that shall look like.
    /// </summary>
    private Color Shining(Color usual) => _glow is { } glow ? usual.Lerp(glow, 0.8f) : usual;

    private static bool IsThrust(WeaponShape weapon) => weapon is WeaponShape.Spear or WeaponShape.Lance;

    /// <summary>How far a weapon reaches from the hand.</summary>
    private static float LengthOf(WeaponShape weapon, bool isGreat) => weapon switch
    {
        WeaponShape.Lance => 1.55f,
        WeaponShape.Dagger => 0.4f,
        WeaponShape.Spear => isGreat ? 1.4f : 1.1f,
        _ => isGreat ? 1.08f : 0.72f,
    };

    /// <summary>Where the left hand holds what needs both, as a way along it from the right one.</summary>
    private static float SecondHandOn(WeaponShape weapon) => weapon switch
    {
        WeaponShape.Crossbow => 0.27f,
        WeaponShape.Spear => 0.36f,
        _ => -0.22f,
    };

    /// <summary>How a weapon is held when it is drawn back for a blow, and when the blow lands.</summary>
    private static ((Vector3 Hand, Vector3 Along) Drawn, (Vector3 Hand, Vector3 Along) Landed) Blow(WeaponShape weapon, bool isGreat, bool isRiding) => (IsThrust(weapon), isGreat) switch
    {
        (true, false) => ((new Vector3(-0.12f, 0.25f, 0.98f), new Vector3(1, -0.05f, 0.05f)), (new Vector3(0.42f, 0.18f, 0.98f), new Vector3(1, -0.08f, -0.05f))),
        (true, true) => ((new Vector3(-0.24f, 0.24f, 0.92f), new Vector3(1, -0.12f, 0.1f)), (new Vector3(0.2f, 0.17f, 0.95f), new Vector3(1, -0.12f, -0.02f))),
        (false, false) => ((new Vector3(-0.08f, 0.24f, 1.32f), new Vector3(-0.45f, 0, 0.89f)), (new Vector3(0.4f, 0.05f, isRiding ? 0.7f : 0.86f), new Vector3(0.9f, -0.3f, -0.3f))),
        (false, true) => ((new Vector3(-0.02f, 0.13f, 1.42f), new Vector3(-0.5f, 0.05f, 0.86f)), (new Vector3(0.44f, 0.02f, 0.84f), new Vector3(0.92f, -0.2f, -0.32f))),
    };

    /// <summary>Where the right hand is, and where the weapon in it points.</summary>
    private (Vector3 Hand, Vector3 Along) Grip(WeaponShape weapon, bool isGreat, bool isRiding)
    {
        float back = Math.Max(0, -_pose.Strike);
        float forth = Math.Max(0, _pose.Strike);
        (Vector3 Hand, Vector3 Along) rest = weapon switch
        {
            WeaponShape.Spear when isGreat => (new Vector3(0.18f, 0.21f, 0.78f), new Vector3(0.05f, 0, 1)),

            // It leans to the left, away from the crown on a card and from the flag on the map. A broad head stands beside the face
            // and above it, and never in front of it.
            WeaponShape.Axe or WeaponShape.Mace or WeaponShape.Hammer when isGreat => (new Vector3(0.18f, -0.06f, 0.82f), new Vector3(0.02f, -0.34f, 0.94f)),
            _ when isGreat => (new Vector3(0.18f, -0.06f, 0.86f), new Vector3(0.06f, -0.2f, 0.975f)),
            WeaponShape.Spear or WeaponShape.Staff => (new Vector3(0.16f, 0.25f, 0.85f), new Vector3(0.08f, 0, 1)),
            WeaponShape.Lance => (new Vector3(0.18f, 0.25f, 0.8f), new Vector3(0.3f, 0.05f, 0.95f)),
            WeaponShape.Bow => (new Vector3(0.05f, 0.25f, 0.72f), Vector3.Right),
            WeaponShape.Crossbow => (new Vector3(0.2f, 0.17f, 0.7f), new Vector3(0.22f, -0.7f, 0.68f)),
            WeaponShape.Javelin => (new Vector3(0.12f, 0.27f, 0.88f), new Vector3(0.28f, 0.08f, 0.96f)),
            _ => (new Vector3(0.18f, 0.27f, 0.8f), new Vector3(0.28f, 0.2f, 0.94f)),
        };
        bool thrusts = IsThrust(weapon);
        ((Vector3 Hand, Vector3 Along) drawn, (Vector3 Hand, Vector3 Along) landed) = Blow(weapon, isGreat, isRiding);
        (Vector3 hand, Vector3 along) = rest;
        hand = hand.Lerp(thrusts ? new Vector3(isGreat ? 0 : 0.12f, 0.24f, 0.86f) : hand, _pose.Lowered);
        along = along.Lerp(thrusts ? new Vector3(1, -0.04f, isRiding ? -0.06f : 0.28f) : along, _pose.Lowered);
        (hand, along) = (hand.Lerp(drawn.Hand, back), along.Lerp(drawn.Along, back));
        (hand, along) = (hand.Lerp(landed.Hand, forth), along.Lerp(landed.Along, forth));
        ((Vector3 Hand, Vector3 Along) aimed, bool canAim) = weapon switch
        {
            WeaponShape.Bow => ((new Vector3(0.02f, 0.1f, 1.12f), along), true),
            WeaponShape.Crossbow => ((new Vector3(0.12f, 0.1f, 1.16f), new Vector3(1, -0.06f, 0.02f)), true),
            WeaponShape.Javelin => ((new Vector3(-0.1f, 0.24f, 1.36f), new Vector3(1, -0.03f, 0.12f)), true),
            WeaponShape.ThrowingAxe => ((new Vector3(-0.12f, 0.24f, 1.36f), new Vector3(-0.5f, 0, 0.86f)), true),
            _ => (default, false),
        };
        (hand, along) = canAim ? (hand.Lerp(aimed.Hand, _pose.Aim), along.Lerp(aimed.Along, _pose.Aim)) : (hand, along);
        return (hand, along.Normalized());
    }

    /// <summary>
    /// Across a weapon, and up along it, as whoever looks on sees both at their full size. So a head is as large when its haft
    /// points at them. Its edge is ahead, as far as there is one.
    /// </summary>
    private (Vector3 Across, Vector3 Up) Broad(Vector3 along)
    {
        // Straight at whoever looks, turned as the figure is.
        Vector2 near = new(0.61237f, 0.61237f);
        Vector3 viewer = new(_ahead.Dot(near), _ahead.Cross(near), 0.5f);
        Vector3 edge = new Vector3(along.Z, 0, -along.X).Normalized();
        Vector3 across = along.Cross(viewer);
        across = across.LengthSquared() < 0.02f ? edge : across.Normalized() * (across.Dot(edge) < 0 ? -1 : 1);
        Vector3 up = across.Cross(viewer).Normalized();
        return (across, up.Dot(along) < 0 ? -up : up);
    }

    private void Weapon(WeaponShape weapon, bool isGreat, Vector3 hand, Vector3 along, Vector3 other)
    {
        (Vector3 broad, Vector3 upright) = Broad(along);
        switch (weapon)
        {
            case WeaponShape.Sword when isGreat:
                Blade(1.12f, 0.062f, guard: 0.17f, hilt: 0.32f);
                break;
            case WeaponShape.Sword:
                Blade(0.72f, 0.048f, guard: 0.115f, hilt: 0.1f);
                break;
            case WeaponShape.Dagger:
                Blade(0.38f, 0.036f, guard: 0.065f, hilt: 0.08f);
                break;
            case WeaponShape.Spear when isGreat:
                Pole(-0.72f, 1.06f, tip: 0.42f, wide: 0.1f);
                break;
            case WeaponShape.Spear:
                Pole(-0.7f, 0.86f, tip: 0.26f, wide: 0.06f);
                break;
            case WeaponShape.Lance:
                Pole(-0.45f, 1.35f, tip: 0.24f, wide: 0.055f);
                break;
            case WeaponShape.Javelin:
                Pole(-0.42f, 0.56f, tip: 0.2f, wide: 0.045f);
                break;
            case WeaponShape.Staff:
                Haft(-0.75f, 0.62f, 0.022f);
                Vector3 top = hand + (along * 0.66f);
                Part(top, () => Add(new Color("8fd0ff").Lightened(0.5f * _pose.Cast), 12, Body(top, 0.075f + (0.05f * _pose.Cast))));
                break;
            case WeaponShape.Axe:
                Haft(isGreat ? -0.34f : -0.2f, isGreat ? 1 : 0.64f, 0.026f);
                AxeHead(isGreat ? 0.82f : 0.5f, isGreat ? 1.35f : 1, hasTwoEdges: isGreat);
                break;
            case WeaponShape.ThrowingAxe:
                Haft(-0.12f, 0.36f, 0.022f);
                AxeHead(0.27f, 0.72f, hasTwoEdges: false);
                break;
            case WeaponShape.Mace:
                Haft(isGreat ? -0.34f : -0.2f, isGreat ? 0.86f : 0.5f, 0.026f);
                MaceHead(isGreat ? 0.92f : 0.56f, isGreat ? 1.4f : 1);
                break;
            case WeaponShape.Hammer:
                Haft(isGreat ? -0.34f : -0.2f, isGreat ? 1.05f : 0.6f, 0.026f);
                HammerHead(isGreat ? 0.96f : 0.54f, isGreat ? 1.4f : 1);
                break;
            case WeaponShape.Club:
                Part(hand + (along * 0.35f), () => Add(Wood, 10, Body(hand - (along * 0.12f), 0.035f), Body(hand + (along * 0.62f), 0.085f)));
                break;
            case WeaponShape.Bow:
                Bow(other, hand);
                break;
            case WeaponShape.Crossbow:
                Crossbow(hand, along);
                break;
            default:
                break;
        }

        // A point beside the middle of the weapon.
        Vector3 At(float far, float aside) => hand + (along * far) + (broad * aside);

        // A point on the head of a weapon, as somebody sees it who looks at its broad side.
        Vector3 On(float far, float up, float aside) => hand + (along * far) + (upright * up) + (broad * aside);

        void Blade(float length, float wide, float guard, float hilt) => Part(hand + (along * length / 2), () =>
        {
            Add(Leather, 6, Body(At(-hilt, 0), 0.027f), Body(hand, 0.027f));
            Add(Edge, 8, Body(At(0.05f, -wide), 0.008f), Body(At(0.05f, wide), 0.008f), Body(At(length * 0.8f, -wide * 0.8f), 0.008f), Body(At(length * 0.8f, wide * 0.8f), 0.008f), Body(At(length, 0), 0.006f));
            Add(Brass, 6, Body(At(0.04f, -guard), 0.024f), Body(At(0.04f, guard), 0.024f));
            Add(Brass, 8, Body(At(-hilt - 0.02f, 0), 0.036f));
        });

        void Haft(float from, float to, float thick) => Part(hand + (along * (from + to) / 2), () => Add(Wood, 6, Body(At(from, 0), thick), Body(At(to, 0), thick)));

        void Pole(float from, float to, float tip, float wide) => Part(hand + (along * (from + to) / 2), () =>
        {
            Add(Wood, 6, Body(At(from, 0), 0.022f), Body(At(to, 0), 0.022f));
            Add(Edge, 8, Body(At(to, 0), 0.018f), Body(At(to + (tip * 0.35f), -wide), 0.006f), Body(At(to + (tip * 0.35f), wide), 0.006f), Body(At(to + tip, 0), 0.006f));
        });

        // Narrow at the haft and wide at its bright, round edge.
        void AxeHead(float far, float size, bool hasTwoEdges) => Part(At(far, 0.02f), () =>
        {
            float half = 0.19f * size;
            for (int side = 1; side >= (hasTwoEdges ? -1 : 1); side -= 2)
            {
                float deep = 0.2f * size * side;
                Add(
                    Metal.Darkened(0.12f), 12, Body(On(far, half * -0.3f, 0), 0.01f), Body(On(far, half * 0.3f, 0), 0.01f), Body(On(far, half * -0.85f, deep), 0.01f), Body(On(far, half * 0.85f, deep), 0.01f));
                Add(
                    Edge, 16, Body(On(far, -half, deep * 0.95f), 0.006f), Body(On(far, half, deep * 0.95f), 0.006f), Body(On(far, half * -0.55f, deep * 1.33f), 0.006f), Body(On(far, half * 0.55f, deep * 1.33f), 0.006f),
                    Body(On(far, 0, deep * 1.45f), 0.006f));
            }

            Add(Metal.Darkened(0.45f), 8, Body(On(far, half * -0.35f, 0), 0.036f), Body(On(far, half * 0.35f, 0), 0.036f));
            if (!hasTwoEdges)
            {
                Add(Metal.Darkened(0.45f), 6, Body(At(far, 0), 0.036f), Body(At(far, -0.1f * size), 0.014f));
            }
        });

        // A ball with ribs all around it.
        void MaceHead(float far, float size) => Part(At(far, 0), () =>
        {
            for (int rib = 0; rib < 3; rib++)
            {
                (float up, float aside) = MathF.SinCos(rib * Mathf.Pi / 3);
                (up, aside) = (up * 0.155f * size, aside * 0.155f * size);
                Add(Edge, 6, Body(On(far, -up, -aside), 0.022f * size), Body(On(far, up, aside), 0.022f * size));
            }

            Add(Metal.Darkened(0.3f), 12, Body(At(far, 0), 0.098f * size));
        });

        // A block across the haft with bright faces.
        void HammerHead(float far, float size) => Part(At(far, 0.02f), () =>
        {
            float half = 0.085f * size;
            float reach = 0.2f * size;
            Block(-reach, reach, half, Metal.Darkened(0.35f));
            Block(-reach - (0.02f * size), -reach + (0.045f * size), half * 1.2f, Edge);
            Block(reach - (0.045f * size), reach + (0.02f * size), half * 1.2f, Edge);

            void Block(float from, float to, float high, Color color) =>
                Add(color, 12, Body(On(far, -high, from), 0.01f), Body(On(far, high, from), 0.01f), Body(On(far, -high, to), 0.01f), Body(On(far, high, to), 0.01f));
        });
    }

    /// <summary>The bow is in the left hand, and the right one draws the string.</summary>
    private void Bow(Vector3 grip, Vector3 fingers)
    {
        float bend = 0.1f + (0.1f * _pose.Aim);
        Vector3 up = new(0.1f * (1 - _pose.Aim), 0, 1);
        Vector3 top = grip + (up * 0.52f) - new Vector3(bend * 1.2f, 0, 0);
        Vector3 bottom = grip - (up * 0.52f) - new Vector3(bend * 1.2f, 0, 0);
        Vector3 upper = grip + (up * 0.28f) - new Vector3(bend * 0.25f, 0, 0);
        Vector3 lower = grip - (up * 0.28f) - new Vector3(bend * 0.25f, 0, 0);
        Vector3 nock = ((top + bottom) / 2).Lerp(fingers, _pose.Aim);
        Part(grip + new Vector3(0.05f, 0, 0), () =>
        {
            Add(Bowstring, 4, Body(top, 0.006f), Body(nock, 0.006f));
            Add(Bowstring, 4, Body(nock, 0.006f), Body(bottom, 0.006f));
            Color limb = Shining(_craft >= FinelyMade ? Gilt : Wood);
            Add(limb, 6, Body(top, 0.018f), Body(upper, 0.03f));
            Add(Wood, 6, Body(upper, 0.03f), Body(lower, 0.03f));
            Add(limb, 6, Body(lower, 0.03f), Body(bottom, 0.018f));
            if (_pose.Aim > 0.3f)
            {
                Add(Bowstring, 4, Body(nock, 0.01f), Body(grip + new Vector3(0.2f, 0, 0.02f), 0.01f));
            }
        });
    }

    /// <summary>A stock in both hands, and a short bow of steel across its end.</summary>
    private void Crossbow(Vector3 hand, Vector3 along)
    {
        // Level when they aim, and otherwise turned so that one sees what it is.
        Vector3 level = along.Cross(Vector3.Back).Normalized();
        Vector3 broad = Broad(along).Across;
        Vector3 across = (broad * (broad.Dot(level) < 0 ? -1 : 1)).Lerp(level, _pose.Aim).Normalized();
        Vector3 front = hand + (along * 0.44f);
        Vector3 nock = front - (along * Mathf.Lerp(0.12f, 0.26f, _pose.Aim));
        Part(hand + (along * 0.2f), () =>
        {
            Add(Wood, 8, Body(hand - (along * 0.2f) - new Vector3(0, 0, 0.03f), 0.045f), Body(hand, 0.034f));
            Add(Wood, 8, Body(hand, 0.034f), Body(front, 0.032f));
        });
        Part(front, () =>
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 end = front + (across * 0.3f * side) - (along * 0.12f);
                Add(Bowstring, 4, Body(end, 0.007f), Body(nock, 0.007f));
                Add(Shining(_craft >= FinelyMade ? Gilt : Metal.Darkened(0.2f)), 6, Body(front, 0.034f), Body(end, 0.018f));
            }

            if (_pose.Aim > 0.3f)
            {
                Add(Steel, 4, Body(nock, 0.012f), Body(front + (along * 0.08f), 0.012f));
            }
        });
    }

    private void Shield(ShieldShape shape, Vector3 centre, Color color)
    {
        // It looks ahead and a little to the left.
        Vector3 ahead = new(0.94f, -0.35f, 0);
        Vector3 across = new(-0.35f, -0.94f, 0);
        Vector3 up = Vector3.Back;
        Color rim = _craft >= FinelyMade ? OldGold : Metal.Darkened(0.15f);
        Color mark = color.Lightened(0.55f);
        Part(centre + new Vector3(0.1f, -0.05f, 0), () =>
        {
            switch (shape)
            {
                case ShieldShape.Round:
                    Plate(0.32f, 0.32f, 0, rim);
                    Plate(0.275f, 0.275f, 0.02f, color);
                    Plate(0.16f, 0.16f, 0.03f, mark);
                    Add(Metal, 10, Body(centre + (ahead * 0.06f), 0.085f));
                    break;
                case ShieldShape.Oval:
                    Plate(0.24f, 0.52f, 0, rim);
                    Plate(0.195f, 0.475f, 0.02f, color);
                    Add(mark, 8, Body(centre + (ahead * 0.03f) - (up * 0.4f), 0.022f), Body(centre + (ahead * 0.05f), 0.045f), Body(centre + (ahead * 0.03f) + (up * 0.4f), 0.022f));
                    Add(Metal, 10, Body(centre + (ahead * 0.06f), 0.075f));
                    break;
                case ShieldShape.Pointed:
                    Tall(0.26f, 0.4f, 0, rim);
                    Tall(0.21f, 0.35f, 0.02f, color);
                    Stripe(-0.055f, 0.055f, -0.27f, 0.33f);
                    break;
                case ShieldShape.Kite:
                    Kite(0.26f, 0.5f, 0, rim);
                    Kite(0.21f, 0.43f, 0.02f, color);
                    Add(mark, 10, On(-0.13f, 0.2f, 0.03f), On(0.13f, 0.2f, 0.03f), On(0, -0.28f, 0.03f));
                    break;
                case ShieldShape.Rimmed:
                    Plate(0.38f, 0.38f, 0, _craft >= FinelyMade ? OldGold : Metal.Lightened(0.1f));
                    Plate(0.28f, 0.28f, 0.02f, color);
                    Add(Metal.Lightened(0.1f), 10, Body(centre + (ahead * 0.06f), 0.1f));
                    break;
                case ShieldShape.Small:
                    Plate(0.21f, 0.21f, 0, rim);
                    Plate(0.17f, 0.17f, 0.02f, color);
                    Add(Metal, 10, Body(centre + (ahead * 0.06f), 0.07f));
                    break;
                case ShieldShape.Square:
                    Slab(0.23f, -0.45f, 0.45f, 0, _craft >= FinelyMade ? OldGold : Wood);
                    Slab(0.185f, -0.4f, 0.4f, 0.02f, color);
                    Slab(0.185f, 0.12f, 0.2f, 0.03f, Wood);
                    Slab(0.185f, -0.2f, -0.12f, 0.03f, Wood);
                    break;
                case ShieldShape.Fringed:
                    for (int strand = -1; strand <= 1; strand++)
                    {
                        Add(mark.Darkened(0.1f * (strand + 1)), 8, On((0.16f * strand) - 0.07f, -0.12f, 0), On((0.16f * strand) + 0.07f, -0.12f, 0), On(0.19f * strand, -0.56f + (0.08f * Math.Abs(strand)), 0));
                    }

                    Plate(0.29f, 0.29f, 0.01f, rim);
                    Plate(0.245f, 0.245f, 0.02f, color);
                    Add(mark, 10, Body(centre + (ahead * 0.05f), 0.08f));
                    break;
                default:
                    Tall(0.26f, 0.4f, 0, rim);
                    Tall(0.21f, 0.35f, 0.02f, color);
                    Stripe(-0.03f, 0.03f, -0.3f, 0.33f);
                    Stripe(-0.19f, 0.19f, 0.11f, 0.17f);
                    break;
            }
        });

        void Plate(float width, float height, float before, Color fill)
        {
            Span<Ball> edge = stackalloc Ball[12];
            for (int corner = 0; corner < edge.Length; corner++)
            {
                (float sin, float cos) = MathF.SinCos(corner * Mathf.Tau / edge.Length);
                edge[corner] = On(width * cos, height * sin, before);
            }

            Add(fill, 14, edge);
        }

        // Straight above and pointed below.
        void Tall(float width, float height, float before, Color fill) => Add(
            fill, 14, On(-width, height, before), On(width, height, before), On(-width, -height * 0.2f, before), On(width, -height * 0.2f, before), On(0, -height * 1.15f, before));

        // Round above, and long and pointed below.
        void Kite(float width, float height, float before, Color fill) => Add(
            fill, 16, On(-width, height * 0.42f, before), On(-width * 0.72f, height * 0.82f, before), On(0, height, before), On(width * 0.72f, height * 0.82f, before), On(width, height * 0.42f, before),
            On(-width * 0.7f, -height * 0.25f, before), On(width * 0.7f, -height * 0.25f, before), On(0, -height * 1.12f, before));

        void Slab(float width, float low, float high, float before, Color fill) => Add(fill, 14, On(-width, low, before), On(width, low, before), On(-width, high, before), On(width, high, before));

        void Stripe(float from, float to, float low, float high) => Add(mark, 8, On(from, low, 0.03f), On(to, low, 0.03f), On(from, high, 0.03f), On(to, high, 0.03f));

        Ball On(float aside, float high, float before) => Body(centre + (ahead * before) + (across * aside) + (up * high), 0.012f);
    }
}
