using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;
using System.Text.Json;

namespace Covenant.Game;

/// <summary>
/// Paints a content pack with pictures for the smoke test: a simple soldier in blue with a spear, a shield and a white stripe that
/// points where it looks. Whoever fights with both hands has a longer spear, a red stripe and no shield, and whoever has better
/// armour is as grey as steel. Whoever throws throws the head of such a soldier from the tip of the spear. So the test needs no art,
/// and its photographs still show whether everything is where it should be.
/// Every second view is a pressed sheet, in which four by four pixels have one colour.
/// </summary>
internal static class TestSheets
{
    /// <summary>From this step on better armour can be seen.</summary>
    public const int BetterArmour = 2;

    private const int Width = 150;
    private const int Height = 150;
    private const int Columns = 4;

    /// <summary>How wide and high a frame of what flies is.</summary>
    private const int Missile = 40;

    /// <summary>In tiles: how high the hip of somebody is who stands, and how much of a spear is steel.</summary>
    private const float UprightHip = 0.65f;
    private const float PointOfASpear = 0.15f;
    private static readonly Vector2 Feet = new(75, 120);
    private static readonly Color Cloth = new("2050d0");
    private static readonly Color Skin = new("d8a878");
    private static readonly Color Wood = new("7a5030");
    private static readonly Color Steel = new("b0b4bc");

    /// <summary>What a soldier has. The files of each begin with its name, but for the usual ones.</summary>
    private enum Things
    {
        Usual,
        Free,
        Armoured,
    }

    /// <param name="free">Those of the units who have other pictures when they fight with both hands.</param>
    /// <param name="armoured">Those who have other pictures from <see cref="BetterArmour"/> on.</param>
    /// <param name="throwers">Those who are not among the units, and also have pictures of a throw and of what they throw. The other pictures of them have neither.</param>
    public static void Paint(string pack, IEnumerable<string> units, IEnumerable<string> free, IEnumerable<string> armoured, IEnumerable<string> throwers)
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
        string[] those = [.. throwers];
        SpriteMotion[] throws = those.Length == 0 ? [] : [.. motions, Motion(SpriteAction.Shoot, frames: 9, contact: 4), Motion(SpriteAction.Shot, frames: 2)];
        File.WriteAllText(Path.Combine(pack, "pack.json"), JsonSerializer.Serialize(new PackInfo("painted", "Painted", "1.0.0"), ContentJson.Options));
        File.WriteAllText(Path.Combine(pack, "sprites.json"), JsonSerializer.Serialize(
            units.Select(unit => new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, motions))
                .Concat(those.Select(unit => new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, throws)))
                .Concat(Others(free, Things.Free, sprites => sprites with { Grip = Grip.BothHands }))
                .Concat(Others(armoured, Things.Armoured, sprites => sprites with { Armour = BetterArmour })),
            ContentJson.Options));

        // They have fewer motions and fewer pictures of each.
        IEnumerable<SpriteDef> Others(IEnumerable<string> whom, Things things, Func<SpriteDef, SpriteDef> only)
        {
            SpriteMotion[] few =
            [
                Motion(SpriteAction.Idle, frames: 1, things: things),
                Motion(SpriteAction.Walk, frames: 6, stride: 970, things: things),
                Motion(SpriteAction.Attack, frames: 6, contact: 3, things: things),
                Motion(SpriteAction.Die, frames: 4, contact: 3, things: things),
            ];
            return whom.Select(unit => only(new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, few)));
        }

        SpriteMotion Motion(SpriteAction action, int frames, int contact = 0, int stride = 0, Things things = Things.Usual) =>
            new(action, frames, [.. Enumerable.Range(0, 8).Select(view => Sheet(pack, action, frames, view, things))], contact, stride);
    }

    private static SpriteSheet Sheet(string pack, SpriteAction action, int frames, int view, Things things)
    {
        bool isPressed = view % 2 == 1;
        string file = $"{(things == Things.Usual ? string.Empty : $"{things}-")}{action}-{view}{(isPressed ? ".dds" : ".png")}";
        bool flies = action == SpriteAction.Shot;
        (int width, int height, Vector2 feet) = flies ? (Missile, Missile, new Vector2(Missile, Missile) / 2) : (Width, Height, Feet);
        using Image image = Image.CreateEmpty(width * Columns, height * Mathf.CeilToInt(frames / (float)Columns), useMipmaps: false, Image.Format.Rgba8);
        Vector2 ahead = Vector2.FromAngle(view * Mathf.Tau / 8);
        for (int frame = 0; frame < frames; frame++)
        {
            Vector2 at = (new Vector2(frame % Columns, frame / Columns) * new Vector2(width, height)) + feet;
            if (flies)
            {
                Head(image, at, Vector3.Zero, ahead, isFree: things == Things.Free);
            }
            else
            {
                Soldier(image, at, ahead, action, (float)frame / Math.Max(1, frames - 1), things);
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

        // In the middle of a throw, when it leaves.
        Vector2 tip = Ground.ToView(TipOf(new Vector3(0, 0, UprightHip), ahead, ThrustOf(SpriteAction.Shoot, part: 0.5f), isFree: things == Things.Free));
        return new SpriteSheet(file, width, height, Columns, (int)feet.X, (int)feet.Y, action == SpriteAction.Shoot ? [[Mathf.RoundToInt(tip.X), Mathf.RoundToInt(tip.Y)]] : null);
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

    /// <param name="part">How much of the motion is over.</param>
    private static void Soldier(Image image, Vector2 feet, Vector2 ahead, SpriteAction action, float part, Things things)
    {
        bool isFree = things == Things.Free;
        float lies = action switch { SpriteAction.Die => part, SpriteAction.Rise => 1 - part, SpriteAction.Stagger => 0.4f * (1 - part), _ => 0 };
        float swing = action is SpriteAction.Walk or SpriteAction.Run ? 0.35f * Mathf.Sin(part * Mathf.Tau) : 0;
        float thrust = ThrustOf(action, part);
        Vector2 aside = AsideOf(ahead);
        Vector3 head = At(back: 1.25f * lies, up: 1.25f * (1 - (0.85f * lies)));
        Vector3 hip = At(back: 0.6f * lies, up: UprightHip * (1 - (0.75f * lies)));

        // Those parts that are further away come first.
        bool showsShield = Ground.ToView(-aside.X, -aside.Y).Y > 0;
        if (!showsShield && !isFree)
        {
            Shield();
        }

        Line(hip, new Vector3(ahead.X * swing, ahead.Y * swing, 0.05f), 5, Wood);
        Line(hip, new Vector3(-ahead.X * swing, -ahead.Y * swing, 0.05f), 5, Wood);
        Line(hip, head - new Vector3(0, 0, 0.2f), 11, things == Things.Armoured ? Steel : Cloth);
        Head(image, feet, head, ahead, isFree);
        Vector3 tip = TipOf(hip, ahead, thrust, isFree);
        Vector3 way = WayOf(ahead, thrust);
        Line(tip - (way * (LengthOf(isFree) + 0.8f)), tip - (way * PointOfASpear), 2, Wood);
        Line(tip - (way * PointOfASpear), tip, 3, Steel);
        if (showsShield && !isFree)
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

        void Line(Vector3 from, Vector3 to, int thick, Color color) => TestSheets.Line(image, feet, from, to, thick, color);
    }

    /// <summary>A head with a stripe that points where it looks.</summary>
    private static void Head(Image image, Vector2 feet, Vector3 at, Vector2 ahead, bool isFree)
    {
        Line(image, feet, at, at, 9, Skin);
        Line(image, feet, at, at + (new Vector3(ahead.X, ahead.Y, 0) * 0.3f), 2, isFree ? Colors.Red : Colors.White);
    }

    private static float ThrustOf(SpriteAction action, float part) =>
        action switch { SpriteAction.Attack => 0.6f, SpriteAction.Shoot => 0.2f, _ => 0 } * Mathf.Sin(part * Mathf.Pi);

    /// <summary>From the hand to the tip of a spear that nobody thrusts.</summary>
    private static float LengthOf(bool isFree) => (isFree ? 1.4f : 1) + PointOfASpear;

    private static Vector2 AsideOf(Vector2 ahead) => ahead.Orthogonal() * 0.2f;

    private static Vector3 WayOf(Vector2 ahead, float thrust) => new Vector3(ahead.X, ahead.Y, 0.5f * (1 - thrust)).Normalized();

    private static Vector3 TipOf(Vector3 hip, Vector2 ahead, float thrust, bool isFree)
    {
        Vector2 aside = AsideOf(ahead);
        return hip + new Vector3(aside.X, aside.Y, 0.25f) + (WayOf(ahead, thrust) * (thrust + LengthOf(isFree)));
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
