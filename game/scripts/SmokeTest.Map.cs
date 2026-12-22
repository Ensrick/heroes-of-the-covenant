using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What the world map tells about places and armies, and how it answers the player.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>The banner of a place says whose it is and how dangerous. Where two would lie on each other, one of them moves down.</summary>
    private async Task ReadTheBanners()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        CampaignState state = session.Truth.State;
        Site capital = session.HumanPlaces.Single();
        Site temple = TempleOf(session);
        Check(main.World.DangerAt(capital.Position) == Danger.None && main.World.DangerAt(temple.Position) == Danger.Weaker, "places of the player are not dangerous, and the army is stronger than the guards of the temple");
        await ClickOn(temple.Position, above: 28);
        Check(main.PlacePanel.Guards.Contains($"Your strength {main.World.StrengthOfAttack}, theirs ", StringComparison.Ordinal), $"the panel of a place compares both sides, not \"{main.PlacePanel.Guards}\"");

        // Only one squad marches.
        foreach (SquadCard card in main.Squads.Skip(1).ToArray())
        {
            await Click(card.GetGlobalRect().GetCenter());
        }

        Check(main.World.DangerAt(temple.Position) == Danger.Stronger, "a place is more dangerous for those who march without the others");
        Site[] neighbours =
        [
            Village("Neighbouring village", new GridPoint(3, 0), 1 - session.HumanPlayer),
            Village("Another village", new GridPoint(1, 3), session.HumanPlayer),
        ];
        Arrange(session, () =>
        {
            neighbours[0].Guards.AddRange(temple.Guards);
            state.Sites.AddRange(neighbours);
        });
        await LookAt(temple.Position);
        await Photograph("banners");
        (string Name, Rect2 Box)[] names = [.. main.World.Names];
        foreach (Site site in (Site[])[temple, .. neighbours])
        {
            Rect2 box = names.Single(name => name.Name == site.Name).Box;
            Check(!Array.Exists(names, other => other.Name != site.Name && other.Box.Intersects(box)), $"no other name covers that of {site.Name}");
            await Click(box.GetCenter());
            Check(main.Place?.Id == site.Id, $"a click on the name of {site.Name} means that place, wherever its banner had to go");
        }

        Site Village(string name, GridPoint aside, int owner) =>
            new() { Id = name, Place = "base:village", Name = name, Position = session.Truth.Map.Grid.Offset(temple.Position, aside), Owner = owner, Guards = [] };
    }

    /// <summary>
    /// What lies under the mouse lights up and says how strong it is, and a right-click is answered where it was made: with the
    /// path, how many turns it takes, and what happens at its end.
    /// </summary>
    private async Task AskTheMap()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        PlayerView view = session.View;
        Army army = session.HumanArmies.Single();
        Site temple = TempleOf(session);
        (int ours, int theirs) = (view.StrengthOf(army.Squads), view.StrengthOf(temple.Guards));
        await LookAt(temple.Position);
        await MoveMouse(main.World.ToScreen(temple.Position, above: 28), by: Vector2.One, held: 0);
        Check(main.World.Cursor == Input.CursorShape.Cross && main.World.HoverNote is null, "the mouse over a guarded place means a fight, and has to rest there for more");
        await WaitUntil(() => main.World.HoverNote is not null);
        Check(main.World.HoverNote is { } note && note.Title == $"Guards: strength {theirs}" && note.Detail == $"Your strength {ours}", $"the map compares both sides, not \"{main.World.HoverNote}\"");
        await Photograph("under-the-mouse");
        await ClickOn(temple.Position, above: 28, MouseButton.Right);
        Check(main.World.GoalNote is { Detail: "Right-click again to go" } attack && attack.Title == $"Attack: {ours} against {theirs}" && main.World.HoverNote is null,
            $"a right-click on a place says there what would happen, not \"{main.World.GoalNote}\"");

        GridPoint lake = view.Map.Grid.TilesWithin(army.Position, session.Content.Rules.Sight.Homeland).First(tile => !view.Map.TerrainAt(tile).IsPassable && view.IsExplored(tile) && view.SiteAt(tile) is null);
        await LookAt(lake);
        await MoveMouse(main.World.ToScreen(lake), by: Vector2.One, held: 0);
        Check(main.World.Cursor == Input.CursorShape.Forbidden, "the mouse shows where nobody can go");
        await ClickOn(lake, with: MouseButton.Right);
        Check(main.World.Plan is null && main.World.Refusal?.Title == "No way there", "an order that nobody can follow is answered where it was given");
        await Photograph("no-way");
        await WaitUntil(() => main.World.Refusal is null);

        // Far into land that nobody has seen, with the whole way on the screen.
        GridPoint afar = view.Map.Grid.TilesWithin(army.Position, 40 * Torus.StraightStep)
            .First(tile => !view.IsExplored(tile) && view.PlanTravel(army, tile) is { } way && view.StagesOf(way, army.Squads).Count == 3);
        await LookAt(afar);
        for (int turn = 0; turn < 10; turn++)
        {
            await Click(main.GetViewport().GetVisibleRect().GetCenter(), MouseButton.WheelDown);
        }

        await ClickOn(afar, with: MouseButton.Right);
        Check(main.World.GoalNote is { Title: "Takes 3 turns, or longer" }, $"a way into unknown land says how long it takes at least, not \"{main.World.GoalNote}\"");
        await LookAt(main.World.Plan!.Path.Steps[main.World.Plan.Path.Steps.Count / 2].Point);
        await Photograph("long-way");
        await ClickOn(afar, with: MouseButton.Right);
        Check(main.World.GoalNote is { Detail: "On its way" }, "once the army has set out, the plate at its goal says so");
    }

    /// <summary>The occupied temple that is closest to the capital of the player.</summary>
    private static Site TempleOf(GameSession session)
    {
        GridPoint home = session.HumanPlaces.First().Position;
        return session.Truth.State.Sites.Where(site => site.Owner == Player.Nobody && session.Truth.PlaceOf(site).Kind == PlaceKind.Temple)
            .MinBy(site => session.Truth.Map.Grid.Distance(site.Position, home))!;
    }
}
