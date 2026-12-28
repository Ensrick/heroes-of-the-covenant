using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What shows somebody large: the portrait that a pack has of them, or else how they stand in a battle, as seen from the front.</summary>
/// <param name="Scale">How many pixels there are to a point of the view.</param>
/// <param name="IsPortrait">Whether the camera may have stood lower than that of a battle.</param>
internal readonly record struct LargeLoop(SpriteSheet Sheet, int Frames, int FramesPerSecond, int Scale, bool IsPortrait)
{
    public static LargeLoop Of(SpriteDef sprites) => sprites.Portrait is { } portrait
        ? new(portrait.Sheet(), portrait.Frames, portrait.FramesPerSecond, portrait.Scale, IsPortrait: true)
        : new(Stills.SheetOf(sprites), sprites.Motions.First(motion => motion.Action == SpriteAction.Idle).Frames, sprites.FramesPerSecond, sprites.Scale, IsPortrait: false);
}

/// <summary>
/// The sheet that shows somebody large and alive. One of them can take as much memory as a whole battle, so there is only ever one, and it goes
/// soon after nobody looks at it any more. It is read in the background. If the player goes through many squads in a moment, only the last one
/// is read.
/// </summary>
internal sealed partial class LargeSheet : Node
{
    /// <summary>So long it stays without anybody who looks at it, in milliseconds: the same one often comes back at once.</summary>
    private const ulong Patience = 1000;
    private readonly Shader _shader = new() { Code = BattleSprites.Dye };
    private (string File, Task<(Image? Picture, Rect2 Body)> Work)? _reading;
    private (string File, ImageTexture Texture, Rect2 Body)? _kept;
    private LargeLoop? _wanted;
    private ulong _asked;

    /// <summary>A broken file is not read again.</summary>
    private string? _broken;

    public LargeSheet() => Material = new ShaderMaterial { Shader = _shader };

    /// <summary>For whatever draws it. It gives the figure the colour of its side.</summary>
    public ShaderMaterial Material { get; }

    /// <summary>For the test: whether a sheet takes any memory now.</summary>
    internal bool IsEmpty => _kept is null && _reading is null;

    /// <summary>The sheet, or null while it is not there. Whoever shows it asks again for every picture.</summary>
    /// <returns>Its body is the part of the frames that is not empty, in pixels from the feet.</returns>
    public (Texture2D Texture, Rect2 Body)? Find(LargeLoop loop)
    {
        (_wanted, _asked) = (loop, Time.GetTicksMsec());
        return _kept is { } kept && kept.File == loop.Sheet.File ? (kept.Texture, kept.Body) : null;
    }

    public override void _Process(double delta)
    {
        if (_wanted is not null && Time.GetTicksMsec() - _asked > Patience)
        {
            _wanted = null;
        }

        // The next one only comes into the memory when this one has left it.
        string? wanted = _wanted?.Sheet.File;
        if (_kept?.File != wanted)
        {
            LetGo();
        }

        if (_reading is { Work.IsCompleted: true } done)
        {
            _reading = null;
            (Image? picture, Rect2 body) = done.Work.Result;
            if (wanted == done.File)
            {
                _broken = picture is null ? done.File : _broken;
                _kept = picture is null ? null : (done.File, ImageTexture.CreateFromImage(picture), body);
            }

            picture?.Dispose();
        }

        if (_reading is null && _wanted is { } next && wanted != _kept?.File && wanted != _broken)
        {
            _reading = (next.Sheet.File, Task.Run(() => Read(next)));
        }
    }

    public override void _ExitTree()
    {
        // The game may be about to end, and nobody may read a picture after that.
        _reading?.Work.Result.Picture?.Dispose();
        _reading = null;
        LetGo();
        Material.Dispose();
        _shader.Dispose();
    }

    private void LetGo()
    {
        _kept?.Texture.Dispose();
        _kept = null;
    }

    private static (Image? Picture, Rect2 Body) Read(LargeLoop loop)
    {
        SpriteSheet sheet = loop.Sheet;
        if (SpriteStore.Read(sheet) is not { } picture)
        {
            return default;
        }

        // A breath moves so little that a few of the frames say how much room all of them need.
        Rect2I used = default;
        foreach (int frame in ((int[])[0, loop.Frames / 3, loop.Frames * 2 / 3]).Distinct())
        {
            using Image? cut = SheetPress.Cut(picture, SheetPress.PlaceOf(sheet, frame));
            if (cut is null)
            {
                picture.Dispose();
                return default;
            }

            used = used.HasArea() ? used.Merge(cut.GetUsedRect()) : cut.GetUsedRect();
        }

        return (picture, new Rect2(used.Position - new Vector2I(sheet.X, sheet.Y), used.Size));
    }
}
