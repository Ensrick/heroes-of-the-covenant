using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Game;

// How the player deals with mercenaries and merchants: with an army on the road, or at a place of theirs, in the same window.
public partial class Main
{
    /// <summary>
    /// To which mercenaries and merchants armies were sent, by their number, see <see cref="PlayerView.NumberOf"/>. Every army whose
    /// goal is the tile where the player last saw them goes after them.
    /// </summary>
    private readonly Dictionary<int, (string Who, GridPoint Tile, int Turn)> _sought = [];

    /// <summary>Those who offer something, and where the player deals with them.</summary>
    /// <param name="NoRoom">Why nobody can be hired. Empty if there is room for another squad.</param>
    /// <param name="About">Whatever else can be done there, or what the player has to know.</param>
    /// <param name="Income">What the player would have every turn with one more squad: with all armies on the march, and right now.</param>
    /// <param name="Joins">Where somebody goes who has been hired, and an artifact that has been bought.</param>
    /// <param name="NoBearer">Why nobody can buy an artifact. Empty if somebody can.</param>
    /// <param name="Again">What comes once something has been bought.</param>
    private sealed record Meeting(
        string Title, IReadOnlyList<Traveller> Travellers, IReadOnlyList<SetOffer> Sets, string NoRoom, string About,
        Func<Squad, (int OnTheMarch, int Now)> Income, (string Squad, string Artifact) Joins, string NoBearer,
        Func<Squad, CampaignCommand> Hire, Func<ArtifactDef, CampaignCommand> BuyArtifact, Func<SetOffer, CampaignCommand> BuySet, CampaignCommand BuyTrade,
        Action Again)
    {
        public IEnumerable<Squad> Mercenaries => Travellers.Where(traveller => traveller.Kind == TravellerKind.Mercenaries).SelectMany(traveller => traveller.Squads);

        public IEnumerable<Traveller> Merchants => Travellers.Where(traveller => traveller.Kind == TravellerKind.Merchant);
    }

    private Meeting MeetingAt(Site place)
    {
        PlayerView view = _session.View;
        return new Meeting(
            $"Travellers: {place.Name}",
            view.TravellersAt(place),
            view.SetOffersAt(place),
            view.CanGatherAt(place) ? string.Empty : "There is no room for anyone else here.",
            AboutSmiths(place) is { Length: > 0 } smiths ? $"{smiths}." : string.Empty,
            squad => (view.NetIncomeOnTheMarch(place, squad), view.NetIncomeOf(place, squad)),
            ("Joins the army here, or forms a new one", "Waits here for a champion of yours"),
            string.Empty,
            squad => new HireMercenary(place.Id, squad.Id),
            artifact => new BuyArtifact(place.Id, artifact.Id),
            offer => new BuySet(place.Id, offer.Number),
            new BuyTrade(place.Id),
            Nothing);
    }

    /// <summary>With an army on the road, the window opens again until the player has seen enough.</summary>
    private Meeting MeetingWith(Army army)
    {
        PlayerView view = _session.View;
        return new Meeting(
            "Travellers on the road",
            view.TravellersWith(army),
            view.SetOffersFor(army),
            view.HasRoom(army) ? string.Empty : "There is no room for anyone else in this army.",
            "They go on when your turn ends.",
            squad => (view.NetIncomeOnTheMarch(army.Owner, squad), view.NetIncomeWith(army.Owner, squad)),
            ("Joins your army here", "A champion in your army here takes it"),
            view.HasChampion(army) ? string.Empty : "No champion here can carry it",
            squad => new HireOnTheRoad(army.Id, squad.Id),
            artifact => new BuyArtifactOnTheRoad(army.Id, artifact.Id),
            offer => new BuySetOnTheRoad(army.Id, offer.Number),
            new BuyTradeOnTheRoad(army.Id),
            () => AskOnTheRoad(army.Id));
    }

    /// <summary>Opens the window with what those offer with whom an army stands on the road, if there still is somebody.</summary>
    private void AskOnTheRoad(int id)
    {
        if (!_isWatching && !_session.IsOver && _session.View.State.Pending is null
            && _session.View.FindArmy(id) is { } army && _session.View.TravellersWith(army).Count > 0)
        {
            Selected = army;
            RefreshStatus();
            DealWith(MeetingWith(army));
        }
    }

    /// <summary>
    /// Lets an army go to a tile in the next turns too. If somebody travels there now, it goes after them, unless there is a place,
    /// because then it was sent to that.
    /// </summary>
    private void SetGoal(int army, GridPoint tile)
    {
        PlayerView view = _session.View;
        _goals[army] = tile;
        foreach (Traveller traveller in view.SiteAt(tile) is null ? view.TravellersOn(tile) : [])
        {
            _sought[view.NumberOf(traveller)] = (EffectText.Passers([traveller]), tile, view.State.Turn);
        }
    }

    /// <summary>
    /// The others have moved, so the goals of all armies that go after somebody move along with them, as long as the player sees
    /// them. An army never follows them to where it would have to fight, or join others. One that stays where it is does not go
    /// after anybody, even if it stands where they were.
    /// </summary>
    /// <returns>The army that stands with those now to whom it was sent.</returns>
    private int? FollowTravellers()
    {
        PlayerView view = _session.View;
        int? met = null;
        foreach ((int number, (string who, GridPoint last, int turn)) in _sought.ToArray())
        {
            Army[] armies = [.. _session.HumanArmies.Where(army => army.Position != last && _goals.TryGetValue(army.Id, out GridPoint goal) && goal == last)];
            if (armies.Length == 0)
            {
                _sought.Remove(number);
                continue;
            }

            // Whoever is farther away than anybody can walk, even on a road, is another band that has taken their place.
            int farthest = (view.State.Turn - turn) * _session.Content.Rules.Travellers.March / _session.Content.Terrains.Values.Where(terrain => terrain.IsPassable).Min(terrain => terrain.MoveCost);
            Traveller? seen = view.FindTraveller(number) is { } found && view.Map.Grid.StepsBetween(found.Position, last) <= farthest ? found : null;
            Site? place = seen?.Site is null ? null : view.SiteAt(seen.Position);
            if (seen is null)
            {
                if (turn == view.State.Turn - 1)
                {
                    _news.Add(new News($"{who} out of sight", last, "your army goes to where they were"));
                }
            }
            else if (place is not null && place.Owner != _session.HumanPlayer)
            {
                _sought.Remove(number);
                Array.ForEach(armies, army => _goals.Remove(army.Id));
                _news.Add(new News($"{who} at {place.Name}", place.Position, "there they only deal with its owner"));
            }
            else
            {
                foreach (Army army in armies.Where(army => view.IsWith(army, seen)))
                {
                    // They may even have come to its own tile.
                    _goals.Remove(army.Id);
                    met ??= army.Id;
                }

                Army[] others = Array.FindAll(armies, army => !view.IsWith(army, seen));
                bool isFree = view.ArmyAt(seen.Position) is null;
                if (isFree && (place is not null || view.SiteAt(seen.Position) is null))
                {
                    _sought[number] = (who, seen.Position, view.State.Turn);
                    Array.ForEach(others, army => _goals[army.Id] = seen.Position);
                }
                else if (place is not null)
                {
                    // They are at a place of the player, who can deal with them there. The army there stays by itself.
                    _sought.Remove(number);
                    Array.ForEach(others, army => _goals.Remove(army.Id));
                }
            }
        }

        return met;
    }

    /// <summary>
    /// Whether an army that was sent to a tile stands with somebody on the road there, on their tile or beside it. Then it has
    /// come as far as it has to. Whoever was sent to a place goes there first, whoever passes it.
    /// </summary>
    private bool HasMet(Army army, GridPoint tile)
    {
        PlayerView view = _session.View;
        return view.TravellersWith(army) is { Count: > 0 } travellers
            && (view.SiteAt(tile) is null ? army.Position == tile || travellers.Any(traveller => traveller.Position == tile)
                : army.Position == tile && travellers.Any(traveller => traveller.Position == tile));
    }

    /// <summary>The army goes no farther, and the window opens as soon as the player has seen it arrive.</summary>
    /// <param name="isFollowed">Whether the player looks at this army already.</param>
    private void Meet(Army army, bool isFollowed)
    {
        Selected = army;
        if (!isFollowed)
        {
            _world.Show(army.Position);
        }

        _goals.Remove(army.Id);
        _world.Plan = null;
        RefreshStatus();
        WhenArrived(() => AskOnTheRoad(army.Id));
    }

    /// <summary>
    /// What a left click on mercenaries or a merchant does. If an army of the player stands with them, their window opens. If not,
    /// the map says what it takes.
    /// </summary>
    /// <param name="hasSelected">Whether this click has selected an army on their tile. Then it was about that one.</param>
    private void LookAtTravellers(GridPoint tile, bool hasSelected)
    {
        PlayerView view = _session.View;
        IReadOnlyList<Traveller> there = view.TravellersOn(tile);
        Army[] beside = [.. _session.HumanArmies.Where(army => view.TravellersWith(army).Any(there.Contains))];
        if (beside.Length > 0 && !hasSelected)
        {
            AskOnTheRoad((Selected is { } ours && Array.IndexOf(beside, ours) >= 0 ? ours : beside[0]).Id);
        }
        else if (beside.Length > 0)
        {
            _world.Welcome(tile, "Your army can deal with them", "Click again to see what they offer");
        }
        else if (there.Any(traveller => traveller.Site is null))
        {
            _world.Welcome(tile, "Too far away to deal with them", Selected is null ? "Only an army can, right beside them" : "Right-click to send the army there");
        }
        else if (there.Count > 0 && view.SiteAt(tile)?.Owner != _session.HumanPlayer)
        {
            _world.Welcome(tile, "You cannot deal with them here", "At a place they only deal with its owner");
        }
    }

    /// <summary>One line in the list at the left for every army that stands with somebody on the road. Nothing has to be done about it.</summary>
    private IEnumerable<TurnRow> Meetings()
    {
        PlayerView view = _session.View;
        return _session.HumanArmies.Select(army => (army, travellers: view.TravellersWith(army))).Where(meeting => meeting.travellers.Count > 0).Select(meeting => new TurnRow(
            TurnRowKind.News,
            $"{EffectText.Passers(meeting.travellers)} on the road",
            "A click shows what they offer. They go on when your turn ends.",
            () =>
            {
                ShowArmy(meeting.army);
                AskOnTheRoad(meeting.army.Id);
            })
        {
            Detail = $"Beside {NameOf(meeting.army)}",
        });
    }
}
