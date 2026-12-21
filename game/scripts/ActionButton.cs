using Godot;

namespace Covenant.Game;

/// <summary>
/// A square button for something that the selected squads can do in battle. Its picture is drawn here until there is art
/// for it. While the mouse rests on it, it explains itself, starting with its key in yellow.
/// </summary>
internal sealed partial class ActionButton : Button
{
    /// <summary>Width and height before the size of text and buttons applies.</summary>
    public const float Side = 48;

    /// <summary>The frame of the button stays in sight around the picture, so that hovering and pressing show.</summary>
    private const float Inset = 4;
    private const int KeySize = 12;

    /// <summary>Explanations break their lines after about this many letters, so that they never grow wider than the screen.</summary>
    private const int LineLength = 50;

    private static readonly Color KeyColor = Colors.Yellow;

    private string[] _lines = [];
    private bool _isOn;
    private Color _color;

    public ActionButton(Action pressed)
    {
        // Without focus, Space and Enter always reach the battle instead of the last button used.
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = new Vector2(Side, Side);
        Pressed += pressed;
    }

    /// <summary>The key that does the same, or null when none does.</summary>
    public string? Hotkey { get; private set; }

    /// <summary>What the button is called. Its explanation starts with it.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Whether it is in force: the way the squads fight, or the spell that the player is aiming.</summary>
    public bool IsOn
    {
        get => _isOn;
        set
        {
            _isOn = value;
            QueueRedraw();
        }
    }

    /// <summary>The square behind the picture.</summary>
    public Color Color
    {
        get => _color;
        set
        {
            _color = value;
            QueueRedraw();
        }
    }

    /// <summary>Draws the picture into a square of the button.</summary>
    public Action<CanvasItem, Rect2> Picture { get; set; } = (_, _) => { };

    /// <summary>Names the button and its key, and says in a line or two what it does for the squads that are selected now.</summary>
    public void Explain(string? hotkey, string title, params string[] lines)
    {
        (Hotkey, Title, _lines) = (hotkey, title, lines);
        TooltipText = string.Join('\n', [hotkey is null ? title : $"({hotkey}) {title}", .. lines]);
        QueueRedraw();
    }

    /// <summary>The explanation with its key in yellow. Godot shows it instead of the plain text.</summary>
    public override GodotObject? _MakeCustomTooltip(string forText)
    {
        if (forText.Length == 0)
        {
            return null;
        }

        string key = Hotkey is null ? string.Empty : $"([color=#{KeyColor.ToHtml(includeAlpha: false)}]{Escaped(Hotkey)}[/color]) ";
        return new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            AutowrapMode = TextServer.AutowrapMode.Off,
            Text = string.Join('\n', [key + Escaped(Title), .. _lines.SelectMany(Wrapped).Select(Escaped)]),
        };
    }

    public override void _Draw()
    {
        Rect2 square = new Rect2(Vector2.Zero, Size).Grow(-Inset);
        DrawRect(square, IsHovered() && !Disabled ? Color.Lightened(0.2f) : Color);
        Picture(this, square);
        if (Hotkey is { } key)
        {
            Font font = ThemeDB.FallbackFont;
            Vector2 at = square.Position + new Vector2(3, 1 + font.GetAscent(KeySize));
            DrawStringOutline(font, at, key, fontSize: KeySize, size: 4, modulate: Colors.Black);
            DrawString(font, at, key, fontSize: KeySize, modulate: KeyColor);
        }

        if (Disabled)
        {
            DrawRect(square, new Color(Colors.Black, 0.55f));
        }

        if (IsOn)
        {
            DrawRect(square, Colors.White, filled: false, width: 2);
        }
    }

    /// <summary>Text that shows as it is, even with brackets in it.</summary>
    private static string Escaped(string text) => text.Replace("[", "[lb]", StringComparison.Ordinal);

    private static IEnumerable<string> Wrapped(string line)
    {
        string rest = line;
        while (rest.Length > LineLength)
        {
            int space = rest.LastIndexOf(' ', LineLength);
            if (space <= 0)
            {
                break;
            }

            yield return rest[..space];
            rest = rest[(space + 1)..];
        }

        yield return rest;
    }
}
