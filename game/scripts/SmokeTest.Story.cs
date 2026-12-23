using System.Text.Json.Nodes;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// What a game leaves behind: its journal, its last window, and a look back at the whole world.
internal sealed partial class SmokeTest
{
    /// <summary>The smallest screen on which all of the last window has to show at once.</summary>
    private static readonly Vector2I LeastScreen = new(1280, 720);

    private const int TurnsOfALongGame = 60;

    /// <summary>All that a window tells of what happened, from top to bottom.</summary>
    private StoryLine[] StoryLines => [.. main.Dialog.FindChildren("*", nameof(HBoxContainer), recursive: true, owned: false).OfType<StoryLine>()];

    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task ReadTheStoryOfALongGame(string pictures)
    {
        if (pictures.Length == 0)
        {
            await OpenAnEmptyJournal();
        }

        GameSession session = await LiveThroughALongGame();
        await Press(Key.Escape);
        await Choose("Journal");
        await Photograph($"{pictures}journal-long");
        string[] headings = [.. WordsInDialog().Where(text => text.StartsWith("Turn ", StringComparison.Ordinal))];
        int[] turns = [.. Enumerable.Range(1, TurnsOfALongGame).Where(turn => headings.Contains($"Turn {turn}")).OrderDescending()];
        Check(turns.Length > 15 && headings.SequenceEqual(turns.Select(turn => $"Turn {turn}")), $"the journal tells every turn once and the last one first, not {string.Join(", ", headings)}");

        // The oldest line is the farthest down.
        StoryLine first = StoryLines.Last(line => line.CanShow);
        await ScrollTo(first);
        await Photograph($"{pictures}journal-beginning");
        ChronicleEntry oldest = Of(session).Entries[0];
        await Click(first.GetGlobalRect().GetCenter());
        Check(!main.Dialog.Visible && main.GetViewport().GetVisibleRect().Grow(-60).HasPoint(main.World.ToScreen(oldest.Places![0].Position)), "a click on a line of the journal shows where it was");
        await WinALongGame(session, pictures);
        await LoseALongGame(pictures);
    }

    /// <summary>A random world has nothing to tell by itself.</summary>
    private async Task OpenAnEmptyJournal()
    {
        GameContent content = GameSession.LoadContent();
        MapFile map = MapGenerator.Generate(content, new MapSettings(64, Factions.ForGame(content, 2, seed: 5)), seed: 5);
        main.StartSession(GameSession.OnMap(content, map, start: 0, seed: 5, content.Rules.Difficulties.First(level => level.IsFair)));
        await Press(Key.Escape);
        await Choose("Journal");
        Check(StoryLines.Length == 0 && WordsInDialog().Contains("Nothing worth telling has happened yet."), $"the journal is always there, even before anything has happened, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Choose("Back");

        // The same game as an earlier version would have saved it, forty turns later.
        Arrange(main.Session!, () => main.Session!.Truth.State.Turn = 41);
        await Press(Key.F5);
        JsonNode save = JsonNode.Parse(await File.ReadAllTextAsync(GameSession.QuickSave))!;
        foreach (JsonNode? player in save["state"]!["players"]!.AsArray())
        {
            player!.AsObject().Remove("chronicle");
        }

        await File.WriteAllTextAsync(GameSession.QuickSave, save.ToJsonString());
        await Press(Key.F9);
        Check(Of(main.Session!).Since == 0, "a game from an earlier version has no story");
        await Press(Key.Escape);
        await Choose("Journal");
        Check(StoryLines.Length == 0 && WordsInDialog().Any(text => text.EndsWith("wrote nothing down before turn 41.", StringComparison.Ordinal)), $"the journal says why it is empty, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph("journal-of-an-old-game");
        await Choose("Back");
    }

    private async Task WinALongGame(GameSession session, string pictures)
    {
        Army rival = RivalOf(session);
        Meet(session, strong: session.HumanArmies.First(), weak: rival);
        Arrange(session, () => rival.HasFled = true);
        await SendToArmy(rival.Position);
        await Choose("Automatic");
        Check(session.Truth.State.Winner == session.HumanPlayer, "a rival who cannot get away again is lost");
        await CheckTheEnd($"{pictures}won-long");
        await Choose("Journal");
        Check(StoryLines.Length > 15, "the end leads to the whole journal");
        await Choose("Back");
        CheckTitle("You have won");

        // Now nothing is hidden any more, and nothing can be done.
        await Choose("See the world");
        Check(!main.Dialog.Visible && Enumerable.Range(0, session.View.Map.Grid.Count).All(tile => session.View.IsExplored(session.View.Map.Grid.PointAt(tile)) && session.View.IsInSight(session.View.Map.Grid.PointAt(tile))), "after the end one sees the whole world");
        Check(session.View.State.Sites.Count == session.Truth.State.Sites.Count, "and all of its places");
        Check(!Find<Button>(main).Any(button => button.Text == "Stay here (S)"), "after the end no army gets an order");
        await Photograph($"{pictures}world-revealed");
        await Press(Key.Escape);
        await Photograph($"{pictures}menu-after-the-end");
        await Choose("Back to the end");
        CheckTitle("You have won");
        await Choose("See the world");
        GridPoint home = session.HumanArmies.First().Position;
        GridPoint near = (await OpenTilesNear(session.Truth, home)).First();
        await ClickOn(near, with: MouseButton.Right);
        await ClickOn(near, with: MouseButton.Right);
        Check(session.HumanArmies.First().Position == home && session.View.IsExplored(session.View.Map.Grid.PointAt(0)), "no army marches any more, and whoever tries it still sees everything");
        await Press(Key.F5);
        Check(main.Message == "This game is over, so there is nothing to save.", $"nobody saves a game that is over, not \"{main.Message}\"");
        await Press(Key.Space);
        CheckTitle("You have won");
        if (pictures.Length > 0)
        {
            return;
        }

        await SeeTheEndOnTheLeastScreen("small-won-long");
    }

    /// <summary>The player has lost their capital some turns ago, and now attacks with nobody but their lord.</summary>
    private async Task LoseALongGame(string pictures)
    {
        GameSession session = await LiveThroughALongGame();
        Army rival = RivalOf(session);
        Army ours = session.HumanArmies.Single();
        Site capital = session.HumanPlaces.Single();
        Meet(session, strong: rival, weak: ours);
        Arrange(session, () =>
        {
            Site lost = session.Truth.State.Sites.Single(site => site.Id == capital.Id);
            lost.Owner = rival.Owner;
            LoseHome(session, lost, rival.Owner);

            // Out of the town, so that they stand on open ground.
            ours.Position = StepsFrom(session.Truth, rival.Position).First(tile => session.Truth.SiteAt(tile) is null && session.Truth.ArmyAt(tile) is null);
            ours.HasFled = true;
            ours.Squads.ForEach(squad => squad.Movement = session.Content.Units[squad.Unit].March);

            // So badly wounded that the first blow that lands is the last. Whoever is worth nothing at all would leave before it.
            ours.Squads.Single().FigureHealth[0] = 40;
        });
        await SendToArmy(rival.Position);
        await Choose("Automatic");
        Check(session.IsOver && session.Truth.State.Winner == rival.Owner, "without an army and without a town the game is lost");
        await CheckTheEnd($"{pictures}lost-long");
        Check(WordsInDialog().Any(text => text.EndsWith($"It was decided on turn {TurnsOfALongGame - 3}: You lost your {capital.Name} to {session.NameOf(rival.Owner)}.", StringComparison.Ordinal)),
            $"whoever has lost reads what decided it, not \"{string.Join(" | ", WordsInDialog())}\"");
        if (pictures.Length > 0)
        {
            return;
        }

        await SeeTheEndOnTheLeastScreen("small-lost-long");
        await SeeARivalReachTheGoal();
    }

    /// <summary>The window is made for the screen that it opens on.</summary>
    private async Task SeeTheEndOnTheLeastScreen(string picture)
    {
        Window window = main.GetTree().Root;
        Vector2I size = window.Size;
        await Choose("See the world");
        window.Size = LeastScreen;
        await NextFrames();
        await Choose("Back to the end (Space)");
        await CheckTheEnd(picture);
        window.Size = size;
        await NextFrames();
    }

    /// <summary>The player still has an army and a town, so nothing that they have lost before is why this game is over.</summary>
    private async Task SeeARivalReachTheGoal()
    {
        GameSession session = await LiveThroughALongGame();
        int rival = 1 - session.HumanPlayer;
        Arrange(session, () =>
        {
            LoseHome(session, session.HumanPlaces.Single(), rival);
            session.Truth.State.Winner = rival;
        });
        await Press(Key.Space);
        CheckTitle("You have lost");
        Check(WordsInDialog().Contains($"{session.NameOf(rival)} has reached the goal of this map first."), $"a rival can win while the player still stands, and nothing else decided that, not \"{string.Join(" | ", WordsInDialog())}\"");
    }

    /// <summary>Some turns ago.</summary>
    private static void LoseHome(GameSession session, Site home, int to) =>
        Of(session).Entries.Add(new ChronicleEntry(TurnsOfALongGame - 3, ChronicleKind.TownLost, [new ChroniclePlace(home.Position, home.Name, IsPlain: true, IsHome: true)], to, IsFirstTown: true));

    /// <summary>The picture, the numbers and a few lines, and every answer in sight. Nobody has to scroll, not even with the largest text.</summary>
    private async Task CheckTheEnd(string picture)
    {
        await Photograph(picture);
        Rect2 screen = main.GetViewport().GetVisibleRect();
        foreach (string answer in (string[])["New game", "Load (F9)", "Journal", "See the world", Dialog.Quit])
        {
            Check(screen.Encloses(ButtonNamed(answer).GetGlobalRect()), $"{picture}: \"{answer}\" is in sight");
        }

        Check(StoryLines.Length is >= 3 and <= 5, $"{picture}: a few lines sum up the game, not {StoryLines.Length}");
        Check(((string[])["turns", "battles won", "battles lost", "places held", "strongest army"]).All(number => WordsInDialog().Contains(number)), $"{picture}: the end counts what the game was");
        ScrollContainer page = Find<ScrollContainer>(main.Dialog).Single();
        float height = page.GetChild<Control>(0).Size.Y;
        Check(height <= page.Size.Y, $"{picture}: all {height} points of the end show at once in {page.Size.Y}");
    }

    private void CheckTitle(string title) => Check(main.Dialog.Visible && WordsInDialog().First() == title, $"the window says \"{title}\"");

    private static Chronicle Of(GameSession session) => session.Truth.State.Players[session.HumanPlayer].Chronicle;

    /// <summary>Loading shows that the story is in the saved game, and that the player has read what the map told.</summary>
    private async Task<GameSession> LiveThroughALongGame()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        LiveThrough(session);
        int lines = Of(session).Entries.Count;
        await SaveAndLoad();
        Check(lines > 25 && Of(main.Session!).Entries.Count == lines, "a saved game keeps its story");
        return main.Session!;
    }

    /// <summary>As if the player had fought and conquered for many turns, all over the map.</summary>
    private static void LiveThrough(GameSession session) => Arrange(session, () =>
    {
        CampaignState state = session.Truth.State;
        Chronicle chronicle = Of(session);
        int rival = 1 - session.HumanPlayer;
        Site[] sites = [.. state.Sites.Where(site => site.Owner == Player.Nobody).OrderBy(site => session.Truth.Map.Grid.Distance(site.Position, session.HumanStart))];
        Site[] small = [.. sites.Where(site => session.Truth.PlaceOf(site).Kind is PlaceKind.Village or PlaceKind.Hamlet)];
        Site[] lairs = [.. sites.Where(site => session.Truth.PlaceOf(site).Kind == PlaceKind.Lair)];
        Site temple = sites.First(site => session.Truth.PlaceOf(site).Kind == PlaceKind.Temple);
        ChroniclePlace capital = Named(state.Sites.Single(site => site.Owner == session.HumanPlayer));
        List<ChronicleEntry> all =
        [
            .. small.Take(12).Select((site, number) => new ChronicleEntry(3 + (4 * number), ChronicleKind.PlacesTaken, [Named(site), .. number % 3 == 0 ? [Named(small[^(number + 1)])] : (ChroniclePlace[])[]], number > 8 ? rival : Player.Nobody)),
            .. small.Take(3).Select((site, number) => new ChronicleEntry(26 + (9 * number), ChronicleKind.PlacesLost, [Named(site)], number == 1 ? Player.Nobody : rival)),
            Battle(4, Named(lairs[0]), Player.Nobody, isAttack: true, isWon: true, new ArmyForce(310, 6, 40, 9), new ArmyForce(240, 3, 24, 24)),
            Battle(19, Named(lairs[1]), Player.Nobody, isAttack: true, isWon: false, new ArmyForce(520, 7, 52, 31), new ArmyForce(610, 5, 18, 6)),
            Battle(33, capital, rival, isAttack: false, isWon: false, new ArmyForce(1240, 8, 61, 61), new ArmyForce(1910, 8, 58, 22)),
            Battle(37, capital, rival, isAttack: true, isWon: true, new ArmyForce(2130, 8, 66, 17), new ArmyForce(1480, 8, 47, 47)),
            Battle(52, Named(small[4]) with { IsNear = true }, rival, isAttack: false, isWon: true, new ArmyForce(3020, 8, 70, 28), new ArmyForce(2760, 8, 64, 49)),
            new(6, ChronicleKind.TownTaken, [Named(temple)]),
            new(11, ChronicleKind.FirstHero, [capital], Units: ["Mage"]),
            new(16, ChronicleKind.CreaturesCalled, [Named(temple)], Units: ["Lion"]),
            new(28, ChronicleKind.VillageGrew, [Named(small[2])]),
            new(33, ChronicleKind.TownLost, [capital], rival, IsFirstTown: true),
            new(33, ChronicleKind.LordFell, [capital], rival),
            new(34, ChronicleKind.LordFollowed, Units: ["Captain"]),
            new(37, ChronicleKind.TownTaken, [capital], rival, IsAgain: true),
            new(41, ChronicleKind.CreaturesCalled, [Named(temple)], Units: ["Sun Rider"]),
            new(44, ChronicleKind.TownSeenTaken, [Named(temple)], rival),
        ];
        state.Turn = TurnsOfALongGame;

        // The map has explained the game long ago.
        List<JournalEntry> journal = state.Players[session.HumanPlayer].Journal;
        journal.AddRange(state.Events.Where(planned => (planned.When.Player ?? session.HumanPlayer) == session.HumanPlayer && !journal.Exists(entry => entry.Event == planned.Id))
            .Select((planned, number) => new JournalEntry(1 + number, planned.Id)).ToList());
        chronicle.Entries.AddRange(all.OrderBy(entry => entry.Turn));
        (chronicle.BattlesWon, chronicle.BattlesLost, chronicle.MostPlaces, chronicle.StrongestArmy) = (23, 4, 17, new ArmyForce(3480, 8, 74));

        ChroniclePlace Named(Site site) => new(site.Position, site.Name, IsPlain: site.Name == session.Truth.PlaceOf(site).Name, IsHome: site.Owner == session.HumanPlayer);

        static ChronicleEntry Battle(int turn, ChroniclePlace place, int who, bool isAttack, bool isWon, ArmyForce ours, ArmyForce theirs) =>
            new(turn, ChronicleKind.Battle, [place], who, Battle: new ChronicleBattle(isAttack, isWon, ours, theirs));
    });
}
