using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// What the list at the left of the world tells: what has happened, what is left to do, and what comes next.
public partial class Main
{
    /// <summary>What the player has heard since the last turn and has not put away yet.</summary>
    private readonly List<News> _told = [];

    /// <param name="Text">What has happened. The list has one line for it, so without a detail it is a whole sentence.</param>
    /// <param name="Place">Where it happened, if that is worth a look.</param>
    /// <param name="Detail">What would be cut off in that line, like "until turn 11".</param>
    private sealed record News(string Text, GridPoint? Place = null, string Detail = "")
    {
        /// <summary>The same in whole sentences, if they say more than there is room for in the list.</summary>
        public string? Whole { get; init; }

        /// <summary>What the player can do about it. Only the explanation has room for that.</summary>
        public string Advice { get; init; } = string.Empty;

        /// <summary>All of it, for the line at the top.</summary>
        public string Sentence => Whole ?? (Detail.Length == 0 ? Text : $"{Text}, {Detail}.");
    }

    /// <summary>For the test.</summary>
    internal TurnList TurnList => _turnList;

    /// <summary>It is only of use while the player can do something about it.</summary>
    private void RefreshTurnList()
    {
        bool isOpen = _world.Visible && !_isWatching && !_session.IsOver && _session.View.IsHumanTurn;
        List<TurnRow> orders = isOpen ? [.. Orders()] : [];
        _turnList.Show(isOpen ? [.. Dangers(), .. Told(), .. NewSets(), .. Meetings(), .. Lessons(), .. Deeds(), .. orders, .. Smiths(), .. Goals(), .. SmithsToCome()] : []);

        // Nothing is left to do but this.
        _endTurn.Text = _session.IsOver ? "Back to the end (Space)" : "End turn (Space)";
        _endTurn.ThemeTypeVariation = isOpen && orders.Count == 0 ? Widgets.UsualButton : string.Empty;
    }

    private IEnumerable<TurnRow> Told() => _told.Select(news => new TurnRow(
        TurnRowKind.News,
        news.Text,
        string.Join('\n', ((string[])[news.Whole ?? string.Empty, news.Advice]).Where(part => part.Length > 0)),
        news.Place is { } place ? () => _world.Show(place) : null,
        () =>
        {
            _told.Remove(news);
            RefreshTurnList();
        })
    {
        Detail = news.Detail.Length == 0 ? string.Empty : Capitalized(news.Detail),
    });

    /// <summary>What is lost for the player if the turn ends now, one line each.</summary>
    private string StillOpen()
    {
        const int Most = 5;
        string[] open = [.. Orders().Select(order => order.Text)];
        return string.Join('\n', ["Still open this turn:", .. open.Length <= Most ? open : [.. open.Take(Most - 1), $"and {open.Length - Most + 1} more"]]);
    }

    /// <summary>What the player can still do in this turn.</summary>
    private IEnumerable<TurnRow> Orders()
    {
        if (FindALord() is { } first)
        {
            yield return first;
        }

        foreach (Army army in _session.HumanArmies.Where(IsIdle))
        {
            yield return new TurnRow(TurnRowKind.Order, $"Move: {NameOf(army)}", "This army can still go somewhere. Press S if it should stay where it is.", () => ShowArmy(army));
        }

        foreach (Site site in _session.HumanPlaces)
        {
            if (CanBuildAt(site))
            {
                yield return new TurnRow(TurnRowKind.Order, $"Build: {site.Name}", "You have the gold for a new building here. Each place builds once per turn.", () =>
                {
                    OpenPlace(site);
                    EnterTown();
                });
            }

            if (CanRecruitAt(site))
            {
                yield return new TurnRow(TurnRowKind.Order, $"Recruit: {site.Name}", "Somebody here would join you for the gold that you have.", () =>
                {
                    OpenPlace(site);
                    AskWhomToRecruit();
                });
            }
        }
    }

    private bool IsOfLord(Army army) => army.Squads.Exists(squad => IsLord(squad, army.Owner));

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

    /// <summary>At the left below the top bar, as far as the small map and the panels at the bottom leave room. One that is beside the list takes none.</summary>
    private Rect2 AreaForTurnList()
    {
        const float Margin = 8;
        Rect2 area = AreaBelowTopBar().Grow(-Margin);
        float right = _overview.IsVisibleInTree() ? _overview.Position.X - Margin : area.End.X;
        float side = area.Position.X + _turnList.LeastWidth;
        float bottom = new[] { _worldBar, _placeBar }.Where(bar => bar.IsVisibleInTree() && bar.Position.X < side + Margin).Select(bar => bar.Position.Y - Margin).Append(area.End.Y).Min();
        return new Rect2(area.Position, Math.Max(0, right - area.Position.X), Math.Max(0, bottom - area.Position.Y));
    }

    private static string Capitalized(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
