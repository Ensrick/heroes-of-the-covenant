using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

// Who the player and the rivals are, for whoever wants to read about them in the middle of a game.
public partial class Main
{
    /// <summary>The name of the own people in the top line. It is a link, because a button would need more height.</summary>
    private readonly LinkButton _people = new() { FocusMode = Control.FocusModeEnum.None, TooltipText = "Your people: what they can do, their creatures and their spells." };

    /// <summary>The same about the people who hold a place.</summary>
    private Button _theirPeople = null!;

    private void AskAboutPeople(int player)
    {
        bool isYours = player == _session.HumanPlayer;
        FactionDef faction = _session.View.State.Players[player].Faction;
        FactionSummary summary = new(_session.Content, _stills);
        summary.Show(faction, _session.Content.StartingArmyOf(faction), isYours);
        _dialog.Ask($"{(isYours ? "Your people" : "Their people")}: {faction.Name}", string.Empty, Nothing, Widgets.Scroll(summary), ("Back", Nothing));
    }

    private void RefreshPeople(Site site)
    {
        _theirPeople.Visible = site.Owner != _session.HumanPlayer && site.Owner != Player.Nobody;
        _theirPeople.Text = _theirPeople.Visible ? $"Who is {_session.NameOf(site.Owner)}?" : string.Empty;
    }
}
