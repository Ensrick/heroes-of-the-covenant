using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

// The way to a new lord, for a side that has none.
public partial class Main
{
    private const string AboutNoLord = "You have no lord";

    private bool IsWithoutLord => _session.View.State.Players[_session.HumanPlayer].Lord is null;

    /// <summary>What the player can do in this turn to have a lord again. Null when there is one, or nothing can be done now.</summary>
    private TurnRow? FindALord()
    {
        if (!IsWithoutLord)
        {
            return null;
        }

        if (_session.View.ChampionsOf(_session.HumanPlayer).Count > 0)
        {
            return new TurnRow(TurnRowKind.Order, "Choose a lord", "One of your champions can lead you from now on. It costs nothing.", AskWhoShouldLead) { Detail = AboutNoLord };
        }

        return WhereAChampionJoins() is { } place ? RecruitAChampion(TurnRowKind.Order, place) : null;
    }

    /// <summary>What a side without a lord and without any champion has to come to in the next turns, because it is not possible now.</summary>
    private TurnRow? FindALordLater() =>
        IsWithoutLord && _session.View.ChampionsOf(_session.HumanPlayer).Count == 0 && WhereAChampionJoins() is null && BattleNews.TownOfChampions(_session) is { } town
            ? RecruitAChampion(TurnRowKind.Goal, town) : null;

    /// <summary>The place where the player can recruit a champion right now, if there is one.</summary>
    private Site? WhereAChampionJoins() => _session.HumanPlaces.FirstOrDefault(site => CanRecruitAt(site, BattleNews.IsChampion));

    private TurnRow RecruitAChampion(TurnRowKind kind, Site place) => new(
        kind,
        "Recruit a champion",
        $"A champion of yours can become your lord. A click shows who joins at {place.Name}, and what is still missing.",
        () =>
        {
            OpenPlace(place);
            _looksAt = _session.View.RecruitableTroops(place).FirstOrDefault(BattleNews.IsChampion) ?? _looksAt;
            AskWhomToRecruit();
        })
    {
        Detail = AboutNoLord,
    };
}
