using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Draws those for whom a content pack has pictures, in a battle and on the world map.</summary>
internal sealed class BattleSprites : IDisposable
{
    /// <summary>
    /// Gives clear blue the colour of the side, as light or dark as it was. Red, green and blue of a sprite are that colour, or
    /// black to leave it as it is, and its opacity is half of how bright it is. The sheets hold colours times opacity. Whatever
    /// the brush draws has only the tiny white picture of the engine, and stays as it is. <see cref="Stills"/> does the same
    /// without a shader.
    /// </summary>
    private const string Dye = """
        shader_type canvas_item;

        varying vec4 paint;

        void vertex() {
            paint = COLOR;
        }

        void fragment() {
            if (textureSize(TEXTURE, 0).x > 8) {
                vec4 pixel = texture(TEXTURE, UV);
                pixel.rgb /= max(pixel.a, 0.001);
                float most = max(pixel.r, max(pixel.g, pixel.b));
                float least = min(pixel.r, min(pixel.g, pixel.b));
                float blue = smoothstep(0.2, 0.4, (pixel.b - max(pixel.r, pixel.g)) / max(most, 0.001));
                float side = max(paint.r, max(paint.g, paint.b));
                vec3 dyed = vec3(least) + ((most - least) * paint.rgb / max(side, 0.001));
                COLOR = vec4(mix(pixel.rgb, dyed, side > 0.0 ? blue : 0.0) * paint.a * 2.0, pixel.a);
            }
        }
        """;

    private readonly SpriteStore _sheets;
    private readonly BodyPictures _bodies = new();
    private readonly Shader _shader = new() { Code = Dye };

    /// <param name="room">See <see cref="SpriteStore"/>.</param>
    public BattleSprites(long room = SpriteStore.UsualRoom)
    {
        _sheets = new SpriteStore(room);
        Material = new ShaderMaterial { Shader = _shader };
    }

    /// <summary>For whatever the sprites are drawn on.</summary>
    public ShaderMaterial Material { get; }

    /// <summary>Whether a sheet is in memory.</summary>
    public bool Has(SpriteSheet sheet) => _sheets.Has(sheet.File);

    /// <summary>Whether every sheet that somebody asked for is there.</summary>
    public bool IsReady => _sheets.IsIdle;

    /// <summary>Whether the pictures of everybody who can die are there, from every side.</summary>
    public bool HasBodies => _bodies.IsReady;

    /// <summary>
    /// Begins to load what somebody needs first: how they stand, go and strike, seen from where they look and close to it. How they
    /// lie when they have died comes from every side, and stays.
    /// </summary>
    public void Prepare(SpritePlayer player)
    {
        PrepareBodies(player.Sprites);
        foreach (SpriteMotion motion in player.Sprites.Motions.Where(motion => motion.Action is SpriteAction.Idle or SpriteAction.Walk or SpriteAction.Run))
        {
            for (int aside = -1; aside <= 1; aside++)
            {
                _sheets.Prepare(motion.Views[(player.View + aside + motion.Views.Count) % motion.Views.Count].File);
            }
        }

        foreach (SpriteMotion motion in player.Sprites.Motions.Where(motion => motion.Action is not (SpriteAction.Idle or SpriteAction.Walk or SpriteAction.Run or SpriteAction.Shot)))
        {
            _sheets.Prepare(motion.Views[player.View].File);
        }

        // Nobody knows yet where they will throw, and what flies is small.
        foreach (SpriteSheet sheet in player.Missile?.Motion.Views ?? [])
        {
            _sheets.Prepare(sheet.File);
        }
    }

    /// <summary>The same for somebody who only stands and goes.</summary>
    public void Prepare(MapFigure figure)
    {
        foreach (SpriteMotion motion in figure.Motions)
        {
            for (int aside = -1; aside <= 1; aside++)
            {
                _sheets.Prepare(motion.Views[(figure.View + aside + motion.Views.Count) % motion.Views.Count].File);
            }
        }
    }

    /// <summary>
    /// The same for a rider and a mount whom a pack can show apart. Nobody knows where they will look when that happens, so this takes
    /// every side, and comes after everybody who is there from the beginning.
    /// </summary>
    public void Prepare(UnitPictures mount, UnitPictures body)
    {
        PrepareBodies(body.Sprites);
        foreach (SpriteSheet sheet in MountSprite.WalkOf(mount.Sprites).Views.Concat(FallOf(body.Sprites).Views))
        {
            _sheets.Prepare(sheet.File);
        }
    }

    /// <summary>
    /// Whether all that shows the two for the first moment is there. Whatever is missing is loaded before anything else then, so that
    /// the next of them find it.
    /// </summary>
    /// <param name="view">The side from which they are seen.</param>
    public bool CanPart(UnitPictures mount, UnitPictures body, int view)
    {
        bool hasMount = _sheets.Find(MountSprite.WalkOf(mount.Sprites).Views[view].File) is not null;
        return _sheets.Find(FallOf(body.Sprites).Views[view].File) is not null && hasMount;
    }

    private static SpriteMotion FallOf(SpriteDef sprites) => sprites.Motions.First(motion => motion.Action == SpriteAction.Die);

    private void PrepareBodies(SpriteDef sprites)
    {
        foreach (SpriteMotion death in sprites.Motions.Where(motion => motion.Action == SpriteAction.Die))
        {
            foreach (SpriteSheet sheet in death.Views)
            {
                _bodies.Add(sheet, death.Frames - 1);
            }
        }
    }

    public void Update()
    {
        _sheets.Update();
        _bodies.Update();
    }

    /// <param name="feet">Where it stands, in points of the view.</param>
    /// <param name="light">How bright it is. One is as in the picture, and more than two is not possible.</param>
    /// <returns>Whether there was a picture. In the first moments there may be none.</returns>
    public bool Draw(CanvasItem field, ISpriteState player, Vector2 feet, Color side, float light)
    {
        SpriteSheet wanted = player.Motion.Views[player.View];
        int last = player.Motion.Frames - 1;

        // Whoever has reached the ground lies there as they come to rest, even if the sheet that shows how they get there is missing.
        bool rests = player is SpritePlayer { HasFallen: true } && (player.Frame == last || !_sheets.Has(wanted.File) || player.Shown == (wanted, last));
        Texture2D? body = rests ? _bodies.Find(wanted, last) : null;
        Texture2D? texture = body ?? _sheets.Find(wanted.File);
        if (texture is not null)
        {
            player.Shown = (wanted, body is null ? player.Frame : last);
        }
        else if (player.Shown is { } before)
        {
            texture = _sheets.Find(before.Sheet.File);
        }

        if (texture is null || player.Shown is not { } shown)
        {
            return false;
        }

        Rect2 source = body is null ? SheetPress.PlaceOf(shown.Sheet, shown.Frame) : new Rect2(Vector2.Zero, new Vector2(shown.Sheet.Width, shown.Sheet.Height));
        Draw(field, texture, shown.Sheet, source, feet, player.Size / player.Sprites.Scale, player.Sprites.Dyed ? side : Colors.Black, light);
        return true;
    }

    /// <summary>Draws what somebody has thrown. It keeps its own colours, whoever threw it.</summary>
    /// <param name="view">Number of the direction in which it flies.</param>
    /// <param name="at">Where it is, in points of the view.</param>
    /// <returns>Whether there was a picture. In the first moments there may be none.</returns>
    public bool Draw(CanvasItem field, SpritePlayer thrower, Pictured missile, int view, double seconds, Vector2 at)
    {
        SpriteSheet sheet = missile.Motion.Views[view];
        if (_sheets.Find(sheet.File) is not { } texture)
        {
            return false;
        }

        int frame = (int)(seconds * missile.Sprites.FramesPerSecond) % missile.Motion.Frames;
        Draw(field, texture, sheet, SheetPress.PlaceOf(sheet, frame), at, thrower.Size / missile.Sprites.Scale, Colors.Black, light: 1);
        return true;
    }

    /// <param name="source">Which part of the texture is the frame: one of many in a sheet, or all of it for a body, which has a texture of its own.</param>
    private static void Draw(CanvasItem field, Texture2D texture, SpriteSheet sheet, Rect2 source, Vector2 at, Vector2 scale, Color paint, float light)
    {
        Rect2 place = new(at - (new Vector2(sheet.X, sheet.Y) * scale), source.Size * scale);
        RenderingServer.CanvasItemAddTextureRectRegion(field.GetCanvasItem(), place, texture.GetRid(), source, new Color(paint, Math.Clamp(light / 2, 0, 1)), transpose: false, clipUV: true);
    }

    public void Dispose()
    {
        _sheets.Dispose();
        _bodies.Dispose();
        Material.Dispose();
        _shader.Dispose();
    }
}
