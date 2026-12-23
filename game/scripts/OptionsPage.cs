using Godot;

namespace Covenant.Game;

/// <summary>Everything that the player can set, and how it is set now. A step that would change nothing any more is grey.</summary>
internal sealed partial class OptionsPage : VBoxContainer
{
    private const double StepOfText = 0.25;
    private const int StepOfSound = 10;

    /// <summary>As wide as a plus, other than the hyphen.</summary>
    private const string Minus = "\u2212";

    /// <summary>Sizes that differ by less than that look the same.</summary>
    private const double Same = 0.001;

    private readonly Action _fitText;
    private readonly Func<double> _largestText;
    private readonly Label _size = Value();
    private readonly Label _volume = Value();

    /// <param name="fitText">Gives the text the size that the player has chosen, as far as there is room for it.</param>
    /// <param name="largestText">For how large a text there is room.</param>
    /// <param name="toggleFullScreen">Fills the screen, or leaves it again.</param>
    public OptionsPage(Action fitText, Func<double> largestText, Action toggleFullScreen)
    {
        (_fitText, _largestText) = (fitText, largestText);
        Smaller = Step(Minus, "Smaller text", () => ChangeText(-StepOfText));
        Larger = Step("+", "Larger text", () => ChangeText(StepOfText));
        Quieter = Step(Minus, "Quieter", () => Settings.Volume -= StepOfSound);
        Louder = Step("+", "Louder", () => Settings.Volume += StepOfSound);
        GridContainer steps = new() { Columns = 4 };
        foreach (Control part in (Control[])[About("Text size"), Smaller, _size, Larger, About("Sound"), Quieter, _volume, Louder])
        {
            steps.AddChild(part);
        }

        FullScreen = Switch("Full screen (F11)", toggleFullScreen);
        KeepsMouse = Switch("Keep the mouse in the game", () => Settings.KeepsMouse = !Settings.KeepsMouse);
        KeepsMouse.TooltipText = "So that every edge moves the view, with a second screen too.\nA menu, a message or Alt+Tab sets it free.";
        Asks = Switch("Ask before a turn ends while armies can move", () => Settings.AsksBeforeEndTurn = !Settings.AsksBeforeEndTurn);
        Explains = Switch("Explain the game while you play", () => Settings.Explains = !Settings.Explains);
        foreach (Control part in (Control[])[steps, FullScreen, KeepsMouse, Asks, Explains])
        {
            AddChild(part);
        }

        static Label About(string text) => new() { Text = text, SizeFlagsHorizontal = SizeFlags.ExpandFill };

        Button Step(string sign, string about, Action change)
        {
            Button button = Widgets.Button(sign, () => Do(change));
            (button.TooltipText, button.CustomMinimumSize) = (about, new Vector2(44, 0));
            return button;
        }

        CheckButton Switch(string text, Action flip) => Widgets.Switch(text, about: string.Empty, () => Do(flip));
    }

    internal Button Smaller { get; }

    internal Button Larger { get; }

    internal Button Quieter { get; }

    internal Button Louder { get; }

    internal CheckButton FullScreen { get; }

    internal CheckButton KeepsMouse { get; }

    internal CheckButton Asks { get; }

    internal CheckButton Explains { get; }

    /// <summary>What it says about the size of the text and about the sounds.</summary>
    internal (string Size, string Volume) Values => (_size.Text, _volume.Text);

    /// <summary>A key can change the window while this page is open, and with it how much room there is for the text.</summary>
    public override void _EnterTree()
    {
        GetTree().Root.SizeChanged += Refresh;
        Refresh();
    }

    public override void _ExitTree() => GetTree().Root.SizeChanged -= Refresh;

    private static Label Value() => new() { CustomMinimumSize = new Vector2(56, 0), HorizontalAlignment = HorizontalAlignment.Center };

    /// <summary>Starts from the size on the screen, so that every step shows an effect when the window limits it.</summary>
    private void ChangeText(double by)
    {
        Settings.InterfaceScale = GetTree().Root.ContentScaleFactor + by;
        _fitText();
    }

    private void Do(Action change)
    {
        change();
        Refresh();
    }

    private void Refresh()
    {
        double size = GetTree().Root.ContentScaleFactor;
        _size.Text = $"{Math.Round(size * 100)}%";
        Smaller.Disabled = size < Settings.SmallestInterface + Same;
        Larger.Disabled = size > Math.Min(Settings.LargestInterface, _largestText()) - Same;
        _volume.Text = $"{Settings.Volume}%";
        Quieter.Disabled = Settings.Volume == 0;
        Louder.Disabled = Settings.Volume == 100;
        FullScreen.SetPressedNoSignal(Settings.IsFullScreen);
        KeepsMouse.SetPressedNoSignal(Settings.KeepsMouse);
        Asks.SetPressedNoSignal(Settings.AsksBeforeEndTurn);
        Explains.SetPressedNoSignal(Settings.Explains);
    }
}
