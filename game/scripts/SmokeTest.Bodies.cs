using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.World;

namespace Covenant.Game;

/// <summary>How people on a battlefield make room for each other.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// A lone warrior of the first level against three squads, as somebody may meet them at the first temple. They close in on
    /// him, and he may give a little ground, but they do not carry him across the field.
    /// </summary>
    private async Task StandAloneAgainstMany()
    {
        GameSession session = await WalkIntoBattle("lone-warrior-world");
        CampaignState state = session.Truth.State;
        int lord = state.Players[session.HumanPlayer].Lord!.Value;
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            army.Clear();
            army.Add(Squad.Fresh(session.Content, lord, "base:warrior", level: 1));
            guards.Clear();
            guards.AddRange(Enumerable.Range(0, 3).Select(_ => Squad.Fresh(session.Content, state.TakeId(), "base:light-infantry", level: 1)));
        });
        await Choose("Fight");
        await Choose("Automatic");
        BattleView view = main.CurrentBattle!;
        BattleFigure warrior = view.Battle.Squads.Single(squad => squad.Side == view.Side).Figures[0];
        await RunUntil(view, () => view.Battle.IsOver || warrior.Health < view.Battle.SquadOf(warrior.Id).MaximumHealth);
        (BattlePoint start, int begun) = (warrior.Position, view.Battle.Tick);
        await Photograph("lone-warrior-first-blow");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Tick >= begun + (10 * Battle.TicksPerSecond));
        double away = Math.Sqrt(warrior.Position.SquaredDistanceTo(start)) / BattlePoint.Tile;
        Check(!view.Battle.IsOver && away < 2.5, $"three squads do not carry a lone warrior away, but by {away:F1} tiles in {view.Battle.Tick - begun} ticks");
        await Photograph("lone-warrior-after-ten-seconds");
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
    }

    /// <summary>
    /// The last ones of a squad may stand behind others for a moment, where nobody can click on them. So a battle goes on until
    /// somebody of every squad can be seen, but for three seconds at most. A pack can have people so large that they hide others for
    /// longer, and then those still have their banner.
    /// </summary>
    private async Task RunUntilEverySquadShows(BattleView view)
    {
        int until = view.Battle.Tick + (3 * Battle.TicksPerSecond);
        while (!IsDone())
        {
            await RunUntil(view, IsDone);
        }

        bool IsDone() => view.Battle.IsOver || view.Battle.Tick >= until || view.Battle.Squads.All(squad => !squad.IsActive || SpotsOn(view, squad).Any());
    }
}
