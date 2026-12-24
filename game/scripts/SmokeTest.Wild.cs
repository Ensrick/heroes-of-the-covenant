using System.Collections.Frozen;
using Covenant.Content;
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
        Arrange(session, () => (campaign.State.Turn, army.Position) = (days, TileBeside(campaign, far)));
        Arrange(session, () => army.Position = TileBeside(campaign, near));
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
        Arrange(session, () => far.Guards.AddRange(Enumerable.Range(0, session.Content.Rules.Opponent.FullArmy - far.Guards.Count)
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
        Check(main.PlacePanel.Cards.Count() == session.Content.Rules.Opponent.FullArmy && main.PlacePanel.Words.Contains("By now its guards are probably stronger.", StringComparison.Ordinal)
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
    }

    /// <summary>
    /// In some lairs of a pack there is only room for one squad. The explanation of such a lair does not say that others join them, and
    /// nobody does. Whoever makes a map reads it before they put the lair there. The open set has none, so here all lairs are like that in which others would join.
    /// </summary>
    private async Task SeeALairWithRoomForOne()
    {
        GameContent usual = GameSession.LoadContent();
        GameContent content = usual with
        {
            Places = usual.Places.Values.Select(place => place is { Kind: PlaceKind.Lair, Tier: > 1 } ? place with { Most = 1, Guards = [place.Guards[0]], OtherGuards = null } : place)
                .ToFrozenDictionary(place => place.Id),
        };
        MapFile map = GameSession.LoadMaps(content)[0];
        GameSession session = GameSession.OnMap(content, map, map.Starts.ToList().FindIndex(start => start.Faction.Name == "Order"), seed: 1, content.Rules.Difficulties.First(difficulty => difficulty.IsFair));
        main.StartSession(session);
        Campaign campaign = session.Truth;
        int days = session.Content.Rules.Wild.TurnsPerLevel;
        Site lair = campaign.State.Sites.Where(site => campaign.PlaceOf(site).Most == 1 && site.Guards.Count > 0).MinBy(site => campaign.Map.Grid.Distance(session.HumanStart, site.Position))!;
        Arrange(session, () =>
        {
            lair.Guards.RemoveRange(1, lair.Guards.Count - 1);
            (campaign.State.Turn, session.HumanArmies.Single().Position) = (days, TileBeside(campaign, lair));
        });
        int level = lair.Guards[0].Level;
        await ClickOn(lair.Position);
        Check(main.PlacePanel.Guards.Contains($"Every {days} turns each squad here gains a level.", StringComparison.Ordinal) && !main.PlacePanel.Guards.Contains("join", StringComparison.Ordinal),
            $"the explanation of a lair with room for one says that they grow and not that others join them, not \"{main.PlacePanel.Guards}\"");
        await RestMouseOn(Find<HBoxContainer>(main.PlacePanel).OfType<SignLabel>().Single(sign => sign.TooltipText == main.PlacePanel.Guards));
        await Photograph("lair-for-one");
        await MoveMouse(main.GetViewport().GetVisibleRect().GetCenter(), by: Vector2.One, held: 0);
        await EndTurn();
        await ClickOn(lair.Position);
        Check(main.PlacePanel.Cards.Count() == 1 && lair.Guards.Single().Level == level + 1 && main.PlacePanel.Guards.Contains($"Strength {campaign.StrengthOf(lair.Guards)}.", StringComparison.Ordinal),
            $"after turn {days} they are stronger, and still alone, not \"{main.PlacePanel.Guards}\"");

        const string Alone = "Room for 1 squad of creatures, so nobody joins them and no bands set out";
        PlaceDef kind = campaign.PlaceOf(lair);
        Check(EffectText.Describe(content, kind).Split('\n').Contains(Alone), $"the editor says that they are alone, not \"{EffectText.Describe(content, kind)}\"");
        int usually = content.Rules.Wild.SquadsPerTier * (kind.Tier - 1);
        Check(EffectText.Describe(content, kind with { Most = 3 }).Contains("\nRoom for 3 squads of creatures at most", StringComparison.Ordinal)
            && EffectText.Describe(content, kind with { Most = MapFile.MostGuards }).Contains($"\nRoom for {usually} squads of creatures at most", StringComparison.Ordinal)
            && !EffectText.Describe(content, kind with { Most = null }).Contains("Room for", StringComparison.Ordinal), "and of others how many come together there, if there is a limit");
    }

    /// <summary>Somewhere from where an army sees the place, but not right next to it.</summary>
    private static GridPoint TileBeside(Campaign campaign, Site site) => campaign.Map.Grid.TilesWithin(site.Position, 5 * Torus.StraightStep)
        .First(tile => campaign.Map.TerrainAt(tile).IsPassable && campaign.SiteAt(tile) is null && campaign.Map.Grid.Distance(tile, site.Position) > 3 * Torus.StraightStep);
}
