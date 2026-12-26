using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Many squads in one spot of a battle: what is written above them can be read, and the mouse means one of them.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// Riders all around the same enemies, whose leader uses two abilities at once. That puts words above everybody, and own figures stand
    /// in front of those whom they fight.
    /// </summary>
    /// <param name="pictures">Put before the names of the pictures.</param>
    private async Task FightInACrowd(string pictures)
    {
        CheckWhoIsWritten();
        GameSession session = await WalkIntoBattle($"{pictures}crowd-world");
        CampaignState state = session.Truth.State;
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            army.AddRange(Enumerable.Range(0, 8).Select(_ => Squad.Fresh(session.Content, state.TakeId(), "base:light-cavalry", level: 4)));
            guards.Clear();
            guards.AddRange(Enumerable.Range(0, 3).Select(_ => Squad.Fresh(session.Content, state.TakeId(), "base:heavy-infantry", level: 8)));
        });
        (bool actAlone, double speed) = (Settings.ChampionsActAlone, Settings.BattleSpeed);
        Settings.ChampionsActAlone = false;
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Settings.BattleSpeed = 1;
        BattleSquad leader = view.Battle.Squads.Single(squad => squad.Side == view.Side && squad.SquadId == army[0].Id);
        BattleSquad enemy = view.Battle.Squads.Where(squad => squad.Side != view.Side).MinBy(squad => squad.Centre.SquaredDistanceTo(leader.Centre))!;
        await Press(Key.A);
        await Click(main.Cards.Theirs.CardOf(enemy).GetGlobalRect().GetCenter(), MouseButton.Right);
        await RunUntil(view, () => view.Battle.IsOver || (view.Battle.HurdleFor(leader, NumberOf(leader, HeavyBlows)) == AbilityHurdle.None && leader.Figures[0].Victim >= 0 && CloseTo(leader) >= 5));
        await SelectByCard(view, leader);
        await ReadTheWordsOfTheCrowd(view, leader, pictures);
        await MeanOneOfTheCrowd(view, leader, pictures);

        await Choose("Automatic");
        Settings.BattleSpeed = 4;
        await ReadOfTheFallen(view);
        Settings.BattleSpeed = Settings.FastestSpeed;
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
        (Settings.ChampionsActAlone, Settings.BattleSpeed) = (actAlone, speed);

        int CloseTo(BattleSquad one) => view.Battle.Squads.Count(squad => squad.Side == one.Side && squad.IsActive && squad.Centre.SquaredDistanceTo(one.Centre) < 9L * BattlePoint.Tile * BattlePoint.Tile);
    }

    /// <summary>
    /// Which words above squads there is room for, and where: none lies on another one, those that have to be read find a place farther
    /// away, and whoever says the same as somebody beside them shares it.
    /// </summary>
    private static void CheckWhoIsWritten()
    {
        const int Line = Captions.LineHeight;
        Rect2 stage = new(0, 0, 1000, 1000);
        Rect2 wanted = new(400, 500, 80, Line - 1);
        Captions captions = new();
        Vector2?[] places = [.. Enumerable.Range(0, 8).Select(squad => Take(squad, $"word {squad}"))];
        Check(places.Take(5).All(place => place is not null) && places.Skip(5).All(place => place is null), $"five words stand above each other, and the others are not written on them: {string.Join(", ", places)}");
        Check(captions.ReadAt(7, "word 7") is null && captions.ReadAt(0, "word 0") == wanted, "one can ask where a word stands, and whether it does");
        Check(Take(8, "Dead", isNeeded: true) is { } aside && aside.Length() < 3 * wanted.Size.X, "whoever is dead is written in any case, beside the others");
        CheckNoneCovers(captions.Rooms);

        // The same crowd in the next picture. Nothing jumps, and nobody comes back for a place that is hardly free.
        captions.Clear();
        Vector2?[] later = [.. Enumerable.Range(0, 8).Select(squad => Take(squad, $"word {squad}"))];
        Check(later.SequenceEqual(places), "the next picture of the same crowd has the same words at the same places");

        captions = new Captions();
        Check(Take(0, "Together", side: 0) == Vector2.Zero && Take(1, "Together", side: 0) is null && captions.ReadAt(1, "Together") == wanted, "two squads beside each other share the same word");
        Check(Take(2, "Together", side: 1) is not null, "but not with those on the other side");
        Check(captions.Take(wanted with { Position = wanted.Position + new Vector2(200, 0) }, 3, "Together", stage, (_, _) => 0, side: 0) == Vector2.Zero, "and whoever stands a little away has their own");
        CheckNoneCovers(captions.Rooms);

        captions = new Captions();
        Check(Take(0, "Dead", side: 0, isNeeded: true) == Vector2.Zero && Take(1, "Dead", side: 0, isNeeded: true) is not null, "everybody who is dead has a word of their own as long as there is room");
        captions.Keep(stage);
        Check(Take(2, "Dead", side: 0, isNeeded: true) is null && captions.ReadAt(2, "Dead") == wanted, "and where everything is full, the word beside them says it for them too, instead of one more on top");

        Vector2? Take(int squad, string text, int? side = null, bool isNeeded = false) => captions.Take(wanted, squad, text, stage, (_, _) => 0, side, isNeeded);

        static void CheckNoneCovers(IReadOnlyList<Rect2> rooms) => Check(rooms.Index().All(one => !rooms.Skip(one.Index + 1).Any(other => other.Intersects(one.Item))), $"no word lies on another one, at {string.Join(", ", rooms)}");
    }

    private async Task ReadTheWordsOfTheCrowd(BattleView view, BattleSquad leader, string pictures)
    {
        await PressDigitOf(leader, StandTogether);
        await PressDigitOf(leader, HeavyBlows);
        await RunUntil(view, () => view.Battle.IsOver || view.Effects.Tellings.Any(telling => telling.Squad == leader && telling.Age > 0.2f));
        await NextFrames();
        await Photograph($"{pictures}crowd-words");
        (BattleSquad Squad, string Text)[] sayings = [.. view.Sayings];
        Check(sayings.Count(saying => saying.Text.Contains(StandTogether, StringComparison.Ordinal)) >= 5, $"a leader in a crowd puts a word above many: {string.Join(", ", sayings.Select(saying => saying.Text))}");
        CheckWritten(view);
        Check(sayings.Where(saying => saying.Squad == leader).All(saying => view.ReadAt(saying.Squad, saying.Text) is not null), "all words about the selected squad can be read");
        foreach (IGrouping<string, BattleSquad> same in sayings.GroupBy(saying => saying.Text, saying => saying.Squad))
        {
            Check(same.Any(squad => view.ReadAt(squad, same.Key) is not null), $"one reads \"{same.Key}\" above somebody");
        }

        // While they fight on, nothing ever covers anything, and nobody goes down without a word.
        int tick = view.Battle.Tick;
        await RunUntil(view, () =>
        {
            IReadOnlyList<Rect2> rooms = view.Written;
            Check(rooms.Index().All(one => !rooms.Skip(one.Index + 1).Any(other => other.Intersects(one.Item))), $"in tick {view.Battle.Tick} no words above squads cover others, at {string.Join(", ", rooms)}");
            Check(!view.Numbers.Any(number => rooms.Any(room => room.Intersects(number))), $"in tick {view.Battle.Tick} no words cover the damage of a critical hit");
            return view.Battle.IsOver || view.Battle.Tick > tick + (4 * Battle.TicksPerSecond);
        });
        await NextFrames();
        await Photograph($"{pictures}crowd-later");

        // Words have come to where a number stands.
        BattleActor victim = view.SeenAs(leader.Figures[0]);
        BattleEffects.Spike above = new(BattleEffects.HeadOf(victim), 1234, Vector2.Zero, 0);
        Rect2 plate = view.Written.MaxBy(room => room.Size.X);
        view.Effects.Tell(victim, above.Damage, plate.GetCenter() - view.LettersOf(above).GetCenter());
        await NextFrames();
        Check(!view.Numbers.Any(number => view.Written.Any(room => room.Intersects(number))),
            $"a number makes room when words get to it, and none is cut: numbers at {string.Join(", ", view.Numbers)}, words at {string.Join(", ", view.Written)}");

        // It was never dealt, so no picture shows it.
        view.Effects.Forget(spike => spike.Damage == above.Damage);
        foreach ((BattleSquad squad, string text) in view.Sayings.Where(saying => !saying.Squad.IsActive))
        {
            Check(view.ReadAt(squad, text) is not null, $"\"{text}\" can be read where the {squad.Unit.Name} went down");
        }
    }

    /// <summary>Where there is no room for all that there is to say of somebody who goes down, one small word says it.</summary>
    private async Task ReadOfTheFallen(BattleView view)
    {
        await RunUntil(view, () => view.Battle.IsOver || Fallen().Any());
        (BattleSquad squad, string text) = Fallen().First();
        await NextFrames();
        Check(view.ReadAt(squad, text) is not null, $"\"{text}\" can be read when the {squad.Unit.Name} go down");
        Rect2 usual = view.ReadAt(squad, text)!.Value;

        // Only two strips of the field stay free, both of them too low for that and high enough for a small word.
        const float High = 37.5f;
        const float Next = 50;
        Rect2 stage = view.Stage();
        float top = Math.Min(usual.Position.Y, stage.End.Y - Next - High);
        view.Taken =
        [
            Between(stage.Position.Y, top),
            Between(top + High, top + Next),
            Between(top + Next + High, stage.End.Y),
        ];
        await NextFrames();
        Rect2? small = view.ReadAt(squad, text);
        Check(small is { } room && room.Size.Y < usual.Size.Y && !view.Taken.Any(taken => taken.Intersects(room)), $"where \"{text}\" has no room, a small word says it, not at {small} instead of {usual}");
        view.Taken = [];
        await NextFrames();
        Check(view.ReadAt(squad, text)?.Size == small?.Size, "and that word stays, so that it does not change with every picture");

        IEnumerable<(BattleSquad Squad, string Text)> Fallen() => view.Sayings.Where(saying => !saying.Squad.IsActive && view.Effects.Tellings.Any(telling => telling.Squad == saying.Squad));

        Rect2 Between(float from, float to) => new(stage.Position.X, from, stage.Size.X, to - from);
    }

    /// <summary>
    /// Where an own figure stands in front of an enemy, the mouse marks the enemy as long as somebody is selected, because a right-click
    /// attacks them. A left-click selects the own squad, and when nobody is selected that one is marked.
    /// </summary>
    private async Task MeanOneOfTheCrowd(BattleView view, BattleSquad leader, string pictures)
    {
        Check(!view.Battle.IsOver && leader.IsActive, "the leader still fights");
        await SelectByCard(view, leader);
        Vector2? found = null;
        while (found is null)
        {
            int tick = view.Battle.Tick;
            await RunUntil(view, () => view.Battle.IsOver || (view.Battle.Tick >= tick + 5 && Covered() is not null));
            Check(!view.Battle.IsOver, "in a crowd an own figure stands in front of an enemy at some time");

            // Banners still move while the battle is paused.
            await SeeEveryBanner(view);
            found = Covered();
        }

        Vector2 spot = found.Value;
        (BattleSquad front, BattleSquad behind) = (view.SeenAt(spot, isOurs: true)!, view.SeenAt(spot, isOurs: false)!);
        await MoveMouse(spot, Vector2.One, 0);
        await NextFrames();
        Check(view.Pointed == behind && view.Lit.Contains(behind) && view.Offer == OrderKind.Attack && Pointer.Shape == Input.CursorShape.Cross,
            $"while a squad is selected the mouse marks whom a right-click attacks, the {behind.Unit.Name} behind the {front.Unit.Name}, not {view.Pointed?.Unit.Name ?? "nobody"} of side {view.Pointed?.Side} with the sign {view.Offer}");
        await Photograph($"{pictures}crowd-mark");
        await Click(spot, MouseButton.Right);
        Check(leader.Order == SquadOrder.AttackSquad(behind.Index), $"and the right-click attacks that one, not {leader.Order}");
        await Click(spot);
        Check(view.SelectedSquads.SequenceEqual([front.Index]), "a left-click at the same spot selects the own squad in front");

        await SelectNobody(view);
        await MoveMouse(spot, Vector2.One, 0);
        await NextFrames();
        Check(view.Pointed == front && Pointer.Shape == Input.CursorShape.Arrow && view.Offer is null, $"while nobody is selected the mouse means whom a left-click selects, the {front.Unit.Name}, not {view.Pointed?.Unit.Name ?? "nobody"} of side {view.Pointed?.Side}");
        await Click(spot);
        Check(view.SelectedSquads.SequenceEqual([front.Index]), "and the left-click selects them");

        // On a body, with no banner close by. An own figure covers only a part of whoever is behind it, so this looks all over them.
        Vector2? Covered() => view.Battle.Figures.Where(figure => figure.IsAlive && view.Battle.SquadOf(figure.Id).Side != view.Side)
            .SelectMany(figure => Enumerable.Range(0, 32).Select(step => view.ToScreen(figure.Position) + new Vector2(((step % 4) - 1.5f) * 8, (step / 4) * -6)))
            .Where(spot => view.FreeArea().HasPoint(spot) && view.SeenAt(spot, isOurs: null)?.Side == view.Side && view.SeenAt(spot, isOurs: false) is not null)
            .Where(spot => view.Battle.Squads.All(squad => view.BannerOf(squad) is not { } banner || !banner.Flag.Grow(12).HasPoint(spot)))
            .Select(spot => (Vector2?)spot).FirstOrDefault();
    }
}
