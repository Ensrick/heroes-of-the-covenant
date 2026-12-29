using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The cards of everybody who can join at a place, and the panel that says all about the one whom the player looks at. A click on a card only
/// chooses it, and a double click recruits. The town and the window of a place share it.
/// </summary>
/// <param name="panel">Says all about whoever is chosen.</param>
/// <param name="changed">Somebody else is chosen, or nobody any more.</param>
internal sealed class RecruitPicker(UnitPanel panel, Action? changed = null)
{
    private readonly List<(RecruitOffer Offer, ChoiceButton Card)> _cards = [];

    /// <summary>Scrolls to the card of whoever is chosen.</summary>
    private Action? _reveal;

    /// <summary>Whom the player looks at, by their id and by the type of which they are the version of a race.</summary>
    private (string Unit, string? Type)? _chosen;

    /// <summary>How far the mouse may go between the two halves of a double click.</summary>
    private const float Shaking = 8;

    /// <summary>Where the mouse was pressed last, and whether that was on the card of whoever is chosen.</summary>
    private (Vector2 At, bool IsOnCard) _pressed;

    /// <summary>Id of the unit that the panel shows, or null if nobody is chosen.</summary>
    public string? Chosen => _chosen?.Unit;

    /// <summary>The card of whoever is chosen.</summary>
    public ChoiceButton? Card => _cards.Find(card => card.Offer.Unit.Id == Chosen).Card;

    public IReadOnlyList<ChoiceButton> Cards => [.. _cards.Select(card => card.Card)];

    /// <summary>Makes a card for everybody. Whoever was chosen stays so, or the same type of another race takes their place.</summary>
    public IReadOnlyList<ChoiceButton> Fill(IEnumerable<RecruitOffer> offers)
    {
        _cards.Clear();
        _cards.AddRange(offers.Select(offer => (offer, CardOf(offer))));
        RecruitOffer? same = _cards.Find(card => card.Offer.Unit.Id == Chosen).Offer ?? _cards.Find(card => _chosen?.Type is { } type && card.Offer.Unit.Type == type).Offer;
        _chosen = same is null ? null : (same.Unit.Id, same.Unit.Type);
        Update();
        return Cards;
    }

    /// <param name="unit">Id of somebody who has a card, or null for nobody.</param>
    public void Choose(string? unit)
    {
        if (unit == Chosen)
        {
            return;
        }

        _chosen = _cards.Find(card => card.Offer.Unit.Id == unit).Offer is { } offer ? (offer.Unit.Id, offer.Unit.Type) : null;
        Update();
        changed?.Invoke();
        _reveal?.Invoke();
    }

    /// <summary>The card of whoever is chosen stays in sight, also when the cards or the room for them change. The player can scroll away from it.</summary>
    /// <param name="cards">Has all cards in it, and lies in the other one.</param>
    public void KeepInSight(ScrollContainer scroll, Container cards)
    {
        _reveal = RevealLater;
        cards.SortChildren += RevealLater;
        scroll.GetVScrollBar().Changed += RevealLater;

        void RevealLater() => Callable.From(Reveal).CallDeferred();

        void Reveal()
        {
            if (!GodotObject.IsInstanceValid(scroll) || Card is not { } card || !GodotObject.IsInstanceValid(card) || !card.IsVisibleInTree())
            {
                return;
            }

            // ScrollContainer.EnsureControlVisible scrolls twice as far if it is asked twice before the next picture.
            float top = card.GlobalPosition.Y - scroll.GetChild<Control>(0).GlobalPosition.Y;
            scroll.ScrollVertical = (int)Math.Min(top, Math.Max(scroll.ScrollVertical, top + card.Size.Y - scroll.Size.Y));
        }
    }

    /// <summary>The keys that mean something while somebody is chosen: Enter recruits, and the arrows go to the next card.</summary>
    /// <returns>Whether it was one of them.</returns>
    public bool Press(InputEvent input)
    {
        if (_chosen is null || input is not InputEventKey { Pressed: true, PhysicalKeycode: { } key } pressed)
        {
            return false;
        }

        switch (key)
        {
            case Key.Enter or Key.KpEnter when !pressed.Echo:
                panel.Act();
                return true;
            case Key.Left or Key.Right:
                int now = _cards.FindIndex(card => card.Offer.Unit.Id == Chosen);
                Choose(_cards[(now + (key == Key.Left ? -1 : 1) + _cards.Count) % _cards.Count].Offer.Unit.Id);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// A double click on a card recruits. On a low screen the first half of it opens the panel over the cards, so the second half would never
    /// reach the card. Whoever has the cards passes everything on that the mouse does, before anybody else gets it.
    /// </summary>
    /// <returns>Whether it was the second half of a double click on the card of whoever is chosen.</returns>
    public bool Click(InputEvent input)
    {
        if (input is not InputEventMouseButton { Pressed: true } click)
        {
            return false;
        }

        bool isSecond = click is { DoubleClick: true, ButtonIndex: MouseButton.Left } && _pressed.IsOnCard && _pressed.At.DistanceTo(click.Position) < Shaking;
        _pressed = (click.Position, false);
        if (isSecond)
        {
            panel.Act();
        }

        return isSecond;
    }

    private void Update()
    {
        foreach ((RecruitOffer offer, ChoiceButton card) in _cards)
        {
            // The panel says all of it already, and the explanation would lie on top of it.
            card.IsLit = offer.Unit.Id == Chosen;
            card.TooltipText = card.IsLit ? string.Empty : offer.Card.Hint;
        }

        if (_cards.Find(card => card.Offer.Unit.Id == Chosen).Offer is { } chosen)
        {
            panel.Show(chosen.Sheet());
        }
    }

    private ChoiceButton CardOf(RecruitOffer offer)
    {
        Choice card = InThreeLines(offer.Card);
        ChoiceButton button = Widgets.Button(card with { Pressed = Press, Look = card.State, KeepsLook = true, IsOnlyChosen = true }, pressed => pressed());

        // They get their width from the row in which they stand.
        button.ClipText = true;
        return button;

        void Press()
        {
            _pressed.IsOnCard = true;
            Choose(offer.Unit.Id);
        }
    }

    /// <summary>What a squad is good for has one line here instead of two, so that all recruits of a town are in sight on a usual screen.</summary>
    private static Choice InThreeLines(Choice choice)
    {
        string[] lines = choice.Text.Split('\n');
        return lines.Length <= 3 ? choice : choice with { Text = string.Join('\n', [lines[0], lines[1], string.Join(' ', lines[2..])]) };
    }
}
