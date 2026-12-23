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
            return view.Battle.IsOver || (IsAmongThem() && HaveMetTheOthers());
        });
        Check(around > 0 && !view.Battle.IsOver && riders.IsActive, "the riders have gone around before the enemies until those have met the others");
        Check(followed.Count < 2 * Battle.TicksPerSecond, $"nobody on foot runs after them for as long as two seconds, but on the ticks {string.Join(", ", followed)}");
        await Photograph("tease");

        bool IsAmongThem() => foot.Any(squad => squad.IsActive && squad.Centre.SquaredDistanceTo(riders.Centre) < 100L * BattlePoint.Tile * BattlePoint.Tile);

        bool HaveMetTheOthers() => foot.Any(squad => squad.Figures.Any(figure => figure.IsAlive && figure.Victim >= 0 && view.Battle.SquadOf(figure.Victim) != riders));

        // Around all of them and never through them, from one corner or side to the next.
        void Ride()
        {
            BattlePoint[] theirs = [.. foot.Where(squad => squad.IsActive).Select(squad => squad.Centre)];
            bool isOnTheWay = riders.Order.Kind == OrderKind.Move && riders.Centre.SquaredDistanceTo(riders.Order.Destination) > 4L * BattlePoint.Tile * BattlePoint.Tile;
            if (isOnTheWay || theirs.Length == 0)
            {
                return;
            }

            (int x, int y) = ((int)theirs.Average(centre => centre.X), (int)theirs.Average(centre => centre.Y));
            BattlePoint[] stations = [.. (((int X, int Y)[])[(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)])
                .Select(way => view.Battle.Arena.Clamp(new BattlePoint(x + (way.X * 9 * BattlePoint.Tile), y + (way.Y * 9 * BattlePoint.Tile))))];
            int here = stations.Index().MinBy(station => station.Item.SquaredDistanceTo(riders.Centre)).Index;
            view.Battle.Give(new BattleCommand(view.Side, riders.Index, SquadOrder.MoveTo(stations[(here + 1) % stations.Length])));
        }

        IEnumerable<Squad> Fresh(params string[] units) => [.. units.Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1))];
    }
}
