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

    /// <summary>How wide the choices are.</summary>
    public const float ColumnWidth = 300;

    /// <summary>The name is this large on a small screen in one line, and at most this large in two.</summary>
    private const int SmallName = 40;
    private const int LargestName = 88;

    /// <summary>How dark it is on the way from the left edge to the right one.</summary>
    private static readonly (float Across, float Darkness)[] Shade = [(0, 0.82f), (0.2f, 0.72f), (0.34f, 0.42f), (0.46f, 0.13f), (0.56f, 0)];

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Hide();
    }

    public override void _Draw()
    {
        for (int part = 1; part < Shade.Length; part++)
        {
            (float from, float dark) = Shade[part - 1];
            (float to, float light) = Shade[part];
            (from, to) = (from * Size.X, to * Size.X);
            (Color left, Color right) = (new Color(0.02f, 0.02f, 0.04f, dark), new Color(0.02f, 0.02f, 0.04f, light));
            DrawPolygon([new(from, 0), new(to, 0), new(to, Size.Y), new(from, Size.Y)], [left, right, right, left]);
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

    /// <summary>The name in the size that fits the screen, with a shadow, because it reaches onto the land.</summary>
    public static void Write(Label name, Vector2 screen, bool isWide)
    {
        int size = isWide ? (int)Math.Clamp(screen.Y / 9.6f, SmallName, LargestName) : SmallName;
        name.HorizontalAlignment = HorizontalAlignment.Left;
        name.Text = isWide ? NameOfTheGame : NameOfTheGame.Replace('\n', ' ');
        name.AddThemeFontSizeOverride("font_size", size);
        name.AddThemeConstantOverride("line_spacing", -size / 6);
        name.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.65f));
        name.AddThemeConstantOverride("shadow_offset_x", 2);
        name.AddThemeConstantOverride("shadow_offset_y", 3);
        name.AddThemeConstantOverride("shadow_outline_size", size / 8);
    }
}
