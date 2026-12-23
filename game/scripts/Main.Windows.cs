using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// The way to the menu, and what the map shows around an open window.
public partial class Main
{
    /// <summary>How to play is behind it too, so it says more than what the keys do.</summary>
    private const string HelpButton = "Help and controls (F1)";
    private Button _menuButton = null!;

    /// <summary>
    /// The top line with the button of the menu at its right end, in the town and in a battle too. The button stays in the first
    /// line, also where the message needs one of its own.
    /// </summary>
    private HBoxContainer BesideTheMenu(Control line)
    {
        _menuButton = Widgets.LowButton(string.Empty, OpenMenuByMouse);
        _menuButton.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        line.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        HBoxContainer row = new();
        row.AddThemeConstantOverride("separation", 16);
        row.AddChild(line);
        row.AddChild(_menuButton);
        return row;
    }

    /// <summary>Esc leaves a town, so there the button does not promise that it opens the menu.</summary>
    private void RefreshMenuButton() => _menuButton.Text = _townScreen.Town is null ? "Menu (Esc)" : "Menu";

    /// <summary>
    /// Whoever does not know yet what a temple looks like finds the one that a message speaks of. The event does not have to be on
    /// the tile of a place itself: several of them can be about the same one, each on a tile of its own right beside it.
    /// </summary>
    private void PointAt(GridPoint tile)
    {
        const int Beside = 2;
        Torus grid = _session.View.Map.Grid;
        _world.Pointed = _session.View.State.Sites.Where(site => grid.StepsBetween(site.Position, tile) <= Beside)
            .OrderBy(site => grid.Distance(site.Position, tile)).FirstOrDefault()?.Position;
    }

    /// <summary>
    /// The list, the small map and the panel of the army are away as long as the open window. Nobody can use them behind it, and
    /// they would cover what it is about, or lie half below it.
    /// </summary>
    private void MakeRoomForTheWindow()
    {
        Show(areAway: true);
        _dialog.PutBackAfterwards(() => Show(areAway: false));

        void Show(bool areAway)
        {
            _overview.Visible = !areAway;
            _worldBar.Visible = !areAway;
            _turnList.IsAway = areAway;
        }
    }

    /// <summary>Who attacks whom, and where. In the open the place has no name.</summary>
    private string TitleOf(int attacker, Site? place)
    {
        if (attacker == _session.HumanPlayer)
        {
            return place is null ? "Battle!" : $"Battle at {place.Name}";
        }

        return $"{_session.NameOf(attacker)} {(attacker == Player.Nobody ? "attack" : "attacks")} {place?.Name ?? "you"}!";
    }

    /// <summary>Whoever guards a place for nobody is known by the place.</summary>
    private string NameOfDefender(int owner, Site? place) => owner == Player.Nobody && place is not null ? $"Guards of {place.Name}" : _session.NameOf(owner);

    /// <summary>A text inside of a window, from the left and as long as it has to be.</summary>
    private static Label Words(string text) => new() { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };

    /// <summary>A battle that is over cannot wait behind the menu, so there the button goes on to the result, just as Esc does.</summary>
    private void OpenMenuByMouse()
    {
        if (_battleView is { IsEnding: true } over)
        {
            over.Leave();
        }
        else
        {
            OpenMenu();
        }
    }
}
