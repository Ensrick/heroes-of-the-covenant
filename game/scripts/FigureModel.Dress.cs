using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>
/// What figures wear because of their culture. A head is no larger than twenty points in a battle, so every cap and every helmet has an
/// outline of its own, and the clothes differ in how far they reach down.
/// </content>
internal sealed partial class FigureModel
{
    private const float RiseOfPlume = 0.1f;

    /// <summary>The colour of helmets and armour.</summary>
    private Color _metal = Metal;

    /// <summary>How far something on a head stands above the head itself, in tiles for somebody of the usual size.</summary>
    private static float CrestOf(LookDef look) => Math.Max(look.Plume ? RootOfPlume(look).Z + RiseOfPlume - 0.06f : 0, look.Headgear is { } own ? CrestOf(own) : 0);

    private static float CrestOf(HeadDef own) => own.Top switch
    {
        HeadTop.Point or HeadTop.Flat => RiseOf(own),
        HeadTop.Fan => 0.08f + RiseOf(own),
        HeadTop.Horns => 0.18f,
        HeadTop.Knot => 0.15f,
        HeadTop.Comb => 0.12f,
        HeadTop.Beast => 0.1f,
        _ => 0,
    };

    private static float RiseOf(HeadDef head) => 0.1f + (0.25f * head.Height / HeadDef.MostHeight);

    /// <summary>One soft plume that sweeps backwards. It is lower than a helmet is high.</summary>
    /// <param name="head">The middle of the head.</param>
    private void Plume(LookDef look, Color color, Vector3 head)
    {
        Vector3 root = head + RootOfPlume(look);
        Vector3 high = root + new Vector3(-0.08f, 0, RiseOfPlume);
        Vector3 back = root + new Vector3(-0.21f, 0, 0.06f);
        Part(high, () =>
        {
            Add(color, 12, Still(back, 0.065f), Still(root + new Vector3(-0.3f, 0, -0.1f), 0.025f));
            Add(color, 12, Still(root, 0.035f), Still(high, 0.065f), Still(back, 0.065f));
        });
    }

    /// <summary>Where a plume begins, from the middle of the head: on top of whatever is there, or behind feathers.</summary>
    private static Vector3 RootOfPlume(LookDef look) => look.Headgear is not { } own ? new Vector3(-0.055f, 0, 0.17f) : own.Top switch
    {
        HeadTop.Point => new Vector3(-0.055f, 0, 0.11f + RiseOf(own)),
        HeadTop.Flat => new Vector3(-0.13f, 0, 0.12f + RiseOf(own)),
        HeadTop.Knot => new Vector3(-0.13f, 0, 0.27f),
        HeadTop.Comb => new Vector3(-0.1f, 0, 0.24f),
        HeadTop.Fan => new Vector3(-0.13f, 0, 0.12f),
        _ => new Vector3(-0.055f, 0, 0.18f),
    };

    /// <summary>What is below the belt, but for the legs. It lies over them.</summary>
    /// <param name="own">The colour of the coat.</param>
    /// <param name="second">The colour of everything that is not to be taken for that of a side.</param>
    private void Cut(CutShape cut, Color own, Color second, float bob, float swing, bool isRiding)
    {
        float waist = 0.74f + bob;
        (float low, float deep, float wide) = (cut, isRiding) switch
        {
            (CutShape.Skirt, false) => (0.43f, 0.11f, 0.14f),
            (CutShape.Wrap, false) => (0.5f, 0.08f, 0.11f),
            (CutShape.Coat, false) => (0.29f, 0.12f, 0.15f),
            (CutShape.Robe, false) => (0.1f, 0.14f, 0.17f),
            (CutShape.Skirt or CutShape.Wrap, true) => (0.5f, 0.14f, 0.24f),
            (CutShape.Coat, true) => (0.36f, 0.17f, 0.27f),
            _ => (0.24f, 0.18f, 0.28f),
        };
        bool isLong = cut is CutShape.Coat or CutShape.Robe;
        float ahead = 0.06f * swing;
        Add(isLong ? own : second, 12, Body(new Vector3(0, -0.07f, waist), 0.1f), Body(new Vector3(0, 0.07f, waist), 0.1f),
            Body(new Vector3(deep + ahead, -wide, low), 0.045f), Body(new Vector3(deep + ahead, wide, low), 0.045f), Body(new Vector3(-deep, -wide, low), 0.045f), Body(new Vector3(-deep, wide, low), 0.045f));
        if (!isLong)
        {
            return;
        }

        Add(second, 12, Body(new Vector3(deep + ahead, -wide, low), 0.05f), Body(new Vector3(deep + ahead, wide, low), 0.05f), Body(new Vector3(-deep, -wide, low), 0.05f), Body(new Vector3(-deep, wide, low), 0.05f));
        if (cut == CutShape.Coat && _ahead.X + _ahead.Y > 0.2f)
        {
            // It is open in front, which nobody sees from behind.
            Add(second, 8, Body(new Vector3(0.12f, 0, waist - 0.06f), 0.02f), Body(new Vector3(deep + ahead + 0.03f, 0, low), 0.055f));
        }
    }

    /// <summary>A cap or a helmet in place of the hair or the helmet that everybody has.</summary>
    /// <param name="usual">Its colour if it has none of its own.</param>
    /// <param name="chest">See <see cref="Head"/>.</param>
    private void Headgear(HeadDef own, Color usual, Color hair, Vector3 head, bool isGilt)
    {
        Color color = isGilt ? Gilt : own.Color is { } dyed ? new Color(dyed) : usual;
        bool showsHair = own.Top is HeadTop.None or HeadTop.Fan or HeadTop.Knot;
        Color rim = own.RimColor is { } edge ? new Color(edge) : showsHair ? color : color.Darkened(0.25f);
        Vector3 crown = head + new Vector3(-0.055f, 0, 0.05f);
        Vector3 above = head + new Vector3(0, 0, 0.18f);
        switch (own.Rim)
        {
            case HeadRim.Neck:
                Part(crown - new Vector3(0.03f, 0, 0.06f), () => Add(
                    rim, 14, Still(crown - new Vector3(0.01f, 0, 0), 0.14f), Still(head + new Vector3(-0.03f, -0.13f, -0.15f), 0.035f), Still(head + new Vector3(-0.03f, 0.13f, -0.15f), 0.035f),
                    Still(head + new Vector3(-0.13f, 0, -0.16f), 0.045f)));
                break;
            case HeadRim.Face:
                Part(head + new Vector3(0.05f, 0, 0), () =>
                {
                    Add(color.Darkened(0.1f), 12, Still(head + new Vector3(0.035f, 0, 0.01f), 0.13f), Still(head + new Vector3(0.09f, 0, -0.12f), 0.05f));
                    Add(Line, 6, Still(head + new Vector3(0.15f, -0.075f, 0.02f), 0.016f), Still(head + new Vector3(0.15f, 0.075f, 0.02f), 0.016f));
                });
                break;
        }

        Part(above, () =>
        {
            if (own.Rim is HeadRim.Narrow or HeadRim.Wide)
            {
                bool isWide = own.Rim == HeadRim.Wide;
                (float radius, float thick) = isWide ? (0.26f, 0.012f) : (0.105f, 0.05f);
                Span<Ball> ring = stackalloc Ball[8];
                for (int part = 0; part < ring.Length; part++)
                {
                    (float sin, float cos) = MathF.SinCos(part * Mathf.Tau / ring.Length);
                    ring[part] = Still(head + new Vector3((radius * cos) - 0.02f, radius * sin, isWide ? 0.055f : 0.045f), thick);
                }

                Add(rim, 16, ring);
            }

            Top(own, color, rim, hair, head, crown);
        });
    }

    private void Top(HeadDef own, Color color, Color rim, Color hair, Vector3 head, Vector3 crown)
    {
        // With a band or a brim it sits a little higher, so that both can be seen.
        Vector3 top = own.Rim is HeadRim.Narrow or HeadRim.Wide ? head + new Vector3(-0.02f, 0, 0.075f) : crown;
        float rise = RiseOf(own);
        switch (own.Top)
        {
            case HeadTop.Point:
                Add(color, 12, Still(top, 0.125f), Still(top + new Vector3(-0.02f, 0, 0.06f + rise), 0.012f));
                break;
            case HeadTop.Flat:
                Span<Ball> sides = stackalloc Ball[7];
                Span<Ball> lid = stackalloc Ball[6];
                sides[6] = Still(top, 0.12f);
                for (int part = 0; part < lid.Length; part++)
                {
                    (float sin, float cos) = MathF.SinCos(part * Mathf.Tau / lid.Length);
                    lid[part] = Still(top + new Vector3(0.115f * cos, 0.115f * sin, 0.06f + rise), 0.008f);
                    sides[part] = lid[part];
                }

                Add(color, 14, sides);
                Add(color.Lightened(0.22f), 12, lid);
                break;
            case HeadTop.Comb:
                Add(color, 14, Still(top, 0.13f));
                Add(rim, 12, Still(top + new Vector3(0.12f, 0, 0.09f), 0.035f), Still(top + new Vector3(0.02f, 0, 0.19f), 0.03f), Still(top + new Vector3(-0.12f, 0, 0.15f), 0.03f), Still(top + new Vector3(-0.19f, 0, -0.02f), 0.03f));
                break;
            case HeadTop.Fan:
                const int Feathers = 5;
                for (int feather = 0; feather < Feathers; feather++)
                {
                    // The ones at the sides first, so that the middle one stands in front.
                    int number = feather % 2 == 0 ? feather / 2 : Feathers - 1 - (feather / 2);
                    (float aside, float up) = MathF.SinCos((number - 2) * 0.55f);
                    Vector3 way = new(-0.2f, aside, up);
                    Add(number % 2 == 0 ? color : color.Darkened(0.28f), 8, Still(crown + (way * 0.08f), 0.022f), Still(crown + (way * (0.14f + rise)), 0.042f));
                }

                Add(hair, 14, Still(crown, 0.115f));
                break;
            case HeadTop.Knot:
                Add(hair, 14, Still(own.Rim is HeadRim.None or HeadRim.Neck ? crown : top, 0.115f));
                Add(hair, 10, Still(top + new Vector3(-0.05f, 0, 0.12f), 0.045f), Still(top + new Vector3(-0.06f, 0, 0.19f), 0.06f));
                break;
            case HeadTop.Horns:
                Add(color, 14, Still(top, 0.13f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 root = top + new Vector3(0.12f, 0.03f * side, 0.04f);
                    Add(rim, 8, Still(root, 0.022f), Still(root + new Vector3(0.02f, 0.1f * side, 0.09f), 0.032f), Still(root + new Vector3(-0.02f, 0.15f * side, 0.24f), 0.008f));
                }

                break;
            case HeadTop.Beast:
                Add(color, 14, Still(top + new Vector3(0, 0, 0.02f), 0.14f), Still(top + new Vector3(0.17f, 0, 0.03f), 0.06f));
                Add(Line, 6, Still(top + new Vector3(0.23f, 0, 0.05f), 0.022f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Add(rim, 8, Still(top + new Vector3(-0.03f, 0.09f * side, 0.12f), 0.045f), Still(top + new Vector3(-0.03f, 0.11f * side, 0.18f), 0.025f));
                }

                break;
            case HeadTop.Round:
                Add(color, 14, Still(top, 0.13f));
                break;
            default:
                Add(hair, 14, Still(own.Rim is HeadRim.None or HeadRim.Neck ? crown : top - new Vector3(0, 0, 0.02f), 0.115f));
                break;
        }
    }
}
