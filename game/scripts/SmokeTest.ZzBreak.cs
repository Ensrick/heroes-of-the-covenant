using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Never committed: tries to break the repairs.</summary>
internal sealed partial class SmokeTest
{
    private readonly List<string> _wrong = [];

    private void Say(bool isTrue, string what)
    {
        if (!isTrue && _wrong.Count(one => one.StartsWith(what[..Math.Min(20, what.Length)], StringComparison.Ordinal)) < 4)
        {
            _wrong.Add(what);
            GD.Print("BROKEN: " + what);
        }
    }

    private async Task BreakLargeBattle(string size, int squads)
    {
        await AttackAnArmy(new GridPoint(1, -1), squads);
        GameSession session = main.Session!;
        Army ours = session.HumanArmies.Single();
        Army theirs = RivalOf(session);
        Arrange(session, () =>
        {
            foreach (List<Squad> army in (List<Squad>[])[ours.Squads, theirs.Squads])
            {
                for (int number = 1; number < army.Count; number++)
                {
                    string unit = (number % 10) switch { 0 or 1 => "base:captain", 2 => "base:rogue", 3 => "base:mage", 4 or 5 => "base:light-cavalry", 6 => "base:archer", _ => "base:heavy-infantry" };
                    army[number] = Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1 + (number % 5));
                }
            }
        });
        (bool actAlone, double speed) = (Settings.ChampionsActAlone, Settings.BattleSpeed);
        Settings.ChampionsActAlone = false;
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Settings.BattleSpeed = 1;
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Squads.Count(squad => squad.Figures.Any(figure => figure.IsAlive && figure.Victim >= 0)) > squads / 2);
        int used = 0;
        foreach (BattleSquad squad in view.Battle.Squads.Where(squad => squad.IsActive))
        {
            for (int number = 0; number < squad.Abilities.Count; number++)
            {
                if (view.Battle.HurdleFor(squad, number) == AbilityHurdle.None && view.Battle.Give(new AbilityCall(squad.Side, squad.Index, number)))
                {
                    used++;
                }
            }
        }

        await Press(Key.Space);
        await WaitUntil(() => view.Effects.Tellings.Any(telling => telling.Age > 0.2f) || view.Battle.IsOver);
        await Press(Key.Space);
        await NextFrames();
        GD.Print($"BREAK {size}{squads}: {used} abilities at once, {view.Sayings.Count()} words to say, {view.Written.Count} written, {view.Battle.Squads.Count(squad => squad.IsHidden)} hide");
        await Photograph($"{size}break-{squads}-paused");
        await Still(view, $"{size}{squads} paused");
        await PointEverywhere(view, $"{size}{squads}");
        Settings.BattleSpeed = 1;
        await Watch(view, $"{size}{squads} at 1x", 4);
        await Photograph($"{size}break-{squads}-1x");
        Settings.BattleSpeed = Settings.FastestSpeed;
        await Watch(view, $"{size}{squads} at {Settings.FastestSpeed}x", 6);
        await Photograph($"{size}break-{squads}-10x");
        await PointEverywhere(view, $"{size}{squads} later");
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
        (Settings.ChampionsActAlone, Settings.BattleSpeed) = (actAlone, speed);
    }

    /// <summary>While the battle is paused nothing may move or come and go.</summary>
    private async Task Still(BattleView view, string where)
    {
        ulong start = Time.GetTicksMsec();
        while (Time.GetTicksMsec() < start + 4000)
        {
            await NextFrames();
        }

        string before = string.Join(';', view.Written);
        int changes = 0;
        for (int time = 0; time < 30; time++)
        {
            await NextFrames();
            string now = string.Join(';', view.Written);
            changes += now == before ? 0 : 1;
            before = now;
        }

        GD.Print($"BREAK {where}: words changed in {changes} of 30 pictures");
    }

    private void Look(BattleView view, string where)
    {
        IReadOnlyList<Rect2> rooms = view.Written;
        int covered = rooms.Index().Count(one => rooms.Skip(one.Index + 1).Any(other => other.Intersects(one.Item)));
        Say(covered == 0, $"words on words: {covered} of {rooms.Count} in {where}, tick {view.Battle.Tick}");
        Rect2 stage = view.FreeArea();
        int outside = rooms.Count(room => !stage.Grow(1).Encloses(room));
        Say(outside == 0, $"words outside of the field: {outside} of {rooms.Count} in {where}, tick {view.Battle.Tick}: {string.Join("; ", rooms.Where(room => !stage.Grow(1).Encloses(room)).Take(3))} of {stage}");
        Say(!view.Numbers.Any(number => rooms.Any(room => room.Intersects(number))), $"words on numbers in {where}, tick {view.Battle.Tick}");
        foreach ((BattleSquad squad, string text) in view.Sayings.Where(saying => !saying.Squad.IsActive))
        {
            Say(view.ReadAt(squad, text) is not null, $"unread fate \"{text}\" of {squad.Unit.Name} in {where}, tick {view.Battle.Tick}");
        }
    }

    private async Task Watch(BattleView view, string where, double seconds)
    {
        Dictionary<(Vector3, int), (float Age, Vector2 Aside)> ages = [];
        List<float> ends = [];
        Dictionary<(int, string), (Vector2 At, Vector2 Banner)> before = [];
        int hops = 0, pictures = 0, comes = 0, goes = 0, jumps = 0, read = 0, all = 0;
        await Press(Key.Space);
        ulong start = Time.GetTicksUsec(), last = start;
        while (!view.Battle.IsOver && last - start < seconds * 1_000_000)
        {
            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
            last = Time.GetTicksUsec();
            pictures++;
            if (view.IsPaused)
            {
                await Press(Key.Space);
            }

            Look(view, where);
            Dictionary<(Vector3, int), (float Age, Vector2 Aside)> now = [];
            foreach (BattleEffects.Spike spike in view.Effects.Spikes)
            {
                now[(spike.At, spike.Damage)] = (spike.Age, spike.Aside);
            }

            ends.AddRange(ages.Where(one => !now.ContainsKey(one.Key)).Select(one => one.Value.Age));
            hops += now.Count(one => ages.TryGetValue(one.Key, out (float Age, Vector2 Aside) old) && old.Aside != one.Value.Aside);
            ages = now;
            Dictionary<(int, string), (Vector2 At, Vector2 Banner)> words = [];
            foreach ((BattleSquad squad, string text) in view.Sayings.Where(saying => saying.Squad.IsActive))
            {
                all++;
                if (view.ReadAt(squad, text) is { } room && view.BannerOf(squad) is { } banner)
                {
                    read++;
                    words[(squad.Index, text)] = (room.Position, banner.Top);
                }
            }

            HashSet<(int, string)> saying = [.. view.Sayings.Select(one => (one.Squad.Index, one.Text))];
            comes += words.Keys.Count(key => !before.ContainsKey(key));
            goes += before.Keys.Count(key => !words.ContainsKey(key) && saying.Contains(key));
            jumps += words.Count(one => before.TryGetValue(one.Key, out (Vector2 At, Vector2 Banner) old) && ((one.Value.At - old.At) - (one.Value.Banner - old.Banner)).Length() > 15);
            before = words;
        }

        await Press(Key.Space);
        ends.Sort();
        string numbers = ends.Count == 0 ? "no numbers" : $"{ends.Count} numbers gone at {string.Join(" ", ((double[])[0.05, 0.1, 0.25, 0.5, 0.75, 0.9]).Select(part => ends[(int)(part * (ends.Count - 1))].ToString("F2", System.Globalization.CultureInfo.InvariantCulture)))} s, {ends.Count(end => end < 0.3f)} before 0.3 s, {hops} times aside";
        GD.Print($"BREAK {where}: {pictures} pictures, {(last - start) / 1000.0 / Math.Max(1, pictures):F1} ms each, words read {read} of {all}, came {comes}, went {goes}, jumped {jumps}; {numbers}; {view.Battle.Squads.Count(squad => !squad.IsActive)} squads down");
    }

    /// <summary>What the mouse shows and what a right-click there does, all over the field.</summary>
    private async Task PointEverywhere(BattleView view, string where)
    {
        if (view.Battle.IsOver)
        {
            return;
        }

        if (view.IsAutomatic)
        {
            await Choose("Automatic");
        }

        BattleSquad? one = view.Battle.Squads.FirstOrDefault(squad => squad.Side == view.Side && squad.IsActive);
        if (one is null)
        {
            return;
        }

        Rect2 field = view.FreeArea().Grow(-12);
        int asked = 0, attacks = 0, behind = 0;
        foreach (bool isSelected in (bool[])[true, false])
        {
            for (int number = 0; number < (view.Battle.Squads.Count > 60 ? 40 : 150); number++)
            {
                BattleFigure[] alive = [.. view.Battle.Figures.Where(figure => figure.IsAlive)];
                Vector2 spot = view.ToScreen(alive[(number * 37) % alive.Length].Position) + new Vector2(((number * 13) % 40) - 20, -((number * 29) % 60));
                if (!field.HasPoint(spot) || main.Panels.Any(panel => panel.GetGlobalRect().Grow(4).HasPoint(spot)))
                {
                    continue;
                }

                if (isSelected)
                {
                    view.Select(one, isAdding: false);
                }
                else
                {
                    ((HashSet<int>)typeof(BattleView).GetField("_selected", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view)!).Clear();
                }

                await MoveMouse(spot, Vector2.One, 0);
                await NextFrames();
                asked++;
                Look(view, $"{where}, mouse at {spot}");
                (BattleSquad? meant, OrderKind? offer) = (view.Pointed, view.Offer);
                if (meant is not null)
                {
                    Say(view.ReadAt(meant, view.WordsAbout(meant, null)) is not null, $"unread name of {meant.Unit.Name} under the mouse in {where}");
                    Say(view.IsInSight(meant), $"a hidden squad is pointed at in {where}");
                }

                if (isSelected)
                {
                    behind += view.SeenAt(spot, isOurs: null)?.Side == view.Side && offer == OrderKind.Attack ? 1 : 0;
                    SquadOrder old = one.Order;
                    await Click(spot, MouseButton.Right);
                    if (offer == OrderKind.Attack)
                    {
                        attacks++;
                        Say(one.Order == SquadOrder.AttackSquad(meant!.Index), $"mark {meant.Unit.Name} {meant.Index} but the order is {one.Order} in {where}");
                    }
                    else
                    {
                        Say(one.Order.Kind == offer || (one.Order == old && one.Order.Kind != OrderKind.Attack), $"offer {offer} but the order is {one.Order} in {where}");
                        Say(meant is null || meant.Side == view.Side, $"an enemy is meant without an attack in {where}");
                    }
                }
                else
                {
                    await Click(spot);
                    int? selected = view.SelectedSquads.Count == 0 ? null : view.SelectedSquads.Single();
                    Say(selected is null ? meant is null || meant.Side != view.Side : meant?.Index == selected, $"nobody selected, the mark is {meant?.Unit.Name} {meant?.Index} of side {meant?.Side}, a left-click selects {selected} in {where}");
                }
            }
        }

        GD.Print($"BREAK {where}: asked at {asked} points, {attacks} attacks, {behind} of them behind an own figure");
        await Choose("Automatic");
    }

    private async Task BreakSiege()
    {
        await DefendTheCapital();
        BattleView view = main.CurrentBattle!;
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Figures.Count(figure => figure.IsAlive && figure.Victim >= 0) > 10);
        await PointEverywhere(view, "siege");
        await Watch(view, "siege", 4);
        view.ShowEveryone();
        await Photograph("break-siege");
        await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
        Settings.BattleSpeed = Settings.FastestSpeed;
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
    }

    private async Task BreakTheList()
    {
        Window window = main.GetTree().Root;
        Vector2I usual = window.Size;
        foreach (Vector2I size in DisplayServer.GetName() == "headless" ? (Vector2I[])[new(1024, 576), new(1280, 720), new(1920, 1080), new(3440, 1440)] : [usual])
        {
            window.Size = size;
            await ManyLists($"{size}");
            await WithTheLargestText(() => ManyLists($"{size} largest"));
        }

        window.Size = usual;
        await NextFrames();

        async Task ManyLists(string where)
        {
            GameSession session = NewGame("Order");
            main.StartSession(session);
            await WaitUntil(() => main.HaveCaptainsAnswered);
            await LookAt(session.HumanPlaces.Single());
            foreach (int rows in (int[])[1, 3, 30])
            {
                TurnRow[] list = [.. Enumerable.Range(1, rows).Select(number => new TurnRow(TurnRowKind.Order, $"Row {number}", string.Empty, null) { Detail = number % 3 == 0 ? "With a second line" : string.Empty })];
                main.TurnList.Show([]);
                main.TurnList.Show(list);
                await SettleTheList();
                Rect2 closed = main.TurnList.GetGlobalRect();
                int guards = main.PlacePanel.Cards.Count(card => card.IsVisibleInTree());
                Button? title = Find<Button>(main.TurnList).SingleOrDefault(button => button.IsVisibleInTree() && button.Text.StartsWith("To do: ", StringComparison.Ordinal));
                if ((title ?? Find<Button>(main.TurnList).SingleOrDefault(button => button.Text.StartsWith("and ", StringComparison.Ordinal))) is { } more)
                {
                    await Click(more.GetGlobalRect().GetCenter());
                    await SettleTheList();
                }

                Rect2 open = main.TurnList.GetGlobalRect();
                int changes = 0;
                Rect2 one = open;
                for (int time = 0; time < 20; time++)
                {
                    await NextFrames();
                    changes += main.TurnList.GetGlobalRect() == one ? 0 : 1;
                    one = main.TurnList.GetGlobalRect();
                }

                open = one;

                ScrollContainer scroll = Find<ScrollContainer>(main.TurnList).Single();
                Button[] all = [.. Find<Button>(scroll)];
                int inSight = all.Count(row => scroll.GetGlobalRect().Grow(1).Encloses(row.GetGlobalRect()));
                int guardsNow = main.PlacePanel.Cards.Count(card => card.IsVisibleInTree());
                Rect2 free = main.TurnList.FreeArea();
                GD.Print($"BREAK list {where}: {rows} rows, folded {title is not null}, closed {closed.Size}, open {open.Size} of {free.Size}, {inSight} of {all.Length} in sight, {guards} then {guardsNow} cards of defenders, {changes} changes");
                Say(changes < 3, $"the list {where} with {rows} rows does not stay as it is");
                Say(main.TurnList.Visible, $"the list {where} with {rows} rows is not there");
                Say(free.Grow(1).Encloses(open), $"the list {where} with {rows} rows leaves its room: {open} in {free}");
                Say(inSight == all.Length || free.End.Y - open.End.Y < 2, $"the list {where} with {rows} rows leaves {free.End.Y - open.End.Y} free and shows {inSight} of {all.Length}");

                // A saved game loaded while the list is open.
                await Press(Key.F5);
                await Press(Key.F9);
                await SettleTheList();
                await NextFrames();
                Rect2 loaded = main.TurnList.GetGlobalRect();
                int after = 0;
                for (int time = 0; time < 10; time++)
                {
                    await NextFrames();
                    after += main.TurnList.GetGlobalRect() == loaded ? 0 : 1;
                    loaded = main.TurnList.GetGlobalRect();
                }

                bool isOpen = Find<Button>(main.TurnList).Any(button => button.IsVisibleInTree() && button.Text.StartsWith("To do: ", StringComparison.Ordinal) && button.ButtonPressed);
                GD.Print($"BREAK list {where}: after loading {main.TurnList.Rows.Count} rows, open {isOpen}, {loaded.Size}, place {main.Place?.Name}, {main.PlacePanel.Cards.Count(card => card.IsVisibleInTree())} cards, {after} changes");
                Say(after < 3, $"the list {where} moves after loading");
                await LookAt(main.Session!.HumanPlaces.Single());
            }

            main.TurnList.Show([]);
        }
    }

    /// <summary>The same place after scrolling once around the world and after loading.</summary>
    private async Task BreakTheMap()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.HaveCaptainsAnswered);
        await LookAt(session.HumanPlaces.Single());
        await Photograph("break-map-first");
        GridPoint home = session.HumanPlaces.Single().Position;
        for (int step = 1; step <= 8; step++)
        {
            await LookAt(new GridPoint((home.X + (step * 12)) % 96, (home.Y + (step * 12)) % 96));
        }

        await LookAt(main.Session!.HumanPlaces.Single());
        await Photograph("break-map-back");
        await Press(Key.F5);
        await Press(Key.F9);
        await WaitUntil(() => main.HaveCaptainsAnswered);
        await LookAt(main.Session!.HumanPlaces.Single());
        await Photograph("break-map-loaded");
    }

    private async Task BreakPart1()
    {
        Window window = main.GetTree().Root;
        Vector2I usual = window.Size;
        foreach (Vector2I size in DisplayServer.GetName() == "headless" ? (Vector2I[])[new(1024, 576), new(1280, 720)] : [usual])
        {
            window.Size = size;
            await WithTheLargestText(() => BreakLargeBattle($"{size.X}-large-", 14));
        }

        window.Size = usual;
        if (DisplayServer.GetName() != "headless")
        {
            await BreakLargeBattle(string.Empty, 100);
            await WithTheLargestText(() => BreakLargeBattle("large-", 100));
        }

        await BreakTheMap();
        SayTheEnd();
    }

    private async Task BreakPart2()
    {
        await BreakLargeBattle(string.Empty, 100);
        SayTheTime();
        SayTheEnd();
    }

    private async Task BreakPart3()
    {
        await WithTheLargestText(() => BreakLargeBattle("large-", 100));
        SayTheTime();
        SayTheEnd();
    }

    private async Task BreakPart4()
    {
        await BreakLargeBattle(string.Empty, 12);
        SayTheTime();
        await BreakSiege();
        await WithTheLargestText(() => BreakLargeBattle("large-", 12));
        SayTheEnd();
    }

    private static void SayTheTime()
    {
        double[] all = [.. BattleView.WordsTook.Order()];
        GD.Print($"BREAK WORDS TOOK {all.Average():F2} ms, {all[all.Length / 2]:F2} in the middle, {all[^1]:F2} at most");
        BattleView.WordsTook.Clear();
    }

    private void SayTheEnd() => GD.Print($"BREAK END: {_wrong.Count} broken");
}
