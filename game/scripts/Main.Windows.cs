using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// The way to the menu, and what the map shows around an open window.
public partial class Main
{
    /// <summary>How to play is behind it too, so it says more than what the keys do.</summary>
    private const string HelpButton = "Help and controls (F1)";
    private Button _menuButton = null!;

    /// <summary>What stands at the left of the button: the turn, what the player has, and the message if there is room for it.</summary>
    private Container _besideTheMenu = null!;

    /// <summary>The same message, for a line of its own below all that.</summary>
    private Label _messageBelow = null!;

    /// <summary>Whether the message is older than the open window, which needs its room.</summary>
    private bool _isMessageAway;

    /// <summary>
    /// The top line with the button of the menu at its right end, in the town and in a battle too. The button stays in that
    /// corner, also where the message needs a line of its own.
    /// </summary>
    private VBoxContainer BesideTheMenu(Container line)
    {
        _menuButton = Widgets.LowButton(string.Empty, OpenMenuByMouse);
        _menuButton.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        _besideTheMenu = line;
        line.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        line.Resized += PlaceTheMessage;
        line.SortChildren += () => Callable.From(PlaceTheMessage).CallDeferred();
        HBoxContainer row = new();
        row.AddThemeConstantOverride("separation", 16);
        row.AddChild(line);
        row.AddChild(_menuButton);
        _messageBelow = new Label { HorizontalAlignment = HorizontalAlignment.Right, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        VBoxContainer both = new();
        both.AddThemeConstantOverride("separation", 0);
        both.AddChild(row);
        both.AddChild(_messageBelow);
        return both;
    }

    /// <summary>
    /// The message stands beside the rest if all of it fits there. Otherwise it gets a line of its own below, as wide as the
    /// screen, and none while a window needs the room. What comes while that window is open is news, like that the game is saved,
    /// so it shows.
    /// </summary>
    private void PlaceTheMessage()
    {
        float others = _besideTheMenu.GetChildren().OfType<Control>().Where(part => part != _message && part.Visible)
            .Sum(part => part.GetCombinedMinimumSize().X + _besideTheMenu.GetThemeConstant("h_separation"));
        float words = _message.GetThemeFont("font").GetStringSize(_message.Text, fontSize: _message.GetThemeFontSize("font_size")).X;
        bool isTold = _message.Text.Length > 0 && !_isMessageAway;
        bool fits = others + Mathf.Ceil(words) <= _besideTheMenu.Size.X;
        _messageBelow.Text = _message.Text;
        _message.Visible = isTold && fits;
        _messageBelow.Visible = isTold && !fits;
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

    /// <summary>What the map and the line at the top have to do with any window in front of them.</summary>
    private void MindTheWindow()
    {
        // The line gets higher or lower with its message, and windows begin below it.
        _topBar.Resized += _dialog.Reconsider;

        // The notes on the map stay out of the way of the window, and go back when it closes.
        _dialog.VisibilityChanged += () =>
        {
            if (_dialog.Visible)
            {
                _world?.LeaveTheMouse();
            }

            _world?.QueueRedraw();
        };
    }

    /// <summary>
    /// The small map is away as long as the open window, and so are the list, the panel of the army and the message if it stands
    /// alone. Nobody can use them behind it, and they would cover what it is about, or lie half below it. An explanation can speak
    /// of the list and of the message.
    /// </summary>
    private void MakeRoomForTheWindow(bool isAlone)
    {
        Show(areAway: true);
        _dialog.PutBackAfterwards(() => Show(areAway: false));

        void Show(bool areAway)
        {
            // A message can come in a town too, where none of this shows.
            _overview.Visible = !areAway && _world.Visible;
            if (isAlone)
            {
                _worldBar.Visible = !areAway && _world.Visible;
                _turnList.IsAway = areAway;
                _isMessageAway = areAway;
                PlaceTheMessage();
            }
        }
    }

    /// <summary>Who attacks whom, and where. In the open the place has no name.</summary>
    private string TitleOf(int attacker, Site? place)
    {
        if (attacker == _session.HumanPlayer)
        {
            return place is null ? "Battle!" : $"Battle at {NameIn(place)}";
        }

        return $"{_session.NameOf(attacker)} {(attacker == Player.Nobody ? "attack" : "attacks")} {(place is null ? "you" : NameIn(place))}!";
    }

    /// <summary>For the middle of a sentence. A place that only has the name of all places of its kind needs a word before it, as in the journal.</summary>
    private string NameIn(Site place) => place.Name != _session.View.PlaceOf(place).Name ? place.Name
        : place.Owner == _session.HumanPlayer ? $"your {place.Name}"
        : $"the {place.Name}";

    /// <summary>Whoever guards a place for nobody is known by the place, but a lair is known by those who live in it.</summary>
    private string NameOfDefender(GridPoint target)
    {
        PlayerView view = _session.View;
        int owner = view.OwnerAt(target);
        return owner != Player.Nobody ? _session.NameOf(owner)
            : view.SiteAt(target) is not { } place ? view.ArmyAt(target) is { } band ? ThemeText.NameOf(_session, band) : _session.NameOf(owner)
            : view.PlaceOf(place).Kind == PlaceKind.Lair && ThemeText.IsKnown(_session.Content, place) ? ThemeText.NameOf(_session, place)
            : $"Guards of {NameIn(place)}";
    }

    /// <summary>
    /// What the player sees or hears of those who fight here for nobody. Of those at a place its panel tells it already, which stays
    /// beside the window. With the largest text the window covers it.
    /// </summary>
    private string SeenOf(PendingBattle battle)
    {
        Army attacker = _session.View.FindArmy(battle.AttackingArmy)!;
        Army? band = attacker.Owner == Player.Nobody ? attacker : _session.View.SiteAt(battle.Target) is null ? _session.View.ArmyAt(battle.Target) : null;
        if (band is not { Owner: Player.Nobody })
        {
            return _dialog.IsCrowded && _session.View.SiteAt(battle.Target) is { Owner: Player.Nobody, Guards.Count: > 0 } place ? Themes.LineAt(_session.Content, place) : string.Empty;
        }

        _sighted.Add(band.Id);
        return ThemeText.LineOf(_session, band);
    }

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
