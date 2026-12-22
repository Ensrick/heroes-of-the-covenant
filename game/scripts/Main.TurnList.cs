using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// What the list at the left of the world tells: what has happened, what is left to do, and what comes next.
public partial class Main
{
    /// <summary>How many places the list names that the army is strong enough to take. The closest ones come first.</summary>
    private const int MostPrey = 2;

    /// <summary>What the player has heard since the last turn and has not put away yet.</summary>
    private readonly List<News> _told = [];

    /// <param name="Place">Where it happened, if that is worth a look.</param>
    private sealed record News(string Text, GridPoint? Place = null);

    /// <summary>For the test.</summary>
    internal TurnList TurnList => _turnList;

    /// <summary>It is only of use while the player can do something about it.</summary>
    private void RefreshTurnList()
    {
        bool isOpen = _worldBar.Visible && !_isWatching && !_session.IsOver && _session.View.IsHumanTurn;
        List<TurnRow> orders = isOpen ? [.. Orders()] : [];
        _turnList.Show(isOpen ? [.. Told(), .. orders, .. Goals()] : []);

        // Nothing is left to do but this.
        _endTurn.ThemeTypeVariation = isOpen && orders.Count == 0 ? Widgets.UsualButton : string.Empty;
    }

    private IEnumerable<TurnRow> Told() => _told.Select(news => new TurnRow(
        TurnRowKind.News,
        news.Text,
        string.Empty,
        news.Place is { } place ? () => _world.Show(place) : null,
        () =>
        {
            _told.Remove(news);
            RefreshTurnList();
        }));

    /// <summary>What the player can still do in this turn.</summary>
    private IEnumerable<TurnRow> Orders()
    {
        PlayerView view = _session.View;
        int gold = view.State.Players[_session.HumanPlayer].Gold;
        foreach (Army army in _session.HumanArmies.Where(IsIdle))
        {
            yield return new TurnRow(TurnRowKind.Order, $"Move: {NameOf(army)}", "This army can still go somewhere. Press S if it should stay where it is.", () => ShowArmy(army));
        }

        foreach (Site site in _session.HumanPlaces)
        {
            if (!site.HasBuilt && view.OffersAt(site).Any(building => building.Price <= gold))
            {
                yield return new TurnRow(TurnRowKind.Order, $"Build: {site.Name}", "You have the gold for a new building here. Each place builds once per turn.", () =>
                {
                    OpenPlace(site);
                    EnterTown();
                });
            }

            if (view.RecruitsLeftAt(site) > 0 && view.CanGatherAt(site) && view.TroopsReadyAt(site).Any(unit => view.PriceAt(site, unit) <= gold))
            {
                yield return new TurnRow(TurnRowKind.Order, $"Recruit: {site.Name}", "Somebody here would join you for the gold that you have.", () =>
                {
                    OpenPlace(site);
                    AskWhomToRecruit();
                });
            }
        }
    }

    /// <summary>
    /// What is worth doing in the next turns, as far as the player can know. The first steps go away once they are done, and so
    /// does the word on how to win, because a map can have a goal of its own.
    /// </summary>
    private IEnumerable<TurnRow> Goals()
    {
        PlayerView view = _session.View;
        GridPoint home = Selected?.Position ?? _session.HumanStart;
        Site[] others = [.. view.State.Sites.Where(site => site.Owner != _session.HumanPlayer).OrderBy(site => view.Map.Grid.Distance(home, site.Position))];
        HashSet<string> named = [];
        bool isBeginning = false;
        foreach ((PlaceKind kind, string take, string? find, string hint) in ((PlaceKind, string, string?, string)[])
        [
            (PlaceKind.Temple, "Free a temple", "Look for a temple", "Magical creatures join you at a temple of your own."),
            (PlaceKind.Village, "Take a village", "Look for a village", "New followers come to your villages. They become recruits, workers and guards."),

            // Not every world has them, so nobody has to look for one.
            (PlaceKind.Hamlet, "Take a hamlet", null, "Fields, vineyards and mines supply your settlements, which make food and other goods out of it."),
        ])
        {
            if (_session.HumanPlaces.Any(site => view.PlaceOf(site).Kind == kind))
            {
                continue;
            }

            if (Array.Find(others, site => view.PlaceOf(site).Kind == kind) is { } closest)
            {
                named.Add(closest.Id);
                yield return new TurnRow(TurnRowKind.Goal, $"{take}: {closest.Name}", $"{hint} This is the closest one that you know.", () => ShowPlace(closest));
            }
            else if (find is not null)
            {
                yield return new TurnRow(TurnRowKind.Goal, find, $"{hint} You have not seen one that you could take.", null);
            }
            else
            {
                continue;
            }

            isBeginning = true;
        }

        foreach (Site prey in others.Where(site => !named.Contains(site.Id) && _world.DangerAt(site.Position) == Danger.Weaker).Take(MostPrey))
        {
            yield return new TurnRow(TurnRowKind.Goal, $"Weaker than you: {prey.Name}", "As far as you know, your army is stronger than whoever is there.", () => ShowPlace(prey));
        }

        if (isBeginning && !_session.HasOwnGoal)
        {
            yield return new TurnRow(TurnRowKind.Goal, "To win, defeat your rivals", "Whoever has neither an army nor a town whose people join them is out of the game.", null);
        }
    }

    /// <summary>An army is known by whoever leads it.</summary>
    private string NameOf(Army army)
    {
        int lord = army.Squads.FindIndex(squad => IsLord(squad, army.Owner));
        Squad leader = lord >= 0 ? army.Squads[lord]
            : army.Squads.Find(squad => _session.Content.Units[squad.Unit].Role == UnitRole.Champion) ?? army.Squads[0];
        string name = _session.Content.Units[leader.Unit].Name;
        return lord >= 0 ? "your lord's army" : army.Squads.Count == 1 ? name : $"{name} and {army.Squads.Count - 1} more";
    }

    /// <summary>Opens the panel of a place, and looks at it.</summary>
    private void ShowPlace(Site site)
    {
        OpenPlace(site);
        _world.Show(site.Position);
    }

    private void OpenPlace(Site site)
    {
        _place = site.Id;
        RefreshStatus();
    }

    /// <summary>At the left below the top bar, as far as the small map and the panels at the bottom leave room.</summary>
    private Rect2 AreaForTurnList()
    {
        const float Margin = 8;
        Rect2 area = AreaBelowTopBar().Grow(-Margin);
        float right = _overview.IsVisibleInTree() ? _overview.Position.X - Margin : area.End.X;
        float bottom = new[] { _worldBar, _placeBar }.Where(bar => bar.IsVisibleInTree()).Select(bar => bar.Position.Y - Margin).Append(area.End.Y).Min();
        return new Rect2(area.Position, Math.Max(0, right - area.Position.X), Math.Max(0, bottom - area.Position.Y));
    }

    private static string Capitalized(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
