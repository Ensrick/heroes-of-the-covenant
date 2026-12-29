using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Somebody as large as there is room for, seen from the front and breathing. A pack can have pictures of them. Without any, the game draws the
/// same figure as everywhere else.
/// </summary>
internal sealed partial class LargeFigure : Control
{
    /// <summary>So much of the height a grown human takes. Whoever is higher or holds something long is drawn smaller, until all of it fits.</summary>
    private const float ShareOfHuman = 0.82f;
    private const float Margin = 6;

    /// <summary>How fast somebody breathes, as in a battle.</summary>
    private const float Breaths = 2.2f;

    /// <summary>The shadow reaches so far below the feet, in points of the view.</summary>
    private const float Shadow = 7;

    /// <summary>The camera of a portrait stands so low that circles on the ground look this much flatter.</summary>
    private const float Flat = 0.35f;
    private static readonly float Human = -Ground.ToView(0, 0, FigureModel.Height).Y;
    private readonly LargeSheet _sheets;

    /// <summary>A line as thick as on a card would look like a cord here.</summary>
    private readonly PortraitPainter _painter = new(outline: 0.8f, fitsAll: true);
    private readonly Brush _brush = new();
    private readonly Alive _alive;
    private (Person Person, UnitPictures? Pictures)? _who;

    public LargeFigure(LargeSheet sheets)
    {
        _sheets = sheets;
        _alive = new Alive { Material = sheets.Material, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
        (MouseFilter, ClipContents, TextureFilter) = (MouseFilterEnum.Ignore, true, TextureFilterEnum.LinearWithMipmaps);
        AddChild(_alive);
    }

    /// <summary>For the test: whether whoever is on show moves already, and does not only stand there until their sheet has been read.</summary>
    internal bool IsAlive => _who is { } who && (who.Pictures is null || _alive.Drawn is not null);

    /// <summary>For the test: the sheet in which whoever is on show moves, or null if none is there.</summary>
    internal string? File => _alive.Drawn?.Sheet.File;

    /// <summary>For the test: the part that somebody takes, in points of this control.</summary>
    internal Rect2 Shown { get; private set; }

    public void Show(Person person, UnitPictures? pictures)
    {
        _who = (person, pictures);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_who is not { } who)
        {
            return;
        }

        Rect2 box = new Rect2(Vector2.Zero, Size).Grow(-Margin);
        float usual = box.Size.Y * ShareOfHuman / Human;
        float seconds = Time.GetTicksMsec() / 1000f;
        if (who.Pictures is not { } pictures || who.Person.Still is not { } still)
        {
            _alive.Show(null);
            _painter.Paint(who.Person with { Still = null }, box, usual, seconds * Breaths);
            _painter.DrawOn(this);
            Shown = _painter.Shown;
            return;
        }

        // One frame of the same picture stands there until the sheet has been read, so nobody sees it come.
        LargeLoop loop = LargeLoop.Of(pictures.Sprites);
        (Texture2D Texture, Rect2 Body)? found = _sheets.Find(loop);
        Vector2 share = SpritePlayer.SizeOf(pictures) / loop.Scale;
        Rect2 body = found is { } read ? new Rect2(read.Body.Position * share, read.Body.Size * share) : still.Body;
        float flat = found is not null && loop.IsPortrait ? Flat : 1;
        float below = Math.Max(body.End.Y, Shadow * flat);
        float scale = Math.Min(usual, Math.Min(box.Size.Y / (below - body.Position.Y), box.Size.X / body.Size.X));
        Vector2 feet = new(box.GetCenter().X - (body.GetCenter().X * scale), box.End.Y - (below * scale));
        Shown = new Rect2(feet + (body.Position * scale), body.Size * scale);
        _brush.Clear();
        _brush.Move(Vector2.Zero, scale);
        _brush.Disc(Vector2.Zero, 0.42f, new Color(0, 0, 0, 0.35f), new Color(0, 0, 0, 0));
        DrawSetTransform(feet, rotation: 0, new Vector2(1, flat));
        _brush.DrawOn(this);
        DrawSetTransform(Vector2.Zero);
        if (found is not { } alive)
        {
            _alive.Show(null);
            DrawTextureRect(still.Texture, new Rect2(feet - (still.Feet * scale), still.Size * scale), tile: false);
            return;
        }

        int frame = (int)(seconds * loop.FramesPerSecond) % loop.Frames;
        _alive.Show(new Picture(alive.Texture, loop.Sheet, frame, feet, share * scale, pictures.Sprites.Dyed ? who.Person.Cloth : Colors.Black));
    }

    private sealed record Picture(Texture2D Texture, SpriteSheet Sheet, int Frame, Vector2 Feet, Vector2 Scale, Color Side);

    /// <summary>One frame of a sheet. Its colours need a shader, and nothing else here may have it.</summary>
    private sealed partial class Alive : Control
    {
        public Picture? Drawn { get; private set; }

        public void Show(Picture? picture)
        {
            if (picture is not null || Drawn is not null)
            {
                Drawn = picture;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            if (Drawn is { } now && IsInstanceValid(now.Texture))
            {
                BattleSprites.Draw(this, now.Texture, now.Sheet, SheetPress.PlaceOf(now.Sheet, now.Frame), now.Feet, now.Scale, now.Side, light: 1);
            }
        }
    }
}
