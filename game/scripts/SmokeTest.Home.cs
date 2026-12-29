using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What the player sees of the people who defend a village, a town or a capital, before a battle and in it.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// The panel of a place, the note at the mouse and the window before a battle say how many defend it, and all of them come
    /// to the battle. A village that has just been taken is alone, and the player reads for how long.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task AttackThoseWhoDefendTheirHomes(string pictures)
    {
        foreach ((string name, PlaceKind kind, bool isOfTheRival, int squads) in ((string, PlaceKind, bool, int)[])[("village", PlaceKind.Village, true, 9), ("town", PlaceKind.Town, false, 14), ("capital", PlaceKind.Town, true, 20)])
        {
            GameSession session = NewGame("Order");
            main.StartSession(session);
            await WaitUntil(() => main.IsPlayersTurn);
            Campaign campaign = session.Truth;
            Army army = session.HumanArmies.Single();
            int rival = 1 - session.HumanPlayer;
            Site place = campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind == kind && site.Owner == (isOfTheRival && kind != PlaceKind.Village ? rival : Player.Nobody))
                .MinBy(site => campaign.Map.Grid.Distance(session.HumanStart, site.Position))!;
            Arrange(session, () =>
            {
                if (isOfTheRival)
                {
                    BelongTo(campaign, place, rival);
                }

                Resize(session, army.Squads, squads);
                army.Position = StepsFrom(campaign, place.Position).First();
            });
            if (session.View.ArmyAt(place.Position) is { } visitor)
            {
                Arrange(session, () => RivalOf(session).Position = StepsFrom(campaign, place.Position).Last());
                Check(session.View.ArmyAt(place.Position) is null, $"the army of {session.NameOf(visitor.Owner)} has left the {name}");
            }

            int defenders = place.Defenders().Count;
            int strength = session.View.StrengthOf(place.Defenders());
            Check(place.Home.Count > 0 && place.Home.Count == campaign.HomeOf(place).Count, $"the whole home defence of the {name} stands there");
            await ClickOn(place.Position);
            Check(main.Place?.Id == place.Id, $"a click on the {name} shows it");
            Check(main.PlacePanel.Defence == $"{defenders} defenders, strength {strength}", $"the panel of the {name} says how many defend it, not \"{main.PlacePanel.Defence}\"");
            Check(main.PlacePanel.Guards.StartsWith("Home defence: ", StringComparison.Ordinal) && main.PlacePanel.Cards.Count() == defenders, $"and who, not \"{main.PlacePanel.Guards}\"");
            await MoveMouse(main.World.PlaceOnScreen(place.Position, above: 28), by: Vector2.One, held: 0);
            await WaitUntil(() => main.World.HoverNote is not null);
            await WaitUntil(() => main.HaveCaptainsAnswered);
            string who = Themes.Of(session.Content, place) is { } theme ? $"{theme.Name}, " : string.Empty;
            Check(kind != PlaceKind.Town || isOfTheRival || who.Length > 0, "the people of a town that belongs to nobody have a name");
            Check(main.World.HoverNote!.Title == $"{who}{defenders} defenders: strength {strength}", $"the note at the mouse says the same, not \"{main.World.HoverNote.Title}\"");
            await Photograph($"{pictures}{name}-defended");
            Check(main.GetViewport().GetVisibleRect().Encloses(main.PlacePanel.GetGlobalRect()), $"all that the panel says of the {name} is on the screen");

            await ClickOnArmy(army.Position);
            await SendTo(place.Position);
            Check(campaign.State.Pending?.Target == place.Position && CardsInDialog() == squads + defenders, $"the window before the battle shows everybody, not {CardsInDialog()} squads");
            await Photograph($"{pictures}{name}-window");
            await Choose("Fight");
            BattleView view = main.CurrentBattle!;
            await Photograph($"{pictures}{name}-battle-begins");
            await Choose("Automatic");
            await RunUntil(view, () => view.Battle.IsOver || view.Battle.Tick >= 20 * Battle.TicksPerSecond);
            await Photograph($"{pictures}{name}-battle");
            await RunUntil(view, () => view.Battle.IsOver);
            await Photograph($"{pictures}{name}-battle-over");
            await Press(Key.Space);
            await WaitUntil(() => main.CurrentBattle is null);
            await Photograph($"{pictures}{name}-after");
            if (place.Owner == session.HumanPlayer && !session.IsOver)
            {
                int turn = campaign.State.Turn + session.Content.Rules.Garrisons.HomeNewOwner;
                Check(SaidInDialog($"Nobody defends it yet: home defence comes from turn {turn} on, one squad after the other."), $"whoever has taken the {name} reads that it is alone now, not \"{string.Join(" | ", WordsInDialog())}\"");
                await Choose("Continue");
                await ClickOn(place.Position);
                Check(main.PlacePanel.Defence == $"Home defence 0 of {campaign.HomeOf(place).Count}, guards 0 of {campaign.RoomAt(place)}", $"and its panel says so, too, not \"{main.PlacePanel.Defence}\"");
                await Photograph($"{pictures}{name}-taken");
            }
        }

        await ReadWhatDefendsTheCapital(pictures);
        await RememberWhoDefendsATown(pictures);
        await RememberAnArmyInATown(pictures);
    }

    /// <summary>A town of the player says how many defend it for free, and what guards add to that. All of it fits beside the largest text.</summary>
    private async Task ReadWhatDefendsTheCapital(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Site capital = session.HumanPlaces.Single();
        Arrange(session, () => FillTheRoom(session, capital));
        await LookAt(capital);
        string says = $"Home defence {capital.Home.Count}, guards {capital.Guards.Count} of {session.View.RoomAt(capital)}";
        Check(main.PlacePanel.Defence == says && main.PlacePanel.Cards.Count() == capital.Defenders().Count, $"the panel of the capital says \"{says}\", not \"{main.PlacePanel.Defence}\"");
        await RestMouseOn(main.PlacePanel.Cards.Last());
        await Photograph($"{pictures}own-capital-defended");
        await Choose("Enter town");
        await Open(TownPart.Guards);
        Check(Find<Label>(main.TownScreen.Strip).Any(text => text.Text.Contains($"Home defence: {EffectText.Rooms(capital.Home.Count)} for free.", StringComparison.Ordinal)), "the town says how many defend it for nothing");
        await Photograph($"{pictures}own-capital-guards");
        await Open(TownPart.Recruit);
        await Press(Key.Escape);
        Settings.InterfaceScale = 2;
        main.GetTree().Root.EmitSignal(Viewport.SignalName.SizeChanged);
        await LookAt(capital);
        await Photograph($"{pictures}own-capital-large");
        Check(main.GetViewport().GetVisibleRect().Encloses(main.PlacePanel.GetGlobalRect()), $"a whole garrison shows with the largest text, too, and not at {main.PlacePanel.GetGlobalRect()}");
        Check(main.TurnList.Visible, "a whole garrison leaves room for the list of what there is to do");
        Check(main.PlacePanel.Defence == $"{capital.Defenders().Count} defenders", $"large text leaves room for one number, not \"{main.PlacePanel.Defence}\"");
        Site temple = TempleOf(session);
        await ClickOn(temple.Position, above: 28);
        Check(main.Place?.Id == temple.Id && main.PlacePanel.Defence == $"strength {session.View.StrengthOf(temple.Defenders())}", $"and at a place of somebody else that is their strength, not \"{main.PlacePanel.Defence}\"");
        Settings.InterfaceScale = 1;
        main.GetTree().Root.EmitSignal(Viewport.SignalName.SizeChanged);
        await NextFrames();
    }

    /// <summary>Whoever leaves a town after a battle reads there later that some of those who fell have probably come back.</summary>
    private async Task RememberWhoDefendsATown(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Army army = session.HumanArmies.Single();
        GridPoint start = army.Position;
        Site town = campaign.State.Sites.Where(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Town).MinBy(site => campaign.Map.Grid.Distance(start, site.Position))!;
        Arrange(session, () =>
        {
            town.Home.RemoveRange(4, town.Home.Count - 4);
            army.Position = StepsFrom(campaign, town.Position).First();
        });
        Arrange(session, () => army.Position = start);
        string seen = $"That is how it was on turn {campaign.State.Turn}.";
        int turn = campaign.State.Turn;
        await ClickOn(town.Position);
        Check(main.PlacePanel.Words.Contains(seen, StringComparison.Ordinal) && !main.PlacePanel.Words.Contains("By now", StringComparison.Ordinal), $"the panel of a town that is out of sight says how old that is, not \"{main.PlacePanel.Words}\"");
        campaign.State.Turn += session.Content.Rules.Garrisons.HomeTurns;
        session.RenewView();
        await ClickOn(town.Position);
        Check(main.PlacePanel.Words.Contains($"{seen} By now its defenders are probably stronger.", StringComparison.Ordinal), $"and later that more of them have come back, not \"{main.PlacePanel.Words}\"");
        await MoveMouse(main.World.PlaceOnScreen(town.Position, above: 28), by: Vector2.One, held: 0);
        await WaitUntil(() => main.World.HoverNote is not null);
        Check(main.World.HoverNote!.Detail == $"Seen on turn {turn}, probably stronger now", $"the note at the mouse warns of it, too, not \"{main.World.HoverNote.Detail}\"");
        await Photograph($"{pictures}town-out-of-sight");
    }

    /// <summary>An army that stood in a town of a rival is probably still there, so whoever plans to go there reads of it. In sight it counts by itself.</summary>
    private async Task RememberAnArmyInATown(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Army army = session.HumanArmies.Single();
        Army theirs = campaign.State.Armies.First(other => other.Owner != army.Owner && other.Owner != Player.Nobody);
        (GridPoint start, GridPoint camp) = (army.Position, theirs.Position);
        Site town = campaign.State.Sites.Where(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Town).MinBy(site => campaign.Map.Grid.Distance(start, site.Position))!;
        Arrange(session, () =>
        {
            town.Owner = theirs.Owner;
            LeaveUndefended(town);
            theirs.Position = town.Position;
            army.Position = StepsFrom(campaign, town.Position).First();
        });
        string who = $"{theirs.Squads.Count} squads, strength {session.View.StrengthOf(theirs.Squads)}";
        int turn = campaign.State.Turn;
        Check(GuardText.ArmySeenAt(session.View, town.Position).Length == 0, "nobody has to remember an army that they see");
        Arrange(session, () => army.Position = start);
        Arrange(session, () => theirs.Position = camp);
        await ClickOn(town.Position);
        Check(main.PlacePanel.Words.Contains($"That is how it was on turn {turn}, with an army of {who}.", StringComparison.Ordinal), $"the panel of a town that is out of sight says who stood there, not \"{main.PlacePanel.Words}\"");
        await MoveMouse(main.World.PlaceOnScreen(town.Position, above: 28), by: Vector2.One, held: 0);
        await WaitUntil(() => main.World.HoverNote is not null);
        Check(main.World.HoverNote is { Title: "An army was here" } note && note.Detail == $"{who}\nSeen on turn {turn}", $"the note at the mouse does not say that nobody guards it, but \"{main.World.HoverNote}\"");
        await Photograph($"{pictures}army-out-of-sight");
        await ClickOn(army.Position);
        await Click(main.World.PlaceOnScreen(town.Position, above: 28), MouseButton.Right);
        Check(main.World.GoalNote?.Detail.Contains($"An army was there on turn {turn}:\n{who}\n", StringComparison.Ordinal) == true, $"and whoever wants to go there reads it, too, not \"{main.World.GoalNote}\"");
        await Photograph($"{pictures}way-to-an-army-out-of-sight");
    }

    /// <summary>Somebody has held this place for a long time, so its people defend it for them.</summary>
    private static void BelongTo(Campaign campaign, Site site, int owner)
    {
        (site.Owner, site.HomeBack) = (owner, null);
        site.Guards.Clear();
        site.Home.Clear();
        campaign.CallUpHomes();
    }

    /// <summary>Nobody is in the way of whoever comes to this place now.</summary>
    private static void LeaveUndefended(Site site)
    {
        site.Guards.Clear();
        site.Home.Clear();
    }

    /// <summary>Followers stand guard wherever the place has room for them.</summary>
    private static void FillTheRoom(GameSession session, Site site)
    {
        Campaign campaign = session.Truth;
        string guard = campaign.GuardsFrom(site)[0].Id;
        while (campaign.FreeRoomAt(site) > 0)
        {
            site.Guards.Add(Squad.Fresh(session.Content, campaign.State.TakeId(), guard, level: 1));
        }
    }
}
