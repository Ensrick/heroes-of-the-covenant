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

    /// <summary>The places where the player does not want to hear that something could be built, until something new stands there.</summary>
    private readonly HashSet<string> _restful = [];

    /// <param name="Text">What has happened. The list has one line for it, so without a detail it is a whole sentence.</param>
    /// <param name="Place">Where it happened, if that is worth a look.</param>
    /// <param name="Detail">What would be cut off in that line, like "until turn 11".</param>
    private sealed record News(string Text, GridPoint? Place = null, string Detail = "")
    {
        /// <summary>What a click does, if there is more to see than where it happened.</summary>
        public Action? Open { get; init; }

        /// <summary>The buildings that stand since this turn, all of them at the same place. Nothing for all other news.</summary>
        public BuildingDef[] Finished { get; init; } = [];

        /// <summary>What is new with them, for the list. One line each.</summary>
        public string Opened { get; init; } = string.Empty;

        /// <summary>What there is to say beyond that, like what the player can do about it. Only the mouse shows it.</summary>
        public string Explanation { get; init; } = string.Empty;

        /// <summary>All of it, for the line at the top.</summary>
        public string Sentence { get; init; } = Detail.Length == 0 ? Text : $"{Text}, {Detail}.";
    }

    /// <summary>For the test.</summary>
    internal TurnList TurnList => _turnList;

    /// <summary>It is only of use while the player can do something about it.</summary>
    private void RefreshTurnList()
    {
        bool isOpen = _world.Visible && !_isWatching && !_session.IsOver && _session.View.IsHumanTurn;
        List<TurnRow> orders = isOpen ? [.. Orders()] : [];
        TurnRow[] returns = isOpen ? [.. Returns()] : [];
        TurnRow[] temples = isOpen ? [.. TemplesToCome()] : [];

        // Whoever is dead can be the lord again. So without a lord that stands with the other ways to have one.
        TurnRow[] heirs = isOpen && IsWithoutLord ? [.. returns, .. temples] : [];
        int first = heirs.Length > 0 && FindALord() is not null ? 1 : 0;
        _turnList.Show(isOpen
            ? [.. Dangers(), .. Told(), .. NewSets(), .. Meetings(), .. Lessons(), .. Deeds(), .. orders.Take(first), .. heirs, .. orders.Skip(first), .. UnderWay(), .. Sieges(areReady: false), .. Healers(), .. Studies(), .. SpotsToSee(), .. returns.Except(heirs), .. Smiths(), .. Goals(), .. temples.Except(heirs), .. SmithsToCome()]
            : []);

        // Nothing is left to do but this.
        _endTurn.Text = _session.IsOver ? "Back to the end (Space)" : "End turn (Space)";
        _endTurn.ThemeTypeVariation = isOpen && orders.Count == 0 ? Widgets.UsualButton : string.Empty;
    }

    private IEnumerable<TurnRow> Told() => _told.Select(news => new TurnRow(
        TurnRowKind.News,
        news.Text,
        news.Explanation,
        news.Open ?? (news.Place is { } place ? () => _world.Show(place) : null),
        () =>
        {
            _told.Remove(news);
            RefreshTurnList();
        })
    {
        Detail = news.Detail.Length == 0 ? string.Empty : $"{Capitalized(news.Detail)}\n{news.Opened}".TrimEnd(),
    });

    /// <summary>What is being built at all places of the player, one line for each of them. Whatever stands first comes first.</summary>
    private IEnumerable<TurnRow> UnderWay() => _session.HumanPlaces.Where(site => site.UnderWay.Count > 0)
        .OrderBy(site => site.UnderWay.Min(_session.View.TurnsLeft))
        .Select(site => new TurnRow(TurnRowKind.UnderWay, $"Being built: {site.Name}", "A click opens this place.", () => LookAt(site))
        {
            Detail = ConstructionText.InShortLines(_session.View, site),
        });

    /// <summary>
    /// One line for everything that stands at the same place since this turn. Several names would be cut off in it, so they
    /// stand below the name of the place, like while they were being built.
    /// </summary>
    private void TellOfBuilding(BuildingFinished finished)
    {
        Site site = _session.View.State.Sites.Single(site => site.Id == finished.Site);
        BuildingDef building = _session.Content.Buildings[finished.Building];

        // Two places can have the same name, but not the same position.
        int earlier = _news.FindIndex(news => news.Finished.Length > 0 && news.Place == site.Position);
        BuildingDef[] all = [.. earlier < 0 ? [] : _news[earlier].Finished, building];
        string[] names = [.. all.Select(built => built.Name)];
        News news = new($"Built: {(earlier < 0 ? building.Name : site.Name)}", site.Position, earlier < 0 ? $"at {site.Name}" : ConstructionText.InShortLines(names))
        {
            Finished = all,
            Opened = BuildingText.OpenedBy(_session.View, site, all),
            Sentence = $"Built: {string.Join(", ", names)}, at {site.Name}.",
            Open = () =>
            {
                OpenPlace(site);
                EnterTown();
                _townScreen.PointAt(building);
            },
        };
        _restful.Remove(site.Id);
        if (earlier < 0)
        {
            _news.Add(news);
        }
        else
        {
            _news[earlier] = news;
        }
    }

    private void TellOfGrowth(SettlementGrew grown)
    {
        Site site = _session.View.State.Sites.Single(site => site.Id == grown.Site);
        PlaceDef into = _session.Content.Places[grown.Into];

        // A place that is only called by its kind has got another name with it.
        string name = site.Name == into.Name ? _session.Content.Places[grown.From].Name : site.Name;
        _news.Add(new News($"{name} is a {into.Name.ToLowerInvariant()} now.", site.Position)
        {
            Open = () => LookAt(site),
        });
    }

    /// <summary>What is lost for the player if the turn ends now, one line each.</summary>
    private string StillOpen()
    {
        const int Most = 5;
        string[] open = [.. Orders().Select(order => order.InOneLine)];
        return string.Join('\n', ["Still open this turn:", .. open.Length <= Most ? open : [.. open.Take(Most - 1), $"and {open.Length - Most + 1} more"]]);
    }

    /// <summary>What the player can still do in this turn.</summary>
    private IEnumerable<TurnRow> Orders()
    {
        if (FindALord() is { } first)
        {
            yield return first;
        }

        // The player asked for this line, so no other one hides it.
        if (WayToGoal() is { Kind: TurnRowKind.Order } way)
        {
            yield return way;
        }

        foreach (TurnRow siege in Sieges(areReady: true))
        {
            yield return siege;
        }

        foreach (Army army in _session.HumanArmies.Where(IsIdle))
        {
            yield return new TurnRow(TurnRowKind.Order, $"Move: {NameOf(army)}", "This army can still go somewhere. Press S if it should stay where it is.", () => ShowArmy(army));
        }

        foreach (Site site in _session.HumanPlaces)
        {
            // Whoever has the gold could always build one more thing somewhere. It is only worth a line where nobody builds at all, and
            // where the player does not know already what they want.
            if (Goal?.Site != site.Id && site.UnderWay.Count == 0 && !_restful.Contains(site.Id) && CanBuildAt(site))
            {
                yield return new TurnRow(
                    TurnRowKind.Order,
                    $"Build: {site.Name}",
                    "Nothing is being built here, and you have the gold for it.",
                    () =>
                    {
                        OpenPlace(site);
                        EnterTown();
                    },
                    () =>
                    {
                        _restful.Add(site.Id);
                        RefreshTurnList();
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
        string name = _session.View.TitleOf(leader, army.Owner);
        return lord >= 0 ? "your lord's army" : army.Squads.Count == 1 ? name : $"{name} and {army.Squads.Count - 1} more";
    }

    /// <summary>Opens the screen of a town, or shows a castle on the map, because nobody can enter that.</summary>
    private void LookAt(Site site)
    {
        ShowPlace(site);
        if (_session.View.PlaceOf(site).Kind != PlaceKind.Castle)
        {
            EnterTown();
        }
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
