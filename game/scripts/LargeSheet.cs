using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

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
    private (SpriteSheet Sheet, Task<(Image? Picture, Rect2 Body)> Work)? _reading;
    private (SpriteSheet Sheet, ImageTexture Texture, Rect2 Body)? _kept;
    private SpriteSheet? _wanted;
    private ulong _asked;

    /// <summary>A broken file is not read again.</summary>
    private string? _broken;

    public LargeSheet() => Material = new ShaderMaterial { Shader = _shader };

    /// <summary>For whatever draws it. It gives the figure the colour of its side.</summary>
    public ShaderMaterial Material { get; }

    /// <summary>For the test: whether a sheet takes any memory now.</summary>
    internal bool IsEmpty => _kept is null && _reading is null;

    /// <summary>The sheet, or null while it is not there. Whoever shows it asks again for every picture.</summary>
    /// <returns>Its body is the part of the first frame that is not empty, in pixels from the feet.</returns>
    public (Texture2D Texture, Rect2 Body)? Find(SpriteSheet sheet)
    {
        (_wanted, _asked) = (sheet, Time.GetTicksMsec());
        return _kept is { } kept && kept.Sheet.File == sheet.File ? (kept.Texture, kept.Body) : null;
    }

    public override void _Process(double delta)
    {
        if (_wanted is not null && Time.GetTicksMsec() - _asked > Patience)
        {
            LetGo();
            _wanted = null;
        }

        if (_reading is { Work.IsCompleted: true } done)
        {
            _reading = null;
            (Image? picture, Rect2 body) = done.Work.Result;
            if (_wanted?.File == done.Sheet.File)
            {
                LetGo();
                _broken = picture is null ? done.Sheet.File : _broken;
                _kept = picture is null ? null : (done.Sheet, ImageTexture.CreateFromImage(picture), body);
            }

            picture?.Dispose();
        }

        if (_reading is null && _wanted is { } next && next.File != _kept?.Sheet.File && next.File != _broken)
        {
            _reading = (next, Task.Run(() => Read(next)));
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

    private static (Image? Picture, Rect2 Body) Read(SpriteSheet sheet)
    {
        Image? picture = SpriteStore.Read(sheet);
        using Image? first = picture is null ? null : SheetPress.Cut(picture, SheetPress.PlaceOf(sheet, 0));
        if (first is null)
        {
            picture?.Dispose();
            return default;
        }

        Rect2I used = first.GetUsedRect();
        return (picture, new Rect2(used.Position - new Vector2I(sheet.X, sheet.Y), used.Size));
    }
}
