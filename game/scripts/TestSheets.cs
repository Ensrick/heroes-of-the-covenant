using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;
using System.Text.Json;

namespace Covenant.Game;

/// <summary>
/// Paints a content pack with pictures for the smoke test: a simple soldier in blue with a spear, a shield and a white stripe that
/// points where it looks. Whoever fights with both hands has a longer spear, a red stripe and no shield. So the test needs no
/// art, and its photographs still show whether everything is where it should be. Riders sit on a simple pony, which can go on alone.
/// Every second view is a pressed sheet, in which four by four pixels have one colour.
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
    private static readonly Color Hide = new("8a6440");

    /// <summary>Whom a sheet shows.</summary>
    private enum Painted
    {
        Soldier,

        /// <summary>One who fights with both hands.</summary>
        Free,
        Rider,

        /// <summary>The pony of a rider, alone.</summary>
        Mount,
    }

    /// <summary>Whoever rides in the pictures, and somebody on foot who shows how they fall once their pony goes on alone.</summary>
    public const string Riders = "base:light-cavalry";
    public const string Fallen = "base:light-infantry";
    public const string Pony = "painted:pony";

    /// <param name="units">Those who get pictures beside the <see cref="Riders"/>. The <see cref="Fallen"/> have to be among them.</param>
    /// <param name="free">Those of the units who have other pictures when they fight with both hands.</param>
    public static void Paint(string pack, IEnumerable<string> units, IEnumerable<string> free)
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
        SpriteMotion[] others =
        [
            Motion(SpriteAction.Idle, frames: 1, painted: Painted.Free),
            Motion(SpriteAction.Walk, frames: 6, stride: 970, painted: Painted.Free),
            Motion(SpriteAction.Attack, frames: 6, contact: 3, painted: Painted.Free),
            Motion(SpriteAction.Die, frames: 4, contact: 3, painted: Painted.Free),
        ];
        SpriteMotion[] riders =
        [
            Motion(SpriteAction.Idle, frames: 1, painted: Painted.Rider),
            Motion(SpriteAction.Walk, frames: 8, stride: 1900, painted: Painted.Rider),
            Motion(SpriteAction.Attack, frames: 6, contact: 3, painted: Painted.Rider),
            Motion(SpriteAction.Die, frames: 6, contact: 4, painted: Painted.Rider),
        ];
        File.WriteAllText(Path.Combine(pack, "pack.json"), JsonSerializer.Serialize(new PackInfo("painted", "Painted", "1.0.0"), ContentJson.Options));
        File.WriteAllText(Path.Combine(pack, "sprites.json"), JsonSerializer.Serialize(
            units.Where(unit => unit != Riders).Select(unit => new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, motions))
                .Concat(free.Select(unit => new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, others, Grip: Grip.BothHands)))
                .Append(new SpriteDef(Riders, FramesPerSecond: 12, Scale: 1, riders, Riderless: new RiderlessDef(Pony, Fallen)))
                .Append(new SpriteDef(Pony, FramesPerSecond: 12, Scale: 1, [Motion(SpriteAction.Walk, frames: 8, stride: 1900, painted: Painted.Mount)], FigureOnly: true)),
            ContentJson.Options));

        SpriteMotion Motion(SpriteAction action, int frames, int contact = 0, int stride = 0, Painted painted = Painted.Soldier) =>
            new(action, frames, [.. Enumerable.Range(0, 8).Select(view => Sheet(pack, action, frames, view, painted))], contact, stride);
    }

    private static SpriteSheet Sheet(string pack, SpriteAction action, int frames, int view, Painted painted)
    {
        bool isPressed = view % 2 == 1;
        string file = $"{(painted == Painted.Soldier ? string.Empty : $"{painted}-")}{action}-{view}{(isPressed ? ".dds" : ".png")}";
        using Image image = Image.CreateEmpty(Width * Columns, Height * Mathf.CeilToInt(frames / (float)Columns), useMipmaps: false, Image.Format.Rgba8);
        Vector2 ahead = Vector2.FromAngle(view * Mathf.Tau / 8);
        for (int frame = 0; frame < frames; frame++)
        {
            Vector2 corner = new Vector2(frame % Columns, frame / Columns) * new Vector2(Width, Height);
            float part = (float)frame / Math.Max(1, frames - 1);
            if (painted is Painted.Rider or Painted.Mount)
            {
                Mount(image, corner + Feet, ahead, action, part);
            }

            if (painted != Painted.Mount)
            {
                Soldier(image, corner + Feet, ahead, action, part, painted);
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

        return new SpriteSheet(file, Width, Height, Columns, (int)Feet.X, (int)Feet.Y);
    }

    /// <summary>The exported game cannot press a sheet, but has to show one. So this writes the simplest blocks that there are.</summary>
    private static void SavePressed(Image image, string file)
    {
        SheetPress.FillBlocks(image);
        SheetPress.Prepare(image);
        using MemoryStream blocks = new();
        using BinaryWriter writer = new(blocks);
        byte[] pixels = image.GetData();
        int last = image.GetMipmapCount();
        for (int copy = 0; copy <= last; copy++)
        {
            // The copy that is a quarter as wide has the average of every block.
            int averages = Math.Min(copy + 2, last);
            (int width, int height) = (Side(image.GetWidth(), averages), Side(image.GetHeight(), averages));
            for (int y = 0; y < Side(image.GetHeight(), copy); y += 4)
            {
                for (int x = 0; x < Side(image.GetWidth(), copy); x += 4)
                {
                    int pixel = (int)image.GetMipmapOffset(averages) + (4 * ((Math.Min(y / 4, height - 1) * width) + Math.Min(x / 4, width - 1)));
                    writer.Write(OneColor(pixels.AsSpan(pixel, 4)));
                    writer.Write(0UL);
                }
            }
        }

        using Image pressed = Image.CreateFromData(image.GetWidth(), image.GetHeight(), useMipmaps: true, Image.Format.BptcRgba, blocks.ToArray());
        pressed.SaveDds(file);

        static int Side(int whole, int copy) => Math.Max(1, whole >> copy);
    }

    /// <summary>
    /// The first half of a block in mode 6 of BC7: the mode, two colours with seven bits each for red, green, blue and opacity,
    /// and the lowest bit of the first colour. The second half is empty, so all 16 pixels have the first colour.
    /// </summary>
    private static ulong OneColor(ReadOnlySpan<byte> color)
    {
        ulong block = 1UL << 6;
        for (int part = 0; part < 4; part++)
        {
            block |= (ulong)(color[part] >> 1) << (7 + (14 * part));
        }

        return color[3] > 127 ? block | (1UL << 63) : block;
    }

    /// <summary>Four legs, a neck and a head, and a blanket in blue.</summary>
    /// <param name="part">How much of the motion is over.</param>
    private static void Mount(Image image, Vector2 feet, Vector2 ahead, SpriteAction action, float part)
    {
        float back = 0.62f * (1 - (action == SpriteAction.Die ? 0.8f * part : 0));
        for (int leg = 0; leg < 4; leg++)
        {
            float end = leg < 2 ? -0.4f : 0.4f;
            float swing = action == SpriteAction.Walk ? 0.25f * Mathf.Sin((part * Mathf.Tau) + (leg * Mathf.Pi / 2)) : 0;
            Line(image, feet, At(end, back), At(end + swing, 0.05f), 5, Hide.Darkened(0.3f));
        }

        Line(image, feet, At(-0.45f, back), At(0.45f, back), 17, Hide);
        Line(image, feet, At(0.45f, back), At(0.7f, back + 0.4f), 9, Hide);
        Line(image, feet, At(0.7f, back + 0.4f), At(0.9f, back + 0.25f), 8, Hide);
        Line(image, feet, At(-0.12f, back + 0.1f), At(0.12f, back + 0.1f), 13, Cloth);

        Vector3 At(float along, float up) => new(ahead.X * along, ahead.Y * along, up);
    }

    /// <param name="part">How much of the motion is over.</param>
    private static void Soldier(Image image, Vector2 feet, Vector2 ahead, SpriteAction action, float part, Painted painted)
    {
        bool isFree = painted == Painted.Free;

        // A long spear on a pony would not fit into the frame.
        float reach = isFree ? 1.4f : painted == Painted.Rider ? 0.4f : 1;
        float saddle = painted == Painted.Rider ? 0.45f : 0;
        float lies = action switch { SpriteAction.Die => part, SpriteAction.Rise => 1 - part, SpriteAction.Stagger => 0.4f * (1 - part), _ => 0 };
        float swing = action is SpriteAction.Walk or SpriteAction.Run ? 0.35f * Mathf.Sin(part * Mathf.Tau) : 0;
        float thrust = action == SpriteAction.Attack ? 0.6f * Mathf.Sin(part * Mathf.Pi) : 0;
        Vector2 aside = ahead.Orthogonal() * 0.2f;
        Vector3 head = At(back: 1.25f * lies, up: 1.25f * (1 - (0.85f * lies)));
        Vector3 hip = At(back: 0.6f * lies, up: 0.65f * (1 - (0.75f * lies)));

        // Those parts that are further away come first.
        bool showsShield = Ground.ToView(-aside.X, -aside.Y).Y > 0;
        if (!showsShield && !isFree)
        {
            Shield();
        }

        Line(hip, new Vector3(ahead.X * swing, ahead.Y * swing, 0.05f + (saddle * (1 - lies))), 5, Wood);
        Line(hip, new Vector3(-ahead.X * swing, -ahead.Y * swing, 0.05f + (saddle * (1 - lies))), 5, Wood);
        Line(hip, head - new Vector3(0, 0, 0.2f), 11, Cloth);
        Line(head, head, 9, Skin);
        Line(head, head + (new Vector3(ahead.X, ahead.Y, 0) * 0.3f), 2, isFree ? Colors.Red : Colors.White);
        Vector3 hand = hip + new Vector3(aside.X, aside.Y, 0.25f);
        Vector3 way = new Vector3(ahead.X, ahead.Y, 0.5f * (1 - thrust)).Normalized();
        Line(hand + (way * (thrust - 0.8f)), hand + (way * (thrust + reach)), 2, Wood);
        Line(hand + (way * (thrust + reach)), hand + (way * (thrust + reach + 0.15f)), 3, Steel);
        if (showsShield && !isFree)
        {
            Shield();
        }

        Vector3 At(float back, float up) => new(-ahead.X * back, -ahead.Y * back, up + (saddle * (1 - lies)));

        void Shield()
        {
            float raised = action == SpriteAction.Block ? 0.35f : 0;
            Vector3 middle = hip + new Vector3((ahead.X * 0.25f) - aside.X, (ahead.Y * 0.25f) - aside.Y, 0.15f + raised);
            Line(middle, middle + new Vector3(0, 0, 0.35f), 10, Cloth);
        }

        void Line(Vector3 from, Vector3 to, int thick, Color color) => TestSheets.Line(image, feet, from, to, thick, color);
    }

    private static void Line(Image image, Vector2 feet, Vector3 from, Vector3 to, int thick, Color color)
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
