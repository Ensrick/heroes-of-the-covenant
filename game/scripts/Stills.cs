using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Somebody who does not move, cut out of the sheets of a battle.</summary>
/// <param name="Size">In points of the view.</param>
/// <param name="Feet">Where they stand in it, from the upper left corner.</param>
/// <param name="Body">The part of it that is not empty, from the feet.</param>
public sealed record Still(Texture2D Texture, Vector2 Size, Vector2 Feet, Rect2 Body);

/// <summary>
/// Pictures of units for cards and buttons. Each is a single frame out of a sheet that is far too large to keep it for that.
/// Cutting it out takes a moment, so all of them are cut in the background when a game begins.
/// </summary>
internal sealed class Stills : IDisposable
{
    /// <summary>They look at whoever looks at them, so that their weapons and shields show.</summary>
    private const int View = 1;

    /// <summary>Whoever is dead lies across the picture. From their feet they would look as if they stood there.</summary>
    private const int ViewOfTheDead = 3;
    private readonly Dictionary<(string File, int Frame), Task<Image?>> _cut = [];
    private readonly Dictionary<(string File, int Frame, Color Side), (Texture2D Texture, Rect2 Used)?> _dyed = [];

    /// <param name="units">All pictures of the content. A mount without a rider is on no card, and does not stand still.</param>
    public void Prepare(IEnumerable<SpriteDef> units)
    {
        foreach (SpriteDef unit in units.Where(unit => !unit.FigureOnly))
        {
            _ = Cut(SheetOf(unit), frame: 0);
        }
    }

    /// <summary>Null for a unit without pictures, and for one whose file is broken.</summary>
    /// <param name="isDead">Whether they lie on the ground, as at the end of their fall. That is so rare that it is not cut out before.</param>
    public Still? Of(UnitPictures? pictures, Color side, bool isDead = false)
    {
        if (pictures is not { } unit)
        {
            return null;
        }

        SpriteMotion? death = isDead ? unit.Sprites.Motions.First(motion => motion.Action == SpriteAction.Die) : null;
        (SpriteSheet sheet, int frame) = death is null ? (SheetOf(unit.Sprites), 0) : (death.Views[ViewOfTheDead], death.Frames - 1);
        Color paint = unit.Sprites.Dyed ? side : Colors.Black;
        if (!_dyed.TryGetValue((sheet.File, frame, paint), out (Texture2D Texture, Rect2 Used)? dyed))
        {
            dyed = Cut(sheet, frame).Result is { } image ? (Dye(image, paint), image.GetUsedRect()) : null;
            _dyed[(sheet.File, frame, paint)] = dyed;
        }

        Vector2 scale = SpritePlayer.SizeOf(unit) / unit.Sprites.Scale;
        Vector2 feet = new(sheet.X, sheet.Y);
        return dyed is not { } picture ? null
            : new Still(picture.Texture, new Vector2(sheet.Width, sheet.Height) * scale, feet * scale, new Rect2((picture.Used.Position - feet) * scale, picture.Used.Size * scale));
    }

    public void Dispose()
    {
        foreach ((Texture2D Texture, Rect2 Used)? dyed in _dyed.Values)
        {
            dyed?.Texture.Dispose();
        }

        foreach (Task<Image?> cut in _cut.Values)
        {
            cut.Result?.Dispose();
        }

        _dyed.Clear();
        _cut.Clear();
    }

    /// <summary>How somebody stands who looks at whoever looks at them.</summary>
    public static SpriteSheet SheetOf(SpriteDef unit) => unit.Motions.First(motion => motion.Action == SpriteAction.Idle).Views[View];

    private Task<Image?> Cut(SpriteSheet sheet, int frame)
    {
        if (!_cut.TryGetValue((sheet.File, frame), out Task<Image?>? cut))
        {
            _cut[(sheet.File, frame)] = cut = Task.Run(() => Read(sheet, frame));
        }

        return cut;
    }

    /// <summary>One frame, with colours that are not times their opacity.</summary>
    private static Image? Read(SpriteSheet sheet, int number)
    {
        using Image? whole = SpriteStore.Read(sheet);
        using Image? frame = whole is null ? null : SheetPress.Cut(whole, SheetPress.PlaceOf(sheet, number));
        if (frame is null)
        {
            return null;
        }

        frame.ClearMipmaps();
        byte[] pixels = frame.GetData();
        for (int at = 0; at < pixels.Length; at += 4)
        {
            int opacity = Math.Max(1, (int)pixels[at + 3]);
            for (int part = at; part < at + 3; part++)
            {
                pixels[part] = (byte)Math.Min(255, pixels[part] * 255 / opacity);
            }
        }

        return Image.CreateFromData(sheet.Width, sheet.Height, useMipmaps: false, Image.Format.Rgba8, pixels);
    }

    /// <summary>Does the same as the shader of <see cref="BattleSprites"/>.</summary>
    private static ImageTexture Dye(Image image, Color side)
    {
        float brightest = Math.Max(side.R, Math.Max(side.G, side.B));
        byte[] pixels = image.GetData();
        for (int at = 0; brightest > 0 && at < pixels.Length; at += 4)
        {
            (int red, int green, int blue) = (pixels[at], pixels[at + 1], pixels[at + 2]);
            float most = Math.Max(1, Math.Max(red, Math.Max(green, blue)));
            float least = Math.Min(red, Math.Min(green, blue));
            float part = Mathf.SmoothStep(0.2f, 0.4f, (blue - Math.Max(red, green)) / most);
            for (int color = 0; color < 3; color++)
            {
                float dyed = least + ((most - least) * side[color] / brightest);
                pixels[at + color] = (byte)Mathf.Lerp(pixels[at + color], dyed, part);
            }
        }

        using Image picture = Image.CreateFromData(image.GetWidth(), image.GetHeight(), useMipmaps: false, Image.Format.Rgba8, pixels);

        // Otherwise the black of empty pixels makes dark edges when the picture is drawn smaller.
        picture.FixAlphaEdges();
        picture.GenerateMipmaps();
        return ImageTexture.CreateFromImage(picture);
    }
}
