using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;
using System.Text.Json;

namespace Covenant.Game;

/// <summary>
/// Paints a content pack with pictures for the smoke test: a simple soldier in blue with a spear, a shield and a white stripe that
/// points where it looks. Whoever fights with both hands has a longer spear, a red stripe and no shield, and whoever has better
/// armour is as grey as steel. Whoever throws throws the head of such a soldier from the tip of the spear. Riders sit on a simple pony,
/// which can go on alone. So the test needs no art, and its photographs still show whether everything is where it should be.
/// Every second view is a pressed sheet, in which four by four pixels have one colour.
/// </summary>
internal static partial class TestSheets
{
    /// <summary>From this step on better armour can be seen.</summary>
    public const int BetterArmour = 2;

    private const int Width = 150;
    private const int Height = 150;
    private const int Columns = 4;

    /// <summary>So much larger the usual soldier is in their portrait.</summary>
    public const int Enlarged = 4;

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
    private static readonly Color Hide = new("8a6440");

    /// <summary>Whom a sheet shows. The files of each begin with its name, but for the usual soldier.</summary>
    private enum Painted
    {
        Soldier,

        /// <summary>One who fights with both hands.</summary>
        Free,

        /// <summary>One in better armour.</summary>
        Armoured,
        Rider,

        /// <summary>The pony of a rider, alone.</summary>
        Mount,
    }

    /// <summary>Whoever rides in the pictures, and somebody on foot who shows how they fall once their pony goes on alone.</summary>
    public const string Riders = "base:heavy-cavalry";
    public const string Fallen = "base:light-infantry";
    public const string Pony = "painted:pony";

    /// <param name="units">Those who get pictures. If the <see cref="Fallen"/> are among them, the <see cref="Riders"/> get some too.</param>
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
        string[] all = [.. units];
        PortraitDef? portrait = all.Length == 0 ? null : Portrait(pack);
        SpriteMotion[] throws = those.Length == 0 ? [] : [.. motions, Motion(SpriteAction.Shoot, frames: 9, contact: 4), Motion(SpriteAction.Shot, frames: 2)];
        File.WriteAllText(Path.Combine(pack, "pack.json"), JsonSerializer.Serialize(new PackInfo("painted", "Painted", "1.0.0"), ContentJson.Options));
        File.WriteAllText(Path.Combine(pack, "sprites.json"), JsonSerializer.Serialize(
            all.Where(unit => unit != Riders).Select(unit => new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, motions, Portrait: portrait))
                .Concat(those.Select(unit => new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, throws)))
                .Concat(Others(free, Painted.Free, sprites => sprites with { Grip = Grip.BothHands }))
                .Concat(Others(armoured, Painted.Armoured, sprites => sprites with { Armour = BetterArmour }))
                .Concat(all.Contains(Fallen) ? Mounted() : []),
            ContentJson.Options));

        // They have fewer motions and fewer pictures of each.
        IEnumerable<SpriteDef> Others(IEnumerable<string> whom, Painted painted, Func<SpriteDef, SpriteDef> only)
        {
            SpriteMotion[] few =
            [
                Motion(SpriteAction.Idle, frames: 1, painted: painted),
                Motion(SpriteAction.Walk, frames: 6, stride: 970, painted: painted),
                Motion(SpriteAction.Attack, frames: 6, contact: 3, painted: painted),
                Motion(SpriteAction.Die, frames: 4, contact: 3, painted: painted),
            ];
            return whom.Select(unit => only(new SpriteDef(unit, FramesPerSecond: 12, Scale: 1, few)));
        }

        SpriteDef[] Mounted()
        {
            SpriteMotion[] riders =
            [
                Motion(SpriteAction.Idle, frames: 1, painted: Painted.Rider),
                Motion(SpriteAction.Walk, frames: 8, stride: 1900, painted: Painted.Rider),
                Motion(SpriteAction.Attack, frames: 6, contact: 3, painted: Painted.Rider),
                Motion(SpriteAction.Die, frames: 6, contact: 4, painted: Painted.Rider),
            ];
            return
            [
                new SpriteDef(Riders, FramesPerSecond: 12, Scale: 1, riders, Riderless: new RiderlessDef(Pony, Fallen)),
                new SpriteDef(Pony, FramesPerSecond: 12, Scale: 1, [Motion(SpriteAction.Walk, frames: 8, stride: 1900, painted: Painted.Mount)], FigureOnly: true),
            ];
        }

        SpriteMotion Motion(SpriteAction action, int frames, int contact = 0, int stride = 0, Painted painted = Painted.Soldier) =>
            new(action, frames, [.. Enumerable.Range(0, 8).Select(view => Sheet(pack, action, frames, view, painted))], contact, stride);
    }

    /// <summary>The usual soldier, as they stand and look at whoever looks at them.</summary>
    private static PortraitDef Portrait(string pack)
    {
        const int Frames = 6;
        using Image image = Image.CreateEmpty(Width * Columns, Height * Mathf.CeilToInt(Frames / (float)Columns), useMipmaps: false, Image.Format.Rgba8);
        for (int frame = 0; frame < Frames; frame++)
        {
            Soldier(image, (new Vector2(frame % Columns, frame / Columns) * new Vector2(Width, Height)) + Feet, Vector2.FromAngle(Mathf.Tau / 8), SpriteAction.Idle, (float)frame / (Frames - 1), Painted.Soldier);
        }

        image.Resize(image.GetWidth() * Enlarged, image.GetHeight() * Enlarged, Image.Interpolation.Nearest);
        image.SavePng(Path.Combine(pack, "portrait.png"));
        return new PortraitDef("portrait.png", Width * Enlarged, Height * Enlarged, Columns, (int)Feet.X * Enlarged, (int)Feet.Y * Enlarged, Frames, FramesPerSecond: 8, Scale: Enlarged);
    }

    /// <summary>The portrait of an animal that is so long and low that it takes all the width there is before it is half as high as a soldier.</summary>
    public static PortraitDef LongAndLow(string folder)
    {
        const int Frames = 2;
        (Vector2I size, string file) = (new Vector2I(640, 200), Path.Combine(folder, "long-and-low.png"));
        using Image image = Image.CreateEmpty(size.X * Frames, size.Y, useMipmaps: false, Image.Format.Rgba8);
        for (int frame = 0; frame < Frames; frame++)
        {
            Vector2I corner = new(frame * size.X, 0);
            foreach (int leg in (int[])[90, 150, 440, 500])
            {
                image.FillRect(new Rect2I(corner + new Vector2I(leg, 130), new Vector2I(30, 60)), Hide.Darkened(0.2f));
            }

            image.FillRect(new Rect2I(corner + new Vector2I(20, 80), new Vector2I(60, 20)), Hide);
            image.FillRect(new Rect2I(corner + new Vector2I(80, 60 - (frame * 6)), new Vector2I(460, 90 + (frame * 6))), Hide);
            image.FillRect(new Rect2I(corner + new Vector2I(530, 30), new Vector2I(90, 70)), Hide.Lightened(0.15f));
            image.FillRect(new Rect2I(corner + new Vector2I(200, 60), new Vector2I(180, 40)), Cloth);
        }

        image.SavePng(file);
        return new PortraitDef(file, size.X, size.Y, Frames, size.X / 2, 190, Frames, FramesPerSecond: 2, Scale: Enlarged);
    }

    private static SpriteSheet Sheet(string pack, SpriteAction action, int frames, int view, Painted painted)
    {
        bool isPressed = view % 2 == 1;
        string file = $"{(painted == Painted.Soldier ? string.Empty : $"{painted}-")}{action}-{view}{(isPressed ? ".dds" : ".png")}";
        bool flies = action == SpriteAction.Shot;
        (int width, int height, Vector2 feet) = flies ? (Missile, Missile, new Vector2(Missile, Missile) / 2) : (Width, Height, Feet);
        using Image image = Image.CreateEmpty(width * Columns, height * Mathf.CeilToInt(frames / (float)Columns), useMipmaps: false, Image.Format.Rgba8);
        Vector2 ahead = Vector2.FromAngle(view * Mathf.Tau / 8);
        for (int frame = 0; frame < frames; frame++)
        {
            Vector2 at = (new Vector2(frame % Columns, frame / Columns) * new Vector2(width, height)) + feet;
            float part = (float)frame / Math.Max(1, frames - 1);
            if (flies)
            {
                Head(image, at, Vector3.Zero, ahead, isFree: painted == Painted.Free);
                continue;
            }

            if (painted is Painted.Rider or Painted.Mount)
            {
                Mount(image, at, ahead, action, part);
            }

            if (painted != Painted.Mount)
            {
                Soldier(image, at, ahead, action, part, painted);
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
        Vector2 tip = Ground.ToView(TipOf(new Vector3(0, 0, UprightHip), ahead, ThrustOf(SpriteAction.Shoot, part: 0.5f), painted));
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
        float saddle = painted == Painted.Rider ? 0.45f : 0;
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

        Line(hip, new Vector3(ahead.X * swing, ahead.Y * swing, 0.05f + (saddle * (1 - lies))), 5, Wood);
        Line(hip, new Vector3(-ahead.X * swing, -ahead.Y * swing, 0.05f + (saddle * (1 - lies))), 5, Wood);
        Line(hip, head - new Vector3(0, 0, 0.2f), 11, painted == Painted.Armoured ? Steel : Cloth);
        Head(image, feet, head, ahead, isFree);
        Vector3 tip = TipOf(hip, ahead, thrust, painted);
        Vector3 way = WayOf(ahead, thrust);
        Line(tip - (way * (LengthOf(painted) + 0.8f)), tip - (way * PointOfASpear), 2, Wood);
        Line(tip - (way * PointOfASpear), tip, 3, Steel);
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

    /// <summary>A head with a stripe that points where it looks.</summary>
    private static void Head(Image image, Vector2 feet, Vector3 at, Vector2 ahead, bool isFree)
    {
        Line(image, feet, at, at, 9, Skin);
        Line(image, feet, at, at + (new Vector3(ahead.X, ahead.Y, 0) * 0.3f), 2, isFree ? Colors.Red : Colors.White);
    }

    private static float ThrustOf(SpriteAction action, float part) =>
        action switch { SpriteAction.Attack => 0.6f, SpriteAction.Shoot => 0.2f, _ => 0 } * Mathf.Sin(part * Mathf.Pi);

    /// <summary>From the hand to the tip of a spear that nobody thrusts. A long one on a pony would not fit into the frame.</summary>
    private static float LengthOf(Painted painted) => (painted switch { Painted.Free => 1.4f, Painted.Rider => 0.4f, _ => 1 }) + PointOfASpear;

    private static Vector2 AsideOf(Vector2 ahead) => ahead.Orthogonal() * 0.2f;

    private static Vector3 WayOf(Vector2 ahead, float thrust) => new Vector3(ahead.X, ahead.Y, 0.5f * (1 - thrust)).Normalized();

    private static Vector3 TipOf(Vector3 hip, Vector2 ahead, float thrust, Painted painted)
    {
        Vector2 aside = AsideOf(ahead);
        return hip + new Vector3(aside.X, aside.Y, 0.25f) + (WayOf(ahead, thrust) * (thrust + LengthOf(painted)));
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
