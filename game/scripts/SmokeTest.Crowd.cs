using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Many squads in one spot of a battle: what is written above them can be read.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// Riders all around the same enemies, whose leader uses two abilities at once. That puts words above everybody.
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

        await Choose("Automatic");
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
            return view.Battle.IsOver || view.Battle.Tick > tick + (4 * Battle.TicksPerSecond);
        });
        await NextFrames();
        await Photograph($"{pictures}crowd-later");
        foreach ((BattleSquad squad, string text) in view.Sayings.Where(saying => !saying.Squad.IsActive))
        {
            Check(view.ReadAt(squad, text) is not null, $"\"{text}\" can be read where the {squad.Unit.Name} went down");
        }
    }
}
