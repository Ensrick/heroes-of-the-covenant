using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Shows a spell where it strikes, in the way of its element: flames, falling stones, ice and so on. What hurts strikes everybody
/// whom it reaches, what helps rises from them, and what weakens sinks onto them. A shot of an element that bursts looks the same,
/// but no larger than it is. So does the breath of a creature, for as long as it hurts.
/// </summary>
internal sealed class SpellPainter(Brush brush)
{
    /// <summary>How long a spell is seen, in seconds.</summary>
    public const float Seconds = 1;

    /// <summary>How far around the middle of a squad a spell shows on the ground, in tiles.</summary>
    public const float UsualRadius = 1.9f;

    /// <summary>More would only hide each other. A spell can reach a hundred people.</summary>
    private const int MostStruck = 24;

    /// <summary>The spells that show a breath begin this long before it and end this long after it, in seconds, so that they are never seen too weak while it hurts.</summary>
    private const float BeforeABreath = 0.1f;
    private const float AfterABreath = 0.2f;

    /// <summary>The next of them begins at most this long after the one before.</summary>
    private const float BetweenTwo = 0.35f;

    /// <summary>With no more places than these, for example in front of a rock, each of them shows all of its spells.</summary>
    private const int FewPlaces = 4;

    /// <summary>How long a sign of the element takes from the mouth to the ground, in seconds.</summary>
    private const float WayOfASign = 0.45f;

    private static readonly Color Edge = new("1c1814");
    private static readonly Color Night = new("150f1c");
    private static readonly Color Ember = new("ffd34d");
    private static readonly Color Straw = new("fff3c0");
    private static readonly Color Snow = new("f2fbff");
    private static readonly Color Vine = new("4c5a2a");

    /// <summary>The colour of an element as light. On green land in the sun, dark and dull colours could not be seen.</summary>
    public static Color GlowOf(ElementDef element)
    {
        new Color(element.Color).ToHsv(out float hue, out float saturation, out float value);
        return Color.FromHsv(hue, Math.Min(1, saturation * 1.15f), Math.Max(value, 0.88f));
    }

    /// <summary>What lies on the ground, below everybody.</summary>
    public void DrawBelow(Miracle spell)
    {
        float done = spell.Age / Seconds;
        Color glow = GlowOf(spell.Element);
        Color ground = GroundOf(spell.Element);
        foreach (Vector2 middle in spell.Middles)
        {
            brush.Disc(middle, UsualRadius * spell.Size, new Color(ground, 0.6f * (1 - done)), new Color(ground, 0));
            if (spell.Hurts && spell.Element.Look is SpellLook.Light or SpellLook.Flashes or SpellLook.Storm)
            {
                brush.Disc(middle, 1.5f * spell.Size, new Color(1, 1, 1, Math.Max(0, 0.9f - (3 * done))), new Color(glow, 0));
            }

            // What helps or hurts spreads, and what weakens closes in.
            float radius = UsualRadius * spell.Size * (spell.Weakens ? 1 - done : MathF.Sqrt(done));
            brush.Ring(middle, radius, radius + 0.12f, new Color(glow, 1 - done));
        }
    }

    /// <summary>What is in the air, on top of everybody.</summary>
    public void DrawAbove(Miracle spell)
    {
        if (spell.Hurts)
        {
            Strike(spell);
            return;
        }

        float done = spell.Age / Seconds;
        Color glow = GlowOf(spell.Element);
        int step = StepOf(spell);
        for (int number = 0; number < spell.Feet.Length; number++)
        {
            if (spell.Element.Look == SpellLook.Storm && number % (2 * step) == 0)
            {
                Wind(spell.Feet[number], done, spell.Seed + (number * 7), spell.Weakens, glow);
            }

            Motes(spell, spell.Feet[number], done, spell.Seed + (number * 7), glow);
        }
    }

    /// <summary>The ground below a breath, wherever it hurts. It is as bright all the time, because whoever steps into it is hurt until its end.</summary>
    public void DrawBelow(Breathing breath)
    {
        if (breath.Drawn >= 1)
        {
            Color ground = GroundOf(breath.Element);
            foreach (Vector2 place in breath.Places)
            {
                brush.Disc(place, 0.7f * breath.Apart, new Color(ground, 0.6f), new Color(ground, 0));
            }
        }
    }

    /// <summary>
    /// A breath in the air: small signs of its element, which gather at the mouth while the creature draws breath and fly to where it
    /// hurts afterwards. There it looks like a spell of the element that hurts, and like several of them in turn if it takes longer.
    /// </summary>
    public void DrawAbove(Breathing breath)
    {
        Color glow = GlowOf(breath.Element);
        if (breath.Drawn < 1)
        {
            const int Signs = 9;
            brush.Puff(breath.Mouth, 12 + (18 * breath.Drawn), new Color(glow.Lightened(0.3f), 0.75f * breath.Drawn));
            for (int sign = 0; sign < Signs; sign++)
            {
                float way = (2 * breath.Drawn) + Part(breath.Seed, sign);
                float own = way - MathF.Floor(way);
                Vector2 far = Vector2.FromAngle((sign + Part(breath.Seed, sign + 20)) * Mathf.Tau / Signs) * (40 + (20 * Part(breath.Seed, sign + 40)));
                Mote(breath.Element.Look, breath.Mouth + (far * (1 - (own * own))), breath.Seed + sign, own, MathF.Sin(own * Mathf.Pi), glow);
            }

            return;
        }

        foreach (Miracle spell in SpellsOf(breath))
        {
            DrawAbove(spell);
        }

        if (breath.Places.Length == 0)
        {
            return;
        }

        const int Flying = 14;
        brush.Puff(breath.Mouth, 24, new Color(glow.Lightened(0.3f), 0.75f));
        for (int sign = 0; sign < Flying; sign++)
        {
            float way = (breath.Passed / WayOfASign) - Part(breath.Seed, sign);
            if (way >= 0)
            {
                // Each time it goes to another place.
                float own = way - MathF.Floor(way);
                Vector2 to = View(breath.Places[(int)(Part(breath.Seed + (int)way, sign + 60) * breath.Places.Length)], 0.3f);
                Mote(breath.Element.Look, breath.Mouth.Lerp(to, own), breath.Seed + sign, own, MathF.Sin(own * Mathf.Pi), glow);
            }
        }
    }

    /// <summary>The spells that show a breath at this moment. Together they are seen from its beginning to its end, and not a moment longer.</summary>
    internal static IEnumerable<Miracle> SpellsOf(Breathing breath)
    {
        float whole = BeforeABreath + breath.Lasts + AfterABreath;
        float seen = breath.Element.Look switch { SpellLook.Storm => 0.62f, SpellLook.Flashes => 0.85f, SpellLook.Light => 0.88f, _ => Seconds };
        int spells = 1 + Math.Max(0, Mathf.CeilToInt((whole - seen) / BetweenTwo));

        // A light or a bolt comes down for every few places, and none of the others asks for a middle.
        Vector2[] middles = [.. breath.Places.Where((_, number) => number % 8 == 0)];
        for (int number = 0; number < spells && breath.Places.Length > 0; number++)
        {
            float begins = spells == 1 ? 0 : (whole - seen) * number / (spells - 1);

            // One that is longer than the breath goes faster.
            float age = (BeforeABreath + breath.Passed - begins) * Math.Max(1, seen / whole);
            if (age is >= 0 and < Seconds)
            {
                // They take turns, because all of them everywhere would hide whoever stands there. The ground shows the whole strip.
                Vector2[] places = spells == 1 || breath.Places.Length <= FewPlaces ? breath.Places : [.. breath.Places.Where((_, place) => (((place + 1) / 2) + number) % 2 == 0)];
                yield return new Miracle(breath.Element, Hurts: true, Heals: false, Weakens: false, Size: 1, middles, places, breath.Seed + (number * 97), age);
            }
        }
    }

    /// <summary>What an element looks like in small, for a button.</summary>
    /// <param name="half">About half as high as it becomes.</param>
    public void DrawSign(ElementDef element, Vector2 at, float half)
    {
        brush.Move(at, half / 10);
        Mote(element.Look, Vector2.Zero, 5, 0.16f, 1, GlowOf(element));
        brush.Move(Vector2.Zero, 1);
    }

    private static Color GroundOf(ElementDef element) => element.Look switch
    {
        SpellLook.Shadows => Night,
        SpellLook.Stones => GlowOf(element).Darkened(0.35f),
        SpellLook.Thorns => Vine,
        _ => GlowOf(element),
    };

    /// <summary>Every how many of them something large is drawn.</summary>
    private static int StepOf(Miracle spell) => Math.Max(1, (spell.Feet.Length + MostStruck - 1) / MostStruck);

    private void Strike(Miracle spell)
    {
        Color glow = GlowOf(spell.Element);
        switch (spell.Element.Look)
        {
            case SpellLook.Light:
                Beams(spell, glow);
                break;
            case SpellLook.Flashes:
                Bolts(spell, glow, fromTheSky: 1);
                Leaps(spell, glow);
                break;
            case SpellLook.Storm:
                Bolts(spell, glow, fromTheSky: 3);
                break;
            default:
                // Each of them has their own, one a little after the other. With too many, only some of them.
                int step = StepOf(spell);
                for (int number = 0; number < spell.Feet.Length; number += step)
                {
                    int seed = spell.Seed + (number * 13);
                    float own = ((spell.Age / Seconds) - (0.25f * Part(seed, 1))) / 0.75f;
                    if (own is > 0 and < 1)
                    {
                        StrikeOne(spell.Element.Look, spell.Feet[number], own, seed, glow);
                    }
                }

                break;
        }
    }

    /// <param name="done">From 0 to 1.</param>
    private void StrikeOne(SpellLook look, Vector2 foot, float done, int seed, Color glow)
    {
        switch (look)
        {
            case SpellLook.Flames:
                Flames(foot, done, seed, glow);
                break;
            case SpellLook.Stones:
                Stone(foot, done, seed, glow);
                break;
            case SpellLook.Ice:
                Ice(foot, done, seed, glow);
                break;
            case SpellLook.Shadows:
                Wisps(foot, done, seed, glow);
                break;
            case SpellLook.Thorns:
                Thorns(foot, done, seed, glow);
                break;
        }
    }

    /// <summary>Wide light falls from the sky onto a few of those whom the spell reaches.</summary>
    private void Beams(Miracle spell, Color glow)
    {
        const float High = 330;
        for (int beam = 0; beam < 3 * spell.Middles.Length; beam++)
        {
            float own = ((spell.Age / Seconds) - (beam % 3 * 0.14f)) / 0.6f;
            if (own is <= 0 or >= 1)
            {
                continue;
            }

            // It opens at once and closes slowly.
            float strength = MathF.Sin(MathF.Sqrt(own) * Mathf.Pi);
            Vector2 below = View(VictimOf(spell, beam), 0);
            Vector2 above = below - new Vector2(0, High);
            foreach ((float half, Color paint) in ((float, Color)[])[(30, new Color(glow, 0.35f)), (17, new Color(glow, 0.6f)), (7, new Color(1, 1, 1, 0.95f))])
            {
                Color bright = new(paint, paint.A * strength);
                Vector2 wide = new(half * (0.5f + (0.5f * strength)), 0);
                brush.Quad(above - (wide * 0.55f), above + (wide * 0.55f), below + wide, below - wide, new Color(paint, 0), bright);
            }

            brush.Star(below - new Vector2(0, 26), 34 * strength, own * 0.6f, new Color(Straw, strength));
            brush.Puff(below, 40 * strength, new Color(glow.Lightened(0.4f), 0.8f * strength));
        }
    }

    /// <summary>Jagged light from above strikes a few of those whom the spell reaches.</summary>
    /// <param name="fromTheSky">How many for each squad.</param>
    private void Bolts(Miracle spell, Color glow, int fromTheSky)
    {
        const float High = 260;
        const float Longest = 0.42f;
        for (int bolt = 0; bolt < fromTheSky * spell.Middles.Length; bolt++)
        {
            float age = spell.Age - (bolt % fromTheSky * 0.1f);
            if (age is >= 0 and <= Longest)
            {
                Vector2 foot = VictimOf(spell, fromTheSky == 1 ? bolt * 3 : bolt);
                Vector2 lean = new((Part(spell.Seed, bolt + 50) - 0.5f) * 150, -High);
                float strength = 1 - (age / Longest * (age / Longest));

                // It flickers: every moment it takes another way to the same victim.
                Jag(View(foot, 0.1f), View(foot, 0.1f) + lean, 44, spell.Seed + (100 * bolt) + (1000 * (int)(age / 0.07f)), glow, strength, fades: true);
                brush.Puff(View(foot, 0.5f), 30 * strength, new Color(glow.Lightened(0.6f), 0.8f * strength));
            }
        }
    }

    /// <summary>Jagged light leaps from one victim to the next.</summary>
    private void Leaps(Miracle spell, Color glow)
    {
        const float Longest = 0.3f;
        const int Leaps = 6;
        for (int leap = 0; leap < Leaps && spell.Feet.Length > 1; leap++)
        {
            float age = spell.Age - (leap * 0.11f);
            if (age is < 0 or > Longest)
            {
                continue;
            }

            float strength = 1 - (age / Longest * (age / Longest));
            (Vector2 from, Vector2 to) = (VictimOf(spell, leap), VictimOf(spell, leap + 1));
            Jag(View(from, 0.8f), View(to, 0.8f), 26, spell.Seed + (100 * leap) + (1000 * (int)(age / 0.06f)), glow, strength, fades: false);
            brush.Puff(View(to, 0.7f), 26 * strength, new Color(glow.Lightened(0.5f), 0.8f * strength));
        }
    }

    /// <param name="wild">How far it strays from the straight way.</param>
    /// <param name="fades">Whether its far end fades into the sky.</param>
    private void Jag(Vector2 from, Vector2 to, float wild, int shape, Color glow, float strength, bool fades)
    {
        const int Turns = 9;
        Vector2 before = from;
        Vector2 across = (to - from).Normalized().Orthogonal();
        for (int turn = 1; turn <= Turns; turn++)
        {
            float way = (float)turn / Turns;
            Vector2 next = from.Lerp(to, way) + (across * ((Part(shape, turn) - 0.5f) * (turn == Turns && !fades ? 0 : wild)));
            float clear = strength * (fades ? Math.Min(1, 2.2f * (1.05f - way)) : 1);
            Vector2 aside = (next - before).Normalized().Orthogonal() * 15;
            Color soft = new(glow, 0.55f * clear);
            brush.Quad(before, next, next + aside, before + aside, soft, new Color(soft, 0));
            brush.Quad(before, next, next - aside, before - aside, soft, new Color(soft, 0));
            brush.Ray(before, next, 3.4f, 3.4f, new Color(glow, clear), new Color(glow, clear));
            brush.Ray(before, next, 1.9f, 1.9f, new Color(1, 1, 1, clear), new Color(1, 1, 1, clear));
            if (turn % 3 == 1)
            {
                Vector2 end = before + new Vector2((Part(shape, turn + 60) - 0.5f) * 120, 30);
                brush.Ray(before, end, 1.3f, 0.6f, new Color(glow.Lightened(0.6f), 0.9f * clear), new Color(glow, 0));
            }

            before = next;
        }
    }

    /// <summary>Tongues of fire that lick up around somebody.</summary>
    private void Flames(Vector2 foot, float done, int seed, Color glow)
    {
        for (int tongue = 0; tongue < 4; tongue++)
        {
            float own = Math.Clamp((done * 1.5f) - (0.5f * Part(seed, tongue + 10)), 0, 1);
            float strength = MathF.Sin(own * Mathf.Pi);
            Vector2 below = View(foot + (Vector2.FromAngle((tongue + Part(seed, tongue)) * Mathf.Tau / 4) * 0.3f), 0);
            float sway = MathF.Sin((done * 14) + Part(seed, tongue + 20) + tongue) * 9;
            float high = (48 + (34 * Part(seed, tongue + 30))) * strength;
            foreach ((float part, Color paint) in ((float, Color)[])[(1, glow), (0.72f, glow.Lerp(Ember, 0.75f)), (0.42f, Straw)])
            {
                Leaf(below, below + new Vector2(sway * part, -high * part), 11 * part * strength, new Color(paint, 0.95f * Math.Min(1, strength * 1.6f)), new Color(paint, 0.7f * strength));
            }
        }
    }

    /// <summary>A rock falls on somebody, and breaks.</summary>
    private void Stone(Vector2 foot, float done, int seed, Color glow)
    {
        const float Falls = 0.35f;
        Vector2 below = View(foot, 0);
        float size = 9 + (7 * Part(seed, 2));
        Color rock = glow.Darkened(0.3f).Lerp(new Color("8d8578"), 0.45f);
        if (done < Falls)
        {
            float way = done / Falls;
            Vector2 at = below - new Vector2((Part(seed, 3) - 0.5f) * 60 * (1 - way), 250 * (1 - (way * way)));
            brush.Ray(at, at - new Vector2(0, 46 * way), size * 0.7f, 1, new Color(glow, 0.45f), new Color(glow, 0));
            Rock(at, size, seed, way * 5, rock, 1);
            return;
        }

        float after = (done - Falls) / (1 - Falls);
        brush.Puff(below - new Vector2(0, 12), 20 + (34 * MathF.Sqrt(after)), new Color(glow.Lightened(0.45f), 0.75f * (1 - after)));
        for (int piece = 0; piece < 5; piece++)
        {
            float far = (piece - 2) * 13 * (0.7f + Part(seed, piece + 5));
            float high = (40 + (30 * Part(seed, piece + 15))) * 4 * after * (0.75f - after);
            Rock(below + new Vector2(far * after, ((Part(seed, piece + 25) - 0.5f) * 18 * after) - Math.Max(0, high)), size * (0.25f + (0.3f * Part(seed, piece + 35))), seed + piece, after * 6, rock, Math.Min(1, 3 * (1 - after)));
        }
    }

    /// <summary>Spikes of ice shoot up around somebody, stand there, and melt.</summary>
    private void Ice(Vector2 foot, float done, int seed, Color glow)
    {
        float grown = Math.Min(1, MathF.Sqrt(done * 4));
        float clear = Math.Min(1, 3 * (1 - done));
        for (int spike = 0; spike < 5; spike++)
        {
            float lean = (spike - 2) * 0.27f;
            Vector2 below = View(foot, 0) + new Vector2((spike - 2) * 9, 4 - Math.Abs((spike - 2) * 2));
            Vector2 way = Vector2.Up.Rotated(lean + (0.15f * (Part(seed, spike) - 0.5f)));
            Vector2 tip = below + (way * grown * (18 + (18 * Part(seed, spike + 10)) + (spike == 2 ? 14 : 0)));
            Vector2 aside = way.Orthogonal() * 4.5f;
            brush.Quad(below - (aside * 1.25f), below + (aside * 1.25f), tip, tip, new Color(Edge, 0.5f * clear), new Color(Edge, 0.5f * clear));
            brush.Quad(below - aside, below, tip, tip, new Color(glow, clear), new Color(Snow, clear));
            brush.Quad(below, below + aside, tip, tip, new Color(glow.Lightened(0.55f), clear), new Color(Snow, clear));
        }

        brush.Puff(View(foot, 0.1f), 34 * grown, new Color(Snow, 0.55f * (1 - done)));
    }

    /// <summary>Dark smoke winds up around somebody, with a pale rim.</summary>
    private void Wisps(Vector2 foot, float done, int seed, Color glow)
    {
        const int Parts = 9;
        float clear = MathF.Sin(done * Mathf.Pi);
        for (int wisp = 0; wisp < 2; wisp++)
        {
            float turn = (wisp * Mathf.Pi) + (Part(seed, wisp) * 2) + (done * 4);
            foreach ((float wide, Color paint) in ((float, Color)[])[(8, new Color(glow, 0.55f * clear)), (4.6f, new Color(Night, 0.8f * clear))])
            {
                Vector2 before = On(0);
                for (int part = 1; part <= Parts; part++)
                {
                    Vector2 next = On(part);
                    float left = 1 - ((float)part / Parts);
                    brush.Ray(before, next, wide * (left + (1f / Parts)), wide * left, paint, paint);
                    before = next;
                }
            }

            Vector2 On(int part)
            {
                float up = (float)part / Parts;
                Vector2 round = Vector2.FromAngle(turn + (up * 3.4f)) * (0.42f * (1 - (up * 0.5f)));
                return View(foot + round, up * 2.1f * Math.Min(1, done * 2.2f));
            }
        }
    }

    /// <summary>Thorns break out of the ground and close over somebody.</summary>
    private void Thorns(Vector2 foot, float done, int seed, Color glow)
    {
        const int Parts = 7;
        float grown = Math.Min(1, done * 2.6f);
        float clear = Math.Min(1, 3 * (1 - done));
        for (int vine = 0; vine < 4; vine++)
        {
            int side = vine % 2 == 0 ? -1 : 1;
            float high = 40 + (34 * Part(seed, vine));
            Vector2 below = View(foot, 0) + new Vector2(side * (14 + (8 * Part(seed, vine + 5))), (vine - 1.5f) * 4);
            Vector2 before = below;
            for (int part = 1; part <= Parts; part++)
            {
                float up = grown * part / Parts;
                Vector2 next = below + new Vector2(-side * 30 * up * up, -high * MathF.Sin(up * 2.2f));
                float wide = 4.2f * (1.15f - ((float)part / Parts));
                brush.Ray(before, next, wide + 1.6f, wide + 1, new Color(Edge, 0.7f * clear), new Color(Edge, 0.7f * clear));
                brush.Ray(before, next, wide, wide * 0.85f, new Color(Vine.Lerp(glow, 0.25f), clear), new Color(Vine.Lerp(glow, 0.5f), clear));
                if (part % 2 == 0)
                {
                    Vector2 point = (next - before).Normalized().Orthogonal() * (part % 4 == 0 ? 9 : -9);
                    brush.Ray(before, before + point, 2.2f, 0.2f, new Color(glow, clear), new Color(Straw, clear));
                }

                before = next;
            }
        }
    }

    /// <summary>Little things of the element around somebody whom a spell changes or heals.</summary>
    private void Motes(Miracle spell, Vector2 foot, float done, int seed, Color glow)
    {
        bool sinks = spell.Weakens;
        for (int mote = 0; mote < (spell.Feet.Length > MostStruck ? 2 : 4); mote++)
        {
            float own = Math.Clamp((done * 1.5f) - (0.5f * Part(seed, mote)), 0, 1);
            float strength = MathF.Sin(own * Mathf.Pi);
            Vector2 at = foot + (Vector2.FromAngle((mote + Part(seed, mote + 5)) * Mathf.Tau / 4) * 0.38f);
            float height = 1.8f * (sinks ? 1 - own : own);

            // A trail behind it says whether it rises or sinks.
            (Vector2 here, Vector2 behind) = (View(at, height), View(at, Math.Max(0, height + (sinks ? 0.6f : -0.6f))));
            Color light = glow.Lightened(0.35f);
            brush.Ray(here, behind, 1.8f, 0.8f, new Color(light, 0.8f * strength), new Color(light, 0));
            if (spell.Heals)
            {
                Cross(here, 6, new Color(light, strength), new Color(Edge, 0.6f * strength));
            }
            else
            {
                Mote(spell.Element.Look, here, seed + mote, own, strength, glow);
            }
        }
    }

    private void Mote(SpellLook look, Vector2 at, int seed, float done, float strength, Color glow)
    {
        Color paint = new(glow.Lightened(0.25f), strength);
        switch (look)
        {
            case SpellLook.Light:
                brush.Star(at, 11, done * 2, paint);
                brush.Star(at, 6, (done * 2) + (Mathf.Pi / 4), new Color(1, 1, 1, strength));
                break;
            case SpellLook.Flashes:
                Vector2 way = Vector2.FromAngle(Part(seed, 7) * Mathf.Tau) * 9;
                Vector2 bend = way.Orthogonal() * 0.45f;
                brush.Ray(at - way, at + bend, 1, 2.4f, paint, new Color(1, 1, 1, strength));
                brush.Ray(at + bend, at - bend, 2.4f, 2.4f, new Color(1, 1, 1, strength), new Color(1, 1, 1, strength));
                brush.Ray(at - bend, at + way, 2.4f, 0.4f, new Color(1, 1, 1, strength), paint);
                break;
            case SpellLook.Storm:
                Curl(at, 9, done * 5, paint);
                break;
            case SpellLook.Flames:
                Leaf(at + new Vector2(0, 6), at - new Vector2(MathF.Sin(done * 11) * 4, 12), 5, new Color(glow.Lerp(Ember, 0.6f), strength), new Color(glow, strength));
                break;
            case SpellLook.Stones:
                Rock(at, 5.5f, seed, done * 4, glow.Darkened(0.2f), strength);
                break;
            case SpellLook.Ice:
                for (int arm = 0; arm < 3; arm++)
                {
                    Vector2 half = Vector2.FromAngle((arm * Mathf.Pi / 3) + done) * 7;
                    brush.Ray(at - half, at + half, 1.2f, 1.2f, new Color(Snow, strength), new Color(Snow, strength));
                }

                break;
            case SpellLook.Shadows:
                // A dark flame with a pale rim.
                Vector2 tip = new(MathF.Sin((done * 9) + seed) * 5, -14);
                Leaf(at + new Vector2(0, 9), at + (tip * 1.15f), 7.5f, paint, paint);
                Leaf(at + new Vector2(0, 7), at + (tip * 0.85f), 5.2f, new Color(Night, strength), new Color(Night, strength));
                break;
            case SpellLook.Thorns:
                Vector2 blade = Vector2.FromAngle((Part(seed, 8) * Mathf.Tau) + (done * 3)) * 10;
                Leaf(at - blade, at + blade, 5.5f, paint, new Color(glow.Darkened(0.25f), strength));
                brush.Ray(at - (blade * 1.3f), at + (blade * 0.6f), 0.9f, 0.4f, new Color(Vine, strength), new Color(Vine, strength));
                break;
        }
    }

    /// <summary>A gust that runs around somebody.</summary>
    private void Wind(Vector2 foot, float done, int seed, bool sinks, Color glow)
    {
        const int Parts = 8;
        float strength = MathF.Sin(done * Mathf.Pi);
        for (int gust = 0; gust < 2; gust++)
        {
            float height = 0.25f + (0.8f * gust) + (0.4f * (sinks ? 1 - done : done));
            float begin = (Part(seed, gust) * Mathf.Tau) + (done * 7);
            Vector2 before = On(0);
            for (int part = 1; part <= Parts; part++)
            {
                Vector2 next = On(part);
                float wide = 2.4f * MathF.Sin((float)part / (Parts + 1) * Mathf.Pi);
                Color paint = new(glow.Lightened(0.55f), 0.85f * strength);
                brush.Ray(before, next, wide, wide, paint, paint);
                before = next;
            }

            Vector2 On(int part) => View(foot + (Vector2.FromAngle(begin + (2.6f * part / Parts)) * (0.5f + (0.06f * gust))), height);
        }
    }

    /// <summary>A line that rolls itself up, like a breath of wind.</summary>
    private void Curl(Vector2 at, float size, float turn, Color color)
    {
        const int Parts = 10;
        Vector2 before = On(0);
        for (int part = 1; part <= Parts; part++)
        {
            Vector2 next = On(part);
            brush.Ray(before, next, 1.7f, 1.7f, color, color);
            before = next;
        }

        Vector2 On(int part) => at + (Vector2.FromAngle(turn + (5.2f * part / Parts)) * (size * (0.2f + (0.8f * part / Parts))));
    }

    /// <summary>A pointed shape with a round belly close to its foot, like a flame or a leaf.</summary>
    private void Leaf(Vector2 foot, Vector2 tip, float half, Color inner, Color outer)
    {
        Vector2 aside = (tip - foot).Normalized().Orthogonal() * half;
        Span<(Vector2 At, Color Color)> rim =
        [
            (foot, outer),
            (foot.Lerp(tip, 0.3f) + aside, outer),
            (foot.Lerp(tip, 0.65f) + (aside * 0.6f), outer),
            (tip, new Color(outer, outer.A * 0.6f)),
            (foot.Lerp(tip, 0.65f) - (aside * 0.6f), outer),
            (foot.Lerp(tip, 0.3f) - aside, outer),
        ];
        brush.Fan(foot.Lerp(tip, 0.35f), inner, rim);
    }

    /// <summary>A lump with corners, lit from above.</summary>
    private void Rock(Vector2 at, float size, int seed, float turn, Color color, float clear)
    {
        const int Corners = 7;
        Span<(Vector2 At, Color Color)> rim = stackalloc (Vector2, Color)[Corners];
        foreach ((float larger, bool isEdge) in ((float, bool)[])[(1.6f, true), (0, false)])
        {
            for (int corner = 0; corner < Corners; corner++)
            {
                Vector2 way = Vector2.FromAngle((corner * Mathf.Tau / Corners) + turn);
                Color paint = isEdge ? Edge : way.Y < -0.2f ? color.Lightened(0.3f) : way.Y > 0.4f ? color.Darkened(0.35f) : color;
                rim[corner] = (at + (way * ((size * (0.78f + (0.4f * Part(seed, corner + 20)))) + larger)), new Color(paint, clear));
            }

            brush.Fan(at, new Color(isEdge ? Edge : color, clear), rim);
        }
    }

    /// <summary>The sign of healing.</summary>
    private void Cross(Vector2 at, float half, Color color, Color edge)
    {
        foreach ((float larger, Color paint) in ((float, Color)[])[(1.4f, edge), (0, color)])
        {
            float thick = (half / 3) + larger;
            brush.Ray(at - new Vector2(half + larger, 0), at + new Vector2(half + larger, 0), thick, thick, paint, paint);
            brush.Ray(at - new Vector2(0, half + larger), at + new Vector2(0, half + larger), thick, thick, paint, paint);
        }
    }

    /// <summary>Someone whom the spell reaches, always the same for the same number. Three follow each other in every squad.</summary>
    private static Vector2 VictimOf(Miracle spell, int number) =>
        spell.Feet.Length == 0 ? spell.Middles[number / 3 % spell.Middles.Length] : spell.Feet[(int)(Part(spell.Seed, number) * spell.Feet.Length)];

    private static Vector2 View(Vector2 tile, float above) => Ground.ToView(tile.X, tile.Y, above);

    /// <summary>From 0 to almost 1, and always the same for the same numbers.</summary>
    private static float Part(int seed, int number) => LandPainter.HashOf(seed, number) % 997 / 997f;

    /// <summary>A spell that has just been cast, or a shot of an element that has just burst.</summary>
    /// <param name="Weakens">Whether it is for enemies and does not hurt them.</param>
    /// <param name="Size">How large its circles on the ground are. 1 for a spell.</param>
    /// <param name="Middles">Of the squads that it reaches, in tiles.</param>
    /// <param name="Feet">Where everybody stands whom it reaches.</param>
    /// <param name="Age">In seconds.</param>
    internal readonly record struct Miracle(ElementDef Element, bool Hurts, bool Heals, bool Weakens, float Size, Vector2[] Middles, Vector2[] Feet, int Seed, float Age);

    /// <summary>The breath of a creature at one moment.</summary>
    /// <param name="Mouth">Where it comes from, in points of the view.</param>
    /// <param name="Places">Points of the ground on which it hurts, spread evenly, in tiles.</param>
    /// <param name="Apart">How far they are from each other, in tiles.</param>
    /// <param name="Drawn">From 0 to 1, how far the creature is with drawing breath. It hurts nobody before it has reached 1.</param>
    /// <param name="Passed">For how long it has hurt whoever stands there, in seconds.</param>
    /// <param name="Lasts">For how long it does so in all, in seconds.</param>
    internal readonly record struct Breathing(ElementDef Element, Vector2 Mouth, Vector2[] Places, float Apart, int Seed, float Drawn, float Passed, float Lasts);
}
