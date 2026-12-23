using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

// What the cards of those who can join the player say, and how somebody who waits for a building leads to it.
public partial class Main
{
    /// <summary>
    /// What the card of somebody who can join says about gold. Every turn counts as on the march, where nobody needs less. So it
    /// is the same wherever the armies stand right now, and the player can compare and plan with it.
    /// </summary>
    /// <param name="onTheMarch">What the player would have every turn with them, and with all armies on the march.</param>
    private string PriceAndUpkeep(int price, int onTheMarch) => $"{price} gold, {Signed(Math.Min(0, ChangeOnTheMarch(onTheMarch)))} per turn";

    /// <summary>The same for the explanation, with what they change right now.</summary>
    /// <param name="now">What the player would have every turn with them, and with all armies where they are.</param>
    private string AboutUpkeep(int onTheMarch, int now) => ChangeOnTheMarch(onTheMarch) is < 0 and int change
        ? $"\nGold per turn: {Signed(change)} on the march, {Change(now)} right now"
        : "\nYour goods cover what this squad needs, so it costs no gold per turn now";

    private int ChangeOnTheMarch(int income) => income - _session.View.NetIncomeWithArmies(_session.HumanPlayer, areAway: true);

    /// <summary>Why so many more guards do not fit into a place: all places are taken, or promised to those who are on their way.</summary>
    private string WhyNoRoomAt(Site place, int fewest)
    {
        PlayerView view = _session.View;
        return view.RoomAt(place) - place.Guards.Count >= fewest ? $"full, {view.GuardsComingTo(place).Count} on the way" : "not enough room";
    }

    /// <summary>The building that somebody waits for. Any building of a guild is enough for its champion, and the first one is what a town offers to build.</summary>
    private BuildingDef? BuildingFor(UnitDef unit) => unit.Building is { } id ? _session.Content.Buildings[id]
        : _session.Content.Buildings.Values.Where(house => house.District == unit.District).OrderBy(house => house.Tier).ThenBy(house => house.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>Lets the card of somebody who waits for a building lead to it, or say why no town of the player can have it.</summary>
    private Choice LeadToBuilding(Site place, UnitDef unit, Choice card)
    {
        if (BuildingFor(unit) is not { } goal)
        {
            return card;
        }

        // Only what stands in a town itself helps its recruits. All other places have the buildings of every town.
        PlayerView view = _session.View;
        bool isTown = view.PlaceOf(place).HasGuilds;
        Site? town = (isTown ? [place] : _session.HumanPlaces).Where(site => view.BuildingsFor(site).Contains(goal)).MinBy(site => StillToBuild(unit, site).Count);
        return town is null
            ? card with { Hint = $"{card.Hint}\n{(isTown ? "This town has no" : "No town of yours has")} room for the {goal.Name}" }
            : card with
            {
                Pressed = () => ShowWhatToBuild(town, unit, goal),
                Hint = $"{card.Hint}\nA click shows where to build it: {_session.Content.Districts[goal.District].Name}",
                KeepsLook = true,
            };
    }

    /// <summary>Opens a town at the building that somebody needs, or at the first one that has to stand before it.</summary>
    private void ShowWhatToBuild(Site town, UnitDef unit, BuildingDef goal)
    {
        if (_townScreen.Town != town)
        {
            OpenPlace(town);
            EnterTown();
        }

        BuildingDef next = StillToBuild(unit, town)[0];
        _townScreen.PointAt(next);
        Say(next == goal ? $"Build the {goal.Name} for the {unit.Name}." : $"The {unit.Name} needs the {goal.Name}. Build the {next.Name} first.");
    }
}
