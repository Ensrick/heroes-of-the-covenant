using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// How the player looks at a spot through the magic of a town: a button there, and then a click on the map.
public partial class Main
{
    private Button _scry = null!;

    /// <summary>Id of the town for which the player is choosing a spot. Null while they do anything else.</summary>
    private string? _scryFrom;

    /// <summary>
    /// The turn in which the list has told the player that a town can show them a spot again, by the id of the town, and 0 where they do not
    /// want to hear it. It tells them once, and then not before they have made use of it.
    /// </summary>
    private readonly Dictionary<string, int> _toldToScry = [];

    /// <summary>The button of a town: the next click on the map is the spot. Another one calls it off.</summary>
    private void AskWhereToScry()
    {
        if (Place is not { } town || _isWatching || _session.IsOver)
        {
            return;
        }

        if (_scryFrom is not null)
        {
            StopScrying();
            return;
        }

        if (_townScreen.Town is not null)
        {
            LeaveTown();
        }

        _world.Plan = null;
        _world.Pointed = null;
        _world.Show(town.Position);
        _scryFrom = town.Id;
        Say($"Click on a spot within the ring around {town.Name} to see what is there until your turn ends. A right-click or Esc calls it off.");
        RefreshStatus();
    }

    private void StopScrying()
    {
        _scryFrom = null;
        Say(string.Empty);
        RefreshStatus();
    }

    /// <summary>The player has clicked on a tile while they choose a spot. Beyond the ring they can try again.</summary>
    private void ScryAt(GridPoint tile)
    {
        Site town = Place!;
        if (!_session.View.CanScry(town, tile))
        {
            _world.Refuse(tile, $"Too far from {town.Name}");
            Say(Text("refusal.too-far-to-scry"));
            return;
        }

        CommandResult result = _session.Execute(new Scry(town.Id, tile));
        _scryFrom = null;
        if (!result.IsDone)
        {
            Say(Text(result.Refusal!));
            return;
        }

        _toldToScry.Remove(town.Id);
        _place = _session.View.SiteAt(tile)?.Id ?? _place;
        ShowTile(tile);
        Say(ServiceText.Scried(_session.View, tile));
        RefreshWorld();
        SeeWhatHappened();
    }

    /// <summary>Whether the player still chooses a spot. Whatever else they do ends it, like a look at another place.</summary>
    private void RefreshScrying()
    {
        Site? town = Place is { } place && place.Id == _scryFrom && _world.Visible && !_isWatching && !_session.IsOver && _session.View.IsHumanTurn
            && _session.View.ScryingAt(place) is { Refusal: null } ? place : null;
        _scryFrom = town?.Id;
        _world.ScriesFrom = town;
    }

    /// <summary>At the beginning of a turn, or for a saved game that goes on within one: which towns can show a spot, and where that is new.</summary>
    /// <param name="turn">The turn in which the list tells of the new ones. 0 if it does not.</param>
    private void RemindToScry(int turn)
    {
        foreach (Site site in _session.HumanPlaces)
        {
            if (_session.View.ScryingAt(site) is { Refusal: null })
            {
                _toldToScry.TryAdd(site.Id, turn);
            }
            else
            {
                _toldToScry.Remove(site.Id);
            }
        }
    }

    /// <summary>The lines in the list at the left, only in the turn in which a town is ready. Nothing is lost if nobody ever does it.</summary>
    private IEnumerable<TurnRow> SpotsToSee() =>
        _session.HumanPlaces.Where(site => _toldToScry.GetValueOrDefault(site.Id) == _session.View.State.Turn && _session.View.ScryingAt(site) is { Refusal: null })
            .Select(site => new TurnRow(
                TurnRowKind.Order,
                $"Scry: {site.Name}",
                $"{ServiceText.WhatToScry(_session.Content)} You can also do so in a later turn.",
                () =>
                {
                    ShowPlace(site);
                    AskWhereToScry();
                },
                () =>
                {
                    _toldToScry[site.Id] = 0;
                    RefreshTurnList();
                }));
}
