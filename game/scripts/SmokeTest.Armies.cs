using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Armies have no largest size, and the player says in which order the squads stand.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>Where the mouse holds a card.</summary>
    private Vector2 _held;

    /// <summary>Everything that shows an army works with one squad and with a hundred, and hides no more of the map for them.</summary>
    /// <param name="size">Put before the names of the pictures.</param>
    private async Task LeadLargeArmies(string size)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Army army = session.HumanArmies.Single();
        await ClickOnArmy(army.Position);
        Dictionary<int, float> heights = [];
        foreach (int squads in (int[])[1, 12, 30, 100])
        {
            Arrange(session, () => Resize(session, army.Squads, squads));
            await ClickOnArmy(army.Position);
            Check(main.Squads.Count() == squads && main.Squads.All(card => card.Size.Y >= 72 && card.Size.X >= 50), $"each of {squads} squads has a card of the usual size");
            heights[squads] = main.ArmyCards.GetGlobalRect().Size.Y;
            float right = main.ArmyCards.GetGlobalRect().End.X;
            Check(main.Squads.All(card => card.GetGlobalRect().End.X <= right), $"no card of {squads} stands beside the list");
            await Photograph($"{size}army-of-{squads}");
            await MeasureAClick(squads);
            if (squads == 1)
            {
                await LeaveTheOnlySquad();
            }
        }

        Check(heights[30] <= heights[12] && heights[100] <= heights[12], $"a hundred squads take no more of the screen than twelve, {heights[100]} and {heights[12]}");
        await ScrollTo(main.Squads.Last());
        await RestMouseOn(main.Squads.Last());
        Check(main.Squads.Last().TooltipText.Contains("Number 100 in the order", StringComparison.Ordinal), "the explanation of a squad says where it stands");

        Arrange(session, () => Resize(session, army.Squads, 30));
        await ClickOnArmy(army.Position);
        await DragSquads(session, size);
        await ArrangeByClicks(session);
        await LeaveManyBehind(session);
        await FightWithMany(size, squads: 30);

        // Once is enough, because it takes long without a graphics card, and larger text changes nothing about longer lists.
        if (size.Length == 0)
        {
            await FightWithMany(size, squads: 100);
        }
    }

    /// <summary>A card that is dragged takes the place of the one on which it is dropped, and the others make room at once.</summary>
    private async Task DragSquads(GameSession session, string size)
    {
        Army army = session.HumanArmies.Single();
        int[] before = Order();
        await ScrollTo(main.Squads.First());
        await Hold(CardOf(1));
        await DragTo(CardOf(8));
        Check(Order().SequenceEqual(before) && main.ArmyCards.IsArranging, $"as long as somebody holds the card, nothing has changed yet, {string.Join(", ", Order())}");

        // Right above its place nobody would see in the picture that it hangs on the mouse.
        await DragTo(CardOf(8) - new Vector2(20, 18));
        await Photograph($"{size}drag-a-squad");
        await DragTo(CardOf(8));
        await LetGo(CardOf(8));
        int[] moved = [before[0], .. before[2..9], before[1], .. before[9..]];
        Check(Order().SequenceEqual(moved) && !main.ArmyCards.IsArranging, $"the second squad is the ninth now, {string.Join(", ", Order())}");

        // Dropped on its own place again, it has only been in the way for a moment.
        await Hold(CardOf(2));
        await DragTo(CardOf(4));
        await DragTo(CardOf(2));
        await LetGo(CardOf(2));
        Check(Order().SequenceEqual(moved) && !main.ArmyCards.IsArranging, "a card that is dropped where it was changes nothing");
        Check(main.Squads.All(card => card.ButtonPressed), "whoever is dragged does not stay behind");

        // A drop on the map means nothing.
        await Hold(CardOf(0));
        await DragTo(CardOf(3));
        Vector2 map = main.GetViewport().GetVisibleRect().Size * new Vector2(0.75f, 0.4f);
        await DragTo(map);
        await LetGo(map);
        Check(Order().SequenceEqual(moved) && !main.ArmyCards.IsArranging, "whoever is dropped on the map stays where they were");

        // At the lower edge the list moves on by itself.
        Rect2 list = main.ArmyCards.GetGlobalRect();
        await Hold(CardOf(0));
        await DragTo(new Vector2(list.GetCenter().X, list.End.Y - 5));
        await WaitUntil(() => main.ArmyCards.ScrollVertical + list.Size.Y >= main.ArmyCards.GetVScrollBar().MaxValue - 1);
        await LetGo(CardOf(29));
        Check(Order()[^1] == moved[0] && session.Truth.State.Players[session.HumanPlayer].Lord == moved[0], "the lord can be dragged to the end of a long list");
        await SaveAndLoad();
        await ClickOnArmy(main.Session!.HumanArmies.Single().Position);
        Check(main.Session!.HumanArmies.Single().Squads[^1].Id == moved[0], "the order is part of a saved game");

        int[] Order() => [.. army.Squads.Select(squad => squad.Id)];
    }

    /// <summary>Whoever cannot drag takes a card with a right-click, and clicks on the place where it should stand.</summary>
    private async Task ArrangeByClicks(GameSession session)
    {
        session = main.Session ?? session;
        Army army = session.HumanArmies.Single();
        await ScrollTo(main.Squads.First());
        int[] before = [.. army.Squads.Select(squad => squad.Id)];
        await Click(CardOf(4), MouseButton.Right);
        Check(main.ArmyCards.IsArranging && main.Message.Contains("click on the place", StringComparison.Ordinal), $"after a right-click the game says what to do, not \"{main.Message}\"");
        await Press(Key.Escape);
        Check(!main.ArmyCards.IsArranging && !main.Dialog.Visible, "Esc puts the squad back, and opens nothing");
        await Click(CardOf(4), MouseButton.Right);
        await MoveMouse(CardOf(2), by: Vector2.One, held: 0);
        await Click(CardOf(2));
        int[] after = [.. army.Squads.Select(squad => squad.Id)];
        Check(after.SequenceEqual([.. before[..2], before[4], .. before[2..4], .. before[5..]]), "the squad stands where the player has clicked");
        Check(main.Squads.All(card => card.ButtonPressed), "that click leaves nobody behind");
        await TakeUpAndDoSomethingElse(army);
        await ArrangeWithAPathOnShow(session, army);
    }

    /// <summary>With a card in the hand, somebody presses a key that opens a window, and somebody else drags it from another place.</summary>
    private async Task TakeUpAndDoSomethingElse(Army army)
    {
        int[] before = [.. army.Squads.Select(squad => squad.Id)];
        await Click(CardOf(4), MouseButton.Right);
        await Press(Key.F1);
        Check(main.Dialog.Visible && !main.ArmyCards.IsArranging, "a key puts the squad back and does what it always does");
        await Press(Key.Escape);
        Check(!main.Dialog.Visible && !main.Message.Contains("click on the place", StringComparison.Ordinal), $"one Esc closes the window, and nobody is told any more to put down a squad, not \"{main.Message}\"");

        // The others have made room for it, so another squad belongs where the mouse takes hold of it.
        await Click(CardOf(4), MouseButton.Right);
        await MoveMouse(CardOf(2), by: Vector2.One, held: 0);
        await Hold(CardOf(2));
        await DragTo(CardOf(7));
        await LetGo(CardOf(7));
        Check(army.Squads.Select(squad => squad.Id).SequenceEqual([.. before[..4], .. before[5..8], before[4], .. before[8..]]), "whoever has been taken up is the one who is dragged");
        Check(!main.ArmyCards.IsArranging && !main.Message.Contains("click on the place", StringComparison.Ordinal), $"nobody is told any more to put down a squad, not \"{main.Message}\"");
    }

    /// <summary>What the game has said about the way of the army still holds, whoever stands first.</summary>
    private async Task ArrangeWithAPathOnShow(GameSession session, Army army)
    {
        GridPoint guarded = session.View.State.Sites.Where(site => site.Owner == Player.Nobody && session.View.DefendersAt(site.Position).Count > 0)
            .MinBy(site => session.View.Map.Grid.Distance(army.Position, site.Position))!.Position;
        await ClickOn(guarded, above: 28, MouseButton.Right);
        string words = main.Message;
        Check(words.Contains("Your strength", StringComparison.Ordinal) && main.World.Plan?.Path.Destination == guarded, $"a right-click shows the way to a place with guards, not \"{words}\"");
        await WaitUntil(() => main.HaveCaptainsAnswered);
        int second = army.Squads[1].Id;
        foreach (int place in (int[])[1, 0])
        {
            await Click(CardOf(1), MouseButton.Right);
            Check(main.Message != words, "a squad is on its way");
            await MoveMouse(CardOf(place), by: Vector2.One, held: 0);
            await Click(CardOf(place));
            Check(army.Squads[place].Id == second && main.Message == words && main.World.Plan?.Path.Destination == guarded, $"the way is still on show with its words, not \"{main.Message}\"");
            Check(main.World.ForecastAt(guarded) is not null, "what the captains have said holds until they have thought again");
        }

        await WaitUntil(() => main.HaveCaptainsAnswered);
    }

    /// <summary>There is no order without a second squad, so nobody can take up the only one.</summary>
    private async Task LeaveTheOnlySquad()
    {
        await Click(CardOf(0), MouseButton.Right);
        Check(!main.ArmyCards.IsArranging, "the only squad has no other place");
        Vector2 card = CardOf(0);
        await Hold(card);
        await DragTo(card + new Vector2(20, 0));
        Check(!main.ArmyCards.IsArranging, "nobody drags the only squad");
        await LetGo(card);
        Check(main.Squads.Single().ButtonPressed, "the only squad marches");
    }

    /// <summary>With Shift, a click leaves everybody behind up to the last squad that was clicked.</summary>
    private async Task LeaveManyBehind(GameSession session)
    {
        session = main.Session ?? session;
        await Click(CardOf(1));
        Vector2 last = CardOf(9);
        foreach (bool isDown in (bool[])[true, false])
        {
            main.GetTree().Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = isDown, ShiftPressed = true, Position = last, GlobalPosition = last }, inLocalCoords: true);
        }

        await NextFrames();
        Check(main.Squads.Index().All(card => card.Item.ButtonPressed == (card.Index is < 1 or > 9)), "nine squads stay behind after two clicks");
        await Click(CardOf(1));
        Check(main.Squads.Count(card => card.ButtonPressed) == session.HumanArmies.Single().Squads.Count - 8, "a click without Shift means one squad");
    }

    /// <summary>The windows before and after a battle and the battle itself, with so many squads on both sides.</summary>
    private async Task FightWithMany(string size, int squads)
    {
        string name = $"{size}{squads}-a-side";
        await AttackAnArmy(new GridPoint(1, -1), squads);
        SquadCard[] cards = CardsIn(main.Dialog);
        Check(cards.Length == 2 * squads && cards.All(card => card.Size.Y >= 72), $"the window before the battle shows both sides, {cards.Length} squads");
        await Photograph($"{name}-before");
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        await NextFrames();
        foreach (BattleCards side in (BattleCards[])[main.Cards.Ours, main.Cards.Theirs])
        {
            Check(side.Cards.All(card => card.Box.Size.Y >= 48 && main.GetViewport().GetVisibleRect().Encloses(card.Box)), $"cards of a large army can be read, too, not {side.Cards.First().Box.Size}");
            Check(side.Bar.Visible && side.Cards.Count() < squads, "whoever has no room there comes into sight with the bar");
        }

        BattleSquad first = main.Cards.Ours.Cards.First().Squad;
        await Click(main.Cards.Ours.Cards.First().Box.GetCenter(), MouseButton.WheelDown);
        Check(main.Cards.Ours.Cards.First().Squad != first, "the wheel moves the list of cards");
        await Photograph(name);
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Tick > 10 * Battle.TicksPerSecond);
        await MeasurePictures(view);
        await Photograph($"{name}-fight");

        // Whoever has fallen still lies there, so nobody makes the picture any easier by dying.
        await RunUntil(view, () => view.Battle.IsOver || view.Dead.Count() * 3 > view.Battle.Figures.Count);
        await MeasurePictures(view);
        await Photograph($"{name}-dead");
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Photograph($"{name}-after");
        await Choose("Continue");
    }

    /// <summary>How long everything stands still when the player clicks on a squad of a large army. Like the time for a picture it is only told.</summary>
    private async Task MeasureAClick(int squads)
    {
        Vector2 card = CardOf(0);
        ulong start = Time.GetTicksUsec();
        for (int click = 0; click < 4; click++)
        {
            foreach (bool isDown in (bool[])[true, false])
            {
                main.GetTree().Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = isDown, Position = card, GlobalPosition = card }, inLocalCoords: true);
            }
        }

        GD.Print($"A click on a squad in an army of {squads} takes {(Time.GetTicksUsec() - start) / 4000.0:F1} ms.");
        await NextFrames();
        Check(main.Squads.All(card => card.ButtonPressed), "after four clicks everybody marches again");
    }

    /// <summary>
    /// How long the computer needs to work out a picture in the thick of a fight, without the graphics card. That depends on the
    /// computer, so it is only told and never fails.
    /// </summary>
    private async Task MeasurePictures(BattleView view)
    {
        // Looking for something wrong with every body takes time that nobody who plays has to wait.
        _isMeasuring = true;
        double before = Settings.BattleSpeed;
        Settings.BattleSpeed = 1;
        await Press(Key.Space);
        (ulong start, ulong frames, ulong longest, ulong last) = (Time.GetTicksUsec(), 0, 0, Time.GetTicksUsec());
        while (!view.Battle.IsOver && last - start < 2_000_000)
        {
            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
            ulong now = Time.GetTicksUsec();
            (frames, longest, last) = (frames + 1, Math.Max(longest, now - last), now);
        }

        await Press(Key.Space);
        Settings.BattleSpeed = before;
        _isMeasuring = false;
        GD.Print($"A picture of {view.Battle.Squads.Count} squads, {view.Dead.Count()} dead and {view.Mounts.Count} mounts without riders takes {(last - start) / 1000.0 / Math.Max(1, frames):F1} ms, and {longest / 1000.0:F1} ms at most.");
    }

    /// <summary>The middle of a card in the panel of the army.</summary>
    private Vector2 CardOf(int number) => main.Squads.ElementAt(number).GetGlobalRect().GetCenter();

    private async Task Hold(Vector2 at)
    {
        Check(main.ArmyCards.GetGlobalRect().HasPoint(at), "only what is in sight can be held");
        await Click(at, release: false);
        _held = at;
    }

    /// <summary>On the way there the mouse is somewhere else, too.</summary>
    private async Task DragTo(Vector2 at)
    {
        for (int step = 1; step <= 4; step++)
        {
            Vector2 next = _held.Lerp(at, step / 4f);
            await MoveMouse(next, by: next - _held, MouseButtonMask.Left);
            _held = next;
        }
    }

    private async Task LetGo(Vector2 at)
    {
        main.GetTree().Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, GlobalPosition = at }, inLocalCoords: true);
        await NextFrames();
    }

    /// <summary>Makes an army exactly this large. Whoever leads it stays.</summary>
    private static void Resize(GameSession session, List<Squad> squads, int size)
    {
        string[] units = [.. ((string[])["base:light-infantry", "base:archer", "base:light-cavalry", "base:bandit"]).Where(session.Content.Units.ContainsKey)];
        squads.RemoveRange(Math.Min(size, squads.Count), Math.Max(0, squads.Count - size));
        while (squads.Count < size)
        {
            squads.Add(Squad.Fresh(session.Content, session.Truth.State.TakeId(), units[squads.Count % units.Length], level: 1 + (squads.Count % 3)));
        }
    }
}
