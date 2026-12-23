using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What the player sees of those who hold places that belong to nobody.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// Creatures whom nobody beats grow stronger. The panel of their place says so before it happens, no news tell that it did,
    /// and whoever cannot see the place reads that those who hold it should be stronger by now.
    /// </summary>
    private async Task SeeALairGrow()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        int days = session.Content.Rules.Wild.TurnsPerLevel;
        Army army = session.HumanArmies.Single();
        Site[] lairs = [.. campaign.State.Sites.Where(campaign.AreJoinedByOthers).OrderBy(site => campaign.Map.Grid.Distance(session.HumanStart, site.Position))];
        Site near = lairs[0];
        Site far = lairs.First(site => campaign.Map.Grid.Distance(near.Position, site.Position) > 2 * session.Content.Rules.Sight.Homeland);

        // The army has been at the other lair before, and now it stands close to this one.
        Arrange(session, () => (campaign.State.Turn, army.Position) = (days, TileBeside(far)));
        Arrange(session, () => army.Position = TileBeside(near));
        await ClickOn(near.Position);
        Check(main.PlacePanel.Words.Contains("Its guards grow stronger with time.", StringComparison.Ordinal), $"the panel of a lair says that its creatures grow stronger, not \"{main.PlacePanel.Words}\"");
        Check(main.PlacePanel.Guards.Contains($"Every {days} turns each squad here gains a level, and another one joins them.", StringComparison.Ordinal), $"and the explanation says how fast, not \"{main.PlacePanel.Guards}\"");
        await Photograph("lair-before");
        int squads = main.PlacePanel.Cards.Count();
        int strength = session.View.StrengthOf(near.Guards);
        await EndTurn();
        await ClickOn(near.Position);
        await Photograph("lair-grown");
        Check(main.PlacePanel.Cards.Count() == squads + 1 && main.PlacePanel.Guards.Contains($"Strength {session.View.StrengthOf(near.Guards)}.", StringComparison.Ordinal) && session.View.StrengthOf(near.Guards) > strength,
            $"after turn {days} more creatures live in the lair, not \"{main.PlacePanel.Guards}\"");
        Check(!main.Dialog.Visible && !main.TurnList.Rows.Any(row => row.Text.Contains(near.Name, StringComparison.Ordinal) && row.Kind == TurnRowKind.News), "nobody tells the player that it happened");

        // What the player knows of the other one is from before that.
        await ClickOn(far.Position);
        Check(session.View.StrengthOf(main.Place!.Guards) < campaign.StrengthOf(far.Guards)
            && main.PlacePanel.Words.Contains($"That is how it was on turn {days}. By now its guards are probably stronger.", StringComparison.Ordinal), $"a place out of sight stays as it was seen, and its panel warns of that, not \"{main.PlacePanel.Words}\"");
        await MoveMouse(main.World.ToScreen(far.Position), by: Vector2.One, held: 0);
        await WaitUntil(() => main.World.HoverNote is not null);
        await Photograph("lair-out-of-sight");
        Check(main.World.HoverNote!.Detail == $"Seen on turn {days}, probably stronger now", $"the plate at the mouse warns of it, too, not \"{main.World.HoverNote.Detail}\"");
        Check(main.World.Plates is [{ Size.X: < 400 }], $"and leaves room beside it: {string.Join(", ", main.World.Plates)}");

        // Even as many creatures as fit into a lair, and all that can be said about them, fit beside the largest text.
        Arrange(session, () => far.Guards.AddRange(Enumerable.Range(0, session.Content.Rules.ArmyMaximumSquads - far.Guards.Count)
            .Select(_ => Squad.Fresh(session.Content, campaign.State.TakeId(), far.Guards[0].Unit, level: 10)).ToArray()));
        campaign.State.Turn = 10 * days;
        session.RenewView();
        Window window = main.GetTree().Root;
        Settings.InterfaceScale = 2;
        window.EmitSignal(Viewport.SignalName.SizeChanged);

        // For larger text the screen counts fewer points, so where the mouse was is now a corner, which moves the map away.
        await MoveMouse(main.GetViewport().GetVisibleRect().GetCenter(), by: Vector2.One, held: 0);
        await ClickOn(far.Position);
        await Photograph("large-lair");
        Check(main.PlacePanel.Cards.Count() == session.Content.Rules.ArmyMaximumSquads && main.PlacePanel.Words.Contains("By now its guards are probably stronger.", StringComparison.Ordinal)
            && main.GetViewport().GetVisibleRect().Encloses(main.PlacePanel.GetGlobalRect()), $"a full lair shows with the largest text, too, not {main.PlacePanel.Cards.Count()} squads and \"{main.PlacePanel.Words}\" at {main.PlacePanel.GetGlobalRect()}");
        await MoveMouse(main.World.ToScreen(far.Position), by: Vector2.One, held: 0);
        await WaitUntil(() => main.World.HoverNote is not null);
        await Photograph("large-lair-out-of-sight");
        Check(main.World.Plates is [{ } large] && !main.World.Panels().Any(panel => panel.Intersects(large)),
            $"no panel hides a part of the plate at the mouse: it is at {string.Join(", ", main.World.Plates)}, and the panels are at {string.Join(", ", main.World.Panels())}");
        Check(main.World.ToScreen(far.Position).DistanceTo(main.GetViewport().GetVisibleRect().GetCenter()) < 50, $"the map stays where the player looks, with the lair in the middle, not at {main.World.ToScreen(far.Position)}");
        Settings.InterfaceScale = 1;
        window.EmitSignal(Viewport.SignalName.SizeChanged);
        await NextFrames();

        GridPoint TileBeside(Site site) => campaign.Map.Grid.TilesWithin(site.Position, 5 * Torus.StraightStep)
            .First(tile => campaign.Map.TerrainAt(tile).IsPassable && campaign.SiteAt(tile) is null && campaign.Map.Grid.Distance(tile, site.Position) > 3 * Torus.StraightStep);
    }
}
