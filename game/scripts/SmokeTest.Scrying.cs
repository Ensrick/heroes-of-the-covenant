using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>How a player looks at a spot far away through the magic of a town.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// The card says what the building does, the list tells once that a town is ready, and a button there and a click on the map do it. Too
    /// far away nothing happens, and a right-click or Esc calls it off.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task ScryForOthers(string pictures)
    {
        (GameSession session, _, Site capital) = await BeginWithGold(1000);
        Campaign campaign = session.Truth;
        GameContent content = session.Content;
        BuildingDef[] steps = [BuildingOf(session, "scrying-chamber"), BuildingOf(session, "scrying-chamber-2"), BuildingOf(session, "scrying-chamber-3")];
        string row = $"Scry: {capital.Name}";
        Arrange(session, () => capital.Buildings.AddRange(content.NeededFor(steps[0], capital.Buildings).SkipLast(1).Select(step => step.Id)));
        await LookAt(capital);
        Check(!ButtonsNamed("Scry").Any(), "there is no button where nobody can do it");
        await Choose("Enter town");
        await ShowGuildOf(steps[0]);
        foreach ((BuildingDef step, string often) in steps.Zip((string[])["Once every 3 turns", "Once every 2 turns", "Once every turn"]))
        {
            string written = string.Join(' ', CardOf(step).Written);
            Check(written.Contains($"Shows a spot up to {EffectText.Distance(content.Rules.Scrying.Reach)} away", StringComparison.Ordinal) && written.Contains(often, StringComparison.Ordinal),
                $"the card of '{step.Name}' says what it does and how often, not \"{written}\"");
            Check(CardOf(step).TooltipText.Contains("Whoever hides, like rogues and rangers, stays hidden", StringComparison.Ordinal), $"its explanation says who stays hidden, not \"{CardOf(step).TooltipText}\"");
        }

        await ScrollTo(CardOf(steps[0]));
        await RestMouseOn(CardOf(steps[0]));
        await Photograph($"{pictures}scrying-to-build");
        await Press(Key.Escape);
        await Press(Key.Escape);

        // It stands since this turn, among as many other services as a town can have, so there is the least room for its button.
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(campaign.BuildingsFor(capital).Where(building => building.WorksForSquads || building.Healing > 0).Select(building => building.Id).Except(capital.Buildings).ToArray());
            capital.Buildings.Add(steps[0].Id);
        });
        await EndTurn();
        await LookAt(capital);
        Check(RowOf(row) is not null, $"the list tells that the town is ready: {RowsInTheList()}");
        await Choose("Enter town");
        await Photograph($"{pictures}scrying-in-the-town");
        await Choose("Scry");
        Check(main.TownScreen.Town is null && main.World.ScriesFrom == capital, "the button in the town leads to the map, where the player chooses a spot");
        Check(main.Message.Contains("within the ring", StringComparison.Ordinal), $"the line at the top says how, not \"{main.Message}\"");
        await Photograph($"{pictures}scrying-choose");

        // Too far away is no answer, and the player can try again.
        Site[] others = [.. campaign.State.Sites.Where(site => site.Owner != session.HumanPlayer && session.View.SiteAt(site.Position) is null).OrderBy(site => campaign.Map.Grid.Distance(capital.Position, site.Position))];
        Site near = others.Last(site => campaign.CanScry(capital, site.Position));
        ulong before = campaign.State.Hash();
        await ClickOn(others[^1].Position);
        Check(!campaign.CanScry(capital, others[^1].Position) && campaign.State.Hash() == before && main.World.ScriesFrom == capital && Pointer.Shape == Input.CursorShape.Forbidden, "beyond the ring nothing happens");
        await Photograph($"{pictures}scrying-too-far");
        await Press(Key.Escape);
        Check(main.World.ScriesFrom is null && !main.Dialog.Visible && main.Message.Length == 0, "Esc calls it off and does nothing else");
        await LookAt(capital);
        await Choose("Scry");
        await ClickOn(near.Position, with: MouseButton.Right);
        Check(main.World.ScriesFrom is null && main.World.Plan is null && campaign.State.Hash() == before, "a right-click calls it off and sends nobody anywhere");

        // An army of the rival stands beside a place that the player has never seen.
        Army rival = RivalOf(session);
        Arrange(session, () => rival.Position = StepsFrom(campaign, near.Position).First(tile => campaign.ArmyAt(tile) is null));
        Check(session.View.SiteAt(near.Position) is null && session.View.ArmyAt(rival.Position) is null, "the player knows neither the place nor the army");
        await ShowAllOfTheList();
        await Photograph($"{pictures}scrying-in-the-list");
        await Choose(row);
        Check(main.World.ScriesFrom == capital, "the line in the list leads there as well");
        await LookAt(near.Position);
        await MoveMouse(main.World.ToScreen(near.Position), Vector2.One, held: 0);
        Check(Pointer.Shape == Input.CursorShape.Cross, "within the ring the mouse shows that a click means this spot");
        await Photograph($"{pictures}scrying-spot");
        await ClickOn(near.Position);
        PlayerView view = session.View;
        Check(view.IsInSight(near.Position) && view.SiteAt(near.Position) is not null && view.ArmyAt(rival.Position)?.Id == rival.Id, $"a click shows {near.Name} and the army there");
        Check(main.World.ScriesFrom is null && main.World.Pointed == near.Position && main.Message.StartsWith("You see this land until your turn ends: ", StringComparison.Ordinal), $"the line at the top says what is there, not \"{main.Message}\"");
        await Photograph($"{pictures}scrying-shows");
        await LookAt(capital);
        Check(ButtonNamed("Scry") is { Disabled: true } button && button.TooltipText == "This town can show you the next spot in 3 turns." && RowOf(row) is null, $"the town needs some time: \"{ButtonNamed("Scry").TooltipText}\"");
        await Photograph($"{pictures}scrying-waits");
        int seen = campaign.State.Turn;
        Arrange(session, () => rival.Position = StepsFrom(campaign, near.Position).First(tile => campaign.ArmyAt(tile) is null || campaign.ArmyAt(tile) == rival));
        await EndTurn();
        view = session.View;
        Check(!view.IsInSight(near.Position) && view.SiteAt(near.Position) is { } known && view.SeenOn(known) == seen, $"the next turn the player only remembers {near.Name} as it was on turn {seen}");
        Check(RowOf(row) is null, "nothing in the list speaks of it while the town is not ready");

        // With the largest step it is ready again at once, and the list says so only once.
        Arrange(session, () => capital.Buildings.AddRange([steps[1].Id, steps[2].Id]));
        await EndTurn();
        Check(RowOf(row) is not null, $"the list tells again that the town is ready: {RowsInTheList()}");
        await EndTurn();
        Check(RowOf(row) is null, "whoever has no use for it hears no more of it");
        await LookAt(capital);
        await Choose("Scry");
        await ZoomOut();
        await MoveMouse(main.World.ToScreen(near.Position), Vector2.One, held: 0);
        await Photograph($"{pictures}scrying-from-afar");
        await Press(Key.Escape);

        async Task ZoomOut()
        {
            for (int turn = 0; turn < 40; turn++)
            {
                await Click(main.World.ToScreen(capital.Position), MouseButton.WheelDown);
            }
        }
    }
}
