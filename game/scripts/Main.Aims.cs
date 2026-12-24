using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

// The building at which the player aims, and the line in the list at the left that leads there, one step after the other.
public partial class Main
{
    private BuildingGoal? Goal => _session.View.State.Players[_session.HumanPlayer].Goal;

    /// <summary>
    /// Makes a building the goal that cannot begin yet, and shows what comes first. If it is the goal already, the player does not
    /// want it any more.
    /// </summary>
    private void AimAt(Site town, BuildingDef building)
    {
        BuildingGoal goal = new(town.Id, building.Id);
        if (Goal == goal)
        {
            PutGoalAway();
            return;
        }

        CommandResult result = _session.Execute(new SetGoal(goal));
        RefreshStatus();
        if (!result.IsDone)
        {
            Say(Text(result.Refusal!));
            return;
        }

        PlayerView view = _session.View;
        BuildingDef next = WayText.Next(view, town, building);
        _townScreen.PointAt(next);
        string takes = ConstructionText.LeftOf(view, town, next) ?? ConstructionText.CostOf(next.Price, next.Turns);
        Say(next == building ? $"Your goal: {building.Name}, {takes}." : $"Your goal: {building.Name}. First: {next.Name}, {takes}.");
    }

    private void PutGoalAway()
    {
        CommandResult result = _session.Execute(new SetGoal(null));
        Say(result.IsDone ? "You have no goal any more." : Text(result.Refusal!));
        RefreshStatus();
    }

    /// <summary>
    /// The line for the goal: what comes next, and what it costs or how much gold is missing for it. With the gold, it is something
    /// to do in this turn. Null without a goal, and while the goal itself is under way, because then another line says when it stands.
    /// </summary>
    private TurnRow? WayToGoal()
    {
        PlayerView view = _session.View;
        if (Goal is not { } goal || _session.HumanPlaces.FirstOrDefault(site => site.Id == goal.Site) is not { } town || town.UnderWay.Exists(work => work.Building == goal.Building))
        {
            return null;
        }

        BuildingDef building = _session.Content.Buildings[goal.Building];
        BuildingDef next = WayText.Next(view, town, building);
        string? left = ConstructionText.LeftOf(view, town, next);
        int missing = next.Price - view.State.Players[_session.HumanPlayer].Gold;
        string price = missing > 0 ? $"{EffectText.Gold(missing)} gold missing" : $"{EffectText.Gold(next.Price)} gold";
        string step = left is not null ? $"{next.Name}: {left}" : next == building ? price : $"{next.Name}{(missing > 0 ? ":" : ",")} {price}";

        // Only whoever could mean another place has to read which one it is.
        string where = _session.HumanPlaces.Count(site => view.BuildingsFor(site).Contains(building)) > 1 ? $" at {town.Name}" : string.Empty;
        return new TurnRow(
            left is null && missing <= 0 && !town.IsResting ? TurnRowKind.Order : TurnRowKind.Goal,
            $"For the {building.Name}{where}",
            $"This is your goal at {town.Name}.\n{(next == building ? string.Empty : $"{WayText.Explain(view, town, building)}\n")}{(town.IsResting ? $"{DeedText.Damaged}\n" : string.Empty)}A click opens the {_session.Content.Districts[next.District].Name}.",
            () =>
            {
                OpenPlace(town);
                EnterTown();
                _townScreen.PointAt(next);
            },
            PutGoalAway)
        {
            Detail = step,
            AboutHide = "A right-click puts this goal away.",
            InOneLine = $"For the {building.Name}{where}: {step}",
        };
    }

    /// <summary>Whether the line for the goal leads to the same building already. Then no other line has to.</summary>
    private bool IsNextForGoal(Site town, BuildingDef next) =>
        Goal is { } goal && goal.Site == town.Id && WayText.Next(_session.View, town, _session.Content.Buildings[goal.Building]) == next;
}
