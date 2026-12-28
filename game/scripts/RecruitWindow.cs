using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Whom the player can recruit at a place, for a window on the map: the panel of the one whom they look at, and the cards of everybody below it.
/// The town has the same on its picture. It takes all the room that the window can give it.
/// </summary>
internal sealed partial class RecruitWindow : VBoxContainer, IFillsWindow
{
    private const float Widest = 1080;
    private const float Highest = 640;

    /// <summary>Of the height, for the cards. More of them can be scrolled.</summary>
    private const float MostOfCards = 0.4f;
    private const int RoomForBar = 12;

    private readonly HFlowContainer _cards = new();
    private readonly ScrollContainer _scroll;

    /// <param name="recruits">At least one.</param>
    /// <param name="last">Whom the player has looked at last, or null for whoever comes first.</param>
    public RecruitWindow(LargeSheet sheets, RecruitChoices recruits, UnitDef? last)
    {
        Panel = new UnitPanel(sheets) { SizeFlagsVertical = SizeFlags.ExpandFill };
        Picker = new RecruitPicker(Panel, Reveal);
        _scroll = Widgets.Scroll(_cards);
        AddChild(Panel);
        AddChild(_scroll);
        foreach (ChoiceButton card in Picker.Fill(recruits.All))
        {
            _cards.AddChild(card);
        }

        // The same type of another race is close enough.
        RecruitOffer[] all = [.. recruits.All];
        RecruitOffer first = Array.Find(all, offer => offer.Unit.Id == last?.Id) ?? Array.Find(all, offer => last?.Type is { } type && offer.Unit.Type == type) ?? all[0];
        Picker.Choose(first.Unit.Id);
    }

    internal UnitPanel Panel { get; }

    internal RecruitPicker Picker { get; }

    public Vector2 Least => new(700, 240);

    public void Fill(Vector2 room)
    {
        CustomMinimumSize = new Vector2(Math.Min(room.X, Widest), Math.Min(room.Y, Highest));
        TownScreen.Spread(Picker.Cards, CustomMinimumSize.X - RoomForBar);
        float row = Picker.Cards.Max(card => card.GetCombinedMinimumSize().Y);
        _scroll.CustomMinimumSize = new Vector2(0, Math.Max(row, Math.Min(_cards.GetCombinedMinimumSize().Y, MathF.Floor(CustomMinimumSize.Y * MostOfCards / row) * row)));
        Reveal();
    }

    /// <summary>The window takes every key, but this lies in front of it.</summary>
    public override void _UnhandledKeyInput(InputEvent @event) => Take(@event, Picker.Press);

    public override void _Input(InputEvent @event) => Take(@event, Picker.Click);

    private void Take(InputEvent input, Func<InputEvent, bool> isMeantForIt)
    {
        // Whoever recruits gets a new window, and this one is gone after that.
        Viewport view = GetViewport();
        if (IsVisibleInTree() && isMeantForIt(input))
        {
            view.SetInputAsHandled();
        }
    }

    /// <summary>The rows of cards only have their places after everything else.</summary>
    private void Reveal() => Callable.From(() =>
    {
        if (IsInstanceValid(this) && IsInsideTree() && Picker.Card is { } card)
        {
            _scroll.EnsureControlVisible(card);
        }
    }).CallDeferred();
}
