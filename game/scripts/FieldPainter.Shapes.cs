using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>The single things that lie on a battlefield. Places are in tiles, and small sizes in points of the view.</summary>
internal sealed partial class FieldPainter
{
    /// <summary>A patch without an edge or a clear shape.</summary>
    private void Soft(Vector2 at, float radius, Color color, uint chance)
    {
        const int Corners = 16;
        ReadOnlySpan<(float Far, float Strength)> rings = [(0.35f, 0.92f), (0.62f, 0.55f), (0.85f, 0.16f), (1.05f, 0)];
        color = Seen(color);
        Span<(Vector2 At, Color Color)> last = stackalloc (Vector2, Color)[Corners];
        Span<(Vector2 At, Color Color)> next = stackalloc (Vector2, Color)[Corners];
        for (int ring = 0; ring < rings.Length; ring++)
        {
            Color paint = new(color, color.A * rings[ring].Strength);
            for (int corner = 0; corner < Corners; corner++)
            {
                next[corner] = (View(at + (Bend(chance, corner * Mathf.Tau / Corners) * radius * rings[ring].Far)), paint);
            }

            if (ring == 0)
            {
                brush.Fan(View(at), color, next);
            }

            for (int corner = 0; corner < Corners && ring > 0; corner++)
            {
                int other = (corner + 1) % Corners;
                brush.Quad(last[corner].At, last[other].At, next[other].At, next[corner].At, last[corner].Color, paint);
            }

            next.CopyTo(last);
        }
    }

    /// <summary>A way out from the middle of a round thing that is not quite round, about 1 long.</summary>
    private static Vector2 Bend(uint chance, float angle) => Vector2.FromAngle(angle)
        * (0.92f + (0.2f * MathF.Sin(angle + (Part(chance, 21) * Mathf.Tau))) + (0.14f * MathF.Sin((2 * angle) + (Part(chance, 22) * Mathf.Tau))) + (0.07f * MathF.Sin((3 * angle) + (Part(chance, 23) * Mathf.Tau))));

    /// <summary>Several patches of bare earth beside each other, where many people have walked.</summary>
    private void Worn(Vector2 middle, float radius, int patches, int number)
    {
        for (int patch = 0; patch < patches; patch++)
        {
            uint chance = LandPainter.HashOf(patch, (int)(seed % 911) + number);
            Vector2 at = middle + (Vector2.FromAngle((patch + Part(chance, 1)) * Mathf.Tau / patches) * radius * 0.55f * Part(chance, 2));
            Soft(at, radius * (0.5f + (0.35f * Part(chance, 3))), new Color(Earth.Lerp(here.Color, 0.15f), 0.42f), chance);
        }
    }

    private void Disc(Vector2 at, float radius, Color middle, Color rim) => brush.Disc(shown(at), radius, Seen(middle), Seen(rim), corners: 16);

    /// <summary>Points close to each other on a smooth line through these.</summary>
    private static Vector2[] Curve(ReadOnlySpan<Vector2> points)
    {
        List<Vector2> line = [];
        for (int point = 0; point < points.Length - 1; point++)
        {
            (Vector2 from, Vector2 to) = (points[point], points[point + 1]);
            (Vector2 before, Vector2 after) = (points[Math.Max(0, point - 1)], points[Math.Min(points.Length - 1, point + 2)]);
            int steps = Math.Max(1, Mathf.CeilToInt(from.DistanceTo(to) / 0.7f));
            for (int step = 0; step < steps; step++)
            {
                line.Add(from.CubicInterpolate(to, before, after, (float)step / steps));
            }
        }

        line.Add(points[^1]);
        return [.. line];
    }

    /// <summary>A way that many feet have made. Its sides fade into the land beside it.</summary>
    /// <param name="half">Half of its width, in tiles.</param>
    private void Way(ReadOnlySpan<Vector2> points, float half, Color color, bool hasRuts)
    {
        Vector2[] line = Curve(points);
        Color paint = Seen(new Color(color.Lerp(here.Color, 0.14f), 0.85f));
        Color clear = new(paint, 0);
        Color rut = Seen(new Color(color.Darkened(0.32f), 0.5f));
        for (int step = 0; step < line.Length - 1; step++)
        {
            (Vector2 from, Vector2 to) = (line[step], line[step + 1]);
            (Vector2 aside, Vector2 next) = (AsideAt(step), AsideAt(step + 1));
            (float wide, float last) = (WidthAt(step), WidthAt(step + 1));
            Strip(-0.6f, 0.6f, paint, paint);
            Strip(0.6f, 1.3f, paint, clear);
            Strip(-0.6f, -1.3f, paint, clear);
            if (hasRuts && step % 5 != 4)
            {
                Strip(-0.42f, -0.28f, rut, rut);
                Strip(0.3f, 0.44f, rut, rut);
            }

            void Strip(float first, float second, Color near, Color far) => brush.Fan(
                View(from + (aside * wide * first)), Fading(near, step),
                [(View(to + (next * last * first)), Fading(near, step + 1)), (View(to + (next * last * second)), Fading(far, step + 1)), (View(from + (aside * wide * second)), Fading(far, step))], isClosed: false);
        }

        // Nobody has cut it off at its ends.
        Color Fading(Color color, int step) => new(color, color.A * Math.Clamp(Math.Min(step, line.Length - 1 - step) / 5f, 0, 1));

        Vector2 AsideAt(int step) => (line[Math.Min(step + 1, line.Length - 1)] - line[Math.Max(step - 1, 0)]).Normalized().Orthogonal();

        float WidthAt(int step) => half * (0.82f + (0.36f * Noise(line[step], 7)));
    }

    /// <summary>A floor of flat stones. Some are missing, and there the ground shows.</summary>
    /// <param name="size">Of one stone.</param>
    /// <param name="strength">How many of the stones are left at a point: all from 1 on, none at 0.</param>
    private void Paving(Rect2 area, Color color, Vector2 size, Func<Vector2, float> strength)
    {
        for (int row = 0; row * size.Y < area.Size.Y; row++)
        {
            for (int column = 0; column * size.X < area.Size.X; column++)
            {
                uint chance = LandPainter.HashOf((column * 71) + 5, (row * 337) + (int)(seed % 5003));
                Vector2 middle = area.Position + new Vector2((column + 0.5f + (row % 2 * 0.5f)) * size.X, (row + 0.5f) * size.Y);
                if (!whole.Grow(-0.4f).HasPoint(middle) || strength(middle) < 0.15f + (0.85f * Part(chance, 1)))
                {
                    continue;
                }

                Vector2 half = size * (0.44f + (0.03f * Part(chance, 2)));
                ReadOnlySpan<Vector2> corners = [Corner(-1, -1, 3), Corner(1, -1, 4), Corner(1, 1, 5), Corner(-1, 1, 6)];
                Tile(middle, corners, color, chance);

                Vector2 Corner(int x, int y, int number) => middle + (new Vector2(x, y) * half * (0.9f + (0.14f * Part(chance, number))));
            }
        }
    }

    /// <summary>Flat stones around a point, like the pieces of a wheel.</summary>
    private void RingOfSlabs(Vector2 middle, float inner, float wide, Color color, float strength, int number)
    {
        int count = Mathf.RoundToInt((inner + (wide / 2)) * Mathf.Tau / 1.25f);
        for (int stone = 0; stone < count; stone++)
        {
            uint chance = LandPainter.HashOf(stone, (int)(seed % 911) + number);
            if (Part(chance, 1) > strength)
            {
                continue;
            }

            float from = (stone + 0.04f + (number * 0.31f)) * Mathf.Tau / count;
            float to = from + (0.92f * Mathf.Tau / count);
            float far = inner + (wide * 0.94f);
            Tile(middle + (Vector2.FromAngle((from + to) / 2) * (inner + (wide / 2))), [On(from, inner), On(from, far), On(to, far), On(to, inner)], color, chance);
        }

        Vector2 On(float angle, float radius) => middle + (Vector2.FromAngle(angle) * radius);
    }

    /// <summary>One flat stone of a floor, with a dark gap at the side that lies in the shade. Some are cracked.</summary>
    private void Tile(Vector2 middle, ReadOnlySpan<Vector2> corners, Color color, uint chance)
    {
        color = color.Darkened(0.16f * Part(chance, 7)).Lerp(here.Color, 0.16f * Part(chance, 8));
        Color gap = Seen(new Color(color.Darkened(0.5f), 0.7f));
        Color seen = Seen(new Color(color, 0.92f));
        Vector2 low = new(1, 2);
        brush.Quad(View(corners[0]) + low, View(corners[1]) + low, View(corners[2]) + low, View(corners[3]) + low, gap, gap);
        brush.Quad(View(corners[0]), View(corners[1]), View(corners[2]), View(corners[3]), Seen(new Color(color.Lightened(0.07f), 0.92f)), seen);
        if (chance / 3 % 7 == 0)
        {
            Vector2 from = View(corners[0].Lerp(corners[1], 0.2f + (0.6f * Part(chance, 9))));
            Vector2 to = View(corners[2].Lerp(corners[3], 0.2f + (0.6f * Part(chance, 10))));
            Vector2 bend = View(middle) + new Vector2((Part(chance, 11) * 10) - 5, 0);
            Stroke(from, bend, 1.3f, gap);
            Stroke(bend, to, 1.3f, gap);
        }
    }

    /// <summary>What is left of a column where it once stood: a round stone in the floor.</summary>
    private void ColumnBase(Vector2 at, Color stone)
    {
        if (!whole.Grow(-1).HasPoint(at))
        {
            return;
        }

        Disc(at + new Vector2(0.06f, 0.06f), 0.62f, new Color(stone.Darkened(0.55f), 0.7f), new Color(stone.Darkened(0.55f), 0.5f));
        Disc(at, 0.58f, stone.Darkened(0.1f), stone.Darkened(0.05f));
        brush.Ring(shown(at), 0.36f, 0.42f, Seen(new Color(stone.Darkened(0.4f), 0.7f)));
        Disc(at, 0.36f, stone.Lightened(0.08f), stone);
    }

    /// <summary>A flat rock that hardly comes out of the ground.</summary>
    /// <param name="radius">In tiles.</param>
    private void Slab(Vector2 at, float radius, Color color, uint chance)
    {
        const int Corners = 7;
        Span<(Vector2 At, Color Color)> rim = stackalloc (Vector2, Color)[Corners];
        Span<(Vector2 At, Color Color)> below = stackalloc (Vector2, Color)[Corners];
        Color dark = Seen(new Color(color.Darkened(0.5f), 0.75f));
        for (int corner = 0; corner < Corners; corner++)
        {
            Vector2 way = Vector2.FromAngle(corner * Mathf.Tau / Corners);
            Vector2 point = View(at + (way * radius * (0.7f + (0.4f * Part(chance, corner + 30)))));
            float light = -0.7f * way.X;
            rim[corner] = (point, Seen(light > 0 ? color.Lightened(0.12f * light) : color.Darkened(-0.2f * light)));
            below[corner] = (point + new Vector2(1.5f, 3), dark);
        }

        brush.Fan(View(at) + new Vector2(1.5f, 3), dark, below);
        brush.Fan(View(at), Seen(color.Lightened(0.05f)), rim);
    }

    /// <summary>A piece of tilled land in long, slightly bent rows. Its ends are not quite even, and nothing grows out of it.</summary>
    /// <param name="isAlongX">Whether the rows run down to the right, or down to the left.</param>
    private void Plot(Rect2 plot, bool isAlongX, Crop crop, int number)
    {
        const float Step = 1.9f;
        const float End = 0.9f;
        float pitch = crop == Crop.Vines ? 1.5f : 0.62f;
        (float length, float width) = isAlongX ? (plot.Size.X, plot.Size.Y) : (plot.Size.Y, plot.Size.X);
        float phase = Part(seed, number) * Mathf.Tau;
        float bend = 0.12f + (0.3f * Part(seed, number + 1));
        Color soil = Earth.Lerp(here.Color, 0.3f);
        soil = crop == Crop.Stubble ? soil.Lerp(Straw, 0.4f) : soil;
        for (int row = 0; (row + 0.5f) * pitch < width; row++)
        {
            uint chance = LandPainter.HashOf(row, (int)(seed % 911) + number);
            float across = (row + 0.5f) * pitch;
            (float start, float end) = (1.1f * Part(chance, 1), length - (1.1f * Part(chance, 2)));
            Color earth = new(soil.Darkened(0.05f * Part(chance, 3)), 0.8f);
            for (float along = start; along < end - 0.05f; along += Step)
            {
                float next = Math.Min(along + Step, end);
                if (shownAt(At((along + next) / 2, across)).Shape == LandShape.Water && here.Shape != LandShape.Water)
                {
                    continue;
                }

                float half = crop == Crop.Vines ? 0.5f : pitch * 0.52f;
                Band(along, next, across, half, earth);
                Band(along, next, across + (half * 0.62f), half * 0.3f, new Color(soil.Darkened(0.34f), 0.55f));
                if (crop != Crop.Vines)
                {
                    Band(along, next, across - (half * 0.45f), half * 0.24f, new Color(soil.Lightened(0.16f), 0.5f));
                }
            }

            float every = crop switch { Crop.Stubble => 0.42f, Crop.Sprouts => 0.5f, Crop.Vines => 0.62f, _ => length };
            for (int plant = 0; start + (plant * every) < end && crop != Crop.Nothing; plant++)
            {
                uint luck = LandPainter.HashOf((row * 211) + plant, number);
                Vector2 at = At(start + ((plant + (0.5f * Part(luck, 1))) * every), across - (pitch * 0.12f));
                if (whole.HasPoint(at) && luck % 9 != 0)
                {
                    Plant(crop, at, luck);
                }
            }

            void Band(float first, float last, float middle, float half, Color color)
            {
                (Color from, Color to) = (Fading(first, color), Fading(last, color));
                brush.Fan(View(At(first, middle - half)), from, [(View(At(last, middle - half)), to), (View(At(last, middle + half)), to), (View(At(first, middle + half)), from)], isClosed: false);
            }

            Color Fading(float along, Color color) => Seen(new Color(color, color.A * Math.Clamp(Math.Min(along - start, end - along) / End, 0, 1)));
        }

        Vector2 At(float along, float across)
        {
            across += bend * MathF.Sin((along * 0.36f) + phase);
            Vector2 at = plot.Position + (isAlongX ? new Vector2(along, across) : new Vector2(across, along));
            return at.Clamp(whole.Position + (0.3f * Vector2.One), whole.End - (0.3f * Vector2.One));
        }
    }

    private void Plant(Crop crop, Vector2 at, uint chance)
    {
        Vector2 foot = View(at);
        switch (crop)
        {
            case Crop.Stubble:
                for (int blade = -1; blade <= 1; blade++)
                {
                    Stroke(foot + new Vector2(blade * 3, 0), foot + new Vector2((blade * 3.6f) + 1, -3 - (chance % 3)), 1.3f, Seen(new Color(Straw.Darkened(0.1f * (chance % 3)), 0.85f)));
                }

                break;
            case Crop.Sprouts:
                Color green = Seen(new Color(_leaf.Lightened(0.06f * (chance % 3)), 0.9f));
                brush.Quad(foot, foot + new Vector2(-6, -3), foot + new Vector2(-2, -5), foot, green, green);
                brush.Quad(foot, foot + new Vector2(6, -2), foot + new Vector2(2, -5), foot, green.Darkened(0.12f), green.Darkened(0.12f));
                break;
            default:
                // Vines that creep over the ground.
                for (int leaf = 0; leaf < 4; leaf++)
                {
                    Vector2 middle = foot + new Vector2((Part(chance, leaf + 2) * 22) - 11, (Part(chance, leaf + 7) * 9) - 6);
                    Color shade = Seen(_leaf.Darkened(0.14f * Part(chance, leaf + 12)).Lerp(here.Color, 0.2f));
                    float size = 5 + (3 * Part(chance, leaf + 17));
                    brush.Quad(middle - new Vector2(size, 0), middle - new Vector2(0, size * 0.7f), middle + new Vector2(size, 0), middle + new Vector2(0, size * 0.55f), shade.Lightened(0.1f), shade);
                }

                if (chance % 6 == 0)
                {
                    brush.Puff(foot, 3.4f, Seen(new Color("5b3568")));
                }

                break;
        }
    }

    /// <summary>Iron rails on sleepers. Their end is broken off.</summary>
    private void Rails(Vector2[] line)
    {
        Color sleeper = Seen(Wood.Darkened(0.3f).Lerp(here.Color, 0.1f));
        Color iron = Seen(new Color("565a61"));
        for (int step = 0; step < line.Length - 1; step++)
        {
            Vector2 ahead = (line[step + 1] - line[step]).Normalized();
            Vector2 aside = ahead.Orthogonal();
            Vector2 half = ahead * 0.11f;
            brush.Quad(View(line[step] - (aside * 0.62f) - half), View(line[step] + (aside * 0.62f) - half), View(line[step] + (aside * 0.62f) + half), View(line[step] - (aside * 0.62f) + half), sleeper, sleeper.Darkened(0.15f));
        }

        for (int step = 0; step < line.Length - 2; step++)
        {
            foreach (float side in (float[])[-0.38f, 0.38f])
            {
                if (step == line.Length - 3 && side > 0)
                {
                    continue;
                }

                Vector2 aside = (line[step + 1] - line[step]).Normalized().Orthogonal() * side;
                Vector2 next = (line[step + 2] - line[step + 1]).Normalized().Orthogonal() * side;
                Stroke(View(line[step] + aside) + new Vector2(0, 1), View(line[step + 1] + next) + new Vector2(0, 1), 3.4f, iron.Darkened(0.4f));
                Stroke(View(line[step] + aside), View(line[step + 1] + next), 2, iron.Lightened(0.25f));
            }
        }
    }

    /// <summary>What is left of a fire: ashes in a ring of stones, and logs that have not burned to the end.</summary>
    private void Ashes(Vector2 at, uint chance)
    {
        Soft(at, 1.7f, new Color(new Color("4a443e"), 0.6f), chance);
        Disc(at, 0.55f, new Color("37322e"), new Color("5d5650"));
        for (int stone = 0; stone < 9; stone++)
        {
            uint luck = LandPainter.HashOf(stone, (int)(chance % 8009));
            Slab(at + (Vector2.FromAngle(stone * Mathf.Tau / 9) * 0.72f), 0.15f + (0.05f * Part(luck, 1)), Rock, luck);
        }

        for (int log = 0; log < 3; log++)
        {
            Vector2 way = Vector2.FromAngle((log * 2.1f) + Part(chance, 4)) * 0.42f;
            Stroke(View(at - (way * 0.4f)), View(at + way), 4, new Color("241f1c"));
            Stroke(View(at + (way * 0.2f)) - new Vector2(0, 1), View(at + way) - new Vector2(0, 1), 1.6f, new Color("8a5a3a"));
        }
    }

    /// <summary>Water in a hollow, with a wet edge. The sky shows in it.</summary>
    private void Puddle(Vector2 at, float radius, uint chance)
    {
        const int Corners = 22;
        Soft(at, radius * 1.7f, new Color(Mud.Darkened(0.12f), 0.62f), chance);
        Color water = new Color("6f97a6").Lerp(here.Color, 0.3f);
        Span<(Vector2 At, Color Color)> rim = stackalloc (Vector2, Color)[Corners];
        Span<(Vector2 At, Color Color)> shore = stackalloc (Vector2, Color)[Corners];
        for (int corner = 0; corner < Corners; corner++)
        {
            Vector2 way = Bend(chance, corner * Mathf.Tau / Corners) * radius;
            rim[corner] = (View(at + way), Seen(water.Darkened(0.14f)));
            shore[corner] = (View(at + (way * 1.07f)), Seen(new Color(Mud.Darkened(0.3f), 0.45f)));
        }

        brush.Fan(View(at), water, shore);
        brush.Fan(View(at) - new Vector2(radius * 8, radius * 4), Seen(water.Lightened(0.14f)), rim);
        Color sky = new(1, 1, 1, 0.26f * _clear);
        for (int line = 0; line < 2; line++)
        {
            Vector2 middle = View(at) + new Vector2(((line * 22) - 14) * radius, ((line * 9) - 7) * radius);
            Vector2 half = new(13 * radius, 0);
            brush.Quad(middle - half, middle - new Vector2(0, 1.5f), middle + half, middle + new Vector2(0, 1.5f), sky, sky);
        }
    }

    /// <summary>A net that dries on the ground, with corks along its edge.</summary>
    private void Net(Vector2 at, uint chance)
    {
        const int Lines = 9;
        Vector2 along = Vector2.FromAngle(Part(chance, 5) * 1.2f) * 2.1f;
        Vector2 aside = along.Orthogonal() * 0.62f;
        Color cord = Seen(new Color(new Color("5f5140"), 0.75f));
        for (int line = 0; line <= Lines; line++)
        {
            float part = ((float)line / Lines * 2) - 1;
            float sag = 0.09f * MathF.Sin(line * 1.7f);
            Stroke(View(at + (along * part) - (aside * (1 + sag))), View(at + (along * (part + sag)) + (aside * (1 - sag))), 1.1f, cord);
            Stroke(View(at + (aside * part) - (along * (1 - sag))), View(at + (aside * (part - sag)) + (along * (1 + sag))), 1.1f, cord);
            brush.Puff(View(at + (along * part) - aside), 2.6f, Seen(new Color("c98f56")));
        }
    }

    private void Bones(Vector2 at, uint chance) => Bones(at, chance, size: 1.3f);

    /// <param name="size">1 for those of a person.</param>
    private void Bones(Vector2 at, uint chance, float size)
    {
        Vector2 foot = View(at);
        Color bone = Seen(Bone.Lerp(here.Color, 0.12f));
        Color dark = Seen(new Color(0.12f, 0.1f, 0.08f, 0.5f));
        float turn = Part(chance, 11) * Mathf.Pi;
        Vector2 way = new Vector2(MathF.Cos(turn), 0.55f * MathF.Sin(turn)) * size;
        switch (size > 2 ? 1 : chance / 11 % 5)
        {
            case 0:
                // A skull.
                brush.Puff(foot + new Vector2(1, 2), 7 * size, dark);
                Round(foot, 5 * size, bone);
                Round(foot + (new Vector2(4.4f, 2) * size), 2.8f * size, bone.Darkened(0.08f));
                Round(foot + (new Vector2(2.2f, 0.4f) * size), 1.4f * size, new Color("2b241d"));
                break;
            case 1:
                // Ribs along a spine.
                Stroke(foot - (way * 15) + (new Vector2(0.6f, 1.4f) * size), foot + (way * 15) + (new Vector2(0.6f, 1.4f) * size), 2.6f * size, dark);
                Stroke(foot - (way * 15), foot + (way * 15), 2.4f * size, bone);
                Round(foot + (way * 18), 3.6f * size, bone);
                for (int rib = -2; rib <= 2; rib++)
                {
                    Vector2 root = foot + (way * rib * 5.5f);
                    foreach (int side in (int[])[-1, 1])
                    {
                        Vector2 bend = root + (new Vector2(3, 5.5f * side) * size);
                        Vector2 tip = bend + (new Vector2(-1.5f, 3 * side) * size);
                        Stroke(root + (new Vector2(0.6f, 1) * size), bend + (new Vector2(0.6f, 1) * size), 1.8f * size, dark);
                        Stroke(root, bend, 1.6f * size, bone);
                        Stroke(bend, tip, 1.3f * size, bone.Darkened(0.06f));
                    }
                }

                break;
            default:
                Long(foot, way);
                if (chance % 2 == 0)
                {
                    Long(foot + (new Vector2(5, 3) * size), new Vector2(-way.Y * 1.6f, way.X * 0.5f));
                }

                break;
        }

        void Long(Vector2 middle, Vector2 along)
        {
            Stroke(middle - (along * 8) + new Vector2(0.5f, 1.4f), middle + (along * 8) + new Vector2(0.5f, 1.4f), 3 * size, dark);
            Stroke(middle - (along * 8), middle + (along * 8), 2 * size, bone);
            foreach (int end in (int[])[-1, 1])
            {
                Round(middle + (along * 8.6f * end) - new Vector2(0, size), 1.8f * size, bone);
                Round(middle + (along * 8.6f * end) + new Vector2(0, size), 1.8f * size, bone);
            }
        }
    }

    /// <summary>Marks of large claws in the ground.</summary>
    private void Claws(Vector2 at, uint chance)
    {
        Color dark = Seen(new Color(new Color("2f271f"), 0.5f));
        float turn = Part(chance, 1) * Mathf.Pi;
        Vector2 way = Vector2.FromAngle(turn);
        for (int claw = -1; claw <= 2; claw++)
        {
            Vector2 from = at + (way.Orthogonal() * claw * 0.2f);
            Vector2 middle = from + (way * 0.55f) + (way.Orthogonal() * 0.08f);
            Stroke(View(from), View(middle), 2.6f, dark);
            Stroke(View(middle), View(from + (way * 1.1f)), 1.4f, dark);
        }
    }

    private void Straws(Vector2 at, uint chance, int count)
    {
        Vector2 foot = View(at);
        for (int straw = 0; straw < count; straw++)
        {
            float turn = Part(chance, straw + 50) * Mathf.Pi;
            Vector2 middle = foot + new Vector2((Part(chance, straw + 60) * 34) - 17, (Part(chance, straw + 70) * 16) - 8);
            Vector2 half = new Vector2(MathF.Cos(turn), 0.5f * MathF.Sin(turn)) * 5;
            Stroke(middle - half, middle + half, 1.2f, Seen(new Color(Straw.Darkened(0.16f * Part(chance, straw + 80)), 0.8f)));
        }
    }

    /// <summary>Chips of fresh wood.</summary>
    private void Chips(Vector2 at, uint chance)
    {
        Vector2 foot = View(at);
        for (int chip = 0; chip < 6; chip++)
        {
            Vector2 middle = foot + new Vector2((Part(chance, chip + 50) * 30) - 15, (Part(chance, chip + 60) * 14) - 7);
            Color wood = Seen(new Color("c9a873").Darkened(0.2f * Part(chance, chip + 70)).Lerp(here.Color, 0.15f));
            brush.Quad(middle + new Vector2(-3.4f, 0), middle + new Vector2(-0.6f, -1.8f), middle + new Vector2(3.2f, 0.3f), middle + new Vector2(0.4f, 1.7f), wood, wood.Darkened(0.2f));
        }
    }

    /// <summary>What is left where somebody has felled a tree. It is lower than a foot.</summary>
    /// <param name="size">1 for that of a young tree.</param>
    private void Stump(Vector2 at, float size)
    {
        Vector2 foot = View(at);
        Vector2 up = new Vector2(0, -5) * size;
        brush.Disc(shown(at) + new Vector2(0.09f, 0.05f), 0.4f * size, Seen(new Color(0, 0, 0, 0.3f)), new Color(0, 0, 0, 0), corners: 12);
        foreach (Vector2 root in (Vector2[])[new(-15, 1), new(13, 4), new(1, 9)])
        {
            Vector2 aside = root.Normalized().Orthogonal() * 4 * size;
            brush.Quad(foot - aside, foot + aside, foot + (root * size), foot + (root * size), Seen(new Color("5d4731")), Seen(new Color("5d4731")));
        }

        Oval(foot, 10.5f, new Color("4f3c2a"));
        brush.Bar(new Rect2(foot + up - new Vector2(10.5f * size, 0), new Vector2(21, 5) * size), Seen(new Color("5d4731")));
        Oval(foot + up, 10.5f, new Color("5d4731"));
        Oval(foot + up, 9, new Color("b99a6b"));
        Oval(foot + up, 6, new Color("a5865a"));
        Oval(foot + up, 4.4f, new Color("bd9f70"));

        void Oval(Vector2 middle, float radius, Color color)
        {
            const int Corners = 12;
            Span<(Vector2 At, Color Color)> rim = stackalloc (Vector2, Color)[Corners];
            for (int corner = 0; corner < Corners; corner++)
            {
                Vector2 way = Vector2.FromAngle(corner * Mathf.Tau / Corners);
                rim[corner] = (middle + (new Vector2(way.X * radius, way.Y * radius / 2) * size), Seen(color));
            }

            brush.Fan(middle, Seen(color), rim);
        }
    }

    private void Pebbles(Vector2 at, uint chance, Color color)
    {
        Vector2 foot = View(at);
        for (int stone = 0; stone < 4; stone++)
        {
            Vector2 middle = foot + new Vector2((Part(chance, stone + 50) * 40) - 20, (Part(chance, stone + 60) * 18) - 9);
            float size = 0.55f + (0.75f * Part(chance, stone + 70));
            Color shade = Seen(color.Darkened(0.16f * Part(chance, stone + 80)).Lerp(here.Color, 0.15f));
            brush.Quad(middle + (new Vector2(-4.4f, 0.6f) * size), middle + (new Vector2(-1.6f, -3.6f) * size), middle + (new Vector2(3.4f, -2.8f) * size), middle + (new Vector2(5, 1.4f) * size), shade.Lightened(0.14f), shade.Darkened(0.24f));
        }
    }

    /// <summary>The print of a cloven hoof.</summary>
    private void Hoof(Vector2 at, uint chance)
    {
        Vector2 foot = View(at);
        Color dark = Seen(new Color(Mud.Darkened(0.35f), 0.55f));
        Vector2 way = new Vector2(1, Part(chance, 5) - 0.5f).Normalized() * 3.4f;
        foreach (float side in (float[])[-1.5f, 1.5f])
        {
            Stroke(foot + new Vector2(0, side) - way, foot + new Vector2(0, side) + way, 2.2f, dark);
        }
    }

    private void Leaves(Vector2 at, uint chance)
    {
        Color[] colors = [new("b98a3e"), new("9c5a30"), new("8a7038"), new("a89a4a"), new("7d5430")];
        Vector2 foot = View(at);
        for (int leaf = 0; leaf < 6; leaf++)
        {
            Vector2 middle = foot + new Vector2((Part(chance, leaf + 50) * 46) - 23, (Part(chance, leaf + 60) * 22) - 11);
            float turn = Part(chance, leaf + 70) * Mathf.Pi;
            Vector2 along = new Vector2(MathF.Cos(turn), 0.6f * MathF.Sin(turn)) * 4.2f;
            Vector2 aside = along.Orthogonal() * 0.42f;
            Color color = Seen(new Color(colors[(chance + leaf) % 5], 0.85f));
            brush.Quad(middle - along, middle + aside, middle + along, middle - aside, color, color.Darkened(0.12f));
        }
    }

    private void Twig(Vector2 at, uint chance)
    {
        Vector2 foot = View(at);
        float turn = Part(chance, 5) * Mathf.Pi;
        Vector2 way = new Vector2(MathF.Cos(turn), 0.5f * MathF.Sin(turn)) * 15;
        Color wood = Seen(new Color(new Color("4d3b29"), 0.85f));
        Stroke(foot - way, foot + way, 2.2f, wood);
        Stroke(foot, foot + (way * 0.55f) + new Vector2(-2, -6), 1.5f, wood);
        Stroke(foot - (way * 0.3f), foot + (way * 0.1f) + new Vector2(5, 5), 1.3f, wood);
    }

    private void Mushrooms(Vector2 at)
    {
        Vector2 foot = View(at);
        foreach ((Vector2 aside, float size) in ((Vector2, float)[])[(new(0, 0), 1), (new(7, 3), 0.8f), (new(-6, 4), 0.7f)])
        {
            Stroke(foot + aside, foot + aside - new Vector2(0, 4 * size), 2.2f * size, Seen(new Color("d8ccb0")));
            Round(foot + aside - new Vector2(0, 4.4f * size), 3.6f * size, Seen(new Color("a96a42")));
        }
    }

    /// <summary>A few flowers of one colour.</summary>
    private void Flowers(Vector2 at, uint chance)
    {
        Color color = ((Color[])[new("f1ead6"), new("e9cf58"), new("b79be0"), new("d98a8a")])[chance / 13 % 4];
        Vector2 foot = View(at);
        for (int flower = 0; flower < 11; flower++)
        {
            Vector2 root = foot + (Vector2.FromAngle(Part(chance, flower + 30) * Mathf.Tau) * new Vector2(38, 18) * Part(chance, flower + 50));
            Vector2 head = root - new Vector2(0, 4 + (2 * Part(chance, flower + 70)));
            Stroke(root, head, 1, new Color(_leaf.Darkened(0.2f), 0.7f));
            Round(head, 1.9f, new Color(color.Darkened(0.12f * Part(chance, flower + 90)), 0.95f));
        }
    }

    /// <summary>A few blades of dry or tall grass.</summary>
    private void Tuft(Vector2 at, uint chance, Color color, int blades, float high)
    {
        Vector2 foot = View(at);
        color = Seen(color.Lerp(here.Color, 0.35f));
        for (int blade = 0; blade < blades; blade++)
        {
            float side = blade - ((blades - 1) / 2f);
            Vector2 root = foot + new Vector2(side * 2, Math.Abs(side) * 0.6f);
            Vector2 tip = root + new Vector2((side * 2.4f) + (Part(chance, blade) * 4) - 2, -high * (0.7f + (0.5f * Part(chance, blade + 9))));
            brush.Quad(root - new Vector2(1.1f, 0), root + new Vector2(1.1f, 0), tip, tip, color.Darkened(0.28f), color);
        }
    }

    /// <summary>Leaves that lie on the water.</summary>
    private void Lilies(Vector2 at, uint chance)
    {
        for (int leaf = 0; leaf < 4; leaf++)
        {
            Vector2 middle = at + new Vector2(Part(chance, leaf + 50) - 0.5f, Part(chance, leaf + 60) - 0.5f);
            brush.Disc(shown(middle), 0.13f + (0.06f * Part(chance, leaf + 70)), _leaf.Lerp(here.Color, 0.3f), _leaf.Darkened(0.1f).Lerp(here.Color, 0.3f), corners: 9);
        }

        if (chance % 3 == 0)
        {
            Round(View(at), 2.6f, new Color("eedfe6"));
        }
    }

    private void Plank(Vector2 at, float turn, float length)
    {
        Vector2 way = Vector2.FromAngle(turn) * length / 2;
        Vector2 aside = way.Normalized().Orthogonal() * 0.1f;
        Color wood = Seen(Wood.Lerp(here.Color, 0.1f));
        Vector2 low = new(1, 2.4f);
        brush.Quad(View(at - way - aside) + low, View(at + way - aside) + low, View(at + way + aside) + low, View(at - way + aside) + low, wood.Darkened(0.55f), wood.Darkened(0.55f));
        brush.Quad(View(at - way - aside), View(at + way - aside), View(at + way + aside), View(at - way + aside), wood.Lightened(0.1f), wood);
    }

    /// <param name="wide">In points of the view.</param>
    private void Stroke(Vector2 from, Vector2 to, float wide, Color color)
    {
        Vector2 aside = (to - from).Normalized().Orthogonal() * wide / 2;
        brush.Quad(from - aside, from + aside, to + aside, to - aside, color, color);
    }

    private void Round(Vector2 at, float radius, Color color)
    {
        const int Corners = 8;
        Span<(Vector2 At, Color Color)> rim = stackalloc (Vector2, Color)[Corners];
        for (int corner = 0; corner < Corners; corner++)
        {
            rim[corner] = (at + (Vector2.FromAngle(corner * Mathf.Tau / Corners) * new Vector2(radius, radius * 0.8f)), color);
        }

        brush.Fan(at, color, rim);
    }
}
