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
        CampaignState state = session.Truth.State;
        Site capital = session.HumanPlaces.Single();
        Site temple = TempleOf(session);

        // A people that a pack brings can pay more for it than ours do, and then one guard less makes up for that.
        if (state.Players[session.HumanPlayer].Faction.LeadingRace != "base:human")
        {
            Arrange(session, () => temple.Guards.RemoveAt(temple.Guards.Count - 1));
        }

        main.StartSession(session);
        await NextFrames();
        await WaitUntil(() => main.HaveCaptainsAnswered);
        Check(main.World.DangerAt(capital.Position) == Danger.None && main.World.DangerAt(temple.Position) == Danger.Weaker, "places of the player are not dangerous, and the army takes the temple at little cost");
        await ClickOn(temple.Position, above: 28);
        Check(main.PlacePanel.Guards.Contains($"Your strength {main.World.StrengthOfAttack}, theirs ", StringComparison.Ordinal), $"the panel of a place compares both sides, not \"{main.PlacePanel.Guards}\"");

        // Only one squad marches.
        foreach (SquadCard card in main.Squads.Skip(1).ToArray())
        {
            await Click(card.GetGlobalRect().GetCenter());
        }

        await WaitUntil(() => main.HaveCaptainsAnswered);
        Check(main.World.DangerAt(temple.Position) is Danger.Even or Danger.Stronger, "a place is more dangerous for those who march without the others");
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
        CheckSignsAgree();
        (string Name, Rect2 Box)[] names = [.. main.World.Names];
        foreach (Site site in (Site[])[temple, .. neighbours])
        {
            Rect2 box = names.Single(name => name.Name == site.Name).Box;
            Check(!Array.Exists(names, other => other.Name != site.Name && other.Box.Intersects(box)), $"no other name covers that of {site.Name}");
            await Click(box.GetCenter());
            Check(main.Place?.Id == site.Id, $"a click on the name of {site.Name} means that place, wherever its banner had to go");
        }

        // An army right in front of the capital stands behind its name, and its flag goes out of the way.
        Army army = session.HumanArmies.Single();
        await LookAt(capital.Position);
        Rect2 ofCapital = BoxOf(capital);
        GridPoint front = session.Truth.Map.Grid.TilesWithin(capital.Position, 6 * Torus.DiagonalStep)
            .Where(tile => ofCapital.Grow(-4).HasPoint(main.World.ToScreen(tile, above: 40)) && session.Truth.Map.TerrainAt(tile).IsPassable && session.Truth.SiteAt(tile) is null)
            .MinBy(tile => Math.Abs(main.World.ToScreen(tile).X - ofCapital.GetCenter().X));
        Arrange(session, () => army.Position = front);
        await LookAt(capital.Position);
        await Photograph("army-behind-a-name");
        Check(main.World.Flags.Any() && !main.World.Flags.Any(flag => main.World.Names.Any(name => name.Box.Intersects(flag))), "no name covers the flag of an army");
        await Click(BoxOf(capital).GetCenter());
        Check(main.Place?.Id == capital.Id, "a click on a name in front of an army means the place");
        await ClickOnArmy(front);
        Check(main.World.Selected == army && main.Place is null, "a click on the army behind it means the army");

        Rect2 BoxOf(Site site) => main.World.Names.Single(name => name.Name == site.Name).Box;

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
        await MoveMouse(main.World.PlaceOnScreen(temple.Position, above: 28), by: Vector2.One, held: 0);
        Check(Pointer.Shape == Input.CursorShape.Cross && main.World.HoverNote is null, "the mouse over a guarded place means a fight, and has to rest there for more");
        await WaitUntil(() => main.World.HoverNote is not null);
        string guards = Themes.Of(session.Content, temple)!.Name;
        Check(main.World.HoverNote is { } note && note.Title == $"{guards}, {temple.Guards.Count} defenders: strength {theirs}" && note.Detail == $"Your strength {ours}", $"the map compares both sides, not \"{main.World.HoverNote}\"");
        await Photograph("under-the-mouse");
        Check(main.World.HoverNote!.Expected.StartsWith("Your captains expect: a victory, ", StringComparison.Ordinal), $"and says what the captains expect, not \"{main.World.HoverNote.Expected}\"");
        await ClickOn(temple.Position, above: 28, MouseButton.Right);
        Check(main.World.GoalNote is { Title: "A victory" } attack && attack.Expected.StartsWith("Your captains: ", StringComparison.Ordinal)
            && attack.Detail == $"Strength {ours} against {theirs}\nRight-click again to attack" && main.World.HoverNote is null,
            $"a right-click on a place says there what would happen, not \"{main.World.GoalNote}\"");

        // Whatever stands close by is larger than its tile, and so is its name, and a click there means the place. So somebody has
        // been at the lake before, and knows more of it than what lies behind the closest place.
        GridPoint home = army.Position;
        GridPoint shore = BlockedTiles().First();
        Arrange(session, () => army.Position = shore);
        Arrange(session, () => army.Position = home);
        GridPoint blocked = await LookAtOpen(BlockedTiles().OrderByDescending(tile => session.View.State.Sites.Min(site => session.View.Map.Grid.Distance(site.Position, tile))));
        await MoveMouse(main.World.ToScreen(blocked), by: Vector2.One, held: 0);
        Check(Pointer.Shape == Input.CursorShape.Forbidden, "the mouse shows where nobody can go");
        await ClickOn(blocked, with: MouseButton.Right);
        Check(main.World.Plan is null && main.World.Answer?.Title == "No way there", "an order that nobody can follow is answered where it was given");
        await Photograph("no-way");
        await WaitUntil(() => main.World.Answer is null);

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
        await StayOnTheWay(session, afar);
        await LoseSightOfTheMouse(session, temple);
        await AttackOneTurnLater();

        IEnumerable<GridPoint> BlockedTiles() => session.View.Map.Grid.TilesWithin(home, 2 * session.Content.Rules.Sight.Homeland)
            .Where(tile => !session.View.Map.TerrainAt(tile).IsPassable && session.View.IsExplored(tile));
    }

    /// <summary>An army marches on by itself, but only the player can begin a battle. So the map asks for that.</summary>
    private async Task AttackOneTurnLater()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        GridPoint temple = TempleOf(session).Position;
        Arrange(session, () => session.HumanArmies.Single().Squads.ForEach(squad => squad.Movement = 0));
        await ClickOn(temple, above: 28, MouseButton.Right);
        await ClickOn(temple, above: 28, MouseButton.Right);
        Check(main.World.GoalNote?.Detail.EndsWith("Next turn. On its way", StringComparison.Ordinal) == true, $"an army without movement sets out in the next turn, not \"{main.World.GoalNote}\"");
        await EndTurn();
        Check(main.World.GoalNote?.Detail.EndsWith("Right-click to attack", StringComparison.Ordinal) == true, $"then the battle waits for the player, not \"{main.World.GoalNote}\"");
        await ClickOn(temple, above: 28, MouseButton.Right);
        Check(session.View.State.Pending is not null, "one right-click is enough then");
    }

    /// <summary>An army that is told to stay on its way keeps its goal, but the map shows no way while nobody marches.</summary>
    private async Task StayOnTheWay(GameSession session, GridPoint goal)
    {
        Army army = session.HumanArmies.Single();
        GridPoint halfway = army.Position;
        await PickEveryCard();
        await EndTurn();
        Check(army.Position == halfway && main.World.Plan is null && main.Message.StartsWith("Turn 2.", StringComparison.Ordinal), $"a turn can begin while everybody is told to stay, not with \"{main.Message}\"");
        await PickEveryCard();
        Check(main.World.GoalNote is { Detail: "On its way" }, "whoever may march again still has the goal");

        async Task PickEveryCard()
        {
            foreach (SquadCard card in main.Squads.ToArray())
            {
                await Click(card.GetGlobalRect().GetCenter());
            }
        }
    }

    /// <summary>What the map says about the tile under the mouse stays true when the mouse rests or is gone.</summary>
    private async Task LoseSightOfTheMouse(GameSession session, Site temple)
    {
        await LookAt(temple.Position);
        await MoveMouse(main.World.PlaceOnScreen(temple.Position, above: 28), by: Vector2.One, held: 0);
        await WaitUntil(() => main.World.HoverNote is not null);
        Check(Pointer.Shape == Input.CursorShape.Cross, "whoever attacks the temple has to fight");
        Arrange(session, temple.Guards.Clear);
        main.World.QueueRedraw();
        await NextFrames();
        Check(Pointer.Shape == Input.CursorShape.PointingHand, "once the guards are gone, the mouse that still rests there does not promise a fight any more");
        main.World.Notification((int)Node.NotificationWMMouseExit);
        await NextFrames();
        Check(main.World.HoverNote is null && Pointer.Shape == Input.CursorShape.Arrow, "nothing lights up once the mouse has left the window");
    }

    /// <summary>An army is seen to walk, but nobody has to wait for that. The window with a battle opens once it has arrived.</summary>
    private async Task WatchAMarch()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        PlayerView view = session.View;
        Army army = session.HumanArmies.Single();
        GridPoint home = army.Position;
        GridPoint goal = view.Map.Grid.TilesWithin(home, session.Content.Rules.Sight.Homeland)
            .First(tile => view.PlanTravel(army, tile) is { Path.Steps.Count: 6, EndsInBattle: false } way && way.Path.TotalCost * 2 <= view.FullMovement(army.Squads) && way.Path.Steps.All(step => view.SiteAt(step.Point) is null));
        await ClickOn(goal, with: MouseButton.Right);
        await ClickOn(goal, with: MouseButton.Right);
        ulong start = Time.GetTicksMsec();
        Check(army.Position == goal && main.World.IsMarching && main.IsPlayersTurn, "an army is still seen to walk when it is already there, and the player can go on");
        await WaitUntil(() => !main.World.IsMarching);
        Check(Time.GetTicksMsec() - start > 500, $"a march can be followed with the eyes, and does not take {Time.GetTicksMsec() - start} ms");
        await SendTo(home);
        Check(army.Position == home && main.World.IsMarching, "it is seen to walk back");
        await Press(Key.W);
        Check(!main.World.IsMarching && main.Ways.ButtonPressed, "a key shows at once where the army is, and does what it always does");
        await Press(Key.W);

        CampaignState state = await AttackTheTemple();
        await Photograph("march", whileMoving: true);
        await WaitUntil(() => main.Dialog.Visible);
        Check(!main.World.IsMarching && !main.IsArriving && state.Pending is not null, "the battle is offered once the army has arrived");
        await SaveAndLoad();
        Check(main.Dialog.Visible && !main.World.IsMarching && !main.IsArriving, "after loading, the offer is there at once");

        state = await AttackTheTemple();
        await Press(Key.Space);
        Check(main.Dialog.Visible && !main.World.IsMarching && state is { Turn: 1, Pending: not null }, "a key ends the march, and only opens the window");

        await AttackTheTemple();
        await Press(Key.F5);
        Check(main.Dialog.Visible && main.Message == "Saved.", $"saving works while an army walks too, not \"{main.Message}\"");
        await HearOfItInTown();

        async Task<CampaignState> AttackTheTemple()
        {
            GameSession fresh = NewGame("Order");
            main.StartSession(fresh);
            GridPoint temple = TempleOf(fresh).Position;
            await ClickOn(temple, above: 28, MouseButton.Right);
            await ClickOn(temple, above: 28, MouseButton.Right);
            Check(fresh.Truth.State.Pending is not null, "the temple can be attacked on the first turn");
            Check(main.IsArriving && !main.Dialog.Visible && !main.IsPlayersTurn, "the player sees the army walk before a window covers the map");
            return fresh.Truth.State;
        }
    }

    /// <summary>
    /// Whoever sends an army to a place sees that it has come there, and what can be done. Where travellers stay, their window
    /// opens by itself. An army that comes to a place by itself at the end of a turn is in the list at the left.
    /// </summary>
    private async Task ArriveAtPlaces()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Site hamlet = campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Hamlet)
            .MinBy(site => campaign.Map.Grid.Distance(site.Position, capital.Position))!;
        Arrange(session, () =>
        {
            hamlet.Guards.Clear();
            army.Position = StepsFrom(campaign, hamlet.Position).First();
        });
        await LookAt(hamlet.Position);
        await ClickOn(hamlet.Position, with: MouseButton.Right);
        await ClickOn(hamlet.Position, with: MouseButton.Right);
        Check(main.World.Answer is null || !main.World.IsMarching, "nobody has arrived who is still on the way");
        await WaitUntil(() => !main.World.IsMarching && main.Dialog.Visible);
        await Choose("Keep");
        Check(hamlet.Owner == session.HumanPlayer && main.World.Answer is { } taken && taken.Title == $"{hamlet.Name} is yours" && taken.Detail.Length > 0,
            $"the map says that the hamlet belongs to the player now, not \"{main.World.Answer}\"");
        await Photograph("arrived-hamlet");

        // Away and back again, this time with wounded soldiers and to their capital.
        Arrange(session, () =>
        {
            army.Position = StepsFrom(campaign, capital.Position).First();
            army.Squads[^1].FigureHealth[0] /= 2;
        });
        await LookAt(capital.Position);
        await SendTo(capital.Position);
        await WaitUntil(() => !main.World.IsMarching);
        Check(main.World.Answer is { Title: "Your army has arrived" } home && home.Detail.Contains("build", StringComparison.Ordinal) && home.Detail.EndsWith("Your wounded heal faster here", StringComparison.Ordinal),
            $"the map says what there is to do at the capital, not \"{main.World.Answer}\"");
        await Photograph("arrived-home");
        await WaitUntil(() => main.World.Answer is null);

        Traveller merchant = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant && traveller.Artifact is not null);
        Arrange(session, () =>
        {
            army.Position = StepsFrom(campaign, capital.Position).First();
            (merchant.Host, merchant.Site, merchant.Goal, merchant.Position, merchant.Until) = (session.HumanPlayer, capital.Id, null, capital.Position, campaign.State.Turn + 3);
        });
        await SendTo(capital.Position);
        await WaitUntil(() => main.Dialog.Visible);
        Check(SaidInDialog($"Travellers: {capital.Name}"), $"whoever comes to a merchant sees what they sell, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph("arrived-merchant");
        await Choose("Back");

        // The way is longer than this turn allows, so the army comes home by itself.
        Arrange(session, () =>
        {
            army.Position = StepsFrom(campaign, capital.Position).First();
            foreach (Squad squad in army.Squads)
            {
                squad.Movement = 0;
            }
        });
        await SendTo(capital.Position);
        Check(!main.Dialog.Visible && army.Position != capital.Position, "nobody has arrived who cannot go any farther in this turn");
        while (army.Position != capital.Position)
        {
            await EndTurn();
        }

        Check(main.TurnList.Rows.Any(row => row.Text == $"Arrived at {capital.Name}: your lord's army."),
            $"the list tells who has arrived by themselves, not \"{string.Join(" | ", main.TurnList.Rows.Select(row => row.Text))}\"");
    }

    /// <summary>The list at the left says what is left to do. A click on a row goes there, and what is done leaves the list.</summary>
    private async Task FollowTheList()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        const string Move = "Move: your lord's army";
        string build = $"Build: {capital.Name}";
        Check(Has(Move) && Has(build) && Has("Free a temple: ") && Has("Win: "), $"the list names what a new player can do, not \"{Listed()}\"");
        Check(ButtonNamed("End turn (Space)").ThemeTypeVariation.IsEmpty, "nothing asks for the end of the turn while there is something left to do");
        await Photograph("to-do");
        (Rect2 screen, Rect2 end, Rect2 place) = (main.GetViewport().GetVisibleRect(), ButtonNamed("End turn (Space)").GetGlobalRect(), main.PlacePanel.GetGlobalRect());
        Check(screen.End.X - end.End.X < 30 && screen.End.Y - end.End.Y < 30, $"the end of the turn is in the corner at the bottom right, not at {end}");
        Check(main.PlacePanel.IsVisibleInTree() && place.Position.X < 30 && place.End.X < end.Position.X, $"and the place that is selected is at the left, not at {place}");

        await Pick(build);
        Check(!main.World.Visible && main.Place?.Id == capital.Id && !main.TurnList.Visible, "a click on what can be built enters the town");
        await Press(Key.Escape);
        Check(main.World.Visible && main.TurnList.Visible, "the list is back outside of the town");

        await LookAt(capital.Position);
        await Pick(Move);
        await WaitUntil(() => !main.World.IsMoving);
        Check(main.World.Selected?.Id == army.Id, "a click on an army that can move selects it");
        await Press(Key.S);
        Check(!Has(Move), "an army that stays where it is has nothing left to do");
        Arrange(session, () => GiveGold(session, 0));
        await Press(Key.S);
        await ClickOn(capital.Position);
        Check(!Has(build) && ButtonNamed("End turn (Space)").ThemeTypeVariation == Widgets.UsualButton, $"without gold and marches only the end of the turn is left, not \"{Listed()}\"");

        // News stays until the player puts it away.
        Arrange(session, () =>
        {
            capital.Followers = 40;
            GiveGold(session, 1000);
        });
        await Press(Key.Space);
        await WaitUntil(() => main.IsPlayersTurn);
        await ClickOn(capital.Position);
        foreach (TurnRow news in main.TurnList.Rows.Where(row => row.Kind == TurnRowKind.News).ToArray())
        {
            await Click(ButtonNamed(news.Text).GetGlobalRect().GetCenter(), MouseButton.Right);
            Check(!main.TurnList.Rows.Any(row => row.Text == news.Text), $"a right-click puts \"{news.Text}\" away");
        }

        bool Has(string start) => main.TurnList.Rows.Any(row => row.Text.StartsWith(start, StringComparison.Ordinal));

        string Listed() => string.Join(" | ", main.TurnList.Rows.Select(row => row.Text));
    }

    /// <summary>Beside large text there is only room for a button. It opens the list, and the wheel leads to every row of it.</summary>
    private async Task UnfoldTheList()
    {
        await NextFrames();
        await WaitUntil(() => main.HaveCaptainsAnswered);
        string title = $"To do: {main.TurnList.Rows.Count}";
        await Photograph("large-goal");
        Check(ButtonNamed(Victory().Text).IsVisibleInTree(), "how to win stays in sight while the list is folded away");
        await Choose(title);
        await NextFrames();
        Check(Find<Button>(main.TurnList).Count(row => main.TurnList.Rows.Any(own => own.Text == row.Text)) == main.TurnList.Rows.Count, "all that is left to do is in the list at once");
        await ScrollTo(ButtonNamed(main.TurnList.Rows[^1].Text));
        await Photograph("large-to-do");
        await Choose(title);
        Check(!Find<Button>(main.TurnList).Any(row => row.Text == main.TurnList.Rows[^1].Text), "a second click folds the list again");
    }

    /// <summary>Behind the picture of a town nobody is seen to walk, and the view does not go on. So nothing waits for that.</summary>
    private async Task HearOfItInTown()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Site capital = session.HumanPlaces.Single();
        await LookAt(capital);
        main.World.Follow(TempleOf(session).Position);
        await Click(ButtonNamed("Enter town").GetGlobalRect().GetCenter());
        Check(main.TownScreen.Town == capital, "the player enters the town while the view is still moving");
        Arrange(session, () => session.Truth.State.Events.Add(new MapEvent("test:fair", "The fair", 0, 0, new EventCause(), new EventEffect("There is dancing in the streets"))));
        await Choose("Mages' guild");
        await Choose("Mages' tower");
        Check(main.Dialog.Visible, "news in a town does not wait for a view that nobody sees");
    }

    /// <summary>What an order means and who travels there can both be read. The army comes from below, so that both stand above the tile.</summary>
    private async Task SendSomebodyToTravellers(GameSession session, GridPoint tile)
    {
        Army army = main.World.Selected!;
        GridPoint home = army.Position;
        GridPoint away = (await OpenTilesNear(session.Truth, tile)).First(open => session.Truth.Map.Grid.StepsBetween(open, tile) > 1 && main.World.ToScreen(open).Y > main.World.ToScreen(tile, above: -90).Y);
        Arrange(session, () => army.Position = away);
        await LookAt(tile);
        Vector2 sign = main.World.TravellerOnScreen(tile);
        await Click(sign, MouseButton.Right);
        await MoveMouse(sign, by: Vector2.One, held: 0);
        await Photograph("travellers-goal");
        Check(main.World.GoalNote is not null && main.World.Hint == "Mercenaries", "the map says what the order means, and who is there");

        // The words are 16 high.
        Rect2 words = new(sign.X - 30, sign.Y + WorldView.TravellerAbove - WorldView.WordsAbove - 16, 60, 16);
        Check(main.World.Plates is [{ } plate] && !plate.Intersects(words), $"the plate at {string.Join(", ", main.World.Plates)} does not cover the words at {words}");
        Arrange(session, () => army.Position = home);
        main.World.Plan = null;
    }

    /// <summary>Hamlets of every kind around the capital. The panel says where their raw goods go, and what is still missing there.</summary>
    private async Task OwnHamlets()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Site capital = session.HumanPlaces.Single();
        Check(main.TurnList.Rows.Any(row => row.Text.Contains("a hamlet", StringComparison.Ordinal)), "the list names hamlets");
        Site[] hamlets = [.. campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Hamlet).DistinctBy(site => site.Place)];
        Check(hamlets.Length == 5, $"the first map has hamlets of all kinds, not {hamlets.Length}");
        Arrange(session, () =>
        {
            capital.Buildings.Clear();
            foreach (Site hamlet in hamlets)
            {
                hamlet.Owner = session.HumanPlayer;
            }
        });
        foreach (Site hamlet in hamlets)
        {
            await LookAt(hamlet);
            Check(
                !ButtonsNamed("Enter town").Any() && !ButtonsNamed("Enter village").Any() && !ButtonsNamed("Followers").Any(),
                $"nobody lives in {hamlet.Name}, so nobody enters it like a town");
            await Photograph($"hamlet-{campaign.PlaceOf(hamlet).Id.Split(':')[^1]}");
        }

        Site mine = hamlets.Single(site => campaign.PlaceOf(site).Appearance == PlaceShape.Mine);
        await LookAt(mine);
        string sold = $"+{campaign.RawGoodsOf(mine, session.HumanPlayer).Sold} gold for raw ore. With buildings in {capital.Name}: 8 gold";
        Check(main.PlacePanel.Words.Contains(sold, StringComparison.Ordinal), $"the panel says what the ore brings and needs, not \"{main.PlacePanel.Words}\"");
        Check(main.PlacePanel.GoldSign == $"+{campaign.IncomeOf(mine)}", $"the raw ore counts at the top of the panel, not {main.PlacePanel.GoldSign}");
        Arrange(session, () => mine.Owner = Player.Nobody);
        await LookAt(mine.Position);
        await ClickOn(mine.Position);
        Check(main.PlacePanel.Words.Contains($"If it were yours: {sold}", StringComparison.Ordinal), $"the panel says what the player could make of the ore, not \"{main.PlacePanel.Words}\"");
        await Photograph("hamlet-of-others");
        Arrange(session, () => mine.Owner = session.HumanPlayer);
        int armaments = campaign.YieldsOf(session.HumanPlayer).Armaments;
        Arrange(session, () => capital.Buildings.Add("base:smithy"));
        Check(campaign.YieldsOf(session.HumanPlayer).Armaments > armaments, "a smithy makes armaments of the ore, even if nobody works there");
        Arrange(session, () => capital.Buildings.AddRange(["base:counting-house", "base:town-temple"]));
        await LookAt(mine);
        Check(main.PlacePanel.Words.Contains($"{capital.Name} makes 8 gold, 8 armaments, 8 crystal of its ore.", StringComparison.Ordinal), $"nothing is left to build for the ore, not \"{main.PlacePanel.Words}\"");
    }

    /// <summary>The occupied temple that is closest to the capital of the player.</summary>
    private static Site TempleOf(GameSession session)
    {
        GridPoint home = session.HumanPlaces.First().Position;
        return session.Truth.State.Sites.Where(site => site.Owner == Player.Nobody && session.Truth.PlaceOf(site).Kind == PlaceKind.Temple)
            .MinBy(site => session.Truth.Map.Grid.Distance(site.Position, home))!;
    }
}
