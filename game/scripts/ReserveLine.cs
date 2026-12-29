using Covenant.Core.Battles;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Says above the cards of a side how many of it still wait, and who comes in next. It is only there in battles in which somebody
/// waits, and then until the end, so that neither the cards nor the field ever change their size.
/// </summary>
internal sealed partial class ReserveLine : PanelContainer
{
    private readonly bool _isOurs;
    private readonly Label _words = new() { TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
    private BattleView? _view;

    /// <param name="isOurs">Whether it is about the side of the player, at the left. The others are at the right.</param>
    public ReserveLine(bool isOurs)
    {
        _isOurs = isOurs;
        this.SetBox("panel", new PanelFrame(6));
        AddChild(_words);
        Hide();
    }

    /// <summary>What it says.</summary>
    public string Words => _words.Text;

    /// <summary>How much height it needs above the cards.</summary>
    public float Height => Visible ? GetCombinedMinimumSize().Y : 0;

    /// <summary>Shows who waits now.</summary>
    public void Refresh(BattleView view)
    {
        int side = _isOurs ? view.Side : 1 - view.Side;
        if (_view != view)
        {
            _view = view;
            Visible = view.Battle.Waiting(side).Count > 0;
        }

        if (Visible)
        {
            _words.Text = SlotText.Waiting(view.Battle, side, view.TitleOf);
            TooltipText = SlotText.Order(view.Battle, side, view.TitleOf);
        }
    }

    /// <summary>Puts it right above the cards of its side, as wide as its words.</summary>
    /// <param name="room">Its lower edge is that of the line.</param>
    public void Place(Rect2 room)
    {
        const float Around = 16;
        float width = Math.Min(room.Size.X, _words.GetThemeFont("font").GetStringSize(_words.Text, fontSize: _words.GetThemeFontSize("font_size")).X + Around);
        Size = new Vector2(width, Height);
        Position = new Vector2(_isOurs ? room.Position.X : room.End.X - width, room.End.Y - Height);
    }
}
