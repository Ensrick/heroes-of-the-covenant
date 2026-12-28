using Covenant.Content;
using Godot;

namespace Covenant.Game;

/// <summary>
/// What the first screen looks like: the name of the game in the upper left with the choices below it, and the land behind them.
/// This part draws the shadow that keeps them readable on any land.
/// </summary>
internal sealed partial class TitlePage : Control
{
    /// <summary>The name of the game, as it stands on a screen with enough room for two lines.</summary>
    public const string NameOfTheGame = "Heroes of\nthe Covenant";

    /// <summary>How wide the choices are on a small screen, and with enough room, where their text is larger as well.</summary>
    private const float SmallColumn = 300;
    private const float WideColumn = 340;
    private const int LargeText = 20;

    /// <summary>The name is this large on a small screen in one line, and at most this large in two.</summary>
    private const int SmallName = 40;
    private const int LargestName = 88;

    /// <summary>How dark it is at the left edge, and from where to where it gets light, in parts of the width.</summary>
    private const float Darkest = 0.82f;
    private const float FadesFrom = 0.08f;
    private const float FadesTo = 0.56f;

    /// <summary>In so many steps, so that nobody sees where one ends.</summary>
    private const int Steps = 24;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Hide();
    }

    public override void _Draw()
    {
        for (int step = 0; step < Steps; step++)
        {
            (float from, Color left) = At(step);
            (float to, Color right) = At(step + 1);
            DrawPolygon([new(from, 0), new(to, 0), new(to, Size.Y), new(from, Size.Y)], [left, right, right, left]);
        }

        (float X, Color Shade) At(int step)
        {
            float across = FadesTo * step / Steps;
            return (across * Size.X, new Color(0.02f, 0.02f, 0.04f, Darkest * (1 - Mathf.SmoothStep(FadesFrom, FadesTo, across))));
        }
    }

    /// <summary>The choices, one below the other.</summary>
    public static void Arrange(Control column, bool isWide)
    {
        column.CustomMinimumSize = new Vector2(isWide ? WideColumn : SmallColumn, 0);
        column.AddThemeConstantOverride("separation", isWide ? 8 : 4);
        foreach (Button button in column.GetChildren().OfType<Button>())
        {
            if (isWide)
            {
                button.AddThemeFontSizeOverride("font_size", LargeText);
            }
            else
            {
                button.RemoveThemeFontSizeOverride("font_size");
            }
        }
    }

    /// <summary>How far everything stays away from the edges.</summary>
    public static StyleBox Around(Vector2 screen) => new StyleBoxEmpty
    {
        ContentMarginLeft = Math.Max(20, MathF.Round(screen.X * 0.045f)),
        ContentMarginTop = Math.Max(8, MathF.Round((screen.Y - 420) * 0.13f)),
        ContentMarginRight = 0,
        ContentMarginBottom = 12,
    };

    /// <summary>
    /// The name as a picture, if a pack brings one. Null without one, and for one that is broken: the log says so, and the name stands there
    /// in letters.
    /// </summary>
    public static TextureRect? Picture()
    {
        if (TitleFile.In(ContentLoader.PacksIn(GameSession.ContentFolder)) is not { } path)
        {
            return null;
        }

        byte[] file = Godot.FileAccess.GetFileAsBytes(path);
        using Image image = new();
        if (TitleFile.ProblemOf(file) is not null || image.LoadPngFromBuffer(file) != Error.Ok)
        {
            GD.PushWarning($"{path} is no picture that the game can show.");
            return null;
        }

        // Most screens show it much smaller than it is.
        image.GenerateMipmaps();
        return new TextureRect
        {
            Texture = ImageTexture.CreateFromImage(image),
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore,
        };
    }

    /// <summary>The picture takes as much height as the letters would, and never more than half of the width of the screen.</summary>
    /// <param name="name">The letters, in the size that <see cref="Write"/> has given them.</param>
    public static void Fit(TextureRect picture, Label name, Vector2 screen)
    {
        Vector2 full = picture.Texture.GetSize();
        float scale = Math.Min(name.GetCombinedMinimumSize().Y / full.Y, screen.X / 2 / full.X);
        picture.CustomMinimumSize = (full * scale).Floor();
    }

    /// <summary>The name in the size that fits the screen, with a shadow, because it reaches onto the land.</summary>
    public static void Write(Label name, Vector2 screen, bool isWide)
    {
        int size = isWide ? (int)Math.Clamp(screen.Y / 9.6f, SmallName, LargestName) : SmallName;
        name.HorizontalAlignment = HorizontalAlignment.Left;
        name.Text = isWide ? NameOfTheGame : NameOfTheGame.Replace('\n', ' ');
        name.AddThemeFontSizeOverride("font_size", size);
        name.AddThemeConstantOverride("line_spacing", -size * 3 / 8);
        name.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.65f));
        name.AddThemeConstantOverride("shadow_offset_x", 2);
        name.AddThemeConstantOverride("shadow_offset_y", 3);
        name.AddThemeConstantOverride("shadow_outline_size", size / 8);
    }
}
