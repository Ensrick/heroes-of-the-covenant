using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Whom the captains of the computer go for.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// Riders who go around before an army lead nobody away. Its infantry walks past them to the archers, whom it can catch.
    /// </summary>
    private async Task TeaseAnArmy()
    {
        GameSession session = await WalkIntoBattle("tease-world");
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(session.Truth.State.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            army.AddRange(Fresh("base:light-cavalry", "base:archer", "base:archer"));
            guards.Clear();
            guards.AddRange(Fresh("base:light-infantry", "base:heavy-infantry", "base:light-infantry"));
        });
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        BattleSquad riders = view.Battle.Squads.Single(squad => squad.Side == view.Side && squad.Unit.Id == "base:light-cavalry");
        BattleSquad[] foot = [.. view.Battle.Squads.Where(squad => squad.Side != view.Side)];
        (int around, HashSet<int> followed) = (0, []);
        await RunUntil(view, () =>
        {
            Ride();
            around += IsAmongThem() ? 1 : 0;
            followed.UnionWith(foot.Where(squad => squad.IsActive && squad.Quarry == riders.Index).Select(_ => view.Battle.Tick));
            return view.Battle.IsOver || (IsAmongThem() && foot.Any(squad => squad.Figures.Any(figure => figure.IsAlive && figure.Victim >= 0)));
        });
        Check(around > 0 && !view.Battle.IsOver && riders.IsActive, "the riders have gone around before the enemies until those have met the others");
        Check(followed.Count < Battle.TicksPerSecond, $"nobody on foot runs after them for as long as a second, but on the ticks {string.Join(", ", followed)}");
        await Photograph("tease");

        bool IsAmongThem() => foot.Any(squad => squad.IsActive && squad.Centre.SquaredDistanceTo(riders.Centre) < 64L * BattlePoint.Tile * BattlePoint.Tile);

        // Six tiles away from whoever is closest, now on this side and now on that one.
        void Ride()
        {
            if (foot.Where(squad => squad.IsActive).MinBy(squad => squad.Centre.SquaredDistanceTo(riders.Centre)) is not { } closest)
            {
                return;
            }

            (int x, int y) = Torus.Directions[view.Battle.Tick / Battle.TicksPerSecond % Torus.StraightDirections];
            BattlePoint goal = view.Battle.Arena.Clamp(new BattlePoint(closest.Centre.X + (x * 6 * BattlePoint.Tile), closest.Centre.Y + (y * 6 * BattlePoint.Tile)));
            view.Battle.Give(new BattleCommand(view.Side, riders.Index, SquadOrder.MoveTo(goal)));
        }

        IEnumerable<Squad> Fresh(params string[] units) => [.. units.Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1))];
    }
}
