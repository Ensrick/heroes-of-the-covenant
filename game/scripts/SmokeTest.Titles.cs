using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <content>
/// What squads are called. A pack can have a title for each of them, so the test never counts on a name, and asks the campaign about the very
/// squad or place that a scene is about. Whatever says the plain name where a title belongs then fails in a pack that has titles for everybody.
/// </content>
internal sealed partial class SmokeTest
{
    /// <summary>What a squad is called. Mercenaries and captives know themselves that they are of no people.</summary>
    /// <param name="owner">Whom it follows, if that is not the player.</param>
    /// <param name="at">The place that it defends, if there is one.</param>
    private string TitleOf(Squad squad, int? owner = null, Site? at = null) => main.Session!.Truth.TitleOf(squad, owner ?? main.Session.HumanPlayer, at);

    private string TitleOf(BattleSquad squad) => TitleInBattle(squad.SquadId, squad.Side);

    /// <summary>What a squad is called in the battle that is fought now, also while it waits. The campaign says it, so a battle that has not asked it fails.</summary>
    /// <param name="id">That of the squad in the campaign.</param>
    private string TitleInBattle(int id, int side)
    {
        Campaign campaign = main.Session!.Truth;
        PendingBattle battle = campaign.State.Pending!;
        Army attacker = campaign.FindArmy(battle.AttackingArmy)!;
        return side == Battle.Attacker ? TitleOf(attacker.Squads.Single(squad => squad.Id == id), attacker.Owner)
            : TitleOf(campaign.DefendersAt(battle.Target).Single(squad => squad.Id == id), campaign.OwnerAt(battle.Target), campaign.SiteAt(battle.Target));
    }

    /// <summary>What somebody is called who joins at a place. A town that was taken from others has its own people.</summary>
    private string TitleOf(UnitDef unit, Site at) => main.Session!.Truth.TitleOf(unit, at);

    /// <summary>What somebody of the people of a player is called.</summary>
    /// <param name="unit">Id of the unit.</param>
    /// <param name="player">Whose people it is, if not that of the player who sits here.</param>
    private string TitleOf(string unit, int? player = null)
    {
        GameSession session = main.Session!;
        return session.Content.TitleOf(session.Content.Units[unit], session.FactionOf(player ?? session.HumanPlayer));
    }

    /// <summary>What a follower of one place is called who stands guard at another one.</summary>
    private string TitleOfGuard(Site from, Site to, string unit) => main.Session!.Truth.TitleOfGuard(from, to, main.Session.Content.Units[unit]);

    /// <summary>The first line on the card of a squad, in every window where one can click it.</summary>
    /// <param name="at">The place that it defends, if there is one.</param>
    private string OnCard(Squad squad, Site? at = null) => $"{TitleOf(squad, at: at)}, level {squad.Level}";

    /// <summary>The same for a unit of the people of the player.</summary>
    private string OnCard(string unit, int level) => $"{TitleOf(unit)}, level {level}";

    /// <summary>
    /// Whether a card of somebody who can join is in sight. Two races can have the same title for a type of troops, and then the last line says
    /// of which of them these are.
    /// </summary>
    private bool HasCard(UnitDef unit, Site at) =>
        ButtonsNamed(TitleOf(unit, at)).Any(card => TitleOf(unit, at) == unit.Name || card.Text.EndsWith($"\n{unit.Name}", StringComparison.Ordinal));

    /// <summary>The title of a squad of the player, and what it is, as every explanation begins.</summary>
    private string WithKind(Squad squad) => UnitText.WithKind(TitleOf(squad), main.Session!.Content.Units[squad.Unit]);

    private string WithKind(string unit) => UnitText.WithKind(TitleOf(unit), main.Session!.Content.Units[unit]);
}
