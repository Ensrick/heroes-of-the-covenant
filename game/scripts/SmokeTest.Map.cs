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
        Site temple = state.Sites.Where(site => site.Owner == Player.Nobody && session.Truth.PlaceOf(site).Kind == PlaceKind.Temple)
            .MinBy(site => session.Truth.Map.Grid.Distance(site.Position, capital.Position))!;
        Check(main.World.DangerOf(capital) == Danger.None && main.World.DangerOf(temple) == Danger.Weaker, "places of the player are not dangerous, and the army is stronger than the guards of the temple");
        await ClickOn(temple.Position, above: 28);
        Check(main.PlacePanel.Guards.Contains($"Your strength {main.World.StrengthOfAttack}, theirs ", StringComparison.Ordinal), $"the panel of a place compares both sides, not \"{main.PlacePanel.Guards}\"");

        // Only one squad marches.
        foreach (SquadCard card in main.Squads.Skip(1).ToArray())
        {
            await Click(card.GetGlobalRect().GetCenter());
        }

        Check(main.World.DangerOf(temple) == Danger.Stronger, "a place is more dangerous for those who march without the others");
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
}
