using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;
using System.Text.Json;

namespace Covenant.Game;

/// <content>
/// Paints a large violet toad, which one can tell from grass and from black sand. It swells while it draws breath, opens a red mouth to
/// breathe, kicks with either foot and bites. So a photograph shows at once which motion is played, and that what it breathes comes out
/// of its mouth.
/// </content>
internal static partial class TestSheets
{
    /// <summary>The frames of a breath: it hurts from the first of these on, and up to and with the second.</summary>
    public const int BreathBegins = 4;
    public const int BreathEnds = 7;

    private const int ToadWidth = 325;
    private const int ToadHeight = 250;

    /// <summary>How much larger it is than the numbers below say, so that it is as high as its look.</summary>
    private const float ToadSize = 1.25f;
    private const int FramesOfABreath = 10;
    private static readonly Vector2 ToadFeet = new(162, 175);
    private static readonly Color Warts = new("8d6bb0");
    private static readonly Color Belly = new("dccfa8");
    private static readonly Color Gullet = new("8c2f2a");

    /// <param name="unit">Who gets these pictures.</param>
    /// <param name="blows">The names of its blows: the right foot, the left foot and the bite. Each has a motion of its own.</param>
    public static void PaintToad(string pack, string unit, string[] blows)
    {
        Directory.CreateDirectory(pack);
        SpriteMotion[] motions =
        [
            ToadMotion(SpriteAction.Idle, frames: 4),
            ToadMotion(SpriteAction.Walk, frames: 8, stride: 1500),
            .. blows.Select(blow => ToadMotion(SpriteAction.Attack, frames: 8, contact: 4, blow: blow)),
            ToadMotion(SpriteAction.Breathe, FramesOfABreath, BreathBegins, until: BreathEnds),
            ToadMotion(SpriteAction.Die, frames: 5, contact: 4),
        ];
        File.WriteAllText(Path.Combine(pack, "pack.json"), JsonSerializer.Serialize(new PackInfo("painted", "Painted", "1.0.0"), ContentJson.Options));
        File.WriteAllText(Path.Combine(pack, "sprites.json"), JsonSerializer.Serialize((SpriteDef[])[new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, motions, Dyed: false)], ContentJson.Options));

        SpriteMotion ToadMotion(SpriteAction action, int frames, int contact = 0, int stride = 0, int? until = null, string? blow = null) => new(
            action, frames, [.. Enumerable.Range(0, 8).Select(view => ToadSheet(pack, action, frames, view, blow, blow is null ? -1 : Array.IndexOf(blows, blow)))], contact, stride, until, blow);
    }

    /// <param name="limb">What it strikes with: 0 for the right foot, 1 for the left one and 2 for the mouth.</param>
    private static SpriteSheet ToadSheet(string pack, SpriteAction action, int frames, int view, string? blow, int limb)
    {
        bool isPressed = view % 2 == 1;
        string file = $"toad-{action}{(blow is null ? string.Empty : $"-{blow}")}-{view}{(isPressed ? ".dds" : ".png")}";
        using Image image = Image.CreateEmpty(ToadWidth * Columns, ToadHeight * Mathf.CeilToInt(frames / (float)Columns), useMipmaps: false, Image.Format.Rgba8);
        Vector2 ahead = Vector2.FromAngle(view * Mathf.Tau / 8);
        List<IReadOnlyList<int>> mouths = [];
        for (int frame = 0; frame < frames; frame++)
        {
            Vector2 feet = (new Vector2(frame % Columns, frame / Columns) * new Vector2(ToadWidth, ToadHeight)) + ToadFeet;
            Vector2 mouth = Ground.ToView(Toad(image, feet, ahead, action, frame, frames, limb));
            if (action == SpriteAction.Breathe && frame is >= BreathBegins and <= BreathEnds)
            {
                mouths.Add([Mathf.RoundToInt(mouth.X), Mathf.RoundToInt(mouth.Y)]);
            }
        }

        if (isPressed)
        {
            SavePressed(image, Path.Combine(pack, file));
        }
        else
        {
            image.SavePng(Path.Combine(pack, file));
        }

        return new SpriteSheet(file, ToadWidth, ToadHeight, Columns, (int)ToadFeet.X, (int)ToadFeet.Y, mouths.Count == 0 ? null : mouths);
    }

    /// <returns>Where its mouth is, in tiles from its feet.</returns>
    private static Vector3 Toad(Image image, Vector2 feet, Vector2 ahead, SpriteAction action, int frame, int frames, int limb)
    {
        // Somebody who looks along x has y at their right hand.
        Vector2 right = new(-ahead.Y, ahead.X);
        float part = (float)frame / Math.Max(1, frames - 1);
        float stroke = action == SpriteAction.Attack ? MathF.Sin(part * Mathf.Pi) : 0;
        float flat = action == SpriteAction.Die ? 1 - (0.7f * part) : 1;
        bool breathes = action == SpriteAction.Breathe;
        float swollen = breathes && frame < BreathBegins ? (frame + 1f) / BreathBegins : 0;
        float open = breathes && frame is >= BreathBegins and <= BreathEnds ? 1 : limb == 2 ? stroke : 0;
        float reach = limb == 2 ? 0.35f * stroke : open * 0.2f;
        float nod = breathes ? (0.12f * swollen) - (0.05f * Math.Max(0, frame - BreathBegins)) : 0;
        Vector3 mouth = At(0.98f + reach, 0, 0.72f + nod);
        List<(Vector3 At, float Radius, Color Color)> balls =
        [
            (At(-0.4f, 0, 0.42f), 34, Hue(Warts)),
            (At(0.1f, 0, 0.52f), 40, Hue(Warts)),
            (At(0.35f, 0, 0.36f), 26 + (14 * swollen), Hue(Belly)),
            (At(0.6f + reach, 0, 0.8f + nod), 27, Hue(Warts)),
            (At(0.55f + reach, 0.24f, 1.12f + nod), 9, Hue(Warts)),
            (At(0.55f + reach, -0.24f, 1.12f + nod), 9, Hue(Warts)),
            (At(0.66f + reach, 0.24f, 1.15f + nod), 5, Colors.Gold),
            (At(0.66f + reach, -0.24f, 1.15f + nod), 5, Colors.Gold),
            (mouth, 4 + (11 * open), Gullet),
        ];
        for (int leg = 0; leg < 4; leg++)
        {
            float side = leg % 2 == 0 ? 1 : -1;
            bool isFront = leg < 2;
            float swing = action == SpriteAction.Walk ? 0.2f * MathF.Sin(((float)frame / frames * Mathf.Tau) + (leg is 0 or 3 ? 0 : Mathf.Pi)) : 0;
            float kick = isFront && leg == limb ? stroke : 0;
            Vector3 hip = At(isFront ? 0.3f : -0.45f, 0.42f * side, 0.36f);
            Vector3 foot = At((isFront ? 0.5f : -0.6f) + swing + (0.75f * kick), 0.62f * side, 0.1f + (0.45f * kick));
            for (int step = 0; step <= 4; step++)
            {
                balls.Add((hip.Lerp(foot, step / 4f), 13 - step, Hue(Warts.Darkened(0.2f))));
            }
        }

        foreach ((Vector3 at, float radius, Color color) in balls.OrderBy(ball => Ground.Nearness(ball.At)))
        {
            Vector2 middle = feet + Ground.ToView(at);
            Disc(image, middle, (radius * ToadSize) + 1.5f, color.Darkened(0.45f));
            Disc(image, middle, radius * ToadSize, color);
        }

        return mouth;

        Vector3 At(float along, float across, float up) => ToadSize * new Vector3((ahead.X * along) + (right.X * across), (ahead.Y * along) + (right.Y * across), up * flat);

        Color Hue(Color color) => action == SpriteAction.Die ? color.Darkened(0.3f * part) : color;
    }

    private static void Disc(Image image, Vector2 middle, float radius, Color color)
    {
        for (int row = Mathf.CeilToInt(middle.Y - radius); row <= middle.Y + radius; row++)
        {
            float half = MathF.Sqrt(Math.Max(0, (radius * radius) - ((row - middle.Y) * (row - middle.Y))));
            image.FillRect(new Rect2I(Mathf.RoundToInt(middle.X - half), row, Math.Max(1, Mathf.RoundToInt(2 * half)), 1), color);
        }
    }
}
