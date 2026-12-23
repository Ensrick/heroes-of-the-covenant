using Covenant.Core.Battles;
using Covenant.Core.Campaigns;

namespace Covenant.Game;

// What the captains of the player expect of battles, wherever it shows.
public partial class Main
{
    /// <summary>
    /// About how many places the list asks at a time. They know nothing about most of the world at first, and nobody has to think
    /// about places at the other end of it while there is something closer.
    /// </summary>
    private const int AskedAtOnce = 6;

    /// <summary>For the test: whether every sword and every plate says what it will go on to say.</summary>
    internal bool HaveCaptainsAnswered => _captains is null || _captains.IsIdle;

    /// <summary>The swords are part of the picture of the map, so it has to be drawn again.</summary>
    private void HearTheCaptains()
    {
        _world.QueueRedraw();
        RefreshTurnList();
        RefreshPlace();
    }

    /// <summary>What the captains expect of the battle that waits for the player.</summary>
    private Expectation ExpectationOf(PendingBattle battle)
    {
        PlayerView view = _session.View;
        Army attacker = view.FindArmy(battle.AttackingArmy)!;
        Expectation expectation = _captains.Ask(
            view.EncounterAt(battle.Target, attacker.Squads, attacker.Owner),
            attacker.Owner == view.Viewer ? Battle.Attacker : Battle.Defender,
            view.State.Players[view.Viewer].Lord,
            view.State.Seed);
        _captains.Hurry(expectation);
        return expectation;
    }

    /// <summary>How strong those are who are left of one side after a battle, or null when nobody is, or when the player does not see all of them any more.</summary>
    private int? StrengthNow(Fighters side, IReadOnlyDictionary<int, SquadLeft> left)
    {
        HashSet<int> alive = [.. side.Squads.Select(fighter => fighter.Before.Squad).Where(squad => left[squad].Figures > 0)];
        CampaignState state = _session.View.State;
        Squad[] seen = [.. state.Armies.SelectMany(army => army.Squads).Concat(state.Sites.SelectMany(site => site.Guards)).Where(squad => alive.Contains(squad.Id))];
        return seen.Length > 0 && seen.Length == alive.Count ? _session.View.StrengthOf(seen) : null;
    }

    /// <summary>
    /// Every place that would be taken at little cost. It ends where the captains still have to weigh one up, so nothing moves up
    /// in between.
    /// </summary>
    /// <param name="isCertain">Whether there is no other one among all these places. Without an army there never is.</param>
    private List<Site> EasyPrey(Site[] places, out bool isCertain)
    {
        List<Site> prey = [];
        int open = 0;
        foreach (Site place in _world.StrengthOfAttack is null ? [] : places)
        {
            Danger danger = _world.DangerAt(place.Position);
            if (danger == Danger.Unknown && ++open == AskedAtOnce)
            {
                break;
            }

            if (danger == Danger.Weaker && open == 0)
            {
                prey.Add(place);
            }
        }

        isCertain = open == 0;
        return prey;
    }
}
