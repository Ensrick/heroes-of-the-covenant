using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>The way to the menu, and what windows and the lines around them say.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>Whoever does not know the key finds the menu with the mouse, wherever they are. The button is always in the same corner.</summary>
    private async Task FindTheMenu()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        CheckTheMenuButton("Menu (Esc)");
        await Choose("Menu (Esc)");
        Check(((string[])["Save (F5)", "Load (F9)", "Help and controls (F1)", "Options"]).All(entry => ButtonNamed(entry).IsVisibleInTree()), "the button leads to saving, help and options");
        await Choose("Back");

        await LookAt(session.HumanPlaces.Single());
        await Choose("Enter town");
        CheckTheMenuButton("Menu");
        await Choose("Menu");
        await Choose("Back");
        Check(main.TownScreen.Town is not null, "in a town the button opens the menu, and the town stays open behind it");
        await Press(Key.Escape);
        Check(main.TownScreen.Town is null && !main.Dialog.Visible, "Esc leaves the town, so the button does not promise the menu there");
        CheckTheMenuButton("Menu (Esc)");

        // In the open, because a rival who loses the only town they have is out of the game.
        Army rival = RivalOf(session);
        GridPoint field = (await OpenTilesNear(session.Truth, rival.Position)).First();
        Arrange(session, () => rival.Position = field);
        Meet(session, strong: session.HumanArmies.Single(), weak: rival);
        await SendToArmy(rival.Position);
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        await Press(Key.Space);
        CheckTheMenuButton("Menu (Esc)");
        await Choose("Menu (Esc)");
        Check(view.IsPaused && ButtonsNamed("Back to the battle").Any(), "a battle waits behind its menu");
        await Choose("Back to the battle");
        await Choose("Automatic");
        await Press(Key.Space);
        await WaitUntil(() => view.ResultStrength == 1);
        await Choose("Menu (Esc)");
        await NextFrames();
        Check(main.CurrentBattle is null && ButtonsNamed("Continue").Any(), $"after the last blow the button goes on to the result, like Esc, not to \"{string.Join(" | ", WordsInDialog())}\"");
        await Choose("Continue");

        // With the largest text the message has a line of its own, and the button stays in the first one.
        await WithTheLargestText(async () =>
        {
            GameSession large = NewGame("Order");
            main.StartSession(large);
            await NextFrames();
            CheckTheMenuButton("Menu (Esc)");
            Label message = Find<Label>(main).Single(label => label.IsVisibleInTree() && label.Text == main.Message);
            Check(message.GetLineCount() == 1, $"\"{message.Text}\" has a line of its own, as wide as the screen");
            await LookAt(large.HumanPlaces.Single());
            await Choose("Enter town");
            CheckTheMenuButton("Menu");
            await Press(Key.Escape);
        });
    }

    /// <summary>What the panel of an army and the line at the top say to somebody who has just clicked on it.</summary>
    private async Task ClickOnTheFirstArmy()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        await ClickOnArmy(session.HumanArmies.Single().Position);
        Check(main.Message == "Right-click a place to march there.", $"a click on an army says how it marches, not \"{main.Message}\"");
        ProgressBar movement = Find<ProgressBar>(main).Single(bar => bar.IsVisibleInTree());
        Check(movement.TooltipText.StartsWith("Movement: ", StringComparison.Ordinal) && ((StyleBoxFlat)movement.GetThemeStylebox("fill")).BgColor != SquadCard.ColorOf(health: 1),
            $"the bar beside the army is no bar of health, and says so: \"{movement.TooltipText}\"");
        await Photograph("army-chosen");
    }

    /// <summary>A realm can have more to do than a small window can say. All of it stands in the list at the left.</summary>
    private async Task EndATurnWithMuchToDo()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        (CampaignState state, bool asked) = (session.Truth.State, Settings.AsksBeforeEndTurn);
        Settings.AsksBeforeEndTurn = true;
        Arrange(session, () =>
        {
            GiveGold(session, 5000);
            foreach (Site village in state.Sites.Where(site => session.Truth.PlaceOf(site).Kind == PlaceKind.Village))
            {
                (village.Owner, village.Followers) = (session.HumanPlayer, 5);
            }
        });
        await ClickOnArmy(session.HumanArmies.Single().Position);

        // The mouse rests on a place. The map does not move for the menu, so only the window can end what is said there.
        await MoveMouse(main.World.PlaceOnScreen(TempleOf(session).Position, above: 28), by: Vector2.One, held: 0);
        await WaitUntil(() => main.World.HoverNote is not null);
        await Press(Key.Escape);
        Check(main.Dialog.Visible && main.World.HoverNote is null, "nothing is said about a place behind the menu, even if the mouse has not moved");
        await Press(Key.Escape);
        Check(!main.Dialog.Visible, "Esc closes the menu again");
        string[] open = [.. main.TurnList.Rows.Where(row => row.Kind == TurnRowKind.Order).Select(row => row.Text)];
        await Press(Key.Space);
        string expected = string.Join('\n', ["Still open this turn:", .. open[..4], $"and {open.Length - 4} more"]);
        Check(open.Length > 5 && WordsInDialog().Contains(expected), $"the window says \"{expected}\", not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph("end-turn-with-much-to-do");
        CheckItCoversNothing();
        await Press(Key.Escape);
        await WithTheLargestText(async () =>
        {
            // The path on show ends below the window, and what the map says about it would lie half below it.
            await ClickOn(TempleOf(session).Position, above: 28, MouseButton.Right);
            Check(main.World.GoalNote is not null && main.World.Plates.Count > 0, "a path to the temple shows, with a plate at its end");
            await Press(Key.Space);
            await Photograph("large-end-turn");
            CheckItCoversNothing();
            CheckIsInSight(session.HumanArmies.Single().Position, "the army that can still move");
            Check(Find<Button>(main.Dialog.Panel).All(button => main.GetViewport().GetVisibleRect().Encloses(button.GetGlobalRect())), "all answers are on the screen with large text too");
            await Press(Key.Escape);
        });
        Settings.AsksBeforeEndTurn = asked;
    }

    /// <summary>Without a lord and without a champion, the list leads to the next one: now, or once there is gold for it.</summary>
    private async Task LookForAChampion(GameSession session)
    {
        Player player = session.Truth.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        int gold = player.Gold;
        GiveGold(session, 1000);
        session.RenewView();
        await LookAt(capital);
        Check(Row() is { Kind: TurnRowKind.Order, Detail: "You have no lord" } && main.TurnList.Rows.First(row => row.Kind == TurnRowKind.Order) == Row(), "the first thing to do is to recruit a champion");
        await Pick(Row().Text);
        string shown = PanelOfRecruit?.Sheet!.Title ?? "nobody";
        Check(WordsInDialog().Contains($"Recruit: {capital.Name}") && ButtonNamed(TitleOf("base:warrior")) is ChoiceButton { State: ChoiceState.Now }, "a click shows the champions who can join");
        Check(session.Truth.RecruitableTroops(capital).Any(unit => unit.Role == UnitRole.Champion && TitleOf(unit, capital) == shown) && ButtonNamed(shown) is ChoiceButton { IsLit: true }, $"and all about one of them, not about '{shown}'");
        await Press(Key.Escape);
        GiveGold(session, 0);
        session.RenewView();
        await LookAt(capital);
        Check(Row().Kind == TurnRowKind.Goal && !main.TurnList.Rows.Any(row => row.Kind == TurnRowKind.Order), "without gold for one it is a goal, and nothing is left to do in this turn");
        GiveGold(session, gold);
        session.RenewView();
        await LookAt(capital);

        TurnRow Row() => main.TurnList.Rows.Single(row => row.Text == "Recruit a champion");
    }

    /// <summary>The heading of the window before a battle says who attacks and where, and the panel at the lower left is about the same place.</summary>
    private void CheckWhereItIs(string title, Site? place)
    {
        string[] words = [.. WordsInDialog()];
        Check(words[0] == title && main.Place?.Id == place?.Id, $"the window says \"{title}\", and the panel is about it, not \"{words[0]}\" and {main.Place?.Name}");
        int sides = Array.FindIndex(words, text => text.StartsWith("Your side: ", StringComparison.Ordinal));
        CheckItCoversNothing();
        Check(sides >= 0 && sides < Array.FindIndex(words, text => text.StartsWith("Automatic: the computer leads", StringComparison.Ordinal)), "it says who fights before it explains the answers");
    }

    /// <summary>A ring on the map marks the place of which a text has just told, until the player shows that they have found it.</summary>
    private async Task FindWhatTheTextSpokeOf(Site place)
    {
        Check(main.World.Pointed == place.Position, $"a ring marks {place.Name}, not {main.World.Pointed}");
        await Photograph("pointed-place");
        await ClickOn(main.World.Selected!.Position);
        Check(main.World.Pointed == place.Position, "it stays while the player looks at something else");
        await ClickOn(place.Position, above: 28, MouseButton.Right);
        Check(main.World.Plan?.Path.Destination == place.Position && main.World.Pointed is null, "it goes away once the player has found the place");
        main.World.Plan = null;
    }

    /// <summary>A window about a battle or an army has its part of the screen for itself. Only the panel of the place and the top line show beside it.</summary>
    /// <param name="leavesTheLine">Whether it is small enough for the line at the top to show too, whatever the size of the text.</param>
    private void CheckItCoversNothing(bool leavesTheLine = false)
    {
        Rect2 window = main.Dialog.Panel.GetGlobalRect();
        Rect2[] others = [.. main.Panels.Where(panel => panel != main.Dialog.Panel).Select(panel => panel.GetGlobalRect())];

        // The line at the top is the first of them. Only a window that needs the whole height covers it.
        Rect2 line = others[0];
        bool needsItAll = !leavesTheLine && window.Size.Y > main.GetViewport().GetVisibleRect().Size.Y - line.Size.Y;
        Check(others.Length == (main.Place is null ? 1 : 2) && !main.Overview.Visible && !others.Any(other => window.Intersects(other) && !(needsItAll && other == line)),
            $"the window at {window} covers none of the panels at {string.Join(", ", others)}, and only those that can be read show");
        Check(!main.World.Plates.Any(plate => plate.Intersects(window)), $"and none of the plates on the map at {string.Join(", ", main.World.Plates)}");
    }

    /// <summary>Nobody has to scroll to know what they are asked.</summary>
    private void CheckAllOfItShows()
    {
        ScrollContainer body = Find<ScrollContainer>(main.Dialog.Panel).Single();
        Check(body.GetChild<Control>(0).Size.Y <= body.Size.Y + 1, $"all {body.GetChild<Control>(0).Size.Y} of the window show, not only {body.Size.Y}");
    }

    /// <summary>All lines of a row in the list at the left can be read to their ends. What matters most is often at the end.</summary>
    private async Task CheckNewsInTheList(string text, string detail)
    {
        Check(main.TurnList.Rows.Any(row => row.Text == text), $"the list has a line \"{text}\", not only \"{string.Join(" | ", main.TurnList.Rows.Select(row => row.Text))}\", and the top line says \"{main.Message}\"");

        // The list is made anew when the captains answer, and nobody can click a line that is gone.
        await WaitUntil(() => main.HaveCaptainsAnswered);
        await NextFrames();

        // With the largest text the list can be folded away, unless it was opened before. With a lot of news the last line can stand for
        // the rest of it.
        foreach (string way in (string[])["To do: ", "and "])
        {
            if (!Find<Button>(main.TurnList).Any(button => button.Text == text)
                && Find<Button>(main.TurnList).SingleOrDefault(button => button.Text.StartsWith(way, StringComparison.Ordinal)) is { ButtonPressed: false } more)
            {
                await ScrollTo(more);
                await Click(more.GetGlobalRect().GetCenter());
            }
        }

        string[] shown = [.. Find<Button>(main.TurnList).Select(button => button.Text)];
        Check(shown.Contains(text), $"the player can read the line \"{text}\" in the list, not only \"{string.Join(" | ", shown)}\", below the message \"{main.Message}\"");
        Button row = Find<Button>(main.TurnList).Single(button => button.Text == text);
        Label below = Find<Label>(row).Single();
        float room = row.Size.X - row.GetThemeStylebox("normal").GetMinimumSize().X;
        Check(below.Text == detail && WidthOf(row, text) <= room && detail.Split('\n').All(line => WidthOf(below, line) <= below.Size.X), $"the list says \"{text}: {detail}\", and nothing is cut off, not \"{row.Text}: {below.Text}\"");
    }

    /// <summary>What the game has to say shows at once, also beside an open window that has the rest of the screen for itself.</summary>
    private void CheckTheMessageShows(string text) =>
        Check(main.Message == text && Find<Label>(main).Any(label => label.IsVisibleInTree() && label.Text == text), $"the line at the top says \"{text}\", not \"{main.Message}\" where nobody sees it");

    private void CheckTheMenuButton(string text)
    {
        Rect2 screen = main.GetViewport().GetVisibleRect();
        Rect2 button = ButtonNamed(text).GetGlobalRect();
        Check(screen.End.X - button.End.X < 20 && button.End.Y < 40, $"\"{text}\" is at the upper right of {screen}, not at {button}");
    }

    /// <summary>Does something with as much text as a window of this size can have, which leaves the least room for everything.</summary>
    private async Task WithTheLargestText(Func<Task> look)
    {
        Window window = main.GetTree().Root;
        double before = Settings.InterfaceScale;
        await Scale(2.5);
        await look();
        await Scale(before);

        async Task Scale(double by)
        {
            Settings.InterfaceScale = by;
            window.EmitSignal(Viewport.SignalName.SizeChanged);
            await NextFrames();

            // The last click can lie at the edge of a screen that has fewer points now, and there the mouse moves the map.
            await MoveMouse(main.GetViewport().GetVisibleRect().GetCenter(), by: Vector2.One, held: 0);
        }
    }
}
