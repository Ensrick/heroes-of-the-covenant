using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

// What the cards of those who can join the player say, and how somebody who waits for a building leads to it.
public partial class Main
{
    /// <summary>
    /// What the card of somebody who can join says about gold. Every turn counts as on the march, and without what a lord would
    /// save them there. So it is the same wherever the armies stand right now, and the player can compare and plan with it.
    /// </summary>
    /// <param name="change">What they change on the march, see <see cref="ChangeOnTheMarch"/>.</param>
    private static string PriceAndUpkeep(int price, int change) => $"{price} gold, {Signed(Math.Min(0, change))} per turn";

    /// <summary>The same for the explanation, with what they change right now.</summary>
    /// <param name="now">What the player would have every turn with them, and with all armies where they are.</param>
    private string AboutUpkeep(int change, int now) => change < 0
        ? $"\nGold per turn: {Signed(change)} on the march, {Change(now)} right now"
        : "\nYour goods cover what this squad needs, so it costs no gold per turn now";

    /// <param name="income">What the player would have every turn with one more squad, and with all armies on the march.</param>
    private int ChangeOnTheMarch(int income) => income - _session.View.NetIncomeWithArmies(_session.HumanPlayer, areAway: true);

    /// <summary>Why more guards do not fit into a place: every place is taken or promised to those who are on their way, or there are too few.</summary>
    private string WhyNoRoomAt(Site place)
    {
        PlayerView view = _session.View;
        return view.FreeRoomAt(place) == 0 && view.GuardsComingTo(place) is { Count: > 0 } coming ? $"full, {coming.Count} on the way" : "not enough room";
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
            ? card with { Hint = $"{card.Hint}\n{(isTown ? "This town has no room" : "You have no town with room")} for the {goal.Name}" }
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
        Say(ConstructionText.LeftOf(_session.View, town, next) is { } left ? $"The {unit.Name} needs the {goal.Name}. Being built: {next.Name}, {left}." : next == goal ? $"Build the {goal.Name} for the {unit.Name}." : $"The {unit.Name} needs the {goal.Name}. Build the {next.Name} first.");
    }
}
