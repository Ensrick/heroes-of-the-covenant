using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;
using System.Text.Json;

namespace Covenant.Game;

/// <summary>
/// Paints a content pack with pictures for the smoke test: a simple soldier in blue with a spear, a shield and a white stripe that
/// points where it looks. So the test needs no art, and its photographs still show whether everything is where it should be.
/// </summary>
internal static class TestSheets
{
    private const int Width = 150;
    private const int Height = 150;
    private const int Columns = 4;
    private static readonly Vector2 Feet = new(75, 120);
    private static readonly Color Cloth = new("2050d0");
    private static readonly Color Skin = new("d8a878");
    private static readonly Color Wood = new("7a5030");
    private static readonly Color Steel = new("b0b4bc");

    public static void Paint(string pack, IEnumerable<string> units)
    {
        Directory.CreateDirectory(pack);
        SpriteMotion[] motions =
        [
            Motion(SpriteAction.Idle, frames: 6),
            Motion(SpriteAction.Walk, frames: 12, stride: 970),
            Motion(SpriteAction.Run, frames: 8, stride: 1750),
            Motion(SpriteAction.Attack, frames: 9, contact: 4),
            Motion(SpriteAction.Stagger, frames: 5),
            Motion(SpriteAction.Block, frames: 5),
            Motion(SpriteAction.Rise, frames: 8),
            Motion(SpriteAction.Die, frames: 8, contact: 5),
        ];
        File.WriteAllText(Path.Combine(pack, "pack.json"), JsonSerializer.Serialize(new PackInfo("painted", "Painted", "1.0.0"), ContentJson.Options));
        File.WriteAllText(Path.Combine(pack, "sprites.json"), JsonSerializer.Serialize(units.Select(unit => new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, motions)), ContentJson.Options));

        SpriteMotion Motion(SpriteAction action, int frames, int contact = 0, int stride = 0) =>
            new(action, frames, [.. Enumerable.Range(0, 8).Select(view => Sheet(pack, action, frames, view))], contact, stride);
    }

    private static SpriteSheet Sheet(string pack, SpriteAction action, int frames, int view)
    {
        string file = $"{action}-{view}.png";
        using Image image = Image.CreateEmpty(Width * Columns, Height * Mathf.CeilToInt(frames / (float)Columns), useMipmaps: false, Image.Format.Rgba8);
        Vector2 ahead = Vector2.FromAngle(view * Mathf.Tau / 8);
        for (int frame = 0; frame < frames; frame++)
        {
            Vector2 corner = new Vector2(frame % Columns, frame / Columns) * new Vector2(Width, Height);
            Soldier(image, corner + Feet, ahead, action, (float)frame / Math.Max(1, frames - 1));
        }

        image.SavePng(Path.Combine(pack, file));
        return new SpriteSheet(file, Width, Height, Columns, (int)Feet.X, (int)Feet.Y);
    }

    /// <param name="part">How much of the motion is over.</param>
    private static void Soldier(Image image, Vector2 feet, Vector2 ahead, SpriteAction action, float part)
    {
        float lies = action switch { SpriteAction.Die => part, SpriteAction.Rise => 1 - part, SpriteAction.Stagger => 0.4f * (1 - part), _ => 0 };
        float swing = action is SpriteAction.Walk or SpriteAction.Run ? 0.35f * Mathf.Sin(part * Mathf.Tau) : 0;
        float thrust = action == SpriteAction.Attack ? 0.6f * Mathf.Sin(part * Mathf.Pi) : 0;
        Vector2 aside = ahead.Orthogonal() * 0.2f;
        Vector3 head = At(back: 1.25f * lies, up: 1.25f * (1 - (0.85f * lies)));
        Vector3 hip = At(back: 0.6f * lies, up: 0.65f * (1 - (0.75f * lies)));

        // Those parts that are further away come first.
        bool showsShield = Ground.ToView(-aside.X, -aside.Y).Y > 0;
        if (!showsShield)
        {
            Shield();
        }

        Line(hip, new Vector3(ahead.X * swing, ahead.Y * swing, 0.05f), 5, Wood);
        Line(hip, new Vector3(-ahead.X * swing, -ahead.Y * swing, 0.05f), 5, Wood);
        Line(hip, head - new Vector3(0, 0, 0.2f), 11, Cloth);
        Line(head, head, 9, Skin);
        Line(head, head + (new Vector3(ahead.X, ahead.Y, 0) * 0.3f), 2, Colors.White);
        Vector3 hand = hip + new Vector3(aside.X, aside.Y, 0.25f);
        Vector3 way = new Vector3(ahead.X, ahead.Y, 0.5f * (1 - thrust)).Normalized();
        Line(hand + (way * (thrust - 0.8f)), hand + (way * (thrust + 1)), 2, Wood);
        Line(hand + (way * (thrust + 1)), hand + (way * (thrust + 1.15f)), 3, Steel);
        if (showsShield)
        {
            Shield();
        }

        Vector3 At(float back, float up) => new(-ahead.X * back, -ahead.Y * back, up);

        void Shield()
        {
            float raised = action == SpriteAction.Block ? 0.35f : 0;
            Vector3 middle = hip + new Vector3((ahead.X * 0.25f) - aside.X, (ahead.Y * 0.25f) - aside.Y, 0.15f + raised);
            Line(middle, middle + new Vector3(0, 0, 0.35f), 10, Cloth);
        }

        void Line(Vector3 from, Vector3 to, int thick, Color color)
        {
            (Vector2 start, Vector2 end) = (feet + Ground.ToView(from), feet + Ground.ToView(to));
            int steps = Mathf.CeilToInt(start.DistanceTo(end)) + 1;
            for (int step = 0; step <= steps; step++)
            {
                Vector2 point = start.Lerp(end, (float)step / steps);
                image.FillRect(new Rect2I((int)point.X - (thick / 2), (int)point.Y - (thick / 2), thick, thick), color);
            }
        }
    }
}
