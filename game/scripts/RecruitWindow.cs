using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Whom the player can recruit at a place, for a window on the map: the panel of the one whom they look at, and the cards of everybody below it.
/// The town has the same on its picture. It takes all the room that the window can give it.
/// </summary>
internal sealed partial class RecruitWindow : VBoxContainer, IFillsWindow
{
    private const float Widest = 1320;
    private const float Highest = 640;

    /// <summary>Of the height, for the cards. More of them can be scrolled.</summary>
    private const float MostOfCards = 0.36f;
    private const int RoomForBar = 12;
    private const int Gap = 4;

    private readonly HFlowContainer _cards = new();
    private readonly ScrollContainer _scroll;

    /// <param name="recruits">At least one.</param>
    /// <param name="last">Whom the player has looked at last, or null for whoever comes first.</param>
    public RecruitWindow(LargeSheet sheets, RecruitChoices recruits, UnitDef? last)
    {
        Panel = new UnitPanel(sheets) { SizeFlagsVertical = SizeFlags.ExpandFill };
        Picker = new RecruitPicker(Panel, Reveal);
        _scroll = Widgets.Scroll(_cards);
        AddThemeConstantOverride("separation", Gap);
        _cards.AddThemeConstantOverride("h_separation", Gap);
        _cards.AddThemeConstantOverride("v_separation", Gap);
        AddChild(Panel);
        AddChild(_scroll);
        foreach (ChoiceButton card in Picker.Fill(recruits.All))
        {
            _cards.AddChild(card);
        }

        // Only then every card has its place.
        _cards.SortChildren += Reveal;

        // The same type of another race is close enough.
        RecruitOffer[] all = [.. recruits.All];
        RecruitOffer first = Array.Find(all, offer => offer.Unit.Id == last?.Id) ?? Array.Find(all, offer => last?.Type is { } type && offer.Unit.Type == type) ?? all[0];
        Picker.Choose(first.Unit.Id);
    }

    internal UnitPanel Panel { get; }

    internal RecruitPicker Picker { get; }

    /// <summary>For one row of cards and whoever has the most numbers, because another card must not make the window larger.</summary>
    public Vector2 Least => new(700, 345);

    public void Fill(Vector2 room)
    {
        Vector2 size = new(Math.Min(room.X, Widest), Math.Min(room.Y, Highest));
        TownScreen.Spread(Picker.Cards, size.X - RoomForBar);

        // Only whole rows of cards are in sight.
        float row = Picker.Cards.Max(card => card.GetCombinedMinimumSize().Y) + Gap;
        int columns = Math.Max(1, (int)((size.X - RoomForBar + Gap) / (Picker.Cards.Max(card => card.CustomMinimumSize.X) + Gap)));
        int rows = Math.Clamp((int)(((size.Y * MostOfCards) + Gap) / row), 1, (Picker.Cards.Count + columns - 1) / columns);
        float cards = (rows * row) - Gap;
        Panel.FitTo(size.Y - cards - Gap);
        (_scroll.CustomMinimumSize, CustomMinimumSize) = (new Vector2(0, cards), size);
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

    /// <summary>The card of whoever is chosen has to be in sight.</summary>
    private void Reveal() => Callable.From(() =>
    {
        if (IsInstanceValid(this) && IsInsideTree() && Picker.Card is { } card)
        {
            _scroll.EnsureControlVisible(card);
        }
    }).CallDeferred();
}
