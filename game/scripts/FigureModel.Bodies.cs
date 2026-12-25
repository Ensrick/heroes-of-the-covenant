using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>Bodies that are neither those of people nor those of horses, hounds and cats, and what grows on a body.</content>
internal sealed partial class FigureModel
{
    private static readonly Color HornColor = new("d9b24a");

    /// <summary>In place of the legs of a person: thick ones with hooves, or none at all.</summary>
    private void OtherLegs(LegShape legs, Color hair, Color cloth, float bob, float swing)
    {
        if (legs == LegShape.Smoke)
        {
            // It trails behind on the way, and sways a little while it waits.
            float behind = 0.1f + (0.16f * _pose.Pace);
            float sway = 0.03f * MathF.Sin(_pose.Breath);
            Part(new Vector3(0, 0, 0.45f), () =>
            {
                Add(cloth.Lightened(0.1f), 12, Body(new Vector3(0, -0.07f, 0.66f + bob), 0.11f), Body(new Vector3(0, 0.07f, 0.66f + bob), 0.11f), Body(new Vector3(-behind * 0.4f, sway, 0.4f), 0.1f));
                Add(cloth.Lightened(0.22f), 10, Body(new Vector3(-behind * 0.4f, sway, 0.4f), 0.09f), Body(new Vector3(-behind, -sway, 0.15f), 0.012f));
            });
            return;
        }

        for (int leg = -1; leg <= 1; leg += 2)
        {
            float step = swing * leg;
            float raised = 0.12f * _pose.Pace * Math.Max(0, MathF.Cos(_pose.Stride) * leg);
            Vector3 hip = new(0, 0.085f * leg, 0.66f + bob);
            Vector3 foot = new((0.3f * step) + (0.06f * Math.Abs(_pose.Strike) * leg) + 0.03f, 0.115f * leg, 0.06f + raised);
            Vector3 knee = ((hip + foot) / 2) + new Vector3(0.11f, 0.03f * leg, 0.08f);
            Vector3 hock = foot + new Vector3(-0.1f, 0, 0.2f);
            Part(knee, () =>
            {
                Add(hair, 8, Body(hip, 0.105f), Body(knee, 0.095f));
                Add(hair, 8, Body(knee, 0.08f), Body(hock, 0.055f), Body(foot + new Vector3(0, 0, 0.05f), 0.05f));
                Add(Line.Lightened(0.12f), 8, Body(foot, 0.055f), Body(foot + new Vector3(0.05f, 0, -0.02f), 0.05f));
            });
        }
    }

    private void Tail(Color color, float bob)
    {
        float sway = (0.07f * MathF.Sin(_pose.Breath * 0.8f)) + (0.1f * _pose.Pace * MathF.Sin(_pose.Stride));
        Vector3 root = new(-0.08f, 0, 0.66f + bob);
        Vector3 bend = new(-0.32f, sway * 0.5f, 0.36f);
        Vector3 tip = new(-0.56f - (0.08f * _pose.Pace), sway, 0.56f);
        Part(bend, () =>
        {
            Add(color, 8, Body(root, 0.05f), Body(bend, 0.036f));
            Add(color, 8, Body(bend, 0.036f), Body(tip, 0.022f));
            Add(color.Darkened(0.35f), 6, Body(tip, 0.045f), Body(tip + new Vector3(-0.08f, 0, 0.09f), 0.006f));
        });
    }

    /// <summary>In front of the face of a person.</summary>
    private void Snout(SnoutShape snout, Color skin, Vector3 head)
    {
        Vector3 root = head + new Vector3(0.09f, 0, -0.02f);
        Part(root + new Vector3(0.06f, 0, 0.02f), () =>
        {
            if (snout == SnoutShape.Beak)
            {
                Add(HornColor, 8, Still(root, 0.07f), Still(root + new Vector3(0.13f, 0, -0.015f), 0.035f), Still(root + new Vector3(0.18f, 0, -0.09f), 0.008f));
                return;
            }

            Add(skin.Lightened(0.08f), 10, Still(root, 0.075f), Still(root + new Vector3(0.12f, 0, -0.035f), 0.05f));
            Add(Line, 6, Still(root + new Vector3(0.165f, 0, -0.015f), 0.024f));
        });
    }

    /// <summary>
    /// Two wings, half raised while somebody stands, that beat on the way. Those of feathers are round at their ends. Those of skin have
    /// long bones and an edge that runs from point to point.
    /// </summary>
    /// <param name="root">Where the left one of them grows. The other one is on the other side.</param>
    /// <param name="span">From there to its tip, in tiles.</param>
    private void Wings(WingShape shape, Vector3 root, float span, Color color)
    {
        float beat = (0.5f + (0.04f * MathF.Sin(_pose.Breath))) * (1 - _pose.Pace);
        beat += _pose.Pace * (0.5f + (0.5f * MathF.Sin(_pose.Stride)));
        beat = Mathf.Lerp(beat, 0.1f, _pose.Fall);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 from = root * new Vector3(1, side, 1);
            Vector3 bend = from + (new Vector3(-0.12f, side * (0.3f + (0.2f * (1 - beat))), 0.12f + (0.5f * beat)) * span);
            Vector3 tip = from + (new Vector3(-0.42f, side * (0.62f + (0.3f * (1 - beat))), -0.12f + (0.95f * beat)) * span);
            Vector3 low = from + (new Vector3(-0.42f, side * 0.14f, -0.2f + (0.12f * beat)) * span);
            Vector3 middle = from + (new Vector3(-0.52f, side * (0.38f + (0.14f * (1 - beat))), -0.16f + (0.4f * beat)) * span);
            if (_pose.Folded > 0)
            {
                bend = bend.Lerp(from + (new Vector3(-0.1f, side * 0.2f, 0.3f) * span), _pose.Folded);
                tip = tip.Lerp(from + (new Vector3(-0.3f, side * 0.3f, -0.66f) * span), _pose.Folded);
                low = low.Lerp(from + (new Vector3(-0.24f, side * 0.08f, -0.4f) * span), _pose.Folded);
                middle = middle.Lerp(from + (new Vector3(-0.32f, side * 0.34f, -0.24f) * span), _pose.Folded);
            }

            Part(bend + new Vector3(-0.1f * span, 0, 0), () =>
            {
                if (shape == WingShape.Feathers)
                {
                    Add(color, 14, Body(bend, 0.04f), Body(tip, 0.055f * span), Body(middle, 0.07f * span), Body(low, 0.06f * span), Body(from, 0.05f));
                    Add(color.Darkened(0.22f), 10, Body(from, 0.05f), Body(bend, 0.05f), Body(from.Lerp(low, 0.5f), 0.05f), Body(bend.Lerp(middle, 0.45f), 0.05f));
                    return;
                }

                Vector3 notch = from.Lerp(low, 0.6f).Lerp(middle, 0.45f) + new Vector3(0.05f * span, 0, 0.05f * span);
                Add(color, 8, Body(from, 0.02f), Body(bend, 0.02f), Body(low, 0.008f), Body(notch, 0.008f));
                Add(color, 8, Body(bend, 0.02f), Body(tip, 0.008f), Body(middle, 0.008f), Body(notch, 0.008f));
                Add(color.Darkened(0.45f), 8, Body(from, 0.028f), Body(bend, 0.03f), Body(bend.Lerp(tip, 0.4f), 0.018f));
            });
        }
    }

    /// <summary>Wings and a snout for an animal of one of the shapes that have neither.</summary>
    private void AnimalSigns(WingShape wings, SnoutShape snout, Color hide, Vector3 chest, Vector3 nose, float head, float thick)
    {
        if (wings != WingShape.None)
        {
            Wings(wings, chest + new Vector3(-0.12f, 0.6f * thick, 0.7f * thick), 0.95f, wings == WingShape.Feathers ? hide.Lightened(0.28f) : hide.Darkened(0.25f));
        }

        if (snout == SnoutShape.Beak)
        {
            Part(nose + new Vector3(0.09f, 0, 0), () => Add(HornColor, 8, Body(nose - new Vector3(0.03f, 0, 0), head * 0.72f), Body(nose + new Vector3(0.1f, 0, -0.02f), head * 0.35f), Body(nose + new Vector3(0.13f, 0, -0.1f), 0.008f)));
        }
        else if (snout == SnoutShape.Muzzle)
        {
            Part(nose + new Vector3(0.09f, 0, 0), () =>
            {
                Add(hide.Lightened(0.12f), 10, Body(nose - new Vector3(0.05f, 0, 0), head * 0.75f), Body(nose + new Vector3(0.08f, 0, -0.01f), head * 0.62f));
                Add(new Color("b07a6c"), 10, Body(nose + new Vector3(0.12f, 0, -0.01f), head * 0.55f));
            });
        }
    }

    /// <summary>On two thin legs, with a body as round as an egg.</summary>
    private void Bird(LookDef look, Color hide, Color side)
    {
        (float gait, float swing) = (_pose.Pace, MathF.Sin(_pose.Stride));
        float lunge = LungeOf(_pose);
        float bob = 0.04f * gait * MathF.Abs(MathF.Cos(_pose.Stride));
        _lean = 0;
        for (int leg = -1; leg <= 1; leg += 2)
        {
            Vector3 hip = new(-0.02f + lunge, 0.09f * leg, 0.36f + bob);
            Vector3 foot = new((0.22f * gait * swing * leg) + 0.02f, 0.1f * leg, 0.03f + (0.1f * gait * Math.Max(0, MathF.Cos(_pose.Stride) * leg)));
            Part((hip + foot) / 2, () =>
            {
                Add(HornColor.Darkened(0.12f), 6, Body(hip, 0.035f), Body(foot, 0.024f));
                Add(HornColor.Darkened(0.12f), 6, Body(foot + new Vector3(-0.04f, 0, 0), 0.018f), Body(foot + new Vector3(0.12f, -0.05f, 0), 0.016f), Body(foot + new Vector3(0.12f, 0.05f, 0), 0.016f));
            });
        }

        Vector3 rump = new(-0.18f + lunge, 0, 0.44f + bob);
        Vector3 chest = new(0.14f + lunge, 0, 0.56f + bob);
        Vector3 head = chest + new Vector3(0.14f + (0.12f * Math.Max(0, _pose.Strike)), 0, 0.3f - (0.12f * Math.Max(0, _pose.Strike)));
        Part(new Vector3(0, 0, 0.5f), () => Add(hide, 16, Body(rump, 0.14f), Body(chest, 0.17f)));
        Part(rump - new Vector3(0.2f, 0, 0), () => Add(
            hide.Darkened(0.3f), 10, Body(rump - new Vector3(0.08f, 0, 0), 0.06f), Body(rump + new Vector3(-0.42f, -0.1f, 0.05f), 0.035f), Body(rump + new Vector3(-0.42f, 0.1f, 0.05f), 0.035f)));
        Wings(look.Wings == WingShape.None ? WingShape.Feathers : look.Wings, chest + new Vector3(-0.08f, 0.13f, 0.08f), 1, look.Wings == WingShape.Skin ? hide.Darkened(0.25f) : hide.Lightened(0.1f));
        Part(chest.Lerp(head, 0.5f), () => Add(hide, 10, Body(chest + new Vector3(0.03f, 0, 0.06f), 0.12f), Body(head, 0.085f)));
        Part(head + new Vector3(0.04f, 0, 0), () =>
        {
            Add(look.Mane ? hide.Lightened(0.55f) : hide, 12, Body(head, 0.1f));
            if (look.Snout == SnoutShape.Muzzle)
            {
                Add(hide.Lightened(0.12f), 8, Body(head + new Vector3(0.06f, 0, -0.02f), 0.06f), Body(head + new Vector3(0.18f, 0, -0.05f), 0.04f));
            }
            else
            {
                Add(HornColor, 8, Body(head + new Vector3(0.07f, 0, -0.01f), 0.055f), Body(head + new Vector3(0.18f, 0, -0.02f), 0.03f), Body(head + new Vector3(0.22f, 0, -0.1f), 0.007f));
            }

            if (look.Horn)
            {
                Add(Bowstring, 6, Body(head + new Vector3(0, 0, 0.08f), 0.03f), Body(head + new Vector3(-0.14f, 0, 0.22f), 0.008f));
            }
        });
        Blanket(chest + new Vector3(-0.12f, 0, 0.12f), 0.1f, side);
    }

    /// <summary>On four legs, with a long neck and a long tail.</summary>
    private void Dragon(LookDef look, Color hide, Color side)
    {
        float gait = _pose.Pace;
        float lunge = LungeOf(_pose);
        float bob = 0.04f * gait * MathF.Sin(_pose.Stride);
        _lean = 0;
        Color belly = hide.Lightened(0.22f);
        for (int end = -1; end <= 1; end += 2)
        {
            for (int leg = -1; leg <= 1; leg += 2)
            {
                float phase = _pose.Stride + (end * leg > 0 ? 0 : Mathf.Pi);
                Vector3 hip = new((0.3f * end) + lunge, 0.13f * leg, 0.5f + (bob * end));
                Vector3 foot = new((0.3f * end) + (0.2f * gait * MathF.Sin(phase)) + (0.3f * lunge), 0.17f * leg, 0.05f + (0.1f * gait * Math.Max(0, MathF.Cos(phase))));
                Vector3 knee = ((hip + foot) / 2) + new Vector3(-0.05f * end, 0.03f * leg, 0);
                Part(knee, () =>
                {
                    Add(hide, 8, Body(hip, 0.12f), Body(knee, 0.075f));
                    Add(hide, 8, Body(knee, 0.07f), Body(foot, 0.055f));
                    Add(hide.Darkened(0.4f), 8, Body(foot, 0.055f), Body(foot + new Vector3(0.08f, 0, -0.01f), 0.045f));
                });
            }
        }

        float reach = 0.16f * Math.Max(0, _pose.Strike);
        float sway = 0.06f * MathF.Sin(_pose.Breath);
        Vector3 rump = new(-0.32f + lunge, 0, 0.52f - bob);
        Vector3 chest = new(0.3f + lunge, 0, 0.56f + bob);
        Vector3 nape = chest + new Vector3(0.24f + reach, 0, 0.56f - (1.4f * reach));
        Vector3 nose = nape + new Vector3(0.27f, 0, -0.1f);
        Vector3 bend = rump + new Vector3(-0.42f, sway, -0.3f);
        Vector3 last = rump + new Vector3(-0.86f, -sway, -0.24f);
        Part(new Vector3(0, 0, 0.55f), () => Add(hide, 16, Body(rump, 0.19f), Body(chest, 0.2f)));
        Part(rump.Lerp(bend, 0.5f), () => Add(hide, 10, Body(rump, 0.14f), Body(bend, 0.075f)));
        Part(bend.Lerp(last, 0.5f), () =>
        {
            Add(hide, 8, Body(bend, 0.072f), Body(last, 0.03f));
            Add(hide.Darkened(0.35f), 8, Body(last, 0.03f), Body(last + new Vector3(-0.1f, -0.08f, 0.02f), 0.01f), Body(last + new Vector3(-0.1f, 0.08f, 0.02f), 0.01f), Body(last + new Vector3(-0.2f, 0, 0.03f), 0.008f));
        });
        Part(chest.Lerp(nape, 0.5f), () =>
        {
            Add(hide, 10, Body(chest + new Vector3(0.02f, 0, 0.06f), 0.15f), Body(chest.Lerp(nape, 0.55f) + new Vector3(0.05f, 0, 0), 0.095f));
            Add(hide, 10, Body(chest.Lerp(nape, 0.55f) + new Vector3(0.05f, 0, 0), 0.095f), Body(nape, 0.085f));
            if (look.Mane)
            {
                Add(hide.Darkened(0.45f), 8, Body(chest + new Vector3(-0.12f, 0, 0.2f), 0.03f), Body(nape + new Vector3(-0.1f, 0, 0.06f), 0.04f));
            }
        });
        Part(nape.Lerp(nose, 0.6f) + new Vector3(0.05f, 0, 0), () =>
        {
            Add(belly, 10, Body(nape + new Vector3(0.02f, 0, -0.05f), 0.075f), Body(nose + new Vector3(-0.02f, 0, -0.05f), 0.045f));
            Add(hide, 12, Body(nape, 0.105f), Body(nose, look.Snout == SnoutShape.Beak ? 0.03f : 0.06f));
            for (int horn = -1; horn <= 1 && look.Horn; horn += 2)
            {
                Vector3 root = nape + new Vector3(-0.03f, 0.06f * horn, 0.07f);
                Add(Bowstring, 6, Body(root, 0.032f), Body(root + new Vector3(-0.2f, 0.05f * horn, 0.12f), 0.008f));
            }

            Add(Line, 6, Body(nose + new Vector3(0.04f, 0, 0.03f), 0.02f));
        });
        if (look.Wings != WingShape.None)
        {
            Wings(look.Wings, new Vector3(0.12f + lunge, 0.12f, 0.7f), 1.15f, look.Wings == WingShape.Feathers ? hide.Lightened(0.28f) : hide.Darkened(0.25f));
        }

        Blanket(new Vector3(lunge - 0.06f, 0, 0.7f), 0.2f, side);
    }

    /// <summary>
    /// A long body that hangs in the air and moves through it as a swimmer does, always a little, and more on the way. It has as many parts
    /// as a horse.
    /// </summary>
    private void Serpent(LookDef look, Color hide, Color side)
    {
        const int Joints = 7;
        const float From = -0.86f;
        const float Step = 0.225f;
        float lunge = LungeOf(_pose);
        float air = 0.62f * (1 - _pose.Fall);
        _lean = 0;
        Vector3[] spine = new Vector3[Joints];
        for (int joint = 0; joint < Joints; joint++)
        {
            // The wave runs from the head to the tail. The tail swings farthest.
            float wave = (joint * 1.15f) + _pose.Stride + (0.6f * _pose.Breath);
            float wide = 0.05f + (0.018f * (Joints - joint));
            spine[joint] = new Vector3(From + (joint * Step) + lunge, wide * MathF.Sin(wave), 0.16f + air + (0.11f * MathF.Sin((joint * 1.7f) + 0.8f)));
        }

        Vector3 nape = spine[^1] + new Vector3(0.14f, 0, 0.16f - (0.1f * Math.Max(0, _pose.Strike)));
        Vector3 nose = nape + new Vector3(0.24f, 0, -0.08f);
        for (int joint = 1; joint < Joints; joint++)
        {
            (Vector3 one, Vector3 other) = (spine[joint - 1], spine[joint]);
            (float thin, float thick) = (0.03f + (0.0165f * (joint - 1)), 0.03f + (0.0165f * joint));
            Part((one + other) / 2, () => Add(hide, 10, Body(one, thin), Body(other, thick)));
        }

        for (int end = 0; end < 2; end++)
        {
            for (int leg = -1; leg <= 1; leg += 2)
            {
                Vector3 hip = spine[end == 0 ? 2 : 5] + new Vector3(0, 0.05f * leg, -0.04f);
                Vector3 foot = hip + new Vector3(-0.06f + (0.05f * MathF.Sin(_pose.Stride + (leg * 1.5f))), 0.1f * leg, -0.16f);
                Part((hip + foot) / 2, () => Add(hide.Darkened(0.25f), 8, Body(hip, 0.045f), Body(foot, 0.03f), Body(foot + new Vector3(0.07f, 0, 0), 0.02f)));
            }
        }

        Part(spine[0] - new Vector3(0.1f, 0, 0), () => Add(hide.Darkened(0.4f), 8, Body(spine[0], 0.03f), Body(spine[0] + new Vector3(-0.2f, -0.02f, 0.12f), 0.02f), Body(spine[0] + new Vector3(-0.2f, 0.02f, -0.08f), 0.02f)));
        Part(spine[^1].Lerp(nape, 0.5f), () =>
        {
            Add(hide, 10, Body(spine[^1], 0.13f), Body(nape, 0.095f));
            if (look.Mane)
            {
                Add(hide.Darkened(0.45f), 12, Body(nape + new Vector3(-0.07f, 0, 0.02f), 0.13f), Body(spine[^1] + new Vector3(-0.12f, 0, 0.12f), 0.05f));
            }
        });
        Part(nape.Lerp(nose, 0.6f) + new Vector3(0.05f, 0, 0), () =>
        {
            Add(hide.Lightened(0.2f), 10, Body(nape + new Vector3(0.02f, 0, -0.05f), 0.07f), Body(nose + new Vector3(-0.02f, 0, -0.045f), 0.045f));
            Add(hide, 12, Body(nape, 0.11f), Body(nose, look.Snout == SnoutShape.Beak ? 0.03f : 0.065f));
            for (int horn = -1; horn <= 1 && look.Horn; horn += 2)
            {
                Vector3 root = nape + new Vector3(-0.03f, 0.06f * horn, 0.08f);
                Add(Bowstring, 6, Body(root, 0.03f), Body(root + new Vector3(-0.16f, 0.09f * horn, 0.16f), 0.008f));
            }

            Add(Line, 6, Body(nose + new Vector3(0.045f, 0, 0.03f), 0.02f));
        });
        Blanket(spine[4] + new Vector3(-0.06f, 0, 0.07f), 0.09f, side);
    }

    /// <summary>In the colour of its side, so that everybody can tell whose animal it is.</summary>
    private void Blanket(Vector3 at, float wide, Color side) => Part(at + new Vector3(0, 0, 0.02f), () => Add(
        side, 12, Body(at + new Vector3(-0.1f, -wide * 0.55f, 0), 0.06f), Body(at + new Vector3(0.1f, -wide * 0.55f, 0), 0.06f), Body(at + new Vector3(-0.1f, wide * 0.55f, 0), 0.06f),
        Body(at + new Vector3(0.1f, wide * 0.55f, 0), 0.06f)));
}
