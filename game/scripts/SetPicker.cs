using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <param name="Squad">Its id.</param>
/// <param name="State">What it looks like when the turn has ended.</param>
/// <param name="Hint">What it says while the mouse rests on it.</param>
internal sealed record SetTaker(int Squad, SquadState State, string Hint);

/// <summary>
/// Who puts on the weapons and armour that a player has found: the cards of everybody who would be better off with them. The one
/// who gets them is lit and wears them already. A click on another one gives them to that squad, and nobody has to click at all.
/// </summary>
internal sealed partial class SetPicker : PanelContainer
{
    /// <summary>The most cards beside each other.</summary>
    private const int Columns = 7;

    private readonly GridContainer _cards = new() { Columns = Columns };
    private readonly Label _about = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly Label _hint = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };

    public SetPicker(int craft)
    {
        // It is the best news in the window, so it has a light frame of its own.
        StyleBoxFlat frame = new() { BgColor = new Color(0.93f, 0.84f, 0.61f, 0.08f), BorderColor = Widgets.Gilt };
        frame.SetBorderWidthAll(1);
        frame.SetCornerRadiusAll(4);
        frame.SetContentMarginAll(8);
        AddThemeStyleboxOverride("panel", frame);
        _hint.AddThemeColorOverride("font_color", new Color("b4b9c4"));
        VBoxContainer column = new();
        column.AddChild(Widgets.Heading(20, $"{Capitalized(KitText.Made(craft))} weapons and armour, +{craft}"));
        column.AddChild(_cards);
        column.AddChild(_about);
        column.AddChild(_hint);
        AddChild(column);

        static string Capitalized(string text) => char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>Somebody else shall take them.</summary>
    public event Action<int>? Chosen;

    /// <param name="taker">Id of the squad that gets them.</param>
    /// <param name="about">What that means for it.</param>
    public void Show(IReadOnlyList<SetTaker> squads, int taker, string about)
    {
        foreach (Node old in _cards.GetChildren())
        {
            _cards.RemoveChild(old);
            old.QueueFree();
        }

        foreach (SetTaker squad in squads)
        {
            // A single one is no choice, so nothing about it looks like a button.
            SquadCard card = new(isChoice: squads.Count > 1, isLarge: true) { TooltipText = squad.Hint };
            card.SetPressedNoSignal(squad.Squad == taker);
            card.Pressed += () => Chosen?.Invoke(squad.Squad);
            card.Show(squad.State);
            _cards.AddChild(card);
        }

        _about.Text = about;
        _hint.Text = "A click on another squad gives them to that one instead.";
        _hint.Visible = squads.Count > 1;
    }
}
