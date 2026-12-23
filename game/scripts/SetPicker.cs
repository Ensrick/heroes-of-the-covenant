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

    /// <summary>With no more than so many there is room for larger ones, on which one sees what they wear.</summary>
    private const int MostLarge = 5;
    private static readonly Vector2 Large = new(70, 97);

    private readonly VBoxContainer _column = new();
    private readonly GridContainer _cards = new() { Columns = Columns };
    private readonly Label _about = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly Label _hint = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };

    /// <param name="hasTitle">Whether it says itself what the player has found.</param>
    public SetPicker(Kit set, bool hasTitle)
    {
        // It is the best news in the window, so it has a light frame of its own.
        StyleBoxFlat frame = new() { BgColor = new Color(0.93f, 0.84f, 0.61f, 0.08f), BorderColor = Widgets.Gilt };
        frame.SetBorderWidthAll(1);
        frame.SetCornerRadiusAll(4);
        frame.SetContentMarginAll(8);
        AddThemeStyleboxOverride("panel", frame);
        _hint.AddThemeColorOverride("font_color", new Color("b4b9c4"));
        if (hasTitle)
        {
            _column.AddChild(Widgets.Heading(20, TitleFor(set)));
        }

        foreach (Control part in (Control[])[_cards, _about, _hint])
        {
            _column.AddChild(part);
        }

        AddChild(_column);
    }

    /// <summary>Somebody else shall take them.</summary>
    public event Action<int>? Given;

    /// <summary>The frame of whoever gets them.</summary>
    private static StyleBoxFlat Chosen
    {
        get
        {
            StyleBoxFlat box = new() { BgColor = new Color("4b5a73"), BorderColor = Widgets.Gilt };
            box.SetBorderWidthAll(2);
            box.SetCornerRadiusAll(3);
            return box;
        }
    }

    /// <summary>What it is that somebody puts on, like "Well made weapons and armour, +1, consecrated +1".</summary>
    public static string TitleFor(Kit set)
    {
        string made = KitText.Made(set.Craft);
        return $"{char.ToUpperInvariant(made[0])}{made[1..]} weapons and armour, +{set.Craft}{(set.Blessing > 0 ? $", {BlessingText.NameOf(set.Blessing)}" : string.Empty)}";
    }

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
            SquadCard card = new(isChoice: squads.Count > 1, isLarge: true) { TooltipText = squad.Hint, StaysLit = true, IsGrowing = true };
            card.AddThemeStyleboxOverride("pressed", Chosen);
            card.AddThemeStyleboxOverride("hover_pressed", Chosen);
            card.SetPressedNoSignal(squad.Squad == taker);
            card.Pressed += () => Given?.Invoke(squad.Squad);
            card.Show(squad.State);

            // It grows as large as what is around it.
            MarginContainer around = new() { CustomMinimumSize = squads.Count > MostLarge ? Vector2.Zero : Large };
            around.AddChild(card);
            _cards.AddChild(around);
        }

        if (CardRows.AreLong(squads.Count, Columns))
        {
            Scroll(squads.Index().FirstOrDefault(squad => squad.Item.Squad == taker).Index);
        }

        _about.Text = about;
        _hint.Text = "A click on another squad gives them to that one.";
        _hint.Visible = squads.Count > 1;
    }

    /// <summary>In a large army there can be more takers than the window has room for.</summary>
    /// <param name="chosen">The number of the card that has to be in sight.</param>
    private void Scroll(int chosen)
    {
        if (_cards.GetParent() is not ScrollContainer list)
        {
            int place = _cards.GetIndex();
            _column.RemoveChild(_cards);
            list = CardRows.Of(_cards);
            _column.AddChild(list);
            _column.MoveChild(list, place);
        }

        CardRows.Fit(list, _cards.GetChildCount(), Columns, height: 72);
        Control card = _cards.GetChild<Control>(chosen);
        Callable.From(() => list.EnsureControlVisible(card)).CallDeferred();
    }
}
