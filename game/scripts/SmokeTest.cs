using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Plays the real interface with real clicks and keys, but without a player:
/// <c>godot --headless --path game -- --smoke-test</c>. The exit code says if it worked. With
/// <c>--screenshots=folder</c>, and without <c>--headless</c>, it also saves pictures on the way. It has its
/// own options and its own save file, so it leaves those of the player alone.
/// </summary>
internal sealed partial class SmokeTest(Main main, string? pictures)
{
    /// <summary>The options of the command line that ask for a test.</summary>
    private const string OfTheGame = "--smoke-test";
    private const string OfTheWindow = "--window-test";

    /// <summary>With <c>--part=2/4</c> it plays only the second of its four parts, so that several computers can share the work.</summary>
    private const string OfAPart = "--part=";
    private const double TimeLimitSeconds = 60;
    private static readonly Vector2I SmallScreen = new(1366, 768);

    /// <summary>Everything that the test saves lies in here, and goes away at the end.</summary>
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), $"covenant-test-{Guid.NewGuid()}");

    /// <summary>Whether whoever started the program wants it to test itself.</summary>
    public static bool IsWanted => OS.GetCmdlineUserArgs().Any(argument => argument is OfTheGame or OfTheWindow);

    /// <summary>Has to come before the first screen, which looks for the last game.</summary>
    public static void KeepAwayFromSaves()
    {
        GameSession.QuickSave = Path.Combine(Folder, "quick.save.json");
        GameSession.AutoSave = Path.Combine(Folder, "auto.save.json");
        GameSession.OwnMaps = Path.Combine(Folder, "maps");
        Directory.CreateDirectory(Folder);
    }

    /// <summary>From this height on, the strip of a town has room for all recruits. CI takes the pictures on such a screen.</summary>
    private const int LargeScreen = 900;

    public static async void Run(Main main)
    {
        const string Option = "--screenshots=";
        string? pictures = Array.Find(OS.GetCmdlineUserArgs(), argument => argument.StartsWith(Option, StringComparison.Ordinal))?[Option.Length..];

        // An exception in an async void method would end the program without a useful exit code.
#pragma warning disable CA1031
        try
        {
            SmokeTest test = new(main, pictures);
            await (OS.GetCmdlineUserArgs().Contains(OfTheWindow) ? test.MoveTheWindow() : test.Play());

            // The engine mixes sounds on a thread of its own. If the game closes before that thread has let go of the last ones, the
            // engine now and then logs an error about it, and the checks fail for no reason.
            main.Sounds.Unload();
            await main.ToSignal(main.GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
            GD.Print("SMOKE TEST PASSED");
            main.GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr($"SMOKE TEST FAILED: {error}");
            main.GetTree().Quit(1);
        }
        finally
        {
            Directory.Delete(Folder, recursive: true);
        }
#pragma warning restore CA1031
    }

    private async Task Play()
    {
        if (DisplayServer.GetName() == "headless")
        {
            // Without a window the screen is tiny. Use the size of a small laptop to check the layout.
            main.GetTree().Root.Size = SmallScreen;
        }

        GD.Seed(1);
        if (OS.GetCmdlineUserArgs().Contains("--scenery-only"))
        {
            await WatchThePlaces();
            return;
        }

        Settings.BattleSpeed = Settings.FastestSpeed;
        main.GetTree().ProcessFrame += WatchTheDead;
        Func<Task>[] parts = [PlayTheFirstTurns, PlayBattles, PlayWithPeopleAndHeroes, PlayToTheEnd];
        string? wanted = Array.Find(OS.GetCmdlineUserArgs(), argument => argument.StartsWith(OfAPart, StringComparison.Ordinal))?[OfAPart.Length..];
        int[] numbers = [.. Enumerable.Range(1, parts.Length).Where(number => wanted is null || wanted == $"{number}/{parts.Length}")];
        Check(numbers.Length > 0, $"there is a part {wanted}, and all {parts.Length} of them are played");
        foreach (int number in numbers)
        {
            ulong start = Time.GetTicksMsec();
            if (number > 1)
            {
                main.StartSession(NewGame("Order"));
            }

            await parts[number - 1]();
            CheckTheDead();
            GD.Print($"Part {number} of {parts.Length} took {(Time.GetTicksMsec() - start) / 1000} s.");
        }
    }

    /// <summary>A short check for a pack with pictures of places. It needs no input and no screenshots.</summary>
    private async Task WatchThePlaces()
    {
        await NextFrames();
        Check(main.Dialog.Visible && main.Session is null, "the first menu is open");
        CheckTheNameOfTheGame();
        GD.Print($"Menu ready at {Time.GetTicksMsec()} ms, display {DisplayServer.GetName()}, audio {AudioServer.GetDriverName()}.");
        GameContent content = GameSession.LoadContent();
        IReadOnlyDictionary<(string Place, string? Culture, string? Terrain), SceneryDef> pictures = SceneryFiles.In(ContentLoader.PacksIn(GameSession.ContentFolder));
        MapFile map = GameSession.LoadMaps(content).First(candidate => candidate.Sites.Any(site => PictureOf(candidate, site) is not null));
        foreach (((string kind, string? _, string? terrain), SceneryDef picture) in pictures)
        {
            // Nobody has to draw a map for every terrain with a picture of its own. The last place with an ordinary one moves there.
            if (terrain is not null && !map.Sites.Any(site => PictureOf(map, site) == picture)
                && map.Sites.LastOrDefault(site => site.Place == kind && PictureOf(map, site)?.Terrains is null) is { } last)
            {
                map = map with { Rows = [.. map.Rows.Select((row, y) => y == last.Y ? $"{row[..last.X]}{map.Legend.First(land => land.Value == terrain).Key}{row[(last.X + 1)..]}" : row)] };
            }
        }

        // One place with a gate in its picture gets a road that comes to it. The world has none of its own before a game begins.
        using MapScenery scenery = new();
        MapSite? gated = map.Sites.FirstOrDefault(site => PictureOf(map, site)?.Road is not null);
        GridPoint gate = gated is null ? default : GateOf(gated);
        if (gated is not null)
        {
            char road = map.Legend.First(land => land.Value == "base:road").Key[0];
            char grass = map.Legend.First(land => land.Value == "base:grass").Key[0];
            Torus grid = new(map.Rows[0].Length, map.Rows.Count);
            GridPoint[] way = [default, gate, new GridPoint(gate.X + Math.Sign(gate.X), gate.Y + Math.Sign(gate.Y))];
            map = map with { Rows = [.. map.Rows.Select((row, y) => new string([.. row.Select((land, x) => LandAt(grid.Delta(new GridPoint(gated.X, gated.Y), new GridPoint(x, y)), land))]))] };

            char LandAt(GridPoint away, char land) => Math.Max(Math.Abs(away.X), Math.Abs(away.Y)) > 3 ? land : way.Contains(away) ? road : grass;
        }

        GameSession session = GameSession.OnMap(content, map, start: 0, seed: 1, content.Rules.Difficulties.First(level => level.IsFair));
        main.StartSession(session);
        SeeEverything(session);
        if (gated is not null)
        {
            GridPoint at = new(gated.X, gated.Y);
            main.World.Focus(at);
            await NextFrames();
            Land end = main.World.LandOf(main.World.Grid.Offset(at, gate));
            Check(end is { RoadEnd: not null, IsRoadPainted: false }, $"the road ends at the gate of {gated.Place}");
            Check(gate == default || main.World.LandOf(at) is { RoadEnd: null, IsRoadPainted: true }, $"the picture of {gated.Place} shows the road behind its gate");
            GD.Print($"Scenery {gated.Place} at {gated.X},{gated.Y} has its gate at {gate}, and the road ends at {end.RoadEnd} on that tile.");
        }

        foreach (MapSite site in map.Sites.Where(site => PictureOf(map, site)?.Atlas is not null).DistinctBy(site => (site.Place, PhaseOf(site))))
        {
            int phase = PhaseOf(site);
            main.World.Focus(new GridPoint(site.X, site.Y));
            await NextFrames();
            Check(main.World.IsVisibleInTree(), "the world is on screen");
            MapScenery shown = main.World.PlacePictures;
            (int first, byte[] before) = shown.Sample(site.Place, phase);
            await WaitUntil(() => shown.FrameOf(site.Place, phase) != first);
            (int next, byte[] after) = shown.Sample(site.Place, phase);
            Check(!before.AsSpan().SequenceEqual(after), "the pictures in the moving part differ");
            GD.Print($"Scenery {site.Place} at {site.X},{site.Y} on the world map at {Time.GetTicksMsec()} ms, atlas of {PictureOf(map, site)!.Atlas!.Frames} frames, phase {phase}, distinct cells {first} and {next}.");
        }

        foreach (MapSite site in map.Sites.Where(site => PictureOf(map, site) is not null).DistinctBy(site => PictureOf(map, site)))
        {
            SceneryDef picture = PictureOf(map, site)!;
            GridPoint at = new(site.X, site.Y);
            Site place = session.Truth.State.Sites.Single(other => other.Position == at);
            foreach (string? building in (picture.GrownBy ?? []).Prepend(null))
            {
                Arrange(session, () => place.Buildings.AddRange(building is null ? [] : [building]));
                main.World.Focus(at);
                await NextFrames();
                int tier = picture.TierWith(place.Buildings);
                IReadOnlyList<int> shown = main.World.PlacePictures.TiersOf(picture);
                Check(shown.Contains(tier), $"{site.Place} at {at} shows its picture {tier} of {Path.GetFileName(Path.GetDirectoryName(picture.Tiers[1]))}, not {string.Join(" and ", shown)}");
                GD.Print($"Scenery {site.Place} at {site.X},{site.Y} on {TerrainsOf(map, site)[0]} shows picture {tier} of {Path.GetFileName(Path.GetDirectoryName(picture.Tiers[1]))}, {main.World.PlacePictures.WidthOf(picture):0} points wide, with {building ?? "what stood there"}.");
            }
        }

        GridPoint GateOf(MapSite site)
        {
            Vector2 point = Ground.FromView(scenery.RoadTo(content.Places[site.Place], map.BuildersOf(site)?.Culture, TerrainsOf(map, site))!.Value) / TileView.Step;
            return new GridPoint(Mathf.RoundToInt(point.X), Mathf.RoundToInt(point.Y));
        }

        static int PhaseOf(MapSite site) => (int)(LandPainter.HashOf(site.X, site.Y) % 8);

        IReadOnlyList<string> TerrainsOf(MapFile world, MapSite site) => SceneryFiles.TerrainsAround(
            new Torus(world.Rows[0].Length, world.Rows.Count), new GridPoint(site.X, site.Y), tile => content.Terrains[world.Legend[$"{world.Rows[tile.Y][tile.X]}"]]);

        SceneryDef? PictureOf(MapFile world, MapSite site) => pictures.For(site.Place, world.BuildersOf(site)?.Culture, TerrainsOf(world, site));
    }

    /// <summary>Everything from the first screen on. The other parts begin in a game, and none needs what happened in the one before it.</summary>
    private async Task PlayTheFirstTurns()
    {
        await ChooseNothingYet();
        ReadEveryName();
        await MakeAMap();
        await LeadAFactionOfTheirOwn();
        await ChooseWhoIsThere(string.Empty);
        await ClickOnWhatOverlaps();
        await ReadTheBanners();
        await AskTheMap();
        await FollowTheList();
        await ReadTheListBesideTheCards();
        await ReadHowToWin();
        await CallTheFirstCreatures();
        await ReadWhereTheGoldGoes();
        await WatchAMarch();
        await ArriveAtPlaces();
        await ZoomAllTheWayOut();
        await SeeTheSameLandAgain();
        await FindTheMenu();
        await ClickOnTheFirstArmy();
        await EndATurnWithMuchToDo();
        await WatchTheRival();
        await LeaveAtBadMoments();
        await MarchOnByItself();
        await GiveUnderPressure();
    }

    private async Task PlayBattles()
    {
        await FightWithPictures();
        await LookAtAllCreatures();
        await TeaseAnArmy();
        await LookAtEveryField();
        await LookAtEveryWeapon();
        await LookAtEliteSquads();
        await LookAtEveryCulture();
        await LookAtTheLandOfEveryHome();
        await FightShieldsWithBothHands();
        await FightWithEverybody(string.Empty);
        await LeadLargeArmies(string.Empty);
        await StartAtTheLowerEnd();
        await FightInADen(string.Empty);
        await FightForACapital(string.Empty);
        await StandAloneAgainstMany();
        await SurroundAGiant();
        await ThrowPots();
        await FaceABreath();
        await LetMountsGo();
        await LeadByHand();
        await UseAbilities(string.Empty);
        await LearnInALibrary(string.Empty);
        await FightInACrowd(string.Empty);
        await OpenAGameFromBefore();
        await WaitForNobody();
        await AttackThoseWhoDefendTheirHomes(string.Empty);
        await WinALordOver(string.Empty);
        await AttackAndWin();
        await RecruitAndJoin();
        await BuildSeveralThings(string.Empty);
        await AimAtBuildings(string.Empty);
        await LeaveTheLordBehind();
        await RuleOtherPeople();
    }

    private async Task PlayWithPeopleAndHeroes()
    {
        await SendFollowersByHand();
        await ReadWhatIsMissing(string.Empty);
        await LeadThePeopleOfATown(string.Empty);
        await LookCloselyAtRecruits(string.Empty);
        await ReadTitlesOfAPeople(string.Empty);
        await ReadWhereNothingIsTold();
        await WithTheLargestText(async () =>
        {
            await LookCloselyAtRecruits("large-");
            await ReadTitlesOfAPeople("large-");
        });
        await SendFollowersToWork(string.Empty);
        await LetAVillageGrow(string.Empty);
        await OwnHamlets();
        await HireMercenariesAndTrade();
        await DealOnTheRoad(string.Empty);
        await HearOfFollowersOnTheirWay();
        await FindANewLord();
        await BeRaided();
        await FindAnArtifact();
        await FreeCaptives(string.Empty);
        await ChooseSkills(string.Empty);
        await HearOfSkills();
        await DoDeeds(string.Empty);
        await LookAtBetterWeapons();
        await FindASet(string.Empty);
        await EquipAnArmy(string.Empty);
        await EnchantAnArmy(string.Empty);
        await UseWorkshops(string.Empty);
        await UseEliteSquads(string.Empty);
        await HaveHealersHelp(string.Empty);
        await StudyAtASchool(string.Empty);
        await HearOfOthers(string.Empty);
        await ScryForOthers(string.Empty);
        await LoseAHeroInAVictory(string.Empty);
        await BuyASet(string.Empty);
        await SeeALairGrow();
        await SeeALairWithRoomForOne();
        await HearOfEverybody(string.Empty);
        await WithTheLargestText(() => HearOfEverybody("large-"));
    }

    private async Task PlayToTheEnd()
    {
        await BeAttackedAndLose();
        await LoseAPlace(isCapital: false);
        await TakeAnOpenPlace();
        await RetreatInTime();
        await WinTheGame();
        await ReadTheStoryOfALongGame(string.Empty);
        await StartEveryGame();
        await LearnTheGame();
        await PlayWithLargerText();
        await TakeOverAFastBattle();
        await Choose("Continue");
        await FightWithEverybody("large-");
        await LeadLargeArmies("large-");
        await FightInADen("large-");
        await FightForACapital("large-");
        await ChooseWhoIsThere("large-");
        await UseAbilities("large-");
        await LearnInALibrary("large-");
        await FightInACrowd("large-");
        await DoDeeds("large-");
        await WinALordOver("large-");
    }

    private async Task ChooseNothingYet()
    {
        await Photograph("start");
        CheckTheNameOfTheGame();
        Check(!ButtonsNamed("Continue").Any() && ButtonNamed("Load (F9)").Disabled && ButtonNamed("First Steps").Text == "First Steps\nStart here, it explains the game", "whoever plays for the first time reads where to start");
        await Press(Key.Enter);
        await Press(Key.F5);
        await Press(Key.Escape);
        Check(main.Dialog.Visible && main.Session is null && ButtonNamed("First Steps").IsVisibleInTree(), "nothing happens before a game is chosen");
        await Press(Key.F1);
        Check(WordsInDialog().Contains("Next army"), "F1 shows the controls before a game, too");
        await Choose(HowToPlay.Title);
        Check(WordsInDialog().Any(text => text.StartsWith("You win when no rival is left.", StringComparison.Ordinal)), "one page explains how to play");
        await Photograph("how-to-play");
        Check(main.GetViewport().GetVisibleRect().Size.Y < LargeScreen || Find<ScrollContainer>(main.Dialog).All(page => !page.GetVScrollBar().Visible), "on a large screen all of it is in sight at once");
        await Press(Key.Enter);
        Check(WordsInDialog().Contains("Next army"), "that page leads back to the controls");
        await Press(Key.Escape);
        await EnlargeTheFirstScreen();

        // An empty file is as broken as a file can be.
        await File.WriteAllTextAsync(GameSession.QuickSave, string.Empty);
        await Press(Key.F9);
        await Photograph("broken-save");
        await Choose("Back");
        await FailToContinue("This saved game is damaged and cannot be loaded.");
        File.Delete(GameSession.QuickSave);
        await Press(Key.F9);
        await Photograph("no-save");
        await Choose("Back");
        await File.WriteAllTextAsync(GameSession.AutoSave, """{ "formatVersion": 1 }""");
        await ShowFirstScreenAgain();
        await FailToContinue("another version of the game");

        // The player saved on turn 5, and the game by itself on turn 12.
        GameSession last = NewGame("Order");
        foreach ((string file, int turn) in ((string, int)[])[(GameSession.QuickSave, 5), (GameSession.AutoSave, 12)])
        {
            last.Truth.State.Turn = turn;
            last.RenewView();
            Check(last.Save(file) is null, "the game can be saved");
        }

        Check(Directory.GetFiles(OlderSaves.Folder).Select(File.ReadAllText).SequenceEqual(["""{ "formatVersion": 1 }"""]), "a save that this version cannot read is kept when a new game takes its place");
        OlderSaves.KeepThoseOfTheBuildBefore();
        OlderSaves.KeepThoseOfTheBuildBefore();
        Check(Directory.GetFiles(OlderSaves.Folder).Count(file => SaveFile.Describe(file) is not null) == 2, "a new build keeps both saves of the one before, and only once");

        File.SetLastWriteTimeUtc(GameSession.AutoSave, DateTime.UtcNow.AddDays(-1));
        await ShowFirstScreenAgain();
        Check(ButtonNamed("Continue").Text == "Continue\nOrder, turn 5", "the first screen offers the newer save, whoever made it");
        await File.WriteAllTextAsync(GameSession.QuickSave, "{");
        await ShowFirstScreenAgain();
        Check(ButtonNamed("Continue").Text == "Continue\nOrder, turn 12", "and the older one if the newer one is broken");
        await Photograph("start-again");

        // The same for the content, which people are invited to change.
        (string content, GameSession.ContentFolder) = (GameSession.ContentFolder, Path.Combine(Path.GetTempPath(), "covenant-no-content"));
        await Press(Key.F9);
        await Choose("Back");
        await Photograph("broken-content");
        await Choose("Try again");
        GameSession.ContentFolder = content;
        await Choose("Try again");
        Check(main.Session is null && ButtonNamed("First Steps").IsVisibleInTree(), "repaired content leads to the choice");

        async Task FailToContinue(string reason)
        {
            await Choose("Continue");
            Check(WordsInDialog().Contains("Loading failed") && WordsInDialog().Any(text => text.Contains(reason, StringComparison.Ordinal)), $"the player reads why the game cannot go on: {string.Join(" / ", WordsInDialog())}");
            await Choose("Back");
            Check(main.Session is null && ButtonNamed("First Steps").IsVisibleInTree(), "a save that cannot be loaded leads back to the choice");
        }

        await SeeItLoad();

        // Nothing is told and nothing can be done until the game is there, and then the player reads that it is broken.
        async Task SeeItLoad()
        {
            Tell(Key.F9);
            Check(main.Dialog is { IsLoading: true, Visible: true } && WordsInDialog().SequenceEqual(["Loading the game"]), $"a sign says that the game is loading, not \"{string.Join(" / ", WordsInDialog())}\"");
            foreach (Key key in (Key[])[Key.F9, Key.F5, Key.F1, Key.Escape, Key.Enter])
            {
                Tell(key);
            }

            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
            Check(main.Dialog.IsLoading && WordsInDialog().SequenceEqual(["Loading the game"]), "it stays until somebody can have seen it, and no key does anything meanwhile");
            await SavePicture("loading");
            await NextFrames();
            Check(WordsInDialog().Contains("Loading failed"), "after that the game goes on");
            await Choose("Back");
        }

        async Task ShowFirstScreenAgain()
        {
            await Press(Key.F1);
            await Press(Key.Escape);
        }
    }

    /// <summary>It stands there in letters, or as the picture of a pack that brings one, and never twice.</summary>
    private void CheckTheNameOfTheGame()
    {
        Rect2 screen = main.GetViewport().GetVisibleRect();
        bool isPicture = TitleFile.In(ContentLoader.PacksIn(GameSession.ContentFolder)) is not null;
        bool isWritten = Find<Label>(main.Dialog.Panel).Any(label => label.IsVisibleInTree() && label.Text.Replace('\n', ' ') == TitlePage.NameOfTheGame.Replace('\n', ' '));
        Check(isWritten == !isPicture, "the first screen says the name of the game unless a pack shows it");
        TextureRect[] pictures = [.. Find<TextureRect>(main.Dialog.Panel).Where(picture => picture.IsVisibleInTree())];
        Check(pictures.Length == (isPicture ? 1 : 0) && pictures.All(picture => screen.Encloses(picture.GetGlobalRect()) && picture.Size is { X: > 60, Y: > 20 }), $"that picture fits: {string.Join(", ", pictures.Select(picture => picture.GetGlobalRect()))}");
    }

    /// <summary>All of it has to fit, even with the largest text.</summary>
    private async Task EnlargeTheFirstScreen()
    {
        Window window = main.GetTree().Root;
        await Choose("Options");
        await EnlargeTheText();
        await Choose("Back");
        await Photograph("large-start");
        CheckTheNameOfTheGame();
        Rect2 screen = main.GetViewport().GetVisibleRect();
        Check(((string[])["First Steps", "First Steps with other factions", "Random world", "Your own maps", "Load (F9)", "Options", "Help and controls (F1)", "Quit"]).All(name => screen.Encloses(ButtonNamed(name).GetGlobalRect())), "the whole first screen shows with the largest text");
        Settings.InterfaceScale = 1;
        window.EmitSignal(Viewport.SignalName.SizeChanged);
        await NextFrames();
    }

    /// <summary>The game that saved itself goes on, saves itself again, and does not mind when that fails. It never touches what the player has saved.</summary>
    private async Task GoOnWithTheLastGame()
    {
        await Press(Key.Enter);
        GameSession session = main.Session!;
        CampaignState state = session.Truth.State;
        Check(state.Turn == 12 && main.IsPlayersTurn, "Enter goes on with the last game");
        await Press(Key.Enter);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(SaveFile.Describe(GameSession.AutoSave) is { Leader: "Order", Turn: 13 } && session.LastSaved == (13, true), "the game saves itself when a turn begins");

        Army army = session.HumanArmies.Single();
        await SendTo((await OpenTilesNear(session.Truth, army.Position)).First());
        CloseTheWindow();
        Check(GameSession.Load(GameSession.AutoSave).Truth.State.Hash() == state.Hash() && session.LastSaved == (13, false), "whoever closes the window can go on in the middle of the turn");

        // Nobody can write into a file as if it were a folder.
        (string file, GameSession.AutoSave) = (GameSession.AutoSave, Path.Combine(GameSession.QuickSave, "auto.save.json"));
        await Press(Key.Enter);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(state.Turn == 14, "the game goes on when it cannot save itself");
        await Press(Key.Escape);
        await Choose("Save and quit");
        await Photograph("saving-failed");
        Check(WordsInDialog().Any(text => text.Contains("You can go on playing. The last save is from turn 13.", StringComparison.Ordinal)), "whoever wants to save and quit reads what is wrong, and what they would lose");
        await Choose("Back");
        Check(ButtonNamed("Save and quit").IsVisibleInTree(), "and can stay");
        GameSession.AutoSave = file;
        Check(SaveFile.Describe(file)!.Turn == 13 && await File.ReadAllTextAsync(GameSession.QuickSave) == "{", "what was saved before is as it was");
        await Choose("New game");
    }

    /// <summary>Everything on the map is larger than its tile. A click on any part that shows means the tile it stands on.</summary>
    private async Task ClickOnWhatOverlaps()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        GridPoint behind = session.Truth.Map.Grid.Offset(capital.Position, new GridPoint(-1, -1));
        Arrange(session, () => army.Position = behind);
        foreach (string part in (string[])["name", "walls", "yard"])
        {
            await ClickOnArmy(behind);
            Check(main.World.Selected == army && main.Place is null, "a click on an army right behind a town means the army");
            await LookAt(capital.Position);
            await Click(part switch
            {
                // A pack may have a picture of the town, and then the name stands below that.
                "name" => main.World.Names.Single(name => name.Name == capital.Name).Box.GetCenter(),
                "walls" => main.World.ToScreen(capital.Position, above: -12, aside: -40),
                _ => main.World.ToScreen(capital.Position),
            });
            Check(main.Place?.Id == capital.Id, $"a click on the {part} of a town means the town");
        }

        await Photograph("behind-the-town");
        GridPoint beside = (await OpenTilesNear(session.Truth, capital.Position)).First();
        await ClickOn(beside, with: MouseButton.Right);
        Check(main.World.Plan?.Path.Destination == beside, "a click beside them means the ground");

        // Two armies on neighbouring tiles, far from everything else. The second one hides a side of the first.
        Torus grid = session.Truth.Map.Grid;
        CampaignState state = session.Truth.State;
        GridPoint left = grid.TilesWithin(capital.Position, session.Content.Rules.Sight.Homeland)
            .First(tile => grid.TilesWithin(tile, 4 * Torus.StraightStep).All(near => session.Truth.Map.TerrainAt(near).IsPassable && session.Truth.SiteAt(near) is null && session.Truth.ArmyAt(near) is null));
        Army front = new() { Id = state.TakeId(), Owner = session.HumanPlayer, Position = grid.Offset(left, new GridPoint(1, 0)), Squads = [Squad.Fresh(session.Content, state.TakeId(), "base:heavy-infantry", level: 1)] };
        Arrange(session, () =>
        {
            army.Position = left;
            state.Armies.Add(front);
        });
        await ClickOnArmy(left);
        Check(main.World.Selected == army, "an army beside another one can be clicked where it shows");
        await Click(main.World.ToScreen(left, above: 20, aside: 12));
        Check(main.World.Selected == front, "a click where two armies overlap means the one in front");
        await Photograph("side-by-side");
    }

    /// <summary>
    /// From far away the screen shows nearly the whole world. Still no tile may show twice, and what stands on a tile has to be
    /// drawn where the mouse finds that tile. The smallest map on a large screen shows larger than any other one is ever shown.
    /// Godot reports what goes wrong there only in the log, which fails the test as well.
    /// </summary>
    private async Task ZoomAllTheWayOut()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await LookAt(session.HumanPlaces.Single().Position);
        Rect2 screen = main.GetViewport().GetVisibleRect();
        for (int turn = 0; turn < 40; turn++)
        {
            await Click(screen.GetCenter(), MouseButton.WheelDown);
        }

        await Photograph("far-away");
        foreach (Vector2 corner in (Vector2[])[screen.Position, new(screen.End.X, screen.Position.Y), screen.End, new(screen.Position.X, screen.End.Y), screen.GetCenter()])
        {
            Check(main.World.IsDrawnAt(corner), $"the tile at {corner} is drawn there from far away, and not on the other side of the screen");
        }

        if (DisplayServer.GetName() != "headless")
        {
            return;
        }

        MapFile map = session.Map;
        IReadOnlyList<MapStart> starts = [map.Starts[0] with { X = 4, Y = 4 }, map.Starts[1] with { X = 20, Y = 20 }];
        MapFile small = MapEditor.Blank("Small", MapFile.SmallestSize) with { Starts = starts };
        main.GetTree().Root.Size = new Vector2I(1920, 1080);
        main.StartSession(GameSession.OnMap(session.Content, small, start: 0, seed: 1, session.Content.Rules.Difficulties.First(level => level.IsFair)));
        await NextFrames();
        screen = main.GetViewport().GetVisibleRect();
        await Click(screen.GetCenter(), MouseButton.WheelUp);
        await Click(screen.GetCenter(), MouseButton.WheelDown);
        Check(main.World.IsDrawnAt(screen.Position) && main.World.IsDrawnAt(screen.End), "the smallest map never shows a tile twice either");
        main.GetTree().Root.Size = SmallScreen;
        await NextFrames();
    }

    private async Task WatchTheRival()
    {
        GameSession session = NewGame("Order");
        CampaignState state = session.Truth.State;
        main.StartSession(session);
        await Press(Key.Enter, withAlt: true);
        Check(state.Turn == 1 && main.IsPlayersTurn && Settings.IsFullScreen, "Alt+Enter fills the screen and does not end the turn");
        await Press(Key.F11);
        Check(!Settings.IsFullScreen, "F11 goes back to the window");

        GridPoint inView = session.HumanArmies.Single().Position;
        Vector2 middle = main.GetViewport().GetVisibleRect().GetCenter();
        Vector2 before = main.World.ToScreen(inView);
        await MoveMouse(middle, new Vector2(40, 20), MouseButtonMask.Right);
        Check(main.World.ToScreen(inView).DistanceTo(before + new Vector2(40, 20)) < 0.1f, "the map follows the mouse while the right button is down");
        await Click(middle, MouseButton.Right, release: false);
        await MoveMouse(middle, new Vector2(40, 20), 0);
        Check(main.World.ToScreen(inView).DistanceTo(before + new Vector2(40, 20)) < 0.1f, "the map lets go of the mouse even if it never saw the release");

        await PushTheEdges(inView);

        // The army of the player stays in the middle of the screen while the rival moves out of sight.
        Check(session.View.FindArmy(RivalOf(session).Id) is null, "the rival is out of sight");
        main.World.Focus(inView);
        before = main.World.ToScreen(inView);
        await Press(Key.Enter);
        await WaitUntil(
            () =>
            {
                Check(main.World.ToScreen(inView).IsEqualApprox(before), "the camera does not give away what the rival does out of sight");
                return main.IsPlayersTurn;
            },
            "the rival has finished its first turn");
        Check(state.Turn == 2, "the first round is over");
        Check(SaveFile.Describe(GameSession.AutoSave) is { Leader: "Order", Turn: 2 }, "from its second turn on, a new game takes the place of the one before");

        // A scout who is too strong to be attacked. The rival is half a world away, where the shortest way flips over.
        Torus grid = session.Truth.Map.Grid;
        GridPoint place = RivalOf(session).Position;
        Squad[] strong = [.. Enumerable.Range(0, 12).Select(_ => Squad.Fresh(session.Content, state.TakeId(), "base:heavy-cavalry", level: 5))];
        Arrange(session, () => state.Armies.Add(new Army { Id = state.TakeId(), Owner = session.HumanPlayer, Position = grid.Offset(place, new GridPoint(4, 4)), Squads = [.. strong] }));
        await ClickOn(place);
        await Photograph("scout");
        int steps = 0;
        await Press(Key.Enter);
        await WaitUntil(
            () =>
            {
                GridPoint now = RivalOf(session).Position;
                bool isInSight = session.View.IsInSight(place) && session.View.IsInSight(now);
                Check(grid.StepsBetween(place, now) <= 2 || !isInSight, $"the rival does not jump from {place} to {now} before the eyes of the scout");
                steps += now == place ? 0 : 1;
                place = now;
                return main.IsPlayersTurn;
            },
            "the rival has finished its turn");
        Check(steps > 1 && place == RivalOf(session).Position, "the rival walks to its goal step by step");
    }

    /// <summary>Whoever leaves can go on where they were, but a look at an old save costs nobody the game that saved itself.</summary>
    private async Task LeaveAtBadMoments()
    {
        File.Delete(GameSession.AutoSave);
        GameSession session = NewGame("Order");
        CampaignState state = session.Truth.State;
        GridPoint start = session.HumanArmies.Single().Position;
        Arrange(session, () => state.Events.Add(new MapEvent("own:omen", "An omen", start.X, start.Y, new EventCause(Turn: 2), new EventEffect("A star falls."))));
        main.StartSession(session);
        await SendTo((await OpenTilesNear(session.Truth, start)).First());
        ulong done = state.Hash();
        await Press(Key.Enter);
        await WaitUntil(() => main.Dialog.Visible);
        Check(state.Turn == 2 && WordsInDialog().Contains("An omen") && Saved() == done, "whoever leaves while the others move can go on at the end of their own turn");
        CloseTheWindow();
        Check(Saved() == state.Hash(), "whoever leaves while they read the news has the new turn already");
        await Choose("Continue");

        foreach ((string leader, int turn, string file) in ((string, int, string)[])[("Chaos", 12, GameSession.AutoSave), ("Order", 5, GameSession.QuickSave)])
        {
            GameSession game = NewGame(leader);
            game.Truth.State.Turn = turn;
            game.RenewView();
            Check(game.Save(file) is null, "the game can be saved");
        }

        await Press(Key.F9);
        CloseTheWindow();
        Check(SaveFile.Describe(GameSession.AutoSave) is { Leader: "Chaos", Turn: 12 }, "a look at an old save does not take the place of the last game");
        await Press(Key.Enter);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(SaveFile.Describe(GameSession.AutoSave) is { Leader: "Order", Turn: 6 }, "whoever plays on from it does");
        await SaveAndLoad();
        await SendTo((await OpenTilesNear(main.Session!.Truth, main.Session.HumanArmies.Single().Position)).First());
        CloseTheWindow();
        Check(Saved() == main.Session.Truth.State.Hash(), "whoever tries a turn once more can go on in the middle of it, too");

        static ulong Saved() => GameSession.Load(GameSession.AutoSave).Truth.State.Hash();
    }

    /// <summary>
    /// The game asks before a turn ends in which an army waits for an order. It does not wait for one that has a goal, because that
    /// marches on by itself, or for one that was told to stay.
    /// </summary>
    private async Task MarchOnByItself()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        CampaignState state = session.Truth.State;
        Army army = session.HumanArmies.Single();
        Settings.AsksBeforeEndTurn = true;
        await Press(Key.Space);
        Check(main.Dialog.Visible && state.Turn == 1, "the game asks before a turn ends in which an army can still move");
        Check(SaidInDialog("Move: your lord's army") && SaidInDialog("Build: Capital") && SaidInDialog("Recruit: Capital"), $"it names everything that is still open, not only the army: \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph("end-turn");
        CheckIsInSight(army.Position, "the army that can still move");
        Check(ButtonNamed("End the turn (Space)").ThemeTypeVariation == Widgets.UsualButton && ButtonNamed("Back").ThemeTypeVariation.IsEmpty, "a frame marks the answer that Enter gives");
        await Choose("Show me");
        Check(main.IsPlayersTurn && main.World.Selected == army, "it shows who can still move");

        PlayerView view = session.View;
        GridPoint afar = view.Map.Grid.Wrap(army.Position.X - 30, army.Position.Y + 11);
        await Click(main.Overview.ToScreen(afar));
        Check(main.World.ToScreen(afar).DistanceTo(main.GetViewport().GetVisibleRect().GetCenter()) < 80 && main.World.Selected == army, "a click on the small map goes there, and does nothing else");
        await Photograph("overview");
        int reach = view.FullMovement(army.Squads);
        GridPoint goal = FarAway();
        await SendTo(goal);
        GridPoint halfway = army.Position;
        Check(halfway != goal && main.World.Plan?.Path.Destination == goal, "the goal of an army stays marked when it cannot get there in one turn");
        await Photograph("marked");
        await Press(Key.Space);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(state.Turn == 2 && army.Position == halfway && main.World.Plan?.Path.Destination == goal, "nobody asks about an army that has a goal and cannot get any closer");
        await Press(Key.Space);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(state.Turn == 3 && army.Position == goal && main.World.Plan is null, $"it marches on by itself to {goal} when the turn ends, and is at {army.Position} on turn {state.Turn}");

        await Press(Key.Space);
        Check(main.Dialog.Visible && state.Turn == 3, "an army that has arrived waits for an order again");
        await Press(Key.Escape);
        await ClickOnArmy(army.Position, MouseButton.Right);
        await Press(Key.Space);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(state.Turn == 4 && army.Position == goal, "nobody asks about an army that was told to stay");

        await SendTo((await OpenTilesNear(session.Truth, army.Position)).First());
        await Press(Key.Space);
        Check(main.Dialog.Visible && state.Turn == 4, "a new order ends the stay");
        await Press(Key.Escape);
        await Press(Key.S);
        Check(ButtonNamed("Stay here (S)").Disabled, "S lets an army stay, and its button says so");
        await Press(Key.Space);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(state.Turn == 5, "nobody asks about that army either");
        await SendTo((await OpenTilesNear(session.Truth, army.Position)).First());
        Check(!ButtonNamed("Stay here (S)").Disabled, "after a new order it can be told to stay again");
        await Press(Key.Space);
        await Press(Key.Space);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(state.Turn == 6, "Space once more ends the turn");

        await Press(Key.Escape);
        int played = main.Sounds.Played;
        await Choose("Help and controls (F1)");
        Check(main.Sounds.Played > played, "a button can be heard");
        Check(WordsInDialog().Any(text => text.StartsWith("Show the path of the selected army", StringComparison.Ordinal)), "the menu shows the controls of the world map");
        await Photograph("controls");
        await Choose("Back");
        await Choose("Options");
        await Photograph("options");
        await TryTheOptions();
        await Choose("Ask before a turn ends while armies can move");
        Check(!Settings.AsksBeforeEndTurn && main.Dialog.Visible, "the question can be turned off");
        await Press(Key.Escape);
        await Press(Key.Escape);
        await Press(Key.Space);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(state.Turn == 7, "then the turn ends at once");

        // Whoever is told to stay does so too when the others march on by themselves.
        int squads = army.Squads.Count;
        goal = FarAway();
        await ClickOnArmy(army.Position);
        await SendTo(goal);
        halfway = army.Position;
        await Click(main.Squads.Last().GetGlobalRect().GetCenter());
        await Photograph("stays-halfway");
        for (int turn = 0; turn < 2; turn++)
        {
            await Press(Key.Space);
            await WaitUntil(() => main.IsPlayersTurn);
        }

        Check(army.Position == halfway && army.Squads.Count == 1, "a squad that is told to stay on the way does not march on");
        Check(session.HumanArmies.Single(other => other != army) is { } gone && gone.Position == goal && gone.Squads.Count == squads - 1, "the others still get to their goal");

        GridPoint FarAway() => session.View.Map.Grid.TilesWithin(army.Position, session.Content.Rules.Sight.Homeland)
            .First(tile => session.View.PlanTravel(army, tile) is { EndsInBattle: false } way && way.Path.TotalCost > reach * 5 / 4 && way.Path.TotalCost < reach * 7 / 4
                && way.Path.Steps.All(step => session.View.SiteAt(step.Point) is null && session.View.IsExplored(step.Point)));
    }

    private async Task AttackAndWin()
    {
        // Those who defend the temple have learned enough to last until the player has seen and tried everything below.
        GameSession session = await WalkIntoBattle("world", begun =>
        {
            LetAMageJoin(begun);
            Site temple = TempleOf(begun);
            Squad[] seasoned = [.. temple.Guards.Select(guard => Squad.Fresh(begun.Content, guard.Id, guard.Unit, level: 6))];
            Arrange(begun, () =>
            {
                temple.Guards.Clear();
                temple.Guards.AddRange(seasoned);
            });
        });
        CampaignState state = session.Truth.State;
        await Photograph("offer");
        CheckTheWindowBefore(state.Pending!);
        Site attacked = session.View.SiteAt(state.Pending!.Target)!;
        CheckWhereItIs($"Battle at the {attacked.Name}", attacked);
        Check(WordsInDialog().Any(text => text.StartsWith($"Defenders of the {attacked.Name}: strength ", StringComparison.Ordinal)), $"it says who defends the place, not \"{string.Join(" | ", WordsInDialog())}\"");
        Check(SaidInDialog("If you retreat, your army stays where it is."), "the window before a battle says what a retreat means");
        CheckIsInSight(state.Pending!.Target, "the place that is attacked");
        int sharing = session.HumanArmies.Single().Squads.Count;
        int fighters = sharing + session.View.DefendersAt(state.Pending!.Target).Count;
        Check(CardsInDialog() == fighters, "the window shows everybody who is about to fight");

        int turn = state.Turn;
        await Press(Key.Enter);
        await Press(Key.Escape);
        await Press(Key.Space);
        Check(main.Dialog.Visible && state.Pending is not null, "a question with two answers waits for one of them");
        GridPoint target = state.Pending!.Target;
        Vector2 before = main.World.ToScreen(new GridPoint(target.X + 3, target.Y));
        await Click(new Vector2(50, 300), MouseButton.WheelUp);
        Check(main.World.ToScreen(new GridPoint(target.X + 3, target.Y)).IsEqualApprox(before), "the map keeps its size behind an open message");
        await SaveAndLoad();

        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        float zoom = view.Zoom;
        await LookAroundTheField(view);
        await CastASpell(view);
        await FightHandToHand(view);
        await GiveOrdersThatShow(view);
        await Choose("Automatic");
        await WatchBlowsAndShots(view);
        await WatchThemStandApart(view);
        int played = main.Sounds.Played;

        // It may take a while until the armies meet again, and then it can be heard. At full speed a slow computer stops the battle too late.
        double speed = Settings.BattleSpeed;
        Settings.BattleSpeed = 1;
        await RunUntil(view, () => (main.Sounds.Played > played && view.Battle.Tick > 7 * Battle.TicksPerSecond) || view.Battle.IsOver);
        int heard = view.Battle.Tick;
        await RunUntilEverySquadShows(view);
        Check(!view.Battle.IsOver, $"everybody still fights in tick {view.Battle.Tick}, and blows were heard in tick {heard}");
        await Photograph("battle");
        await CommandEverySquad(view);
        Settings.BattleSpeed = speed;
        await Press(Key.Space);
        await WaitUntil(() => view.Battle.IsOver);
        await Click(EmptiestSpot(view), MouseButton.Right);
        await Press(Key.Escape);
        Check(view.IsEnding, "whoever is just giving orders when the last blow falls does not skip the end");
        await WaitUntil(() => view.Result is not null);
        Check(view.Zoom > zoom, $"the view has closed in on the fight, from {zoom} to {view.Zoom}");
        Check(!main.Dialog.Visible && main.CurrentBattle == view && view.IsEnding, "the field stays for a moment after the last blow");
        await WaitUntil(() => view.ResultStrength == 1);
        await Photograph("victory");
        await Press(Key.Space);
        Check(view.IsEnding && !view.IsPaused, "Space, which pauses a battle, does not cut its end short");
        await Press(Key.Enter);
        Check(main.CurrentBattle is null && main.Dialog.Visible, "Enter does");
        Check(CardsInDialog() == fighters, "and it shows them again after the battle, with those who have fallen");
        // The game was saved and loaded in between, so this is another one than at the start.
        Site won = main.Session!.Truth.State.Sites.Single(site => site.Position == target);
        Check(won.Owner == main.Session.HumanPlayer && WordsInDialog().Any(text => text.Contains($"{won.Name} is yours: ", StringComparison.Ordinal)), $"the window says what the battle has brought: {string.Join(" / ", WordsInDialog())}");
        await Photograph("result");
        CheckWhatTheyLearned(sharing);
        await ReadWhatACardSays(string.Empty);
        CheckIsInSight(target, "the place of the battle");
        CheckItCoversNothing();
        await Press(Key.Space);
        Check(main.Dialog.Visible, "Space, which pauses a battle, does not close the message at its end");
        await Choose("Menu (Esc)");
        state = main.Session!.Truth.State;
        Check(main.Dialog.Visible && CardsInDialog() == fighters && state.Turn == turn, "an open message blocks the buttons behind it");
        await Press(Key.Enter);
        Check(main.IsPlayersTurn && state.Turn == turn, "Enter closes the message without ending the turn");
        Check(ButtonNamed("End turn (Space)").IsVisibleInTree() && main.TurnList.Visible && main.Overview.Visible, "and the panels are back that have made room for it");
        Check(state.Pending is null && state.BattleCount > 0, "the battle was written back");
        await SaveAndLoad();
    }

    /// <summary>The temple is free by now. Soldiers join at the capital, and creatures at the temple too. Places can be used wherever the armies are.</summary>
    private async Task RecruitAndJoin()
    {
        GameSession session = main.Session!;
        Campaign campaign = session.Truth;
        Player player = campaign.State.Players[session.HumanPlayer];
        Army army = session.HumanArmies.Single();

        // Whoever came along to cast would train the creatures of the temple. Who of the others has outlived the battle depends on the moments
        // in which they got their orders, and every squad less needs less gold and food. So whoever fell is back, or the top line would show
        // other numbers in some runs.
        Arrange(session, () =>
        {
            army.Squads.RemoveAll(squad => session.Content.Units[squad.Unit].Mana > 0);
            StandUpAgain(session, army);
        });
        Check(army.Squads.Select(squad => squad.Unit).Order().SequenceEqual(NewGame("Order").HumanArmies.Single().Squads.Select(squad => squad.Unit).Order()), "the towns below are seen with the same army in every run");
        int squads = army.Squads.Count;
        int gold = player.Gold;
        (Site capital, Site temple) = (session.HumanPlaces.Single(site => campaign.BuildingsFor(site).Count > 0), session.HumanPlaces.Single(site => site.Position == army.Position));
        UnitDef cheapest = campaign.RecruitableTroops(capital)[0];
        await LookAt(temple);
        Check(!ButtonsNamed("Enter town").Any(), "nothing can be built at a temple");
        Check(main.PlacePanel.Guards.Contains($". Room for {EffectText.Rooms(campaign.RoomAt(temple))}.", StringComparison.Ordinal)
            && main.PlacePanel.Guards.StartsWith(temple.Guards.Count == 0 ? "No guards" : "Guards: ", StringComparison.Ordinal),
            $"the panel of a place tells who guards it and how much room it has, not \"{main.PlacePanel.Guards}\"");
        await Photograph("place");
        await Choose("Recruit");
        await Photograph("temple-recruit");
        IReadOnlyList<UnitDef> creatures = campaign.RecruitsAt(temple);
        Check(creatures.Count > 0 && creatures.All(unit => ButtonNamed(TitleOf(unit, temple)) is ChoiceButton { State: ChoiceState.Locked } button
            && button.Text.Contains($"\nneeds {session.Content.Buildings[unit.Building!].Name}\nin a town of yours (Mages' guild)", StringComparison.Ordinal)), "the creatures of a temple wait for a building of the mages' guild, and read where it stands");
        Check(WordsInDialog().Any(text => text.Contains("comes once the Mages' tower and the Summoning circle stand in a town of yours", StringComparison.Ordinal)), "the window says what to build for the first of them");
        Check(!ButtonsNamed(TitleOf(cheapest, capital)).Any() && !ButtonsNamed(TitleOf("base:warrior")).Any(), "neither soldiers nor champions join at a temple");
        await Choose("Back");

        Arrange(session, () => army.Position = capital.Position);
        await LookAt(capital);
        await Choose("Recruit");
        await Photograph("recruit");
        Check(ButtonNamed(TitleOf("base:warrior")).Text.Contains(" gold, ", StringComparison.Ordinal) && ButtonNamed(TitleOf("base:rogue")).Text.Contains(" gold, ", StringComparison.Ordinal)
            && ButtonNamed(TitleOf("base:mage")).Text.Contains("\nneeds Mages' tower\n", StringComparison.Ordinal), "the capital's barracks and range let two champions join, and the third names what to build");
        await RestMouseOn(ButtonNamed(TitleOf("base:warrior")));
        await Photograph("unit");
        await Recruit(TitleOf(cheapest, capital));
        Check(army.Squads.Count == squads + 1 && player.Gold == gold - cheapest.Price, "a new squad is paid for and joins the army at the capital");
        Check(ButtonNamed("Recruit").Disabled, "the capital recruits only once per turn");

        GiveGold(session, player.Gold + 1000);
        gold = player.Gold;
        await LookAt(capital);
        string[] stores = [.. main.Stores.Select(store => store.Text)];
        Check(stores[0].StartsWith($"1,{gold - 1000:000} (", StringComparison.Ordinal) && main.Stores.Skip(1).Select(store => store.TooltipText.Split(' ')[0]).SequenceEqual(["Food", "Drink", "Armaments", "Crystal"]),
            $"the top line shows gold and goods, not \"{string.Join("  ", stores)}\"");
        Check(stores.Skip(1).All(store => int.TryParse(store, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out _)),
            $"every good has a single number there, not \"{string.Join("  ", stores)}\"");
        await RestMouseOn(main.Stores.ElementAt(1));
        await Photograph("goods");
        Check(main.Fame.Text == $"{campaign.FameOf(session.HumanPlayer)}", $"the top line shows fame, not \"{main.Fame.Text}\"");
        await RestMouseOn(main.Fame);
        Check(Widgets.Wrapped(main.Fame.TooltipText).Split('\n').Length <= 3, $"three lines are enough for fame, not \"{main.Fame.TooltipText}\"");
        await Photograph("fame");

        // Two thousand people eat far more than there is, and nobody can buy anything without gold.
        (int spent, int lived, int turn) = (player.Gold, capital.Followers, campaign.State.Turn);
        Arrange(session, () =>
        {
            capital.Followers = 2000;
            GiveGold(session, 0);
        });
        await Press(Key.Space);
        Check(main.Dialog.Visible && WordsInDialog().Any(text => text.StartsWith("Your people need ", StringComparison.Ordinal)), "the game warns before anybody goes hungry");
        await Photograph("hunger");
        await Choose("Back");
        Check(!main.Dialog.Visible && campaign.State.Turn == turn, "and the turn goes on, so that the player can do something about it");
        Arrange(session, () =>
        {
            capital.Followers = lived;
            GiveGold(session, spent);
        });
        await Choose("Enter town");
        Check(main.TownScreen.Town == capital && !main.World.Visible, "the town takes the place of the world");

        TownPicture picture = main.TownScreen.Picture;
        Check(picture.IsVisibleInTree() && main.TownScreen.TabOf(TownPart.Recruit).ButtonPressed && ButtonNamed(TitleOf(cheapest, capital)).IsVisibleInTree(), "the town shows its picture and its recruits at once");
        CheckNamesOf(picture);
        CheckPlansOfTowns();
        CheckNotesOfWays();
        await ReadTheCardsOfBuildings(campaign, capital);
        Vector2 barracks = main.TownScreen.PlotOnScreen("base:barracks");
        Check(AboutPlot("base:barracks").StartsWith("Barracks: built", StringComparison.Ordinal), $"what stands in the town explains itself, not \"{AboutPlot("base:barracks")}\"");
        Check(AboutPlot("base:stables").Contains(" gold", StringComparison.Ordinal), $"a plot where something can be built says what it costs, not \"{AboutPlot("base:stables")}\"");
        Check(AboutPlot("base:coursers").StartsWith("Coursers\nFirst: Stables\n", StringComparison.Ordinal), $"a plot that has to wait says for what, not \"{AboutPlot("base:coursers")}\"");
        await Click(barracks);
        Check(ButtonNamed("Warriors' guild").ButtonPressed && ButtonNamed("Light armoury").IsVisibleInTree(), "a click on a building opens its district");
        Check(picture.Plate == "Barracks\nbuilt", $"and says what it is, not \"{picture.Plate}\"");
        await MoveMouse(main.TownScreen.PlotOnScreen("base:stables"), Vector2.One, 0);
        Check(Lit() == "Stables", "the mouse on a plot lights up its button in the list");
        await Photograph("town");
        await Choose("Mages' guild");
        Check(ButtonNamed("Library") is BuildingCard { IsLink: true }, "what extends another building waits for it");
        Check(ButtonNamed("Library").TooltipText.Contains(" mana: One ", StringComparison.Ordinal), $"a library explains its spells, not only \"{ButtonNamed("Library").TooltipText}\"");
        await RestMouseOn(ButtonNamed("Mages' tower"));
        await Photograph("town-build");

        // In the picture the first click says what a building costs, and the second builds it. A double click is only the first.
        Vector2 tower = main.TownScreen.PlotOnScreen("base:mages-tower");
        await MoveMouse(tower, Vector2.One, 0);
        await Click(tower);
        Check(Lit() == "Mages' tower", $"the click opens the district with the button of the plot lit up, not '{Lit()}'");
        CheckPlateOf(picture);
        Check(picture.Plate.StartsWith("Mages' tower\n", StringComparison.Ordinal) && picture.Plate.EndsWith(" gold, 4 turns\nClick again to build", StringComparison.Ordinal), $"a click on a plot says what it costs to build there, not \"{picture.Plate}\"");
        main.GetTree().Root.Push(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true, Position = tower, GlobalPosition = tower }, inLocalCoords: true);
        await Photograph("town-plot");
        Check(player.Gold == gold && capital.UnderWay.Count == 0, "a double click builds nothing, because nobody can have read the price");
        await Click(tower);
        Check(player.Gold < gold && !capital.Buildings.Contains("base:mages-tower") && picture.Plate.Length == 0, "a building is paid for when it begins");
        Check(ButtonNamed("Summoning circle") is BuildingCard { IsLink: true }, "what needs it waits until it stands");
        await Click(main.TownScreen.PlotOnScreen("base:library"));
        Check(picture.Plate == "Library\nFirst: Mages' tower (4\u00a0turns)", $"and the plots say so instead of offering more, not \"{picture.Plate}\"");
        CheckPlateOf(picture);
        CheckNamesOf(picture);
        gold = player.Gold;
        await Click(main.TownScreen.PlotOnScreen("base:library"));
        Check(player.Gold == gold && player.Goal is null && capital.UnderWay is [{ Building: "base:mages-tower" }], "another click on one of them does nothing");
        await Photograph("town-built");
        await Press(Key.Escape);
        Check(main.TownScreen.Town is null && main.World.Visible && !main.Dialog.Visible, "Esc leaves the town");

        GridPoint outside = (await OpenTilesNear(campaign, army.Position)).First();
        await SendTo(outside);
        await EndTurn();
        await LookAt(temple);
        Check(campaign.GuardsComingTo(temple).Count > 0 ? main.PlacePanel.Words.Contains("On their way to stand guard: ", StringComparison.Ordinal)
            : temple.Guards.Count > 0 && main.PlacePanel.Cards.Count() == temple.Guards.Count,
            $"followers of the capital come to guard the temple, and its panel tells who is on the way, not \"{main.PlacePanel.Words}\"");
        await LookAt(capital);
        await Choose("Recruit");
        await Recruit(TitleOf(cheapest, capital));
        Army second = session.HumanArmies.Single(other => other != army);
        Check(main.World.Selected == second && second.Squads.Count == 1, "a squad recruited at an empty capital forms an army, ready for orders");
        await Press(Key.Tab);
        Check(main.World.Selected == army, "Tab selects the next army");

        // Both go to the temple, where a creature joins the new army once the capital has a circle.
        Arrange(session, () =>
        {
            second.Position = temple.Position;
            army.Position = StepsFrom(campaign, temple.Position).First(point => !campaign.State.Armies.Exists(other => other.Position == point));
            capital.Buildings.AddRange(["base:mages-tower", "base:summoning-circle"]);
            capital.UnderWay.Clear();
        });
        (UnitDef creature, int followers) = (campaign.RecruitableTroops(temple).Single(), temple.Followers);
        gold = player.Gold;
        await LookAt(temple);
        await Choose("Recruit");
        await Recruit(TitleOf(creature, temple));
        Check(second.Squads.Count == 2 && second.Squads[^1].Unit == creature.Id && player.Gold == gold - creature.Price && temple.Followers == followers,
            "a creature joins the army at the temple, and takes no follower");
        await ClickOnArmy(army.Position);
        await ClickOnArmy(second.Position);
        Check(main.World.Selected == second, "a click on another army selects it");
        await ClickOnArmy(army.Position, MouseButton.Right);
        Check(main.World.Plan is not null, "a right-click on another army shows the way there");
        await ClickOnArmy(army.Position);
        Check(main.World.Selected == army && main.World.Plan is null && second.Squads.Count == 2, "a left click only selects, even at the end of the path on show");
        await LookAt(second.Position);

        // Every culture builds temples in its own way, so the picture itself says how far this one reaches at that height.
        Brush drawn = new();
        new Scenery(drawn).Place(PlaceShape.Temple, Vector2.Zero, Colors.White, 0, session.Content.StyleOf(temple).Building);
        int edge = Enumerable.Range(-60, 60).First(aside => drawn.Covers(new Vector2(aside, -14), (0, drawn.Mark)));
        await Click(main.World.ToScreen(second.Position, above: 14, aside: edge + 2));
        Check(main.World.Selected == second, "a click on the edge of the temple, beside the army before it, means the temple and not the ground behind it");
        await ClickOnArmy(army.Position, MouseButton.Right);
        await Photograph("join");
        await ClickOnArmy(army.Position, MouseButton.Right);
        Check(session.HumanArmies.Single() == army && army.Squads.Count == squads + 3, "two right-clicks on another army join it");
        await SaveAndLoad();

        string AboutPlot(string building) => picture._GetTooltip(picture.GetGlobalTransformWithCanvas().AffineInverse() * main.TownScreen.PlotOnScreen(building));

        string? Lit() => Find<Button>(main.TownScreen).OfType<BuildingCard>().SingleOrDefault(button => button.IsLit)?.Text;
    }

    /// <summary>A content pack can have any number of districts, with any number of buildings. Their lots never cover each other, nor the square.</summary>
    private static void CheckPlansOfTowns()
    {
        for (int lots = 0; lots <= 20; lots++)
        {
            foreach (int[] plots in (int[][])[[.. Enumerable.Repeat(3, lots)], [.. Enumerable.Range(1, lots)]])
            {
                TownPlan plan = new(plots);
                (Vector2 Middle, float Reach)[] all = [(plan.Square, TownPlan.SquareReach), .. plots.Select((_, lot) => (plan.CentreOf(lot), plan.ReachOf(lot)))];
                foreach (((Vector2 one, float reach), int number) in all.Select((entry, number) => (entry, number)))
                {
                    Check(all.Skip(number + 1).All(other => Ground.FromView(one - other.Middle).Abs() is var way && Math.Max(way.X, way.Y) >= reach + other.Reach - 0.01f),
                        $"number {number} in a town of {lots} districts has its ground for itself");
                }
            }
        }
    }

    /// <summary>The plate beside a plot is about that plot, so it hides neither the plot nor the name of any district.</summary>
    private static void CheckPlateOf(TownPicture picture)
    {
        Rect2 plate = picture.PlaceOfPlate;
        Check(picture.Plate.Length > 0 && picture.GetGlobalRect().Encloses(plate), $"the plate at {plate} is inside of the picture");
        Check(!plate.HasPoint(picture.Asked!.Value), $"the plate at {plate} does not hide its plot at {picture.Asked}");
        foreach (Button name in picture.Names)
        {
            Check(!plate.Intersects(name.GetGlobalRect()), $"the plate at {plate} does not hide the name '{name.Text}' at {name.GetGlobalRect()}");
        }
    }

    /// <summary>The picture of a town shows all of it at once, so the name of every district can be read and clicked.</summary>
    private static void CheckNamesOf(TownPicture picture)
    {
        Rect2 shown = picture.GetGlobalRect();
        Rect2[] names = [.. picture.Names.Select(name => name.GetGlobalRect())];
        foreach (Rect2 name in names)
        {
            Check(shown.Encloses(name), $"the name at {name} is inside of the picture at {shown}");
            Check(names.Count(other => other.Intersects(name)) == 1, $"no other name covers the one at {name}");
            Check(picture.Buildings.All(building => building.Intersection(name).Area <= name.Area / 3), $"the name at {name} does not stand on a building like a sign");
        }
    }

    private async Task LeaveTheLordBehind()
    {
        GameSession session = main.Session!;
        Army army = session.HumanArmies.Single();
        GridPoint home = army.Position;
        GridPoint next = (await OpenTilesNear(session.Truth, home)).First();
        int squads = army.Squads.Count;
        int? lord = session.Truth.State.Players[session.HumanPlayer].Lord;
        await ClickOn(next, with: MouseButton.Right);
        await Click(main.Squads.ElementAt(army.Squads.FindIndex(squad => squad.Id == lord)).GetGlobalRect().GetCenter());
        await Photograph("split");
        await ClickOn(next, with: MouseButton.Right);
        Army marching = main.World.Selected!;
        Check(army.Position == home && army.Squads.Single().Id == lord, "the squad that was left behind stays");
        Check(marching.Position == next && marching.Squads.Count == squads - 1, "the others march, and stay selected");
        await ClickOnArmy(home);
        await Click(main.Squads.Single().GetGlobalRect().GetCenter());
        Check(main.World.Selected == army && main.Squads.Single().ButtonPressed, "an army of one squad cannot leave it behind");
        await ClickOnArmy(next);
        await SendToArmy(home);
        Check(session.HumanArmies.Single().Squads.Count == squads && main.Squads.Count() == squads && main.Squads.All(card => card.ButtonPressed), "they can come back, and then everyone marches again");
        await SaveAndLoad();
    }

    /// <summary>
    /// Two towns have fallen to the player: that of the rival, where nobody joins them, and one whose people ask for more,
    /// once a follower lives there.
    /// </summary>
    private async Task RuleOtherPeople()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        (CampaignState state, Player player) = (campaign.State, campaign.State.Players[session.HumanPlayer]);
        Army rival = RivalOf(session);
        Site hostile = campaign.SiteAt(rival.Position)!;
        GridPoint[] around = [.. StepsFrom(campaign, hostile.Position)];
        Site wary = new()
        {
            Id = "far-town",
            Place = "base:town",
            Name = "Far town",
            Position = around[0],
            People = new FactionDef("test:neighbours", "The Neighbours", "8fd18a", "base:order-chaos", "base:norse", ["base:dwarf", "base:elf", "base:elf"]),
            Owner = session.HumanPlayer,
            Guards = [],
            Buildings = ["base:barracks"],
        };
        Arrange(session, () =>
        {
            rival.Position = around[1];
            hostile.Owner = session.HumanPlayer;
            state.Sites.Add(wary);
        });
        await LookAt(hostile);
        Check(!ButtonsNamed("Recruit").Any() && ButtonsNamed("Enter town").Any(), "nobody joins in a hostile town, but it can be built up");
        ReadWhyNobodyJoins(main.PlacePanel, campaign, hostile);
        await Photograph("hostile-town");

        await LookAt(wary);
        await Photograph("wary-town");
        await Choose("Recruit");
        UnitDef dwarves = campaign.RecruitableTroops(wary).First(unit => unit.Race == "base:dwarf");
        Check(ButtonNamed(TitleOf(dwarves, wary)) is ChoiceButton { State: ChoiceState.NotNow } nobody && nobody.Text.Contains($"\nno followers: {campaign.PriceAt(wary, dwarves)} gold\n", StringComparison.Ordinal), "nobody joins without a follower, and the card still says what they cost");
        await Photograph("no-followers");
        await Press(Key.Escape);
        Arrange(session, () => wary.Followers = 1);
        await LookAt(wary);
        await Choose("Recruit");
        await Photograph("recruit-wary");
        (int gold, int price) = (player.Gold, campaign.PriceAt(wary, dwarves));
        await Recruit(TitleOf(dwarves, wary));
        Check(price > dwarves.Price && player.Gold == gold - price, "people of another faith ask for more");
        Check(wary.Followers == 0, "the follower has joined as a squad");
    }

    /// <summary>
    /// The player sends two followers of the capital to guard the temple, keeps everyone else where they are for a turn, and
    /// then lets a guard of the capital join the army.
    /// </summary>
    private async Task SendFollowersByHand()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        Player player = campaign.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Site temple = campaign.State.Sites.Where(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Temple)
            .MinBy(site => campaign.Map.Grid.Distance(site.Position, capital.Position))!;
        Arrange(session, () =>
        {
            temple.Owner = session.HumanPlayer;
            temple.Guards.Clear();
            GiveGold(session, player.Gold + 1000);
            FillTheRoom(session, capital);
        });
        int followers = capital.Followers;
        UnitDef guard = campaign.GuardsOffered(capital, temple)[0];
        await LookAt(capital);
        await Choose("Followers");
        await Photograph("followers");
        await Choose("Send followers");
        await WriteInto(Find<SpinBox>(main.Dialog).Single().GetLineEdit(), "2");
        await Photograph("send-followers");
        Check(WordsInDialog().Contains($"Send followers from {capital.Name}"), "the window says where they come from");
        ChoiceButton[] others = [.. Find<Button>(main.Dialog).OfType<ChoiceButton>().Where(button => button.Text.Contains("\nlost to you, ", StringComparison.Ordinal))];
        Check(others.Length > 0 && others.All(button => button is { State: ChoiceState.NotNow, Disabled: false }) && ButtonsNamed($"{temple.Name}, yours").Single().Text.Split('\n')[1].EndsWith(" away", StringComparison.Ordinal),
            "a place of others says at once that whoever goes there is lost");
        Check(ButtonNamed($"{capital.Name}, as guards") is { Disabled: true } full && full.Text.EndsWith("\nnot enough room", StringComparison.Ordinal), "nobody is offered to stand guard where there is no room");
        await Choose($"{temple.Name}, yours");
        await Photograph("send-how");
        Check(WordsInDialog().Contains($"Send 2 followers to {temple.Name}"), "the next window says where they go");
        await Choose($"Stand guard as {TitleOfGuard(capital, temple, guard.Id)}");
        Check(capital.Followers == followers - 2 && campaign.GuardsComingTo(temple).SequenceEqual([guard.Id, guard.Id]),
            $"two followers of the capital set out to guard the temple, not \"{main.Message}\"");

        await Choose("Followers");
        await TurnTheSwitchForFollowers(player);
        Check(player.DirectsFollowers && main.Dialog.Visible, "the player sends all followers themselves now, and still sees them");
        Check(WordsInDialog().Any(text => text.Contains($"Guards: {capital.Guards.Count} of {campaign.RoomAt(capital)}. The followers wait until you send them.", StringComparison.Ordinal)), "the words say who waits: the followers, and not the guards");
        await Photograph("followers-by-hand");
        await Choose("Back");
        await EndTurn();
        Check(capital.Followers == followers - 2 && temple.Guards.Count + campaign.GuardsComingTo(temple).Count == 2,
            "at the end of the turn nobody goes anywhere by themselves");

        await LookAt(capital);
        await Choose("Followers");
        await TurnTheSwitchForFollowers(player);
        Check(!player.DirectsFollowers, "followers can go by themselves again");
        Squad enlisted = capital.Guards[0];
        (int gold, int guards, int price) = (player.Gold, capital.Guards.Count, campaign.PriceOf(session.HumanPlayer, enlisted));
        await Pick(OnCard(enlisted, capital));
        Check(army.Squads.Contains(enlisted) && capital.Guards.Count == guards - 1 && player.Gold == gold - price && capital.Followers == followers - 2,
            "a guard joins the army at the capital for the usual price, without another follower");
        await SaveAndLoad();
    }

    /// <summary>
    /// Everything that the player does with the people of a town, inside the town and without any question: recruit, let a guard
    /// join the army, and set followers on guard. The capital recruits once per turn, and all its room for guards is taken.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task LeadThePeopleOfATown(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Player player = campaign.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Arrange(session, () =>
        {
            GiveGold(session, player.Gold + 1000);
            FillTheRoom(session, capital);
        });
        await LookAt(capital);
        await Choose("Enter town");
        Check(!ButtonsNamed("Recruit").Any() && !ButtonsNamed("Followers").Any(), "the town shows its people itself, without buttons that ask about them");
        await Open(TownPart.Recruit);
        ChoiceState[] states = [.. Find<Button>(main.TownScreen.Strip).OfType<ChoiceButton>().Select(button => button.State).OfType<ChoiceState>()];
        Check(states.Contains(ChoiceState.Now) && states.Contains(ChoiceState.Locked) && states.SequenceEqual(states.Order()), "whoever can join now comes first, and whoever waits for a building last");
        await Photograph($"{pictures}town-people");
        await ReadTheCardsOfRecruits(campaign);
        await RestMouseOn(main.TownScreen.TabOf(TownPart.Recruit));
        await Photograph($"{pictures}town-rules");

        UnitDef recruit = campaign.RecruitableTroops(capital).First(unit => unit.TakesFollower);
        string title = TitleOf(recruit, capital);
        UnitDef later = campaign.RecruitsAt(capital).First(unit => !campaign.RecruitableTroops(capital).Contains(unit) && unit.Building is not null);
        Check(ButtonNamed(TitleOf(later, capital)) is ChoiceButton { State: ChoiceState.Locked } waiting && waiting.Text.Contains($"\nneeds {session.Content.Buildings[later.Building!].Name}\n", StringComparison.Ordinal),
            "whoever cannot join yet says what has to be built for them");
        Check(main.GetViewport().GetVisibleRect().Size.Y < LargeScreen || !main.TownScreen.Strip.GetVScrollBar().Visible, "on a large screen nobody has to scroll to see all recruits");
        (int gold, int followers, int squads, int price) = (player.Gold, capital.Followers, army.Squads.Count, campaign.PriceAt(capital, recruit));
        int perTurn = campaign.NetIncomeOnTheMarch(capital, recruit) - campaign.NetIncomeWithArmies(session.HumanPlayer, areAway: true);
        Check(perTurn < 0 && ButtonNamed(title).Text.Contains($"\n{price} gold, {perTurn} per turn\n", StringComparison.Ordinal),
            $"a recruit shows the price, and what the squad costs every turn on the march, not \"{ButtonNamed(title).Text}\"");
        await RestMouseOn(ButtonNamed(title));
        await Photograph($"{pictures}town-recruit-hint");
        ScrollContainer strip = main.TownScreen.Strip;
        int scrolled = strip.ScrollVertical;
        await Recruit(title);
        Check(army.Squads.Count == squads + 1 && army.Squads[^1].Unit == recruit.Id && player.Gold == gold - price && capital.Followers == followers - 1,
            $"a double click in the town recruits at once, not \"{main.Message}\"");
        Check(InTown(capital) && main.Stores.First().Text.StartsWith($"{EffectText.Gold(player.Gold)} (", StringComparison.Ordinal)
            && ButtonNamed(title) is ChoiceButton { State: ChoiceState.NotNow } joined && joined.Text.Contains($"\nnext turn: {price} gold\n", StringComparison.Ordinal),
            "the player stays in the town, which shows the gold that is left, and what the next squad costs in the next turn");
        Check(strip.ScrollVertical == scrolled && main.TownScreen.TabOf(TownPart.Recruit).Text == "Recruit: 0 left", "the strip stays where the player has scrolled to, and says that this was all for now");
        await Photograph($"{pictures}town-recruited");
        await Open(TownPart.Guards);
        Check(main.TownScreen.TabOf(TownPart.Guards).Text == $"Guards: {capital.Guards.Count} of {campaign.RoomAt(capital)}" && !ButtonsNamed(title).Any(), "the strip shows one part at a time");
        (string guard, string standGuard) = (OnCard(capital.Guards[0], capital), $"Stand guard as {TitleOfGuard(capital, capital, recruit.Id)}");
        Check(ButtonsNamed(guard).All(button => button.Disabled), "a guard who joins the army counts as a recruit");
        Check(ButtonNamed(standGuard) is { Disabled: true } full && full.Text.EndsWith("\nnot enough room", StringComparison.Ordinal), "nobody can stand guard without room");
        await Photograph($"{pictures}town-guards");

        // Followers who go on guard by themselves would take the room that the guard leaves.
        await TurnTheSwitchForFollowers(player);
        Check(player.DirectsFollowers && InTown(capital), "the switch for followers works in the town");
        await Press(Key.Escape);
        await EndTurn();
        await LookAt(capital);
        await Choose("Enter town");
        Check(main.TownScreen.TabOf(TownPart.Picture).Visible ? main.TownScreen.Picture.IsVisibleInTree() : main.TownScreen.TabOf(TownPart.Guards).ButtonPressed,
            "the strip still shows what the player left it on, and where the picture has no room beside it, the picture comes first");
        await Open(TownPart.Guards);
        Squad enlisted = capital.Guards[0];
        int guards = capital.Guards.Count;
        (gold, followers, price) = (player.Gold, capital.Followers, campaign.PriceOf(session.HumanPlayer, enlisted));
        await Pick(guard);
        Check(army.Squads.Contains(enlisted) && capital.Guards.Count == guards - 1 && player.Gold == gold - price && capital.Followers == followers && InTown(capital),
            $"a click in the town lets a guard join the army, not \"{main.Message}\"");
        await Photograph($"{pictures}town-guard-joined");

        // The number that the player writes counts at once. More than there is room for do not go.
        LineEdit howMany = main.TownScreen.HowMany.GetLineEdit();
        await ScrollTo(howMany);
        await WriteInto(howMany, "2");
        await Choose(standGuard);
        Check(capital.Followers == followers && main.Message == "There is not enough room for that many guards there.", $"two followers do not fit where one guard has left, not \"{main.Message}\"");
        await ScrollTo(howMany);
        await WriteInto(howMany, "1");
        await Choose(standGuard);
        Check(capital.Followers == followers - 1 && campaign.GuardsComingTo(capital).SequenceEqual([recruit.Id]) && InTown(capital),
            $"a click in the town sets a follower on guard, not \"{main.Message}\"");
        Check(ButtonNamed(standGuard) is { Disabled: true } promised && promised.Text.EndsWith("\nfull, 1 on the way", StringComparison.Ordinal)
            && main.TownScreen.TabOf(TownPart.Guards).Text == $"Guards: {capital.Guards.Count}+1 of {campaign.RoomAt(capital)}", "the room is promised to them, and the town says so");
        await Photograph($"{pictures}town-on-guard");

        // Only for other places there is a question, and it leads back to the town.
        await Choose("Send elsewhere");
        Check(main.Dialog.Visible, "whoever sends followers elsewhere is asked where to");
        await Photograph($"{pictures}town-send-elsewhere");
        await Press(Key.Escape);
        Check(InTown(capital), "Esc leads back to the town from there");
        await TurnTheSwitchForFollowers(player);
        Check(!player.DirectsFollowers && InTown(capital), "followers can go by themselves again");

        // The town of the rival has fallen to the player too, and nobody there joins them.
        Site hostile = campaign.State.Sites.First(site => site.Owner == 1 - session.HumanPlayer && campaign.PlaceOf(site).Kind == PlaceKind.Town);
        Arrange(session, () => hostile.Owner = session.HumanPlayer);
        await ScrollTo(howMany);
        await WriteInto(howMany, "1");
        await Press(Key.P);
        Check(InTown(hostile), "P goes to the next town, even while the player writes a number");
        Check(main.TownScreen.TabOf(TownPart.Guards).ButtonPressed && !ButtonsNamed("Send elsewhere").Any() && !Find<Button>(main).Any(button => button.IsVisibleInTree() && button.Text.StartsWith("Stand guard as ", StringComparison.Ordinal)), "nobody goes anywhere in a hostile town");
        await Open(TownPart.Recruit);
        Check(!Find<Button>(main.TownScreen.Strip).OfType<ChoiceButton>().Any(card => card.IsVisibleInTree()), "nobody joins in a hostile town");
        ReadWhyNobodyJoins(main.TownScreen, campaign, hostile);
        Check(main.TownScreen.TabOf(TownPart.Recruit).Text == "Recruit: 0 left", $"where nobody joins, nobody is left to recruit, not \"{main.TownScreen.TabOf(TownPart.Recruit).Text}\"");
        await Photograph($"{pictures}town-hostile");
        await ReadTheCardsOfAHostileTown(session, capital, $"{pictures}town-hostile-cards");
        await Press(Key.P);
        await Open(TownPart.Guards);
        await ScrollTo(howMany);
        await WriteInto(howMany, "1");
        await Press(Key.Escape);
        Check(main.TownScreen.Town is null && main.World.Visible && !main.Dialog.Visible, "Esc leaves the town, even while the player writes a number");
        await SaveAndLoad();

        bool InTown(Site town) => main.TownScreen.Town == town && !main.Dialog.Visible;
    }

    /// <summary>
    /// Followers of a capital go to work by themselves as soon as something stands there. The player decides how many brew, and
    /// then leaves it to them again. The top line shows at once what that changes.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task SendFollowersToWork(string pictures)
    {
        const string Brewing = "base:brewing";
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Player player = campaign.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Arrange(session, () =>
        {
            capital.Followers = 20;
            GiveGold(session, 1000);
        });
        await LookAt(capital);
        await Choose("Enter town");
        Check(!main.TownScreen.Work.Fields.Any(), "without a building nobody finds work");
        BuildingDef house = session.Content.Buildings["base:counting-house"];
        int before = campaign.NetIncomeOf(session.HumanPlayer);
        await Choose("Treasury");
        await Choose(house.Name);
        Check(!main.TownScreen.Work.Fields.Any(), "and nobody works where a building is not ready");
        LetItStand(session, capital);
        await Press(Key.Escape);
        await Choose("Enter town");
        Check(main.TownScreen.Work.Fields.Single() is { Value: 20 } && campaign.NetIncomeOf(session.HumanPlayer) == before + (20 * house.IncomePerWorker),
            "everyone with nothing to do works in the first building that has work for them");

        Arrange(session, () => capital.Buildings.AddRange(["base:brewery", "base:market"]));
        await Press(Key.Escape);
        await Choose("Enter town");
        await Open(TownPart.Work);
        SpinBox[] fields = [.. main.TownScreen.Work.Fields];
        Check(fields.Length == 3 && fields.Sum(field => field.Value) == 20 && main.TownScreen.TabOf(TownPart.Work).Text == "Work: 20 of 20", "the town shows who works in every industry");
        await ScrollTo(fields[0]);
        await WriteInto(fields[0].GetLineEdit(), "7");
        Check(capital.Work.SequenceEqual([new WorkOrder(Brewing, 7)]) && Brewers() == 7 && InTown(), $"the player decides how many brew, not \"{main.Message}\"");
        Check(main.Stores.First().Text == $"{EffectText.Gold(player.Gold)} ({campaign.NetIncomeOf(session.HumanPlayer):+0;-0;0})", "the top line shows what that changes");
        Check(!ButtonsNamed("By themselves").First().ButtonPressed && ButtonsNamed("By themselves").Skip(1).All(button => button.ButtonPressed), "only there the player has decided");
        await Photograph($"{pictures}work");
        await RestMouseOn(ButtonsNamed("By themselves").First());
        await Photograph($"{pictures}work-hint");
        await Pick("By themselves");
        Check(capital.Work.Count == 0 && ButtonsNamed("By themselves").First().ButtonPressed, "followers go to work by themselves again");

        // What is written counts at once, whatever the player presses next.
        await ScrollTo(fields[0]);
        await WriteInto(fields[0].GetLineEdit(), "6");
        await Pick("By themselves");
        Check(capital.Work.Count == 0 && fields[0].GetLineEdit().Text != "6", $"the button counts more than the number before it, and not {fields[0].GetLineEdit().Text}");
        int shown = (int)fields[0].Value;
        await WriteInto(fields[0].GetLineEdit(), $"{shown}");
        await Press(Key.Enter);
        Check(capital.Work.SequenceEqual([new WorkOrder(Brewing, shown)]), "Enter keeps the number that is there");

        // The wheel moves the strip, also with the mouse on a field. With small text there is nothing to move.
        int wheel = main.TownScreen.Strip.ScrollVertical;
        await WriteInto(fields[0].GetLineEdit(), "5");
        await Click(fields[0].GetGlobalRect().GetCenter(), MouseButton.WheelUp);
        Check(capital.Work.SequenceEqual([new WorkOrder(Brewing, 5)]) && (wheel == 0 || main.TownScreen.Strip.ScrollVertical < wheel), "the wheel moves the strip and changes no number");

        // Another town with the same work gets no number that was written here.
        Site town = campaign.State.Sites.First(site => site.Owner != session.HumanPlayer && campaign.PlaceOf(site) is { Kind: PlaceKind.Town } place && place.Id != capital.Place);
        Arrange(session, () =>
        {
            town.Owner = session.HumanPlayer;
            town.Followers = 20;
            town.Buildings.AddRange(["base:counting-house", "base:brewery", "base:market"]);
        });
        await Press(Key.Escape);
        await Choose("Enter town");
        await Open(TownPart.Work);
        await ScrollTo(fields[0]);
        await WriteInto(fields[0].GetLineEdit(), "4");
        await Press(Key.P);
        Check(main.TownScreen.Town == town && town.Work.Count == 0 && capital.Work.SequenceEqual([new WorkOrder(Brewing, 4)]),
            $"a number counts for the town where it was written, not {string.Join(", ", town.Work)}");
        await Photograph($"{pictures}town-small");

        // Whoever sends all followers decides about work too. Everybody goes on with what they do.
        await Press(Key.P);
        int[] working = [.. campaign.WorkAt(capital).Select(industry => industry.Workers)];
        await Open(TownPart.Guards);
        await TurnTheSwitchForFollowers(campaign.State.Players[session.HumanPlayer]);
        await Open(TownPart.Work);
        Check(campaign.WorkAt(capital).Select(industry => industry.Workers).SequenceEqual(working) && ButtonsNamed("By themselves").All(button => button is { Disabled: true, ButtonPressed: false }),
            "nobody stops to work when the player sends all followers");
        await Photograph($"{pictures}work-by-hand");
        await Open(TownPart.Guards);
        await TurnTheSwitchForFollowers(campaign.State.Players[session.HumanPlayer]);
        await Open(TownPart.Work);
        Check(capital.Work.Count == 0 && ButtonsNamed("By themselves").All(button => button is { Disabled: false, ButtonPressed: true }), "all of them go by themselves again");
        await Press(Key.Escape);

        // Once everything stands, there is a building or a field for each industry, and still no name covers another.
        Arrange(session, () =>
        {
            capital.Buildings.AddRange([.. campaign.BuildingsFor(capital).Select(building => building.Id).Except(capital.Buildings)]);
            capital.Followers = 130;
        });
        await Choose("Enter town");
        CheckNamesOf(main.TownScreen.Picture);
        Rect2 seen = main.TownScreen.Picture.GetGlobalRect();
        Check(main.TownScreen.TabRow.GetChildren().OfType<Control>().Where(part => part.Visible).All(part => !part.GetGlobalRect().Intersects(seen)), "the picture leaves room for the buttons above it, however large the numbers are");
        await Photograph($"{pictures}town-full");
        await Open(TownPart.Work);
        Check(main.TownScreen.Work.Fields.Count() == campaign.WorkAt(capital).Count, "every industry has its line");
        await Photograph($"{pictures}work-full");

        // Nothing has to be built for anybody any more, so every recruit shows a price and what they need.
        await Open(TownPart.Recruit);
        Check(main.GetViewport().GetVisibleRect().Size.Y < LargeScreen || !main.TownScreen.Strip.GetVScrollBar().Visible, "on a large screen all recruits are in sight even then");
        await Photograph($"{pictures}recruits-full");
        await Press(Key.Escape);

        // Whoever wants more workers than there are followers is told so, and the cards still fit into the strip.
        Arrange(session, () =>
        {
            capital.Followers = 25;
            capital.Work.AddRange(campaign.WorkAt(capital).Select((industry, number) => new WorkOrder(industry.District, number == 0 ? 6 : industry.Places)));
        });
        await Choose("Enter town");
        await Open(TownPart.Work);
        Label[] about = [.. Find<Label>(main.TownScreen.Work)];
        Industry[] tooFew = [.. campaign.WorkAt(capital).Where(industry => industry.Workers < industry.Wanted)];
        Check(tooFew.Length > 0 && tooFew.All(industry => about.Any(words => words.Text.StartsWith(session.Content.Districts[industry.District].Name, StringComparison.Ordinal) && words.Text.EndsWith($"\n{industry.Wanted - industry.Workers} workers missing", StringComparison.Ordinal))),
            "the town says how many are missing where there are fewer than the player wants");
        Check(about.All(words => words.GetThemeFont("font").GetMultilineStringSize(words.Text, fontSize: words.GetThemeFontSize("font_size")).X <= words.Size.X + 1), "and nothing of that is cut off");
        await Photograph($"{pictures}work-short");
        await Press(Key.Escape);
        await SaveAndLoad();

        int Brewers() => campaign.WorkAt(capital).Single(industry => industry.District == Brewing).Workers;

        bool InTown() => main.TownScreen.Town == capital && !main.Dialog.Visible;
    }

    /// <summary>A village gets its first industry, whose workers stay there. Then nobody leaves it any more, until it is a town.</summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task LetAVillageGrow(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Player player = campaign.State.Players[session.HumanPlayer];
        Site village = campaign.State.Sites.First(site => campaign.PlaceOf(site).Kind == PlaceKind.Village);
        GrowthDef growth = campaign.GrowthOf(village)!;
        Arrange(session, () =>
        {
            (village.Owner, village.Followers) = (session.HumanPlayer, 14);
            GiveGold(session, 5000);
            LeaveUndefended(village);
        });
        await DoubleClickOn(village.Position);
        string grow = $"Grow: {ConstructionText.CostOf(growth.Price, growth.Turns)}";
        Check(main.TownScreen.Town == village && ButtonNamed(grow) is { Disabled: true }, "a small village cannot become a town yet");
        BuildingDef house = session.Content.Buildings["base:counting-house"];
        await Choose("Treasury");
        await Choose(house.Name);
        LetItStand(session, village);
        await Press(Key.Escape);
        await LookAt(village);
        await Choose("Enter village");
        Check(village.Buildings.SequenceEqual([house.Id]) && campaign.WorkAt(village).Single() is { Workers: 10, Places: 10 }, $"ten followers work in the village, not \"{main.Message}\"");
        await Photograph($"{pictures}village");
        await Choose("Keep everyone here");
        await Press(Key.Escape);
        await EndTurn();
        Check(village.KeepsEveryone && village.Followers >= 14, $"nobody leaves the village, so {village.Followers} live there");

        // Whoever takes a place can find something begun there for which it has no plot in the picture.
        BuildingDef tooLarge = session.Content.Buildings["base:great-library"];
        Arrange(session, () =>
        {
            village.Followers = growth.Followers;
            village.UnderWay.Add(new Construction(tooLarge.Id, campaign.State.Turn - 1, campaign.State.Turn + 5, Paid: 0));
        });
        await LookAt(village);
        await Choose("Enter village");
        await Click(main.TownScreen.UnderWay.Single().GetGlobalRect().GetCenter());
        Check(main.Dialog.Visible && WordsInDialog().Any(words => words.Contains("Nothing comes back", StringComparison.Ordinal)), $"a click on its line asks whether to call it off, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Choose("Call it off");
        Check(village.UnderWay.Count == 0 && main.TownScreen.UnderWay.Count == 0, "and then nobody builds it any more");
        string name = village.Name;
        await DoubleClickAt(ButtonNamed(grow).GetGlobalRect().GetCenter());
        Check(!main.Dialog.Visible && village.UnderWay.Count == 1, "a double click begins it once, and does not ask to end it");
        Check(village.Place != growth.Into && ButtonNamed($"Growing: {growth.Turns} turns left") is { Disabled: false }, "the village stays one until everything is done");
        await Photograph($"{pictures}village-growing");
        await Press(Key.Escape);
        Arrange(session, () => village.UnderWay[0] = village.UnderWay[0] with { Stands = campaign.State.Turn + 1 });
        await EndTurn();
        Check(village.Place == growth.Into && main.Message.Contains($"{name} is a town now.", StringComparison.Ordinal), $"the village is a town now, not \"{main.Message}\"");
        main.TurnList.Rows.Single(row => row.Text == $"{name} is a town now.").Pressed!();
        await NextFrames();
        Check(main.TownScreen.Town == village, "a click on the news opens the new town");
        await Photograph($"{pictures}village-grown");
        await Press(Key.Escape);
        await SaveAndLoad();
    }

    /// <summary>
    /// Mercenaries and a merchant stay at the capital. The player hires a squad, buys the artifact and better trade, sees the
    /// next band on its way, and hears when it comes.
    /// </summary>
    private async Task HireMercenariesAndTrade()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        TravellerRules rules = session.Content.Rules.Travellers;
        Player player = campaign.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Traveller band = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries);
        Traveller merchant = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant && traveller.Artifact is not null);
        ArtifactDef artifact = session.Content.Artifacts[merchant.Artifact!];
        int leaves = campaign.State.Turn + rules.Stay;
        Squad hired = Squad.Fresh(session.Content, campaign.State.TakeId(), "base:wolf-rider", level: 2, culture: Squad.OfNoPeople);
        Squad stays = Squad.Fresh(session.Content, campaign.State.TakeId(), "base:bandit", level: 2, culture: Squad.OfNoPeople);
        Arrange(session, () =>
        {
            GiveGold(session, player.Gold + 2000);
            (band.Host, band.Site, band.Goal, band.Position, band.Until) = (session.HumanPlayer, capital.Id, null, capital.Position, leaves);
            band.Squads.Clear();
            band.Squads.AddRange([stays, hired]);
            (merchant.Host, merchant.Site, merchant.Goal, merchant.Position, merchant.Until) = (session.HumanPlayer, capital.Id, null, capital.Position, leaves);
        });
        await LookAt(capital);
        Check(main.PlacePanel.Words.Contains($"Until turn {leaves - 1}: mercenaries, a merchant.", StringComparison.Ordinal),
            $"the panel of the capital tells who stays there and until when, not \"{main.PlacePanel.Words}\"");
        await Photograph("travellers-place");

        // They stand side by side at the corner of the town, so the second one is far from its tile.
        await MoveMouse(main.World.TravellerOnScreen(capital.Position, number: 1), by: Vector2.One, held: 0);
        Check(main.World.Hint == "Mercenaries and a merchant", $"the map says who stays there when the mouse rests on the second of them, not \"{main.World.Hint}\"");
        Vector2 drag = new(-80, 40);
        await MoveMouse(main.World.TravellerOnScreen(capital.Position, number: 1) + drag, by: drag, MouseButtonMask.Right);
        Check(main.World.Hint == "Mercenaries and a merchant", $"the map still says so after it was moved with them under the mouse, not \"{main.World.Hint}\"");
        await Choose("Travellers");
        await Photograph("travellers");
        Check(ButtonNamed(OnCard(stays)).IsVisibleInTree() && ButtonNamed(artifact.Name).TooltipText.StartsWith(artifact.Name, StringComparison.Ordinal),
            "the travellers show whom the player can hire and what the merchant sells");
        Check(ButtonNamed(artifact.Name).Text.Replace('\n', ' ').EndsWith($" gold {EffectText.EffectOf(artifact)}", StringComparison.OrdinalIgnoreCase), $"what it does stands on the button too, not \"{ButtonNamed(artifact.Name).Text}\"");
        (int gold, int followers, int price) = (player.Gold, capital.Followers, campaign.WorthOf(hired));
        Check(ButtonNamed(OnCard(hired)).Text.Contains($"\n{price} gold, ", StringComparison.Ordinal), "the price of a mercenary is what the squad is worth");
        await Choose(OnCard(hired));
        Check(player.Gold == gold - price && capital.Followers == followers && session.HumanArmies.Any(army => army.Squads.Contains(hired)) && !band.Squads.Contains(hired),
            "a mercenary is paid for, takes no follower and joins an army at the capital");

        await Choose("Travellers");
        gold = player.Gold;
        await Choose(artifact.Name);
        Check(merchant.Artifact is null && campaign.State.Artifacts.Exists(bought => bought.Id == artifact.Id) && player.Gold == gold - artifact.Price
            && main.Message.StartsWith($"Bought: {artifact.Name}.", StringComparison.Ordinal),
            $"the merchant sells the artifact for its price, not \"{main.Message}\"");

        await Choose("Travellers");
        gold = player.Gold;
        await Choose($"Better trade for {rules.TradeTurns} turns");
        Check(player.TradeDeal == rules.TradeTurns && player.Gold == gold - rules.TradePrice, "better trade is paid for");
        await RestMouseOn(main.Stores.First());
        Check(main.Stores.First().TooltipText.Contains($"better prices for {rules.TradeTurns} more turns", StringComparison.Ordinal), "the gold tells how long better trade lasts");
        await Photograph("trade");

        // The rest of the band goes on, and the next one comes to the capital. It stands in front of it, where the player sees it.
        GridPoint near = StepsFrom(campaign, capital.Position).OrderBy(step => campaign.Map.Grid.Delta(capital.Position, step) is { X: >= 0, Y: >= 0 } ? 0 : 1).First();
        Arrange(session, () =>
        {
            (band.Site, band.Goal, band.Position, band.Until) = (null, capital.Id, near, campaign.State.Turn + 1);
        });
        await SeeTravellersOn(near, "Mercenaries");
        await Photograph("travellers-on-the-way");
        await SendSomebodyToTravellers(session, near);
        await EndTurn();
        Check(band.Site == capital.Id && band.Position == capital.Position
            && main.Message.Contains($"Mercenaries at {capital.Name}, until turn {campaign.State.Turn + campaign.StayAt(capital) - 1}.", StringComparison.Ordinal),
            $"the player hears of the mercenaries who came to their capital, not \"{main.Message}\"");
        await CheckNewsInTheList($"Mercenaries at {capital.Name}", $"Until turn {campaign.State.Turn + campaign.StayAt(capital) - 1}");
        await Photograph("mercenaries-came");
    }

    /// <summary>The view moves on while the mouse rests at an edge of the screen, also where a panel lies, and stops when it leaves.</summary>
    private async Task PushTheEdges(GridPoint seen)
    {
        Vector2 size = main.GetViewport().GetVisibleRect().Size;
        foreach ((Vector2 edge, Vector2 way) in ((Vector2, Vector2)[])[(new(1, 400), Vector2.Left), (new(size.X - 1, 400), Vector2.Right), (new(700, 1), Vector2.Up), (new(700, size.Y - 1), Vector2.Down)])
        {
            Vector2 before = main.World.ToScreen(seen);
            await MoveMouse(edge, by: Vector2.One, held: 0);
            await main.ToSignal(main.GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
            await MoveMouse(size / 2, by: Vector2.One, held: 0);
            Vector2 after = main.World.ToScreen(seen);
            Check((before - after).Normalized().Dot(way) > 0.99f, $"the mouse at {edge} moves the view {way}, not from {before} to {after}");
            await NextFrames();
            Check(main.World.ToScreen(seen).IsEqualApprox(after), "the view stops when the mouse leaves the edge");
        }

        main.World.Focus(seen);
    }

    /// <summary>The map says who travels on a tile when the mouse rests on them, and so does a click on them. An army stands beside them, so their window opens.</summary>
    private async Task SeeTravellersOn(GridPoint tile, string who)
    {
        await LookAt(tile);
        Vector2 sign = main.World.TravellerOnScreen(tile);
        await MoveMouse(sign, by: Vector2.One, held: 0);
        Check(main.World.Hint == who, $"the map says who travels under the mouse, not \"{main.World.Hint}\"");
        await Click(sign);
        Check(main.Message.EndsWith($"{who} are there.", StringComparison.Ordinal), $"a click on travellers says who they are, not \"{main.Message}\"");
        Check(SaidInDialog("Travellers on the road"), "and shows what they offer, because an army stands beside them");
        await Press(Key.Escape);
    }

    /// <summary>
    /// The player comes second here, so that followers of the computer arrive in the turns of the others too. The player sends
    /// two followers of the capital to live at the temple, watches their way, and hears when they arrive. A guard of the
    /// computer comes to its capital meanwhile, and the player never hears of that.
    /// </summary>
    private async Task HearOfFollowersOnTheirWay()
    {
        GameSession session = NewGame("Chaos");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        int rival = 1 - session.HumanPlayer;
        Site capital = session.HumanPlaces.Single();
        Site theirs = campaign.State.Sites.First(site => site.Owner == rival && campaign.PlaceOf(site).Kind == PlaceKind.Town);
        Site temple = campaign.State.Sites.Where(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Temple)
            .MinBy(site => campaign.Map.Grid.Distance(site.Position, capital.Position))!;
        Arrange(session, () =>
        {
            temple.Owner = session.HumanPlayer;
            temple.Guards.Clear();
        });
        await LookAt(capital);
        await Choose("Followers");
        await Choose("Send followers");
        await WriteInto(Find<SpinBox>(main.Dialog).Single().GetLineEdit(), "2");
        await Choose($"{temple.Name}, yours");
        await Choose("Live there");
        int arrives = session.View.WaysOf(session.HumanPlayer).Single().Arrives;

        // A squad of guards of the computer has fallen, and a follower comes to take its place when the others arrive.
        FillTheRoom(session, theirs);
        Squad fallen = theirs.Guards[^1];
        Journey coming = new() { Owner = rival, Followers = 1, From = theirs.Id, To = theirs.Id, Arrives = arrives, Guard = fallen.Unit, Settles = true };
        Arrange(session, () =>
        {
            theirs.Guards.Remove(fallen);
            campaign.State.Journeys.Add(coming);
        });
        await Press(Key.W);
        Check(main.World.ShowsWays && main.Ways.ButtonPressed && main.Message.StartsWith("Your followers on their way: 2.", StringComparison.Ordinal),
            $"W shows the way of the two followers, not \"{main.Message}\"");
        ReadTheWays(notes: 1);
        await Photograph("ways");

        while (campaign.State.Turn < arrives)
        {
            await EndTurn();
        }

        Check(!campaign.State.Journeys.Contains(coming), "the guard of the computer has arrived in the turns of the others");
        Check(main.Message.Contains($"Arrived: 2 at {temple.Name}.", StringComparison.Ordinal)
            && !main.Message.Contains(" at Capital", StringComparison.Ordinal) && !main.Message.Contains("a place", StringComparison.Ordinal),
            $"the player hears of their own followers who arrived, and of nobody else, not \"{main.Message}\"");
        await Photograph("followers-arrived");
        Button[] news = [.. Find<Button>(main.TurnList).Where(row => row.Text.StartsWith("Arrived: ", StringComparison.Ordinal) || row.Text.StartsWith("New guards: ", StringComparison.Ordinal))];
        Check(news.Length == 2 && Array.TrueForAll(news, row => row.GetThemeFont("font").GetStringSize(row.Text, fontSize: row.GetThemeFontSize("font_size")).X <= row.Size.X - row.GetThemeStylebox("normal").GetMinimumSize().X),
            $"the list tells who arrived and who stands guard, and nothing is cut off, not \"{string.Join(", ", news.Select(row => row.Text))}\"");
        await Choose("On the way (W)");
        Check(!main.World.ShowsWays && !main.Ways.ButtonPressed, "the button hides the ways again");
    }

    /// <summary>The lord falls together with the only army. The game goes on from the capital, until there is somebody else to lead.</summary>
    private async Task FindANewLord()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        CampaignState state = session.Truth.State;
        Player player = state.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Army rival = RivalOf(session);
        GridPoint field = (await OpenTilesNear(session.Truth, capital.Position)).First();
        Arrange(session, () => army.Position = field);
        Meet(session, strong: rival, weak: army);

        // So badly wounded that the first blow that lands is the last. Whoever is worth nothing at all would leave before it.
        Arrange(session, () => army.Squads.Single().FigureHealth[0] = 40);
        await SendToArmy(rival.Position);
        CheckWhereItIs("Battle!", place: null);
        await Choose("Automatic");
        Check(player.Lord is null && !session.HumanArmies.Any() && !session.IsOver, "the game goes on without the lord, and even without an army");
        Check(SaidInDialog("You need a new lord: recruit a champion in one of your towns."), $"the window says how to get a new lord, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph("lord-fallen");
        await Choose("Continue");
        Check(!ButtonsNamed("Choose a lord").Any(), "nobody is left who could be the new lord");
        await Photograph("no-army");
        await LookForAChampion(session);
        await SaveAndLoad();

        session = main.Session!;
        state = session.Truth.State;
        player = state.Players[session.HumanPlayer];
        await LookAt(session.HumanPlaces.Single());
        await Choose("Recruit");
        await Recruit(TitleOf(session.Truth.RecruitableTroops(main.Place!)[0], main.Place!));
        Squad heir = Squad.Fresh(session.Content, state.TakeId(), "base:captain", level: 3);
        Arrange(session, () => session.HumanArmies.Single().Squads.Add(heir));
        await Press(Key.Tab);
        await Photograph("no-lord");
        Check(main.TurnList.Rows.First(row => row.Kind == TurnRowKind.Order) is { Text: "Choose a lord", Detail: "You have no lord" }, "the list says first that a champion could lead");
        await Pick("Choose a lord", nth: 1);
        Check(ButtonsNamed(OnCard(heir)).Any(), "its row asks who");
        await Press(Key.Escape);

        // The button in the top line does the same, and the line does not grow with it.
        Check(ButtonsNamed("Choose a lord").First().GetGlobalRect().End.Y < 40 && main.Panels.First().Size.Y < 50, "the button for it fits into the top line");
        await Pick("Choose a lord");
        await Photograph("choose-lord");
        await Choose(OnCard(heir));
        Check(player.Lord == heir.Id && !ButtonsNamed("Choose a lord").Any(), "a champion can take the place of the fallen lord");
        await SaveAndLoad();
    }

    private async Task BeRaided()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        CampaignState state = session.Truth.State;
        GridPoint beside = StepsFrom(session.Truth, session.HumanArmies.Single().Position).First();

        // Enough of them that they dare to attack a whole town with an army in it.
        Army trolls = new() { Id = state.TakeId(), Owner = Player.Nobody, Position = beside, Squads = [] };
        int needed = session.Truth.StrengthOf(session.Truth.DefendersAt(session.HumanArmies.Single().Position)) * 5 / 4;
        while (session.Truth.StrengthOf(trolls.Squads) < needed)
        {
            trolls.Squads.Add(Squad.Fresh(session.Content, state.TakeId(), "base:cave-troll", level: 5));
        }

        Arrange(session, () => state.Armies.Add(trolls));
        await Photograph("creatures");
        await Press(Key.Enter);
        await WaitUntil(() => main.Dialog.Visible);
        await Photograph("raid");
        CheckWhereItIs($"Creatures attack your {session.HumanPlaces.Single().Name}!", session.HumanPlaces.Single());
        Check(state.ActivePlayer == Player.Nobody && state.Pending is not null, "roaming creatures attack in a turn of their own");
        await SaveAndLoad();
        await Choose("Automatic");
        Check(main.Session!.Truth.State.BattleCount > 0, "the raid is fought after loading too");
    }

    private async Task FindAnArtifact()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        Army army = session.HumanArmies.Single();
        Site lair = campaign.State.Sites.Find(site => campaign.State.Artifacts.Exists(artifact => artifact.Site == site.Id))!;
        Arrange(session, () => army.Position = StepsFrom(campaign, lair.Position).First());
        Check(session.View.State.Artifacts.Count == 0, "nobody knows where the artifacts are");
        await ClickOn(lair.Position, with: MouseButton.Right);
        await Photograph("dangerous-lair");
        Arrange(session, lair.Guards.Clear);

        // The name reaches over the tiles in front, but it belongs to the lair.
        await ClickOn(lair.Position, above: -32, MouseButton.Right);
        Check(session.View.ArtifactsOf(army.Squads) is [{ } artifact] && main.Message.Contains(artifact.Name), "a champion picks up what the lair held, and the player hears of it");
        await Photograph("artifact");
    }

    /// <summary>The player comes second here, so the computer also has to open the game.</summary>
    private async Task BeAttackedAndLose()
    {
        GameSession session = NewGame("Chaos");
        File.Delete(GameSession.AutoSave);
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(SaveFile.Describe(GameSession.AutoSave) is { Leader: "Chaos", Turn: 1 }, "a new game saves itself at once if there is none that it could cost");
        Army ours = session.HumanArmies.Single();
        Meet(session, strong: RivalOf(session), weak: ours);
        Artifact trophy = session.Truth.State.Artifacts[0];
        Arrange(session, () => (trophy.Site, trophy.Bearer) = (null, session.Truth.State.Players[RivalOf(session).Owner].Lord));
        await Press(Key.Enter);
        await WaitUntil(() => main.Dialog.Visible);
        await Photograph("attacked");
        string carries = $"\nCarries: {session.Content.Artifacts[trophy.Id].Name}";
        SquadCard[] bearers = [.. main.Dialog.FindChildren("*", nameof(Button), recursive: true, owned: false).OfType<SquadCard>().Where(card => card.TooltipText.Contains(carries, StringComparison.Ordinal))];
        Check(bearers.Length == 1, "the window before a battle tells who carries an artifact, because it counts for their strength");
        await RestMouseOn(bearers[0]);
        await Photograph("attacked-hint");

        // On the way to a button the mouse leaves the card, and the explanation closes. It would lie above the button.
        await MoveMouse(new Vector2(60, 60), by: Vector2.One, held: 0);
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Check(view.Side == Battle.Defender, "the player leads the defence");
        await Choose("Retreat");
        await Press(Key.Space);
        await WaitUntil(() => view.ResultStrength == 1);
        Check(view.Result == "Defeat", $"whoever leaves the field has lost the battle, not \"{view.Result}\"");
        await Photograph("defeat");
        await Click(view.FreeArea().GetCenter());
        Check(main.CurrentBattle is null && main.Dialog.Visible, "a click goes on to the result");
        Check(session.HumanArmies.Contains(ours), "an army that retreats survives");

        while (!session.IsOver)
        {
            await WaitUntil(() => main.Dialog.Visible || main.IsPlayersTurn);
            await Choose(!main.Dialog.Visible ? "End turn (Space)" : session.Truth.State.Pending is null ? "Continue" : "Automatic");
        }

        await Photograph("lost");
        Check(!File.Exists(GameSession.AutoSave), "nobody goes on with a game that is over");
        await Press(Key.Enter);
        await Press(Key.Escape);
        File.Delete(GameSession.QuickSave);
        await Press(Key.F5);
        Check(main.Dialog.Visible && !File.Exists(GameSession.QuickSave), "the end of a game is neither closed by accident nor saved");
    }

    private async Task WinTheGame()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Army rival = RivalOf(session);
        Meet(session, strong: session.HumanArmies.Single(), weak: rival);

        // Alone against a whole army that comes at once, but just tough enough to get out of it again.
        Check(Enumerable.Range(4, 20).Any(level =>
        {
            Arrange(session, () => rival.Squads[0] = Squad.Fresh(session.Content, rival.Squads[0].Id, rival.Squads[0].Unit, level));
            return GetsAway(session, rival);
        }), "somebody who is tough enough gets away from a whole army");
        await SendToArmy(rival.Position);
        Check(main.Dialog.Visible, "two right-clicks on the top of an army attack it");
        await Choose("Automatic");
        await Photograph("taken");
        Site town = session.Truth.SiteAt(session.HumanArmies.Single().Position)!;
        Check(SaidInDialog($"{town.Name} is yours: {BattleNews.Brings(session.View, town)}.") && SaidInDialog($"{session.NameOf(rival.Owner)} got away. Your army can go on in the next turn."),
            $"the window after a battle says first what was won, and who got away, not \"{string.Join(" | ", WordsInDialog())}\"");
        Check(session.Truth.State.Armies.Contains(rival) && session.Truth.State.Winner is null, "a rival who cannot win gets away once");
        await Choose("Keep");

        // Another army would not have to rest, and could catch them now.
        Arrange(session, () => session.HumanArmies.Single().Squads.ForEach(squad => squad.Movement = session.Content.Units[squad.Unit].March));
        await SendToArmy(rival.Position);
        await Choose("Automatic");
        Check(session.Truth.State.Winner == session.HumanPlayer, "taking the last army and the last town of the last rival wins the game");
        await Photograph("won");
    }

    /// <summary>Whether an army will lose its place to the one army of the player, but not its life. Played ahead with the same dice in a copy of the game.</summary>
    private static bool GetsAway(GameSession session, Army rival)
    {
        string file = Path.GetTempFileName();
        SaveFile.Write(file, session.Map, session.Truth.State);
        Campaign ahead = SaveFile.Load(file, session.Content).Campaign;
        File.Delete(file);
        ahead.Execute(new MoveArmy(session.HumanArmies.Single().Id, rival.Position));
        return ahead.Execute(new FightAutomatically()).IsDone && ahead.FindArmy(rival.Id) is not null && ahead.SiteAt(rival.Position)?.Owner == session.HumanPlayer;
    }

    private async Task MakeAMap()
    {
        const char Sea = '~';
        await Choose("Your own maps");
        await Photograph("no-maps");
        await Choose("New map");
        await Photograph("new-map");
        await Choose("Random world, 64 by 64");
        await Press(Key.Escape);
        await Choose("Leave the editor");
        Check(main.Editor is null && main.Session is null && ButtonNamed("First Steps").IsVisibleInTree(), "whoever came from the start screen gets back to it");
        await GoOnWithTheLastGame();
        await Choose("Your own maps");
        await Choose("New map");
        await Choose("Open grass, 64 by 64");
        EditorScreen editor = main.Editor!;
        Check(editor.IsOpen && ButtonNamed("Play").Disabled && !Directory.Exists(GameSession.OwnMaps), "a new map cannot be played, and leaves no file before it changes");

        // One stroke, with a quick move of the mouse that jumps over tiles.
        await Choose("Sea");
        await ClickOn(new GridPoint(32, 32), release: false);
        Check(SeaTiles() == 21, "the brush is five tiles wide, without the corners");
        Vector2 from = Shown.ToScreen(new GridPoint(32, 32));
        Vector2 to = Shown.ToScreen(new GridPoint(44, 32));
        await MoveMouse(to, to - from, MouseButtonMask.Left);
        Check(SeaTiles() == 81 && editor.Map.Rows[32][30..47] == new string(Sea, 17), "a stroke has no gaps");
        await Press(Key.Z, withCtrl: true);
        Check(SeaTiles() == 0, "one step back takes the whole stroke away");
        await Press(Key.Y, withCtrl: true);
        Check(SeaTiles() == 81, "one step forward brings it back");

        await Choose("Great Temple");
        await ClickOn(new GridPoint(16, 20));
        await Pick("Order");
        await ClickOn(new GridPoint(16, 24));
        await Choose("Another faction");
        await Photograph("another-faction");
        await Choose("Cancel");
        Check(!main.Dialog.Visible, "whoever wants no other faction gets back to the map");
        await Choose("Another faction");
        await Choose("Choose");
        await ClickOn(new GridPoint(48, 48));
        await Choose("Brewing village");
        await ClickOn(new GridPoint(20, 28));
        await ClickOn(new GridPoint(24, 28));
        await ClickOn(new GridPoint(24, 28), above: 10, MouseButton.Right);
        await Choose("Take it away");
        Check(editor.Map.Sites.Select(site => site.Name).SequenceEqual(["Great Temple", "Brewing village"]) && editor.Map.Starts.Count == 2, "places and starts stay where they were put, until they are taken away");
        await WaitUntil(() => !ButtonNamed("Play").Disabled);
        await Photograph("editor");
        await ChangeAPlace(editor);
        await PlanEvents(editor);

        await WriteInto(Find<LineEdit>(editor).Single(), "My own map");
        await Press(Key.Enter);
        Check(editor.Map.Name == "My own map", $"the map has the name that was written, not '{editor.Map.Name}'");
        Check(Directory.GetFiles(GameSession.OwnMaps).Select(Path.GetFileName).SequenceEqual(["own-my-own-map.map.json"]), "its file has the same name, and the old one is gone");

        await Choose("Play");
        Select(Lists.First(), "Order");
        await Photograph("leader-on-own-map");
        await Choose("Start");
        await WaitUntil(() => main.IsPlayersTurn);
        Check(!editor.IsOpen && main.Session!.Map.Name == "My own map", "the map can be tried at once");
        await Photograph("own-map-played");
        await SeeAnEvent();
        await Press(Key.Escape);
        Check(ButtonNamed("Quit").IsVisibleInTree() && SaveFile.Describe(GameSession.AutoSave)!.Turn == 14, "a game that only tries a map does not take the place of a real one, which was saved when the player left it");
        await Choose("Back to the editor");
        Check(editor.IsOpen && editor == main.Editor, "the editor is as it was");
        await Press(Key.Escape);
        await Photograph("editor-menu");
        await Choose("Leave the editor");
        Check(main.Editor is null && main.IsPlayersTurn, "behind the editor waits the game");

        await Press(Key.Escape);
        Check(ButtonNamed("Quit").IsVisibleInTree(), "it still only tries a map when the editor is gone");
        await Choose("New game");
        await Choose("Your own maps");
        await Photograph("own-maps");
        await Choose("Change");
        Check(main.Editor!.Map.Rows.SequenceEqual(editor.Map.Rows) && main.Editor.Map.Events.Count == 2, "the map is as it was left");
        await ReachTheGoal();
        main.StartSession(NewGame("Order"));
        await WaitUntil(() => main.IsPlayersTurn);
        await Press(Key.Escape);
        Check(ButtonNamed("Save and quit").IsVisibleInTree(), "a game on another map is a real one, even while the editor waits");
        await Choose("Back to the editor");
        await Press(Key.Escape);
        await Choose("Leave the editor");
        Check(SaveFile.Describe(GameSession.AutoSave)!.Turn == 14, "a look at a new game costs nobody the one before");
        await Press(Key.Escape);
        await Choose("Save and quit");
        await Photograph("save-over");
        Check(WordsInDialog().Any(text => text.Contains("Order, turn 14", StringComparison.Ordinal)), "nobody saves over another game without knowing which one");
        await Choose("Back");
        await Choose("New game");

        int SeaTiles() => editor.Map.Rows.Sum(row => row.Count(tile => tile == Sea));
    }

    private async Task ChangeAPlace(EditorScreen editor)
    {
        await ClickOn(new GridPoint(20, 28), above: 10, MouseButton.Right);
        await WriteInto(Find<LineEdit>(main.Dialog).First(), "Old Mill");
        await WriteInto(Find<SpinBox>(main.Dialog).First().GetLineEdit(), "250");
        int guards = editor.Map.Sites[^1].Guards.Count;
        await Choose("Add a squad");
        Select(Find<OptionButton>(main.Dialog).Last(), Array.FindIndex(SquadList.Everyone(GameSession.LoadContent()), unit => unit.Id == "base:unicorn"));
        await Photograph("change-place");
        await Choose("Done");
        MapSite mill = editor.Map.Sites[^1];
        Check(mill.Name == "Old Mill" && mill.Loot == 250, $"the place has the name and the gold that were written, not '{mill.Name}' and {mill.Loot}");
        Check(mill.Guards.Count == guards + 1 && mill.Guards[^1].Unit == "base:unicorn", "the new guards are there");

        await Choose("Capital");
        await ClickOn(new GridPoint(16, 24));
        await ClickOn(new GridPoint(16, 24), above: 10, MouseButton.Right);
        await Choose("Change Capital");
        await WriteInto(Find<LineEdit>(main.Dialog).First(), "Home");
        await Choose("Done");
        Check(editor.Map.Sites[^1].Name == "Home" && editor.Map.Starts.Count == 2, "a people can start in a town");
        await ClickOn(new GridPoint(16, 24), above: 10, MouseButton.Right);
        Select(Find<OptionButton>(main.Dialog).Last(), "can lead them");
        await Photograph("change-start");
        await Choose("Done");
        Check(editor.Map.Starts.Single(start => start.Faction.Name == "Order").Kind == StartKind.Fixed, "nobody can take the place of Order");
        await Press(Key.Z, withCtrl: true);
        Check(editor.Map.Starts.Single(start => start.Faction.Name == "Order").Kind == StartKind.Open, "that can be undone like everything else");
    }

    /// <summary>One event close to where Order starts, and the goal of the map behind it.</summary>
    private async Task PlanEvents(EditorScreen editor)
    {
        await Choose("Event");
        await ClickOn(new GridPoint(16, 28));
        await WriteInto(Find<LineEdit>(main.Dialog).First(), "The old bridge");
        await Click(Find<TextEdit>(main.Dialog).Single().GetGlobalRect().GetCenter());
        await Write("A stranger waits for you");
        await WriteInto(Find<SpinBox>(main.Dialog).ElementAt(1).GetLineEdit(), "75");
        await Photograph("plan-event");
        await Choose("Done");
        MapEvent bridge = editor.Map.Events.Single();
        Check(
            bridge.Name == "The old bridge" && bridge.When == new EventCause(Within: 2) && bridge.Then == new EventEffect("A stranger waits for you", Gold: 75),
            $"the event is what the form says, not {bridge}");

        await ClickOn(new GridPoint(16, 36));
        await WriteInto(Find<LineEdit>(main.Dialog).First(), "The goal");
        Select(Find<OptionButton>(main.Dialog).First(), "only Order");
        Select(Find<OptionButton>(main.Dialog).ElementAt(5), "The old bridge");
        Select(Find<OptionButton>(main.Dialog).Last(), "is won");
        await Choose("Done");
        await ClickOn(new GridPoint(16, 36), above: 10, MouseButton.Right);
        await Photograph("change-event");
        await Choose("Cancel");
        MapEvent goal = editor.Map.Events[^1];
        Check(
            goal.When == new EventCause(Player: editor.Map.Starts.ToList().FindIndex(start => start.Faction.Name == "Order"), Within: 2, After: bridge.Id)
                && goal.Then.Ending == EventEnding.Victory,
            $"one event can wait for another, not {goal}");
        await Photograph("events");
    }

    private async Task SeeAnEvent()
    {
        GameSession session = main.Session!;
        int gold = session.View.State.Players[session.HumanPlayer].Gold;
        await SendTo(new GridPoint(16, 30));
        Check(session.HumanArmies.Single().Position == new GridPoint(16, 26) && main.Dialog.Visible, "the army stops where something happens, and the player reads what it is");
        await Photograph("event");
        CheckIsInSight(new GridPoint(16, 28), "the place where something happens");
        await Choose("Continue");
        Check(main.IsPlayersTurn && session.View.State.Players[session.HumanPlayer].Gold == gold + 75, "then the player can go on, and has the gold");
        await SaveAndLoad();
        Check(main.IsPlayersTurn, "nobody is told the same thing twice");
        await Press(Key.Escape);
        await Choose("Journal");
        await Photograph("journal");
        await Choose("Back");
    }

    private async Task ReachTheGoal()
    {
        await WaitUntil(() => !ButtonNamed("Play").Disabled);
        await Choose("Play");
        Select(Lists.First(), "Order");
        await Choose("Start");
        await WaitUntil(() => main.IsPlayersTurn);
        for (int order = 0; order < 2; order++)
        {
            await SendTo(new GridPoint(16, 34));
            if (order == 0)
            {
                await Choose("Continue");
            }
        }

        Check(main.Session!.View.State.Winner == main.Session.HumanPlayer, "a map can have a goal of its own");
        await Photograph("goal-reached");
        await Choose("Back to the editor");
    }

    private async Task LeadAFactionOfTheirOwn()
    {
        GameContent content = GameSession.LoadContent();

        // Prefer two different races, as in the open set. A pack can keep cultures or some of their races for later.
        (string culture, string theirs) = (content.OpenCultureFor(Norse), content.OpenCultureFor("base:celtic"));
        FaithDef faith = content.FaithOf(Fire, Life)!;
        CultureDef home = content.Cultures[culture];
        IReadOnlyList<string> available = content.StartingRacesFor(faith, home);
        string[] preferred = [content.RaceIn(faith, home, "base:dwarf"), content.RaceIn(faith, home, "base:elf")];
        string[] pair = [.. preferred.Intersect(available).Union(available).Take(2)];
        (RaceDef leading, RaceDef second) = (content.Races[pair[0]], content.Races[pair[^1]]);
        bool mixed = pair.Length == 2;
        string[] offered = [.. available.Select(id => content.Races[id].Name).Order(NameOrder.Instance)];
        string[] picks = [leading.Id, second.Id, second.Id];
        string[] shields = EntriesFor(Fire, Life, culture, picks, Grip.Shield);
        string[] own = [.. shields[..^1], KitText.NameOf(Grip.BothHands)];
        await Choose("Random world");
        await Photograph("new-game-window");
        Check(Lists.Count() == 2 + FactionPicks.Names.Count && WordsInDialog().Contains("You meet Chaos."), "the lists for the rivals open only for whoever wants to choose them");
        await Choose("Choose your rivals");
        Check(Chosen(row: 0).SequenceEqual(EntriesFor(ReadyMade("Order"))) && Chosen(row: 1).SequenceEqual(EntriesFor(ReadyMade("Chaos"))), "a random world begins with the ready-made factions");
        Check(Lists.Count() == 2 + (2 * FactionPicks.Names.Count), "only as many rivals show as there are");
        Check(Land!.GetItemText(Land.Selected) == "Any" && Land.ItemCount == content.Landscapes.Count + 1, "luck chooses the land of a random world, unless the player does");
        string[] cultures = [.. Enumerable.Range(0, CulturesOf(row: 0).ItemCount).Select(CulturesOf(row: 0).GetItemText)];
        Check(cultures.Order(StringComparer.Ordinal).SequenceEqual(content.OpenCultures().Select(open => open.Name).Order(StringComparer.Ordinal)), $"the player can choose every culture that is not kept for later, not {string.Join(", ", cultures)}");
        SetAll(row: 0, shields);
        await NextFrames();
        Check(WordsInDialog().Any(text => text.Contains("Shields: your infantry have 20 more armour and do 15% less damage with blows.", StringComparison.Ordinal)), "the window says what shields mean");
        await Photograph("own-faction-shields");
        SetAll(row: 0, own);
        await NextFrames();
        CheckRaces(row: 0, offered, [leading.Name, second.Name, second.Name]);
        FactionDef shown = Summary().Faction!;
        string troops = mixed ? $"{leading.Adjective} and {second.Adjective}" : leading.Adjective;
        Check(shown.Races.SequenceEqual(picks) && WordsInDialog().Any(text => text.Contains($"You recruit {troops} troops", StringComparison.Ordinal)) && ButtonNamed("Start").IsVisibleInTree(), "the window says what the faction brings");
        await Photograph("own-faction");
        CheckChoices(except: string.Empty);
        await ReadWhatTheyCarry();
        IReadOnlyList<Control> explained = Summary().Explained;
        Check(explained.Count == 5 + content.CreaturesOf(shown).Count + 6, "the window shows the first army, and every creature and every spell of the faction");
        await RestMouseOn(explained[5]);
        await Photograph("creature-of-a-faction");
        await RestMouseOn(explained[^6]);
        Check(explained[^6].TooltipText.StartsWith($"{content.SpellsOf(shown.Faith)[0].Name}, ", StringComparison.Ordinal) && explained[^6].TooltipText.Contains("One enemy squad: ", StringComparison.Ordinal), $"and explains them, not \"{explained[^6].TooltipText}\"");
        await Photograph("spells-of-a-faith");

        // Everybody can be anybody, but nobody meets their own people.
        SetAll(row: 1, [own[1], own[0], .. own[2..^1]]);
        await NextFrames();
        CheckRaces(row: 1, ["Any", .. offered], [leading.Name, second.Name, second.Name]);
        Check(WordsInDialog().Any(text => text.Contains("Nobody can meet their own people", StringComparison.Ordinal)), "the window says when a rival is the same people");
        await Choose("Start");
        Check(ButtonsNamed("Try again").Any(), "such a game does not start");
        await Choose("Try again");
        Check(WordsInDialog().Any(text => text.Contains("Nobody can meet their own people", StringComparison.Ordinal)), "another try fails for the same reason");
        await Choose("Back");
        Check(Chosen(row: 0).SequenceEqual(own), "all choices are still there after a mistake");
        SetAll(row: 1, EntriesFor(ReadyMade("Chaos"))[..^1]);
        Select(Lists.ElementAt(FactionPicks.Names.Count), "3");
        await NextFrames();
        Check(Chosen(row: 3).All(entry => entry == "Any"), "whom the player does not choose is left to luck");
        (string death, string celtic) = (ElementNamed("base:death"), CultureNamed(theirs));
        Set(row: 2, "Any", death, "Any", "Any", "Any", celtic);
        Check(WordsInDialog().Contains("You meet Chaos and 2 other rivals."), "one line says whom the player meets");
        await Photograph("rivals");
        await Choose("Surprise me");
        Check(!Chosen(row: 0).Contains("Any") && Chosen(row: 2).SequenceEqual(["Any", death, "Any", "Any", "Any", celtic, "Any"]), "a surprise only changes the player");
        SetAll(row: 0, own);
        shown = Summary().Faction!;
        Select(Land!, "Highlands");
        await Choose("Start");
        await WaitUntil(() => main.IsPlayersTurn);

        GameSession session = main.Session!;
        Check(session.Map.Name.EndsWith(": Highlands", StringComparison.Ordinal) && main.Message.StartsWith(session.Map.Name, StringComparison.Ordinal), $"the world has the land that the player chose, and says so, not \"{main.Message}\"");
        FactionDef[] factions = [.. session.Truth.State.Players.Select(other => other.Faction)];
        foreach (FactionDef faction in factions)
        {
            IReadOnlyList<string> allowed = content.StartingRacesFor(content.Faiths[faction.Faith], content.Cultures[faction.Culture]);
            Check(faction.Races.All(allowed.Contains), $"{faction.Name} begins with races open to their faith and culture");
        }

        Check(factions.Length == 4 && factions[1].Id == "base:chaos" && factions[1].IsSamePeopleAs(ReadyMade("Chaos")), "the chosen rival is there, and two more");
        Check(factions[2].Culture == theirs && session.Content.Faiths[factions[2].Faith].Elements.Contains("base:death"), "a rival is what the player has asked for, and luck decides about the rest");
        Player player = session.Truth.State.Players[session.HumanPlayer];
        Check(session.Content.Faiths[player.Faction.Faith].Joins(Life, Fire) && player.Faction.Culture == culture, "the player has the faith and the culture they chose");
        Check(player.Faction.Color == shown.Color && player.Faction.Name == shown.Name, "and the colour and the name that the window has shown");
        Check(player.Faction.Races.SequenceEqual(picks), "the races are there in the order in which they were chosen");
        Check(player.Faction.Grip == Grip.BothHands && factions[1].Grip == Grip.BothHands, "and everybody fights as they were told to");
        string described = EffectText.Describe(session.Content, player.Faction);
        string times = mixed ? "twice" : "three times";
        Check(
            described.Contains("Your culture: ", StringComparison.Ordinal) == (content.Cultures[culture].Customs is { Count: > 0 })
                && described.Contains($"{second.Name} chosen {times}: {second.Adjective} troops ", StringComparison.Ordinal) == ((second.Deeper?[mixed ? 0 : 1] ?? new SquadChange()) != new SquadChange()),
            $"the player reads what the culture and repeated picks change in \"{described}\"");
        Check(session.HumanArmies.Single().Squads.Skip(1).All(squad => session.Content.Units[squad.Unit].Race == leading.Id), "the leading race fills the first army");
        UnitDef archer = content.VersionOf(second.Id, "base:archer", player.Faction);
        (string leaders, string others) = ($"{leading.Adjective} troops", $"{second.Adjective} troops");
        Site town = session.HumanPlaces.Single();
        await Choose("Recruit");
        if (mixed)
        {
            await Photograph("recruit-dwarves");
            await Choose(others);
            await Photograph("recruit-elves");
        }
        else
        {
            Check(!ButtonsNamed(leaders).Any() && HasCard(archer, town), "the only race can be recruited directly");
            await Photograph("recruit-one-race");
        }

        string about = await ReadAbout(TitleOf(archer, town));
        Check(
            about.Contains("Culture and races: ", StringComparison.Ordinal) == (SquadChange.Sum(content.ChangesOf(player.Faction, archer)) != new SquadChange()),
            "a recruit says what the people of the player change about them");
        Check(!about.Contains("Carries: ", StringComparison.Ordinal), "archers have no choice between a shield and both hands, so nothing is said about it");
        await Recruit(TitleOf(archer, town));
        Check(session.HumanArmies.Last().Squads[^1].Unit == archer.Id, "every race of the faction can be recruited");
        await Choose("Enter town");
        if (mixed)
        {
            Check(ButtonNamed(others).ButtonPressed && HasCard(archer, town), "the town begins with the race that the player recruited last");
            await Choose(leaders);
            Check(ButtonNamed(leaders).ButtonPressed && !HasCard(archer, town) && HasCard(content.VersionOf(leading.Id, "base:archer", player.Faction), town), "the town shows its other races too");
        }
        else
        {
            Check(!ButtonsNamed(leaders).Any() && HasCard(archer, town), "the town shows its one race without a switch");
        }

        await Photograph("town-races");
        await Press(Key.Escape);

        Site temple = session.Truth.State.Sites.First(site => session.Truth.PlaceOf(site).Kind == PlaceKind.Temple);
        Arrange(session, () =>
        {
            temple.Owner = session.HumanPlayer;
            temple.Guards.Clear();
        });
        await LookAt(temple);
        Check(main.PlacePanel.Explanation.Split('\n').Contains(FallenText.OfPlace), $"a Great Temple says that it brings back the dead, not \"{main.PlacePanel.Explanation}\"");
        await Choose("Recruit");
        Check(ButtonNamed(TitleOf(session.Truth.RecruitsAt(temple)[0], temple)) is ChoiceButton { State: ChoiceState.Locked } && !ButtonsNamed(leaders).Any() && !ButtonsNamed(others).Any(), "only creatures come to a temple, and they have no race to choose");
        await Choose("Back");
        await SaveAndLoad();
    }

    private async Task StartEveryGame()
    {
        foreach ((string world, string leader) in ((string, string)[])[("First Steps with other factions", "Chaos"), ("First Steps with other factions", "Order"), ("Random world", "Order"), ("Random world", "Chaos")])
        {
            if (!main.Dialog.Visible)
            {
                await Press(Key.Escape);
                await Photograph("menu");
            }

            await Choose("New game");
            await Photograph("new-game");
            await Choose(world);
            await Choose("Back");
            await Choose(world);
            if (world == "Random world")
            {
                await Choose("Choose your rivals");
                Select(Lists.ElementAt(FactionPicks.Names.Count), "1");
                SetAll(row: 0, EntriesFor(ReadyMade(leader)));
                Set(row: 1, "Any", "Any", "Any", "Any", "Any", "Any", "Any");
            }
            else
            {
                Select(Lists.First(), leader);
            }

            OptionButton level = Lists.First(list => list.GetItemText(list.Selected) is "Normal" or "Hard");
            Select(level, "Easy");
            await Photograph("easy");
            Check(level.Size.Y <= level.GetCombinedMinimumSize().Y + 1, $"a list stays as tall as its one line, not {level.Size.Y}");
            Select(level, "Hard");
            await Photograph("prepared");
            await Choose("Start");
            await WaitUntil(() => main.IsPlayersTurn);
            Check(main.Session!.Truth.State.Turn == 1 && main.Session.NameOf(main.Session.HumanPlayer) == leader, $"{leader} gets a first turn in the world '{world}'");
            Check(main.Session.IncomeOfRivals > 100 && main.Session.Truth.State.Players[main.Session.HumanPlayer].Income == 10_000, "only the rivals earn more on a hard level");
        }

        Window window = main.GetTree().Root;
        Vector2I size = window.Size;
        window.Size = size * 2 / 3;
        await NextFrames();
        bool isDrawn = false;
        main.World.Draw += () => isDrawn = true;
        window.Size = size;
        await Photograph("random-world");
        Check(isDrawn, "the map fills the window again after its size changes");
    }

    private async Task PlayWithLargerText()
    {
        Window window = main.GetTree().Root;
        await Press(Key.Escape);
        await Choose("Options");
        await EnlargeTheText();
        float before = window.ContentScaleFactor;
        Check(before > 1.5f, "the text can grow");
        await Photograph("large-options");
        await Choose("Back");
        await Photograph("large-menu");
        await Choose("New game");
        await Photograph("large-new-game");
        await Choose("Random world");
        Select(Lists.ElementAt(FactionPicks.Names.Count), "7");
        await Photograph("large-own-faction");
        await Choose("Choose your rivals");
        await ScrollTo(Lists.Last());
        await Photograph("large-rivals");
        Rect2 panel = main.Dialog.Panel.GetGlobalRect();
        Check(
            main.Dialog.GetGlobalRect().Encloses(panel) && Lists.All(list => list.GetGlobalRect() is var box && box.Position.X >= panel.Position.X && box.End.X <= panel.End.X),
            "even the largest text leaves room for all lists of a faction beside each other");
        CheckChoices(except: "Culture");
        await Choose("Back");
        MapFolder folder = new(GameSession.OwnMaps, GameSession.LoadContent());
        for (int number = 1; number <= 12; number++)
        {
            folder.WriteAs(MapEditor.Blank($"Many maps {number}", 64), before: null);
        }

        await Choose("Your own maps");
        await Photograph("large-own-maps");
        await Choose("New map");
        await Photograph("large-new-map");
        await Choose("Copy of First Steps");
        await Photograph("large-editor");
        await Choose("Event");
        await ClickOn(await LookAtOpen(Enumerable.Range(24, 8).Select(tile => new GridPoint(tile, tile + 4))));
        await Photograph("large-event");
        await Choose("Cancel");
        MapEvent[] lessons = [.. GameSession.LoadMaps(GameSession.LoadContent())[0].Events];
        Check(main.Editor!.Map.Events.SequenceEqual(lessons), "nothing is left of an event that nobody has planned");
        await LookAt(lessons[0].Position);
        Check(main.Editor.View.EventUnderMouse is null, "no event shows its name, so that none covers anything");
        await MoveMouse(main.Editor.View.ToScreen(lessons[0].Position, above: 24), by: Vector2.One, held: 0);
        Check(main.Editor.View.EventUnderMouse is { } named && named.Note.Title == lessons[0].Name && main.Editor.View.FreeArea().Encloses(named.Box), "the event under the mouse does, where no bar covers it");
        await Photograph("large-event-name");
        await ClickOn(lessons[0].Position, above: 24, MouseButton.Right);
        await ScrollTo(Find<CheckButton>(main.Dialog).Single());
        await Photograph("large-lesson-form");
        await Choose("Done");
        Check(main.Editor.Map.Events.SequenceEqual(lessons), "the form knows everything that an explanation can be");
        await Press(Key.Escape);
        await Photograph("large-editor-menu");
        await Choose("Leave the editor");
        await ShowWaysOfEveryKind();
        await ReadLargeLessons();
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        Check(main.Overview.WidestMark < main.Overview.Size.X / 25, $"marks hide no land on the small map, which is only {main.Overview.Size.X} points wide with large text");
        await UnfoldTheList();
        List<Squad> squads = session.HumanArmies.Single().Squads;
        while (squads.Count < session.Content.Rules.Opponent.FullArmy)
        {
            squads.Add(Squad.Fresh(session.Content, session.Truth.State.TakeId(), squads[^1].Unit, level: 1));
        }

        // Mercenaries and a merchant stay at the capital.
        Campaign campaign = session.Truth;
        Site capital = session.HumanPlaces.Single();
        Arrange(session, () =>
        {
            foreach (Traveller traveller in campaign.State.Travellers.Where(traveller => traveller.Host == session.HumanPlayer))
            {
                (traveller.Site, traveller.Goal, traveller.Position, traveller.Until) = (capital.Id, null, capital.Position, campaign.State.Turn + session.Content.Rules.Travellers.Stay);
                if (traveller.Kind == TravellerKind.Mercenaries)
                {
                    traveller.Squads.Clear();
                    traveller.Squads.AddRange(((string[])["base:bandit", "base:goblin", "base:outlaw-archer"]).Select(unit => Squad.Fresh(session.Content, campaign.State.TakeId(), unit, level: 1)));
                }
            }
        });
        await Press(Key.P);
        await Photograph("large-place");
        await Choose("Travellers");
        await Photograph("large-travellers");
        await Press(Key.Escape);
        await Choose("Recruit");
        await Photograph("large-recruit");
        await Press(Key.Escape);
        await Choose("Followers");
        await Photograph("large-followers");
        await Choose("Send followers");
        await Photograph("large-send-followers");
        await Press(Key.Escape);
        await Press(Key.Escape);
        Check(!main.Dialog.Visible, "Esc goes back from where followers go to the followers of the place, and then closes");
        await Choose("Enter town");
        await Choose("Warriors' guild");
        Check(ButtonNamed("Warriors' guild").ButtonPressed, "a click on the name of a district chooses it");
        CheckNamesOf(main.TownScreen.Picture);
        await Photograph("large-town");
        await Press(Key.P);
        Check(main.TownScreen.Town is { } next && next.Id == main.Place?.Id, "P goes to the next town");
        await Press(Key.Escape);
        Check(main.TownScreen.Town is null && !main.Dialog.Visible, "Esc leaves the town, and does not open the menu");
        await ReadWhatIsMissing("large-");
        await LeadThePeopleOfATown("large-");
        await SendFollowersToWork("large-");
        await LetAVillageGrow("large-");
        await BuildSeveralThings("large-");
        MeasureEveryWay();
        await AimAtBuildings("large-");
        await LoseAPlace(isCapital: true, "large-");
        await ReadTheStoryOfALongGame("large-");
        await FreeCaptives("large-");
        await ChooseSkills("large-");
        await FindASet("large-");
        await EquipAnArmy("large-");
        await EnchantAnArmy("large-");
        await UseWorkshops("large-");
        await UseEliteSquads("large-");
        await HaveHealersHelp("large-");
        await StudyAtASchool("large-");
        await HearOfOthers("large-");
        await ScryForOthers("large-");
        await LoseAHeroInAVictory("large-");
        await BuyASet("large-");
        await DealOnTheRoad("large-");
        await WalkIntoBattle("large-world", session =>
        {
            LetNobodyBeHitEasily(session);
            LetAMageJoin(session);
        });
        await Photograph("large-offer");
        CheckAllOfItShows();
        string ways = WordsInDialog().Single(words => words.StartsWith("Automatic: ", StringComparison.Ordinal)).ReplaceLineEndings(" ");
        string[] seen = [.. Find<Label>(main.Dialog).Select(label => label.Text)];
        Check(!seen.Any(words => words.StartsWith("Automatic: ", StringComparison.Ordinal)) && seen.Any(words => words.Contains("of blows and shots miss", StringComparison.Ordinal)),
            $"a warning about the guards needs the room of what never changes, and the window says \"{string.Join(" | ", seen)}\"");
        await RestMouseOn(ButtonNamed("Fight"));
        await RestMouseOn(ButtonNamed("Automatic"));
        Check(ways.Contains(ButtonNamed("Fight").TooltipText.ReplaceLineEndings(" "), StringComparison.Ordinal) && ways.Contains(ButtonNamed("Automatic").TooltipText[1..], StringComparison.Ordinal), $"the buttons still say \"{ways}\"");
        CheckItCoversNothing(leavesTheLine: true);
        await Choose("Fight");
        await Photograph("large-battle");
        BattleView view = main.CurrentBattle!;
        await SelectWhoCasts(view);
        await Press(Key.Key1);
        await MoveMouse(SpotOn(view, view.Battle.Squads.First(squad => squad.Side != view.Side)), Vector2.Zero, 0);
        Check(view.IsTooFar, "a spell can be aimed with large text too");
        await Photograph("large-aim");
        await Press(Key.Escape);
        await Press(Key.A);
        await Press(Key.F);
        ActionButton swap = ActionNamed("Swap Weapons") ?? throw new InvalidOperationException("Expected a button to swap weapons with large text.");
        Check(swap.IsOn, "the shooters among the selected squads fight hand to hand");
        await RestMouseOn(swap);
        await Photograph("large-hand-to-hand");
        CheckWords(view, "Hand to hand", squad => squad.FightsHandToHand);
        CheckWritten(view);
        await Press(Key.F);
        Check(!swap.IsOn, "they shoot again");

        // While an explanation shows, Esc only closes it.
        Arena arena = view.Battle.Arena;
        await MoveMouse(view.ToScreen(new BattlePoint(arena.Width * BattlePoint.Tile / 2, arena.Height * BattlePoint.Tile / 2)), Vector2.One, 0);
        await Press(Key.Escape);
        before = window.ContentScaleFactor;
        await Choose("Options");
        await Press(Key.Escape);
        await Choose("Back to the battle");
        await Press(Key.F1);
        Check(WordsInDialog().Any(text => text.StartsWith("The selected squads attack them", StringComparison.Ordinal)), "F1 shows the controls of a battle");
        await Photograph("large-controls");
        await Press(Key.Escape);
        Check(!main.Dialog.Visible && view.IsPaused, "the battle waits behind them");
        await Press(Key.Escape);
        await Choose("Options");
        await Use(Options.Smaller);
        Check(window.ContentScaleFactor < before, "the text can shrink during a battle");
        await Choose("Back");
        Check(ButtonNamed("Quit").IsVisibleInTree() && WordsInDialog().Any(text => text.EndsWith("This game has not been saved yet.", StringComparison.Ordinal)), "whoever wants to leave a battle reads what they would lose");
        await Photograph("battle-menu");
        await Choose("Back to the battle");
    }

    /// <summary>
    /// Followers of the capital on their way to the temple in two turns, to live there and to stand guard, and one who comes to
    /// guard the capital itself. With large text the panels cover most of the map, so the army waits beside the capital with no
    /// place chosen, and the camera looks from a little below the capital, where the ways show above the panel of the army.
    /// </summary>
    private async Task ShowWaysOfEveryKind()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Site temple = campaign.State.Sites.Where(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Temple)
            .MinBy(site => campaign.Map.Grid.Distance(site.Position, capital.Position))!;
        (int owner, int turn, string guard) = (session.HumanPlayer, campaign.State.Turn, campaign.GuardsFrom(capital)[0].Id);
        Arrange(session, () =>
        {
            army.Position = StepsFrom(campaign, capital.Position).First();
            temple.Owner = owner;
            temple.Guards.Clear();
            campaign.State.Journeys.AddRange(
            [
                new Journey { Owner = owner, Followers = 3, From = capital.Id, To = temple.Id, Arrives = turn + 1, Settles = true },
                new Journey { Owner = owner, Followers = 1, From = capital.Id, To = temple.Id, Arrives = turn + 1, Guard = guard, Settles = true },
                new Journey { Owner = owner, Followers = 1, From = capital.Id, To = temple.Id, Arrives = turn + 2, Guard = guard, Settles = true },
                new Journey { Owner = owner, Followers = 1, From = capital.Id, To = capital.Id, Arrives = turn + 1, Guard = guard, Settles = true },
            ]);
        });
        await ClickOnArmy(army.Position);
        main.World.Focus(campaign.Map.Grid.Offset(capital.Position, new GridPoint(2, 2)));
        await Press(Key.W);
        Check(main.World.ShowsWays && main.Place is null, "W shows the ways of followers with large text too, with no place chosen");
        ReadTheWays(notes: 2, TitleOfGuard(capital, temple, guard));
        await Photograph("large-ways");
        await Press(Key.W);
        Check(!main.World.ShowsWays, "W hides them again");
    }

    /// <summary>
    /// Only the first blow of a battle pauses it, and only for a player who gives the orders. Whatever is seen of a battle does
    /// not change it: one that nobody sees goes the same way.
    /// </summary>
    private async Task TakeOverAFastBattle()
    {
        BattleView view = main.CurrentBattle!;
        Battle unseen = main.Session!.CreatePendingBattle();
        await Choose("Automatic");
        await Press(Key.Space);
        await WaitUntil(() => view.Battle.Figures.Count(figure => !figure.IsAlive) >= 6);
        BattleAi[] captains = [new(1 - view.Side), new(view.Side)];
        while (unseen.Tick < view.Battle.Tick)
        {
            Array.ForEach(captains, captain => captain.Act(unseen));
            unseen.Step();
        }

        Check(unseen.Hash() == view.Battle.Hash(), "a battle goes the same way whether somebody sees it or not");
        await Choose("Automatic");
        int tick = view.Battle.Tick;
        await WaitUntil(() => view.IsPaused || view.Battle.IsOver || view.Battle.Tick > tick + Battle.TicksPerSecond);
        Check(!view.IsPaused, "taking over a battle in full swing does not pause it");
        await WaitUntil(() => view.ResultStrength == 1);
        await Photograph("large-victory");
        await WaitUntil(() => main.CurrentBattle is null);
        Check(main.Dialog.Visible, "after a moment the window with the result opens by itself");
        await Photograph("large-result");
        CheckItCoversNothing();
        await ReadWhatACardSays("large-");
    }

    /// <summary>A window that is about something on the map does not cover it.</summary>
    private void CheckIsInSight(GridPoint tile, string what)
    {
        Vector2 at = main.World.ToScreen(tile);
        Rect2 window = main.Dialog.Panel.GetGlobalRect();
        Check(main.GetViewport().GetVisibleRect().HasPoint(at) && !window.Grow(20).HasPoint(at), $"{what} at {at} can be seen beside the window at {window}");
    }

    /// <summary>Puts guards at the temple whom half of all blows miss, instead of those whom chance has picked.</summary>
    private static void LetNobodyBeHitEasily(GameSession session)
    {
        Site temple = TempleOf(session);
        GameContent content = session.Content;
        IReadOnlyList<SquadSpec> few = session.Truth.PlaceOf(temple).OtherGuards!.First(guards => guards.Any(guard => content.Units[guard.Unit].Avoidance >= 5000));
        Arrange(session, () =>
        {
            temple.Guards.Clear();
            temple.Guards.AddRange(few.Select(guard => Squad.Fresh(content, session.Truth.State.TakeId(), guard.Unit, guard.Level)));
        });
    }

    private int CardsInDialog() => main.Dialog.FindChildren("*", nameof(Button), recursive: true, owned: false).OfType<SquadCard>().Count();

    private IEnumerable<string> WordsInDialog() => main.Dialog.FindChildren("*", nameof(Label), recursive: true, owned: false).OfType<Label>().Select(label => label.Text);

    /// <summary>Walks to the nearest site, turn by turn, until its guards have to be fought.</summary>
    private async Task<GameSession> WalkIntoBattle(string picture, Action<GameSession>? before = null)
    {
        GameSession session = NewGame("Order");
        before?.Invoke(session);
        main.StartSession(session);
        CampaignState state = session.Truth.State;
        GridPoint target = TempleOf(session).Position;
        await ClickOn(target, above: 28);
        Check(main.World.Plan is null && state.Pending is null, "a left click sends nobody anywhere");
        await ClickOn(target, above: 28, MouseButton.Right);
        Check(main.World.Plan?.Path.Destination == target, "a click on the top of a site means the site, not the tile behind it");
        await Photograph(picture);
        while (state.Pending is null)
        {
            if (main.World.Plan is null)
            {
                await ClickOn(target, above: 28, MouseButton.Right);
            }

            await ClickOn(target, above: 28, MouseButton.Right);
            await WaitUntil(() => !main.IsArriving);
            if (state.Pending is null)
            {
                await EndTurn();
            }
        }

        return session;
    }

    /// <summary>Every squad has a card above the orders. A click there means the same as one on the squad itself.</summary>
    private async Task LeadByCards(BattleView view)
    {
        (BattleSquad Squad, Rect2 Box, bool IsMarked)[] cards = [.. main.Cards.Ours.Cards, .. main.Cards.Theirs.Cards];
        Check(cards.Length == view.Battle.Squads.Count && main.Cards.Ours.Cards.All(card => card.Squad.Side == view.Side), "every squad of both sides has a card on its side");
        BattleSquad ours = view.Battle.Squads.First(squad => squad.Side == view.Side && squad != view.Champion);
        BattleSquad theirs = view.Battle.Squads.First(squad => squad.Side != view.Side);
        await Click(CardOf(ours).GetCenter());
        Check(view.SelectedSquads.SequenceEqual([ours.Index]), "a click on a card selects that squad alone");
        await MoveMouse(CardOf(theirs).GetCenter(), by: Vector2.One, held: 0);
        await NextFrames();
        Check(view.Pointed == theirs && view.LightOn(theirs) is not null, "the mouse on a card lights up the squad on the field");
        await Photograph("battle-cards");
        await Click(CardOf(theirs).GetCenter(), MouseButton.Right);
        Check(ours.Order == SquadOrder.AttackSquad(theirs.Index), "a right-click on the card of an enemy attacks them");
        await Press(Key.A);

        Rect2 CardOf(BattleSquad squad) => cards.Single(card => card.Squad == squad).Box;
    }

    /// <summary>
    /// A content pack can have pictures of its units. This one is painted here, for some on both sides, so that they fight beside
    /// others whom the game draws. It leaves out some motions, for which others have to stand in.
    /// </summary>
    private async Task FightWithPictures()
    {
        string own = GameSession.ContentFolder;
        string folder = FolderWithBase();

        // Whoever leads the army of the player shows on the world map. Another pack can have others there.
        string open = Path.Combine(folder, "base");
        GameContent content = ContentLoader.Load(open);
        GameSession first = NewGame("Order", content, MapFile.LoadAll(content, open)[0]);
        string leader = first.HumanArmies.Single().Squads.First(squad => first.Content.Units[squad.Unit].Role == UnitRole.Champion).Unit;
        string[] units = [.. first.Truth.State.Sites.SelectMany(site => site.Defenders()).Select(squad => squad.Unit).Append("base:light-infantry").Append(leader).Distinct()];
        string painted = Path.Combine(folder, "painted");
        TestSheets.Paint(painted, units, free: [.. units.Where(unit => GameContent.HasChoice(first.Content.Units[unit]))], armoured: ["base:light-infantry"], throwers: []);
        GameSession.ContentFolder = folder;
        if (SheetPress.CanPress)
        {
            Check(SheetPress.Run(painted) == 0 && !File.ReadAllText(Path.Combine(painted, "sprites.json")).Contains(".png"), "the sheets of a pack can be pressed");
            Check(File.ReadAllText(Path.Combine(painted, "sprites.json")).Contains($"\"armour\": {TestSheets.BetterArmour}"), "and the list still says whom they show");
            GameSession.LoadContent();
        }

        await MarchInPictures();
        await ChooseBetweenPictures();
        await WearBetterArmour();
        GameSession session = await WalkIntoBattle("pictures-world");
        CampaignState state = session.Truth.State;
        Arrange(session, () =>
        {
            // Somebody who casts knows more spells than the first one, and does not run out of mana.
            state.Sites.First(site => site.Owner == session.HumanPlayer).Buildings.AddRange(["base:library", "base:larger-library"]);
            LetAMageJoin(session);
            session.HumanArmies.First().Squads.Where(squad => squad.Mana > 0).ToList().ForEach(squad => squad.Mana = 400);

            // Of two squads of the same kind only this one has better armour.
            session.HumanArmies.First().Squads.First(squad => squad.Unit == "base:light-infantry").Kit = new Kit(0, Armour: TestSheets.BetterArmour);
        });
        SquadCard[] cards = [.. main.Dialog.FindChildren("*", nameof(Button), recursive: true, owned: false).OfType<SquadCard>()];
        Check(cards.Any(card => card.HasStill) && !cards.All(card => card.HasStill), "cards show the same pictures");
        GameSession.ContentFolder = own;
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        SpritePlayer[] players = [.. view.SpritePlayers];
        Check(players.Length > 6 && players.Length < view.Battle.Figures.Count, "some have pictures, and some do not");
        BattleSquad[] twins = [.. view.Battle.Squads.Where(squad => squad.Side == view.Side && squad.Unit.Id == "base:light-infantry")];
        Check(twins.Length > 1 && players.Count(player => player.Sprites.Armour is not null) == twins[0].Figures.Count, "one of two squads has better armour, and only that one looks like it");
        await WaitUntil(() => view.HasSprites);
        await WaitUntil(() => players.All(player => player.Shown is not null));
        await Photograph("pictures");
        SpriteDef[] worn = [.. players.Select(player => player.Sprites)];
        await LeadByCards(view);
        HashSet<SpriteAction> seen = [];
        IEnumerable<SpriteAction> onTheScreen = players.Where(player => player.Shown?.Sheet == player.Motion.Views[player.View]).Select(player => player.Motion.Action);
        BattleSquad caster = await SelectWhoCasts(view);

        // Spells last as long as they do for a player. At full speed a slow computer would fight on for a minute until the last of
        // them has been seen, and nothing would be left to watch.
        Settings.BattleSpeed = 1;
        CheckTheRoomForWords();
        await SeeSpell("Rally", view.Battle.Squads.Where(squad => squad.Side == view.Side && squad != caster).MinBy(squad => squad.Centre.SquaredDistanceTo(caster.Centre))!, "spell-helps");
        await SeeSpell("Bind", view.Battle.Squads.Where(squad => squad.Side != view.Side).MinBy(squad => squad.Centre.SquaredDistanceTo(caster.Centre))!, "spell-weakens");
        await SeeEveryElement(view);
        await StandTogetherInPictures(view);
        Check(players.Select(player => player.Sprites).SequenceEqual(worn) && view.SpritePlayers.SequenceEqual(players), "armour that somebody has for a moment changes no pictures");
        Settings.BattleSpeed = Settings.FastestSpeed;
        await Choose("Automatic");
        await Watch(() => view.Effects.Bursts >= 2);
        await Photograph("pictures-fight");
        await Watch(() => view.Battle.IsOver || seen.IsSupersetOf([SpriteAction.Idle, SpriteAction.Run, SpriteAction.Attack, SpriteAction.Die]));
        Check(seen.IsSupersetOf([SpriteAction.Idle, SpriteAction.Run, SpriteAction.Attack, SpriteAction.Die]),
            $"the pictures show how they stand, run, strike and die, not only {string.Join(", ", seen)}");
        await WaitUntil(() => view.Battle.IsOver || view.HasSprites);
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        Check(!players.Any(player => player.IsDown), "whoever lay on the ground at the last blow has got up again");
        await Choose("Continue");
        await LookBackAtTheDead(folder);
        await LetPaintedMountsGo(folder);
        await LeadThoseWhoAreDrawn(folder);
        await LeadInPicturesOfLords(folder);
        await LookAtPortraits(folder);
        Directory.Delete(folder, recursive: true);

        Task Watch(Func<bool> isDone, [CallerArgumentExpression(nameof(isDone))] string condition = "") => RunUntil(
            view,
            () =>
            {
                seen.UnionWith(onTheScreen);
                return isDone();
            },
            condition);

        async Task SeeSpell(string name, BattleSquad target, string picture)
        {
            int number = caster.Spells.Index().First(spell => spell.Item.Name == name).Index;
            await Press(Key.Key1 + number);
            CheckResistance(view, caster, caster.Spells[number], target);
            await Click(SpotOn(view, target));
            Check(caster.Order == SquadOrder.Cast(number, target.Index), $"the caster can cast {name}");
            int mana = caster.Mana;
            await Watch(() => caster.Mana < mana && view.Effects.SpellSeen > 0.3f);
            Check(view.Effects.Tellings.Any(telling => telling.Squad == target && telling.Text.StartsWith($"{name}: ", StringComparison.Ordinal)), $"it says above them what {name} has done");
            await Photograph(picture);
            CheckWritten(view);
        }
    }

    /// <summary>What spells of every element look like when they strike, and when they help, side by side.</summary>
    private async Task SeeEveryElement(BattleView view)
    {
        ElementDef[] elements = [.. view.Session.Content.Elements.Values.OrderBy(element => element.Id, StringComparer.Ordinal)];
        SpellDef[] spells = [.. view.Session.Content.Spells.Values];
        foreach ((string picture, Func<SpellDef, bool> isWanted) in ((string, Func<SpellDef, bool>)[])
            [("spells-that-hurt", spell => spell.Damage > 0), ("spells-that-help", spell => spell.Target == SpellTarget.Friend)])
        {
            foreach ((int number, ElementDef element) in elements.Index())
            {
                Vector2 middle = view.Middle + Ground.FromView(new Vector2(((number % 4) - 1.5f) * 300, ((number / 4) - 0.5f) * 230) * view.Effects.Pixel);
                Vector2[] feet = [.. Enumerable.Range(0, 9).Select(place => middle + (new Vector2((place % 3) - 1, (place / 3) - 1) * 0.7f))];
                view.Effects.Cast(spells.First(spell => spell.Element == element.Id && isWanted(spell)), element, [middle], feet);
            }

            await RunUntil(view, () => view.Effects.SpellSeen > 0.35f);
            await Photograph(picture);
            await RunUntil(view, () => view.Effects.SpellSeen == 0);
        }
    }

    /// <summary>
    /// An army whose leader has pictures shows them on the world map too: standing, and running while it is on its way. The guards
    /// of a town have them as well.
    /// </summary>
    private async Task MarchInPictures()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Army army = session.HumanArmies.Single();
        GridPoint home = army.Position;
        await WaitUntil(() => main.World.Pictured.IsReady);
        Check(main.World.Pictured.Actions.All(action => action == SpriteAction.Idle), "whoever waits on the map stands there in the pictures of the pack");
        await Photograph("pictures-map");

        // Somebody without pictures stands beside the army for a moment, and neither may disappear.
        CampaignState state = session.Truth.State;
        string unseen = session.Content.Units.Values.First(unit => session.Content.PicturesOf(unit, owner: null) is null).Id;
        Army stranger = new() { Id = state.TakeId(), Owner = Player.Nobody, Position = StepsFrom(session.Truth, home).First(), Squads = [Squad.Fresh(session.Content, state.TakeId(), unseen, level: 1)] };
        int drawn = main.World.Pictured.Drawn;
        Arrange(session, () => state.Armies.Add(stranger));
        main.World.QueueRedraw();
        await WaitUntil(() => main.World.Pictured.Drawn > drawn && main.World.Pictured.IsReady);
        await Photograph("pictures-beside");
        Arrange(session, () => state.Armies.Remove(stranger));
        main.World.QueueRedraw();
        GridPoint goal = session.View.Map.Grid.TilesWithin(home, session.Content.Rules.Sight.Homeland)
            .First(tile => session.View.PlanTravel(army, tile) is { Path.Steps.Count: 6, EndsInBattle: false } way && way.Path.TotalCost * 2 <= session.View.FullMovement(army.Squads));
        await SendTo(goal);
        Check(army.Position == goal && main.World.IsMarching, "an army with pictures walks like any other");
        await WaitUntil(() => main.World.Pictured.Actions.Contains(SpriteAction.Run) || !main.World.IsMarching);
        Check(main.World.IsMarching, "whoever is on the way runs in the pictures of the pack");
        await Photograph("pictures-march", whileMoving: true);
        await WaitUntil(() => !main.World.IsMarching);
        await SendTo(home);
        Check(army.Position == home, "it finds its way back");
        await WaitUntil(() => !main.World.IsMarching && main.World.Pictured.IsReady);
        await ClickOnArmy(home);
        Check(main.World.Selected == army, "a click on the picture of a leader selects the army");
        await Choose("Enter town");
        Check(main.TownScreen.Picture.Stills.Any(), "guards of a town stand there in the pictures of the pack");
        await Photograph("pictures-town");
        await Press(Key.Escape);
        Check(main.TownScreen.Town is null && main.World.Visible, "and the map comes back");
    }

    /// <summary>The buttons of all spells, side by side for whoever looks at the pictures: no sign may lie across a name.</summary>
    private async Task LookAtAllSpells()
    {
        GameContent content = GameSession.LoadContent();
        GridContainer buttons = new() { Columns = 10 };
        foreach (SpellDef spell in content.Spells.Values.OrderBy(spell => spell.Name, StringComparer.Ordinal))
        {
            ActionButton button = new(() => { });
            ActionBar.Picture(button, spell, content.Elements[spell.Element]);
            button.Explain("1", spell.Name);
            buttons.AddChild(button);
        }

        PanelContainer panel = Widgets.Panel();
        panel.AddChild(buttons);
        CanvasLayer above = new() { Layer = 100 };
        above.AddChild(panel);
        main.AddChild(above);
        await Photograph("all-spells");
        above.QueueFree();
    }

    /// <summary>
    /// Everybody who is no ordinary soldier, side by side for whoever looks at the pictures. After that the creatures of the
    /// circles fight each other, half of them on each side, however large or strange they are. Packs can bring many more, and
    /// then there are several pictures and several battles.
    /// </summary>
    private async Task LookAtAllCreatures()
    {
        const int OnASheet = 36;
        const int OnBothSides = 22;
        GameContent content = GameSession.LoadContent();
        UnitDef[] units = [.. content.Units.Values.Where(unit => !unit.Conventional && unit.Role != UnitRole.Champion).OrderBy(unit => unit.Name, StringComparer.Ordinal).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
        foreach ((int number, UnitDef[] some) in units.Chunk(OnASheet).Index())
        {
            CanvasLayer above = new() { Layer = 100 };
            above.AddChild(new UnitSheet(some));
            main.AddChild(above);
            await Photograph($"all-creatures{Numbered(number)}");
            above.QueueFree();
        }

        await LookAtAllSpells();
        UnitDef twin = units[0] with { Id = "mod:twin" };
        string both = EffectText.Squads(content with { Units = content.Units.Values.Append(twin).ToFrozenDictionary(unit => unit.Id) }, [twin.Id, units[0].Id]);
        Check(both == $"{twin.Name} (2)", $"two who share a name are counted together, not \"{both}\"");

        // Those who are as tall as a house still fit into a narrow picture, where the edges would cut off their arms. An animal is
        // as long as it is.
        PortraitPainter painter = new();
        Rect2 narrow = new(0, 0, 100, 160);
        foreach (UnitDef giant in units.Where(unit => unit.Look is { Body: BodyShape.Person, Mount: null, Size: >= 14000 }))
        {
            painter.Paint(new Person(giant.Look!, Colors.White), narrow, usual: 1);
            Check(painter.Shown.Position.X >= -5 && painter.Shown.End.X <= narrow.End.X + 5, $"the arms of {giant.Name} fit into a narrow picture, not {painter.Shown} into {narrow}");
        }

        // Dealt out like cards, so that the last battle is not that of a single one against nobody.
        UnitDef[] circles = [.. units.Where(unit => !unit.TakesFollower)];
        int battles = (circles.Length + OnBothSides - 1) / OnBothSides;
        for (int number = 0; number < battles; number++)
        {
            await LetCreaturesFight([.. circles.Where((_, creature) => creature % battles == number)], Numbered(number));
        }

        static string Numbered(int number) => number == 0 ? string.Empty : $"-{number + 1}";
    }

    /// <param name="units">At most eleven for each side. With the lord that is an army of the size that most battles have.</param>
    /// <param name="number">What the names of the pictures end with.</param>
    private async Task LetCreaturesFight(UnitDef[] units, string number)
    {
        GameSession session = await WalkIntoBattle($"circle-creatures-world{number}");
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(session.Truth.State.Pending!.Target)!.Guards;
        Squad[] creatures = [.. units.Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit.Id, level: 1))];
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            army.AddRange(creatures.Where((_, number) => number % 2 == 0));
            guards.Clear();
            guards.AddRange(creatures.Where((_, number) => number % 2 == 1));
        });
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Check(view.Battle.Squads.Count == creatures.Length + 1, "all creatures of the circles are there, beside the lord");
        await Photograph($"circle-creatures{number}");
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Tick > 12 * Battle.TicksPerSecond);
        await Photograph($"circle-creatures{number}-fight");
    }

    /// <summary>Gives the first army of a game back whoever it has lost.</summary>
    private static void StandUpAgain(GameSession session, Army army)
    {
        List<string> lost = [.. NewGame("Order").HumanArmies.Single().Squads.Select(squad => squad.Unit)];
        army.Squads.ForEach(squad => lost.Remove(squad.Unit));
        army.Squads.AddRange(lost.Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1)));
    }

    /// <summary>The champion of the first army casts nothing, so somebody has to come who does, from the first town of the player.</summary>
    private static void LetAMageJoin(GameSession session) => AddMages(session, session.HumanPlaces.FirstOrDefault(site => session.Truth.PlaceOf(site).HasGuilds));

    /// <summary>The buttons above the orders belong to the first champion who is selected, so somebody else may not be.</summary>
    private async Task<BattleSquad> SelectWhoCasts(BattleView view)
    {
        BattleSquad caster = view.Battle.Squads.First(squad => squad.Side == view.Side && squad.Spells.Count > 0);
        await Click(main.Cards.Ours.Cards.Single(card => card.Squad == caster).Box.GetCenter());
        await NextFrames();
        Check(view.Champion == caster, "a click on the card of somebody who casts shows their spells");
        return caster;
    }

    /// <summary>A selected caster has a button for each spell above the orders. A digit or a click on it aims the spell.</summary>
    private async Task CastASpell(BattleView view)
    {
        BattleSquad caster = await SelectWhoCasts(view);
        BattleSquad target = view.Battle.Squads.First(squad => squad.Side != view.Side);
        (int mana, SquadOrder before, string spell) = (caster.Mana, caster.Order, caster.Spells[0].Name);
        ActionButton button = ActionNamed(spell) ?? throw new InvalidOperationException("Expected a button for the first spell of the caster.");
        Check(button.TooltipText.StartsWith($"(1) {spell}\n", StringComparison.Ordinal), $"the button of the first spell names its key, not \"{button.TooltipText}\"");
        await Press(Key.Key1);
        Check(view.AimedSpell == 0 && button.IsOn && main.Message.StartsWith($"{spell}: click on", StringComparison.Ordinal),
            $"a digit picks a spell, its button shows it, and the top bar says how to cast it, not \"{main.Message}\"");
        await MoveMouse(SpotOn(view, target), Vector2.Zero, 0);
        Check(view.Lit.ToHashSet().SetEquals(view.Battle.AffectedBy(caster.Spells[0], target)), "exactly those are marked whom the spell would reach");
        Check(view.IsTooFar, "it says that the caster has to walk before the spell reaches them");
        await Photograph("aim");
        await Press(Key.Escape);
        Check(view.AimedSpell is null && !button.IsOn && !main.Dialog.Visible && main.Message == Main.BattleHint,
            "Esc puts the spell away, opens no menu, and the top bar says again how to fight");
        await Click(button.GetGlobalRect().GetCenter());
        Check(view.AimedSpell == 0, "a click on the button of a spell picks it too");
        await Click(SpotOn(view, target), MouseButton.Right);
        Check(view.AimedSpell is null && !main.Dialog.Visible && caster.Order == before && main.Message == Main.BattleHint,
            $"a right-click puts the spell away too, nothing is cast, and the top bar says again how to fight, not \"{main.Message}\"");

        CheckReach();

        await Press(Key.Key1);
        await Click(SpotOn(view, target));
        Check(caster.Order == SquadOrder.Cast(0, target.Index) && main.Message == Main.BattleHint,
            $"a click on an enemy casts the spell on them, and the top bar says again how to fight, not \"{main.Message}\"");
        await Press(Key.Space);
        await WaitUntil(() => caster.Mana < mana);
        Check(view.IsPaused && view.Notice == "The first blow has fallen. Paused.", $"a fast battle stops at the first blow and says why, not \"{view.Notice}\"");
        string[] told = [.. view.Effects.Tellings.Select(telling => telling.Text)];
        int fallen = target.Figures.Count(figure => !figure.IsAlive);
        int hurt = target.Figures.Count(figure => figure.IsAlive && figure.Health < target.MaximumHealth);
        string expected = $"{spell}: {string.Join(", ", ((string[])[fallen > 0 ? $"{fallen} fallen" : "", hurt > 0 ? $"{hurt} hurt" : ""]).Where(part => part.Length > 0))}";
        Check(told.SequenceEqual([expected]), $"it says above them what the spell has done, \"{expected}\" and not \"{string.Join(", ", told)}\"");
        await Photograph("spell");

        // Others strike at the same moment.
        int by = caster.Figures[0].Id;
        BattleEvent[] happened =
        [
            new FigureHit(90, by + 1, 30, HitKind.Blow), new FigureDied(90, target.Index), new FigureHit(91, by, 30, HitKind.Spell), new FigureDied(91, target.Index),
            new FigureHit(92, by, 5, HitKind.Spell), new FigureHit(92, by + 1, 30, HitKind.Shot), new FigureDied(92, target.Index), new FigureHit(93, by + 1, 5, HitKind.Spell),
        ];
        string text = EffectText.Done(caster.Spells[0], caster, happened, healed: 0);
        Check(text == $"{spell}: 1 fallen, 1 hurt", $"what others do does not count for a spell, but it says \"{text}\"");

        // In a battle that nobody sees: the view has to say that somebody is out of reach exactly as long as the caster walks.
        void CheckReach()
        {
            Battle unseen = main.Session!.CreatePendingBattle();
            (BattleSquad walker, BattleSquad enemy) = (unseen.Squads[caster.Index], unseen.Squads[target.Index]);
            Check(unseen.Give(new BattleCommand(view.Side, walker.Index, SquadOrder.Cast(0, enemy.Index))) && walker.Figures.Count == 1, "one caster can cast in a battle that nobody sees");
            while (walker.CastingMs == 0)
            {
                bool isInReach = Battle.IsInReach(walker, walker.Spells[0], enemy);
                unseen.Step();
                Check(isInReach == walker.CastingMs > 0, $"the spell is in reach exactly when the caster stops for it, on tick {unseen.Tick}");
            }
        }
    }

    /// <summary>At its usual speed a battle shows every blow and every arrow. What nobody has to see any more goes.</summary>
    private async Task WatchBlowsAndShots(BattleView view)
    {
        double before = Settings.BattleSpeed;
        Settings.BattleSpeed = 1;
        await RunUntil(view, () => view.Effects.Bursts >= 2);
        await Photograph("blows");
        await RunUntil(view, () => view.Effects.ShotsInTheAir >= 2);
        await Photograph("arrows");
        await RunUntil(view, () => view.Effects.Spikes.Any(spike => spike.Age is > 0.05f and < 0.3f));
        await Photograph("critical");

        // Three at once on somebody with nobody else's around, and one can still read all of them. Words and the edge of the field take
        // room too, so it is whoever stands farthest from both.
        int victim = view.Battle.Figures.Where(figure => figure.IsAlive).MaxBy(figure => RoomAround(view.ToScreen(figure.Position)))!.Id;
        view.Effects.Forget(_ => true);
        ShowCriticals(3);
        Check(view.Effects.Spikes.Count() == 3, "the damage of three critical hits on the same enemy stands side by side");

        // In a crowd there is no room for all of them, and then the newest one counts.
        ShowCriticals(12);
        Check(view.Effects.Spikes.Last().Damage == 211, "the damage of the last critical hit shows even if there is no room left for it");
        int shown = view.Effects.Spikes.Count();
        view.Effects.Tell(view.Battle.Squads.Single(squad => squad.Figures.Any(figure => figure.Id == victim)), Vector2.Zero, "Bind: slower for 8 s", Colors.White);
        await RunUntil(view, () => view.Effects.Spikes.Count() < shown);
        Rect2[] words = [.. view.WordsOfDeeds];
        Check(words.Length > 0 && !view.Effects.Spikes.Any(spike => words.Any(word => word.Intersects(view.RoomOf(spike)))), "what a spell has done covers no damage of a critical hit");

        // Nobody should miss a critical hit. So its damage only goes where there is no room for it any more.
        view.Effects.Forget(_ => true);
        ShowCriticals(1);
        BattleEffects.Spike hit = view.Effects.Spikes.Single();
        view.Effects.MoveAside(_ => hit.Aside + words[0].GetCenter() - view.LettersOf(hit).GetCenter());
        Vector2 covered = view.Effects.Spikes.Single().Aside;
        await NextFrames();
        Check(view.Effects.Spikes.SingleOrDefault() is { Damage: 200 } moved && moved.Aside != covered && !view.Written.Any(room => room.Intersects(view.RoomOf(moved))), "where words get to the damage of a critical hit, it stands beside them");
        Check(view.RoomOf(hit with { At = new Vector3(0, 0, 1000) }).Position.Y >= view.Stage().Position.Y, "above somebody at the upper edge of the field, that damage does not rise behind the line at the top");
        Settings.BattleSpeed = before;

        float RoomAround(Vector2 at)
        {
            Rect2 field = view.FreeArea();
            float[] edges = [at.X - field.Position.X, at.Y - field.Position.Y, field.End.X - at.X, field.End.Y - at.Y];
            return edges.Concat(view.Written.Select(room => room.GetCenter().DistanceTo(at))).Min();
        }

        void ShowCriticals(int blows)
        {
            for (int blow = 0; blow < blows; blow++)
            {
                view.ShowCritical(victim, 200 + blow);
                Rect2[] numbers = [.. view.Effects.Spikes.Select(view.RoomOf)];
                Check(!numbers.Where((number, index) => numbers.Skip(index + 1).Any(other => other.Intersects(number))).Any(), $"no damage of a critical hit covers another one after {blow + 1} of them");
            }
        }
    }

    /// <summary>
    /// Shooters told to fight hand to hand stop shooting and walk into the fight. The order is called Swap Weapons. Its button
    /// above the others shows only for squads with shots, names its key in yellow, and gives the order like the key.
    /// </summary>
    private async Task FightHandToHand(BattleView view)
    {
        BattleSquad shooters = view.Battle.Squads.FirstOrDefault(squad => squad.Side == view.Side && squad.IsActive && squad.HasShotsLeft)
            ?? throw new InvalidOperationException("Expected that the army has a squad that can shoot.");
        BattleSquad others = view.Battle.Squads.First(squad => squad.Side == view.Side && squad.IsActive && !squad.HasShotsLeft);
        await Click(SpotOn(view, others));
        Check(view.SelectedSquads.SequenceEqual([others.Index]) && ActionNamed("Swap Weapons") is null, "the button to swap weapons only shows for squads that can shoot");
        await Click(SpotOn(view, shooters));
        ActionButton swap = ActionNamed("Swap Weapons") ?? throw new InvalidOperationException("Expected that a selected squad with shots can swap weapons.");
        Check(view.SelectedSquads.SequenceEqual([shooters.Index]) && !swap.IsOn && swap.TooltipText.StartsWith("(F) Swap Weapons\nThe selected shooters shoot", StringComparison.Ordinal),
            $"a selected squad with shots shows that it shoots, and the button names its key, not \"{swap.TooltipText}\"");
        string explanation = TooltipOf(swap);
        Check(explanation.StartsWith($"([color=#{Colors.Yellow.ToHtml(includeAlpha: false)}]F[/color]) Swap Weapons\n", StringComparison.Ordinal), $"the key is yellow in \"{explanation}\"");
        BattleSquad target = view.Battle.Squads.Where(squad => squad.Side != view.Side && squad.IsActive).MinBy(squad => squad.Centre.SquaredDistanceTo(shooters.Centre))!;
        await Click(SpotOn(view, target), MouseButton.Right);
        int shots = ShotsOf(shooters);
        await RunUntil(view, () => ShotsOf(shooters) < shots);

        await Press(Key.F);
        Check(shooters.FightsHandToHand && swap.IsOn, "F tells them to fight hand to hand");
        (shots, BattlePoint from, int tick) = (ShotsOf(shooters), shooters.Centre, view.Battle.Tick);
        await RunUntil(view, () => view.Battle.Tick > tick + (2 * Battle.TicksPerSecond));
        Check(ShotsOf(shooters) == shots && shooters.Centre.SquaredDistanceTo(from) > (long)BattlePoint.Tile * BattlePoint.Tile / 4, "they stop shooting and close in");
        await Photograph("hand-to-hand");

        await Click(swap.GetGlobalRect().GetCenter());
        Check(!shooters.FightsHandToHand && !swap.IsOn, "a click on the button tells them to shoot again");
        await Photograph("shoot-again");
        await RestMouseOn(swap);
        explanation = TooltipOf(swap);
        Check(Find<RichTextLabel>(main.GetTree().Root).Any(label => label.Text == explanation), "the explanation with the key in yellow shows while the mouse rests on the button");
        await Photograph("swap-weapons");

        await SelectNobody(view);
        Check(!main.Actions.Visible && !main.Actions.Buttons.Any(), "the bar hides while nobody is selected");
        await Photograph("nobody-selected");

        // The dead keep theirs, so only a shot changes the sum.
        static int ShotsOf(BattleSquad squad) => squad.Figures.Sum(figure => figure.ShotsLeft);
    }

    /// <summary>What the squads have been told shows on the field, also while the battle is paused. An order that nobody can follow says so.</summary>
    private async Task GiveOrdersThatShow(BattleView view)
    {
        Check(view.IsPaused && view.Notice == "Paused. Give orders, then press Space.", $"a line over the field says that the battle is paused, not \"{view.Notice}\"");
        await SelectNobody(view);
        await Click(EmptiestSpot(view), MouseButton.Right);
        Check(main.Message.StartsWith("Nobody is selected.", StringComparison.Ordinal) && view.Answers == 0, $"an order without squads says why nothing happens, not \"{main.Message}\"");
        await Press(Key.H);
        Check(main.Message.StartsWith("Nobody is selected.", StringComparison.Ordinal), "so does an order from the keyboard");
        await Press(Key.A);
        Check(view.SelectedSquads.Count > 0 && main.Message == Main.BattleHint, $"once squads are selected the top bar says again how to fight, not \"{main.Message}\"");

        BattleSquad[] ours = [.. view.Battle.Squads.Where(squad => squad.Side == view.Side && squad.IsActive)];
        await Press(Key.H);
        Check(Array.TrueForAll(ours, squad => squad.Order == SquadOrder.Hold), "H tells them to hold their place");
        await WaitUntil(() => AreShieldsClear(view));
        await Photograph("hold");
        CheckShields(view);
        await Click(SpotOn(view, ours[^1]));
        await Click(EmptiestSpot(view), MouseButton.Right, withCtrl: true);
        Check(ours[^1].Order.Kind == OrderKind.Move && view.Answers == 1, "a right-click on the ground with Ctrl sends them there, and the ground answers");

        // Ours may stand in front of an enemy by now, and then the mouse is on them. The attackers still have a way to go, so
        // that one sees it.
        BattleSquad target = view.Battle.Squads.First(squad => squad.Side != view.Side && squad.IsActive && Uncovered(squad) is not null);
        BattleSquad attackers = ours[..^1].MaxBy(squad => squad.Centre.SquaredDistanceTo(target.Centre))!;
        await Click(SpotsOn(view, attackers).Where(spot => view.SeenAt(spot, isOurs: false) is null).Select(spot => (Vector2?)spot).FirstOrDefault() ?? SpotOn(view, attackers));
        Check(!view.Lit.Contains(target) && Pointer.Shape == Input.CursorShape.Arrow, "nobody is marked while the mouse rests on an own squad with no enemy beside it");
        await MoveMouse(Uncovered(target)!.Value, Vector2.One, 0);
        Check(view.Pointed == target && view.Lit.Contains(target) && Pointer.Shape == Input.CursorShape.Cross,
            $"the enemy under the mouse is marked while somebody could attack them, not {view.Pointed?.Unit.Name ?? "nobody"} of side {view.Pointed?.Side}");
        await Click(Uncovered(target)!.Value, MouseButton.Right);
        await MoveMouse(EmptiestSpot(view), Vector2.One, 0);
        Check(attackers.Order == SquadOrder.AttackSquad(target.Index) && view.Lit.Contains(target) && Pointer.Shape == Input.CursorShape.Arrow, "and they stay marked while somebody goes for them");
        await Photograph("orders");

        Vector2? Uncovered(BattleSquad squad) =>
            squad.Figures.Where(figure => figure.IsAlive).Select(figure => view.SpotOn(figure, forBothSides: true)).FirstOrDefault(spot => spot is not null);
    }

    /// <summary>The view can be moved and zoomed like that of the world, and one key shows everybody again.</summary>
    private async Task LookAroundTheField(BattleView view)
    {
        Rect2 free = view.FreeArea();
        BattlePoint seen = view.Battle.Squads.First(squad => squad.Side == view.Side && squad.IsActive).Centre;
        BattlePoint aside = new(seen.X + BattlePoint.Tile, seen.Y);
        (Vector2 before, float tile) = (view.ToScreen(seen), view.ToScreen(seen).DistanceTo(view.ToScreen(aside)));
        await Click(before, MouseButton.WheelUp);
        await Click(before, MouseButton.WheelUp);
        Check(view.ToScreen(seen).DistanceTo(before) < 1, "what lies under the mouse stays there when the wheel zooms");
        Check(view.ToScreen(seen).DistanceTo(view.ToScreen(aside)) > tile * 1.2f && !view.ShowsEveryone, "the wheel makes the figures larger");

        before = view.ToScreen(seen);
        await MoveMouse(new Vector2(0, free.GetCenter().Y), Vector2.One, 0);
        await WaitUntil(() => view.ToScreen(seen).X > before.X + 5);
        CheckBannersCloseBy(view);
        await Press(Key.Home);
        await NextFrames();
        Check(view.ShowsEveryone && Mathf.IsEqualApprox(view.ToScreen(seen).DistanceTo(view.ToScreen(aside)), tile, 0.01f), $"Home shows everybody again, as in the beginning, and not {view.ToScreen(seen).DistanceTo(view.ToScreen(aside))} instead of {tile}");
    }

    /// <summary>
    /// Where the player can click on a squad, because one of its figures is seen there and nobody in front of it. If all of them stand
    /// behind others, that is their banner.
    /// </summary>
    private static Vector2 SpotOn(BattleView view, BattleSquad squad) =>
        SpotsOn(view, squad).Select(spot => (Vector2?)spot).FirstOrDefault() ?? view.BannerOf(squad)?.Cloth.GetCenter()
            ?? throw new InvalidOperationException($"nobody of the squad {squad.Unit.Name} can be seen, and no banner");

    /// <summary>A point on each figure of a squad that is seen.</summary>
    private static IEnumerable<Vector2> SpotsOn(BattleView view, BattleSquad squad) => squad.Figures.Where(figure => figure.IsAlive).Select(figure => view.SpotOn(figure)).OfType<Vector2>();

    /// <summary>A click on the ground of the battlefield, as far from everyone as it can be.</summary>
    private async Task SelectNobody(BattleView view)
    {
        await Click(EmptiestSpot(view));
        Check(view.SelectedSquads.Count == 0, "a click where nobody stands selects nobody");
    }

    private static Vector2 EmptiestSpot(BattleView view)
    {
        Arena arena = view.Battle.Arena;
        Rect2 inside = view.FreeArea().Grow(-10);
        return view.ToScreen(Enumerable.Range(0, arena.Width * arena.Height).Select(arena.CellAt).Where(arena.IsOpen).Select(BattlePoint.CentreOf).Where(point => inside.HasPoint(view.ToScreen(point)))
            .MaxBy(point => view.Battle.Figures.Where(figure => figure.IsAlive).Min(figure => figure.Position.SquaredDistanceTo(point))));
    }

    /// <summary>
    /// Lets the battle run until something comes true, also past the pause where the armies meet, and pauses it. However long that
    /// takes on a slow computer, the time only runs out while the battle stands still, and every battle ends.
    /// </summary>
    private async Task RunUntil(BattleView view, Func<bool> isDone, [CallerArgumentExpression(nameof(isDone))] string condition = "")
    {
        while (!isDone())
        {
            if (view.IsPaused)
            {
                await Press(Key.Space);
            }

            int next = view.Battle.Tick + Battle.TicksPerSecond;
            string when = view.Battle.IsOver ? "after the end of the battle" : "in battle";
            await WaitUntil(() => view.IsPaused || view.Battle.Tick >= next || isDone(), $"{condition}, {when} on tick {view.Battle.Tick}");
        }

        if (!view.IsPaused)
        {
            await Press(Key.Space);
        }
    }

    /// <summary>Squads stand mixed in a fight. A click has to find the one it points at.</summary>
    private async Task CommandEverySquad(BattleView view)
    {
        foreach (BattleSquad squad in view.Battle.Squads.Where(squad => squad.IsActive))
        {
            int seen = 0;
            foreach (Vector2 spot in SpotsOn(view, squad))
            {
                await Press(Key.A);
                await ClickOnIt(squad, spot);
                seen++;
            }

            if (seen == 0)
            {
                // The bar below changes with who is selected, and then the banners move for a moment.
                await Press(Key.A);
                await SeeEveryBanner(view);
                await ClickOnIt(squad, SpotOn(view, squad));
            }
        }

        await Choose("Hold");
        Check(Ours().All(ours => ours.Order == SquadOrder.Hold), "all selected squads hold their place");

        async Task ClickOnIt(BattleSquad squad, Vector2 spot)
        {
            bool isOurs = squad.Side == view.Side;
            await Click(spot, isOurs ? MouseButton.Left : MouseButton.Right);
            Check(
                isOurs ? view.SelectedSquads.SequenceEqual([squad.Index]) : Ours().All(ours => ours.Order == SquadOrder.AttackSquad(squad.Index)),
                $"a click on {squad.Unit.Name} means that squad");
        }

        IEnumerable<BattleSquad> Ours() => view.Battle.Squads.Where(squad => squad.Side == view.Side && squad.IsActive);
    }

    /// <summary>A fair game on the first map.</summary>
    private static GameSession NewGame(string leader)
    {
        GameContent content = GameSession.LoadContent();
        return NewGame(leader, content, GameSession.LoadMaps(content)[0]);
    }

    private static GameSession NewGame(string leader, GameContent content, MapFile map)
    {
        int start = map.Starts.ToList().FindIndex(start => start.Faction.Name == leader);
        return GameSession.OnMap(content, map, start, seed: 1, content.Rules.Difficulties.First(level => level.IsFair));
    }

    /// <summary>The army of the other lord, in a game for two.</summary>
    private static Army RivalOf(GameSession session) => session.Truth.ArmyOfLord(1 - session.HumanPlayer)!;

    /// <summary>Puts two armies side by side, the strong one rested and the weak one with nobody but its lord.</summary>
    private static void Meet(GameSession session, Army strong, Army weak) => Arrange(session, () =>
    {
        weak.Squads.RemoveRange(1, weak.Squads.Count - 1);
        Squad[] rested = [.. strong.Squads.Select(squad => Squad.Fresh(session.Content, squad.Id, squad.Unit, squad.Level))];
        strong.Squads.Clear();
        strong.Squads.AddRange(rested);
        strong.Position = StepsFrom(session.Truth, weak.Position).First();
        if (session.Truth.SiteAt(weak.Position) is { } site)
        {
            LeaveUndefended(site);
        }
    });

    /// <summary>Goes through the places of the player until this one is open.</summary>
    private async Task LookAt(Site place)
    {
        do
        {
            await Press(Key.P);
        }
        while (main.Place?.Id != place.Id);
    }

    /// <summary>Changes the world by hand, and then shows everyone the land around their armies.</summary>
    private static void Arrange(GameSession session, Action change)
    {
        change();
        session.Truth.Begin();
        session.RenewView();
    }

    /// <summary>Leaves the player with exactly this much gold, whatever they had. The windows learn of it with the next view, as in <see cref="Arrange"/>.</summary>
    private static void GiveGold(GameSession session, int gold) => session.Truth.GiveGold(session.HumanPlayer, gold);

    /// <summary>
    /// Tiles nearby that an army could march to and that the player can click on, because nothing is drawn over them. The nearest come first.
    /// Pictures of places may leave the corners of their ground free, but whoever stands there steps aside and may hide somebody.
    /// </summary>
    private async Task<List<GridPoint>> OpenTilesNear(Campaign campaign, GridPoint point)
    {
        await LookAt(point);
        Torus grid = campaign.Map.Grid;
        return
        [
            .. grid.TilesWithin(point, 6 * Torus.StraightStep).OrderBy(tile => grid.Distance(point, tile))
                .Where(tile => tile != point && campaign.Map.TerrainAt(tile).IsPassable && campaign.SiteAt(tile) is null && campaign.ArmyAt(tile) is null
                    && main.World.IsOpen(tile) && main.World.IsClearOfPlaces(tile)),
        ];
    }

    /// <summary>The tiles next to this one that an army could step onto and that hold no site.</summary>
    private static IEnumerable<GridPoint> StepsFrom(Campaign campaign, GridPoint point) =>
        Torus.Directions.Where(direction => campaign.Map.CanStep(point, direction))
            .Select(direction => campaign.Map.Grid.Offset(point, direction))
            .Where(next => campaign.SiteAt(next) is null);

    private async Task SaveAndLoad()
    {
        GameSession saved = main.Session!;
        await Press(Key.F5);
        CheckTheMessageShows("Saved.");
        await Press(Key.F9);
        Check(main.Session != saved && main.Session!.Truth.State.Hash() == saved.Truth.State.Hash(), "a loaded game equals the saved one");
    }

    /// <summary>Only tells the game about it. The window stays open.</summary>
    private void CloseTheWindow() => main.Notification((int)Node.NotificationWMCloseRequest);

    private async Task EndTurn()
    {
        await Press(Key.Enter);
        await WaitUntil(() => main.IsPlayersTurn);
    }

    /// <param name="text">The first line on the button.</param>
    private Button ButtonNamed(string text) => ButtonsNamed(text).Single();

    /// <summary>From top to bottom and from left to right.</summary>
    private IEnumerable<Button> ButtonsNamed(string text) =>
        main.FindChildren("*", nameof(Button), recursive: true, owned: false).OfType<Button>().Where(button => button.Text.Split('\n')[0] == text && button.IsVisibleInTree());

    /// <summary>The square button for something that the selected squads can do in battle, or null while it does not show.</summary>
    private ActionButton? ActionNamed(string title) => main.Actions.Buttons.SingleOrDefault(button => button.Title == title);

    /// <summary>What shows while the mouse rests on the control, in BBCode.</summary>
    private static string TooltipOf(Control control)
    {
        GodotObject tooltip = control._MakeCustomTooltip(control.TooltipText);
        string text = ((RichTextLabel)tooltip).Text;
        tooltip.Free();
        return text;
    }

    /// <summary>Clicks one of several buttons with the same name.</summary>
    private async Task Pick(string button, int nth = 0)
    {
        await NextFrames();
        await ScrollTo(ButtonsNamed(button).ElementAt(nth));
        await Click(ButtonsNamed(button).ElementAt(nth).GetGlobalRect().GetCenter());
    }

    private async Task Choose(string button)
    {
        await NextFrames();
        await ScrollTo(ButtonNamed(button));
        await Click(ButtonNamed(button).GetGlobalRect().GetCenter());
    }

    /// <summary>Turns the mouse wheel over a part that can be scrolled, until the middle of something in it can be seen.</summary>
    private async Task ScrollTo(Control control)
    {
        Node? around = control;
        while (around is not null and not ScrollContainer)
        {
            around = around.GetParent();
        }

        if (around is not ScrollContainer scroll)
        {
            return;
        }

        const float Edge = 4;
        while (!scroll.GetGlobalRect().Grow(-Edge).HasPoint(control.GetGlobalRect().GetCenter()))
        {
            int before = scroll.ScrollVertical;
            Rect2 shown = scroll.GetGlobalRect();
            await Click(shown.GetCenter(), control.GetGlobalRect().GetCenter().Y > shown.GetCenter().Y ? MouseButton.WheelDown : MouseButton.WheelUp);
            Check(scroll.ScrollVertical != before, $"the mouse wheel scrolls on to the button at {control.GetGlobalRect()} within {shown}");
        }
    }

    /// <summary>What lies behind the panels: the world, or the map in the editor.</summary>
    private TileView Shown => main.Editor is { IsOpen: true } editor ? editor.View : main.World;

    private async Task ClickOn(GridPoint tile, float above = 0, MouseButton with = MouseButton.Left, bool release = true)
    {
        await LookAt(tile);
        await Click(Shown.PlaceOnScreen(tile, above), with, release);
    }

    /// <summary>The figure of an army that stands on this tile. Beside a town it stands outside of the walls.</summary>
    private async Task ClickOnArmy(GridPoint tile, MouseButton with = MouseButton.Left)
    {
        await LookAt(tile);
        await Click(main.World.ArmyOnScreen(tile), with);
    }

    /// <summary>Nobody can click on what the picture does not show yet.</summary>
    private async Task LookAt(GridPoint tile)
    {
        await NextFrames();
        Shown.Focus(tile);
        await NextFrames();
        await WaitUntil(() => !Shown.IsMoving);
    }

    /// <summary>Looks at the first of some tiles that no place and no name covers. A click there means the tile itself.</summary>
    private async Task<GridPoint> LookAtOpen(IEnumerable<GridPoint> tiles)
    {
        foreach (GridPoint tile in tiles)
        {
            await LookAt(tile);
            if (Shown.IsOpen(tile))
            {
                return tile;
            }
        }

        throw new InvalidOperationException("Every tile has something in front of it.");
    }

    /// <summary>The first right-click shows the way, the second goes. A window that comes of it opens once the army has arrived.</summary>
    private async Task SendTo(GridPoint tile)
    {
        await ClickOn(tile, with: MouseButton.Right);
        await ClickOn(tile, with: MouseButton.Right);
        await WaitUntil(() => !main.IsArriving);
    }

    private async Task SendToArmy(GridPoint tile)
    {
        await ClickOnArmy(tile, MouseButton.Right);
        await ClickOnArmy(tile, MouseButton.Right);
        await WaitUntil(() => !main.IsArriving);
    }

    /// <summary>All controls of a kind that can be seen, from top to bottom.</summary>
    private static IEnumerable<T> Find<T>(Node within)
        where T : Control => within.FindChildren("*", typeof(T).Name, recursive: true, owned: false).OfType<T>().Where(control => control.IsVisibleInTree());

    /// <summary>All lists in the open window but that for the land, which only random worlds have.</summary>
    private IEnumerable<OptionButton> Lists => Find<OptionButton>(main.Dialog).Where(list => list != Land);

    /// <summary>The list that says what most of a random world looks like.</summary>
    private OptionButton? Land => Find<OptionButton>(main.Dialog).SingleOrDefault(list => list.TooltipText == NewGameForm.AboutLand);

    /// <summary>What the window before a game says about the faction of the player.</summary>
    private FactionSummary Summary() => main.Dialog.FindChildren("*", nameof(VBoxContainer), recursive: true, owned: false).OfType<FactionSummary>().Single();

    /// <summary>All lists of a faction in the window before a random world. Between the player and the first rival are two others.</summary>
    /// <param name="row">0 is the player.</param>
    private IEnumerable<OptionButton> ListsOf(int row) => Lists.Skip((row * FactionPicks.Names.Count) + (row > 0 ? 2 : 0)).Take(FactionPicks.Names.Count);

    private string[] Chosen(int row) => [.. ListsOf(row).Select(list => list.GetItemText(list.Selected))];

    /// <summary>Puts together a faction in the window before a random world.</summary>
    private void Set(int row, params string[] entries)
    {
        foreach ((OptionButton list, string entry) in ListsOf(row).Zip(entries).ToArray())
        {
            Select(list, entry);
        }
    }

    /// <summary>Takes an entry of a list that opens. The list itself is a window of its own, which does not exist here.</summary>
    private static void Select(OptionButton list, string entry) => Select(list, Enumerable.Range(0, list.ItemCount).Single(item => list.GetItemText(item) == entry));

    private static void Select(OptionButton list, int item)
    {
        list.Select(item);
        list.EmitSignal(OptionButton.SignalName.ItemSelected, item);
    }

    private async Task WriteInto(LineEdit field, string text)
    {
        await Click(field.GetGlobalRect().GetCenter());
        await Press(Key.A, withCtrl: true);
        await Write(text);
    }

    private async Task Write(string text)
    {
        foreach (char letter in text)
        {
            main.GetTree().Root.Push(new InputEventKey { Unicode = letter, Pressed = true });
        }

        await NextFrames();
    }

    private async Task MoveMouse(Vector2 to, Vector2 by, MouseButtonMask held)
    {
        main.GetTree().Root.Push(new InputEventMouseMotion { Position = to, GlobalPosition = to, Relative = by, ButtonMask = held }, inLocalCoords: true);
        await NextFrames();
    }

    /// <summary>All explanations that show, of which there should never be two.</summary>
    private IEnumerable<PopupPanel> Explanations => main.GetTree().Root.FindChildren("*", nameof(PopupPanel), recursive: true, owned: false).OfType<PopupPanel>()
        .Where(popup => popup.Visible && popup.ThemeTypeVariation == "TooltipPanel");

    /// <summary>Waits until the explanation shows.</summary>
    private async Task RestMouseOn(Control control)
    {
        Check(control.TooltipText.Length > 0, $"'{control}' has an explanation");
        await ScrollTo(control);
        await RestMouseAt(control.GetGlobalRect().GetCenter(), $"{control}");
    }

    /// <param name="what">What lies there.</param>
    /// <param name="text">What the explanation says. Null if somebody else has compared it.</param>
    /// <returns>Where the explanation shows.</returns>
    private async Task<Rect2> RestMouseAt(Vector2 mouse, string what, string? text = null)
    {
        await MoveMouse(mouse, by: Vector2.One, held: 0);
        await main.ToSignal(main.GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        PopupPanel[] open = [.. Explanations];
        Check(open.Length == 1, $"one explanation opens for '{what}', not {open.Length}");
        Rect2 explanation = new(open[0].Position, open[0].Size);
        string words = string.Concat(open[0].GetChildren().OfType<Label>().Select(label => label.Text));
        Check(!explanation.HasPoint(mouse), $"an explanation never lies under the mouse, but that of '{what}' does");
        Check(words.Split('\n').All(line => line.Length <= 60), $"the lines of the explanation of '{what}' are short enough to read");
        Check(text is null || words.Replace('\n', ' ') == text.Replace('\n', ' '), $"the explanation of '{what}' is \"{text}\", and not \"{words}\"");
        return explanation;
    }

    /// <summary>Shows a part of the town in the strip below the picture.</summary>
    private Task Open(TownPart part) => Choose(main.TownScreen.TabOf(part).Text);

    /// <remarks>
    /// The mouse goes there first, as that of a player does, and that closes any explanation. On a slow computer one can have opened
    /// since the last click. With the largest text it covers half the screen, and takes a click on whatever is below it. The engine
    /// only removes it at the end of the frame.
    /// </remarks>
    private async Task Click(Vector2 at, MouseButton with = MouseButton.Left, bool release = true, bool withCtrl = false)
    {
        bool isCovered = Explanations.Any();
        main.GetTree().Root.Push(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = Vector2.One }, inLocalCoords: true);
        if (isCovered)
        {
            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        foreach (bool isDown in release ? (bool[])[true, false] : [true])
        {
            main.GetTree().Root.Push(new InputEventMouseButton { ButtonIndex = with, Pressed = isDown, CtrlPressed = withCtrl, Position = at, GlobalPosition = at }, inLocalCoords: true);
        }

        await NextFrames();
    }

    private async Task DoubleClickOn(GridPoint tile)
    {
        await ClickOn(tile);
        await ClickAgain(Shown.ToScreen(tile));
    }

    private async Task DoubleClickAt(Vector2 at)
    {
        await Click(at);
        await ClickAgain(at);
    }

    /// <summary>The second of two quick clicks says that it is one.</summary>
    private async Task ClickAgain(Vector2 at)
    {
        main.GetTree().Root.Push(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true, Position = at, GlobalPosition = at }, inLocalCoords: true);
        main.GetTree().Root.Push(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, GlobalPosition = at }, inLocalCoords: true);
        await NextFrames();
    }

    private async Task Press(Key key, bool withAlt = false, bool withCtrl = false)
    {
        Tell(key, withAlt, withCtrl);
        await NextFrames();
    }

    /// <summary>Presses a key, and does not wait for what comes of it.</summary>
    private void Tell(Key key, bool withAlt = false, bool withCtrl = false)
    {
        foreach (bool isDown in (bool[])[true, false])
        {
            main.GetTree().Root.Push(new InputEventKey { Keycode = key, PhysicalKeycode = key, AltPressed = withAlt, CtrlPressed = withCtrl, Pressed = isDown });
        }
    }

    /// <summary>Right after a change the layout is still the old one.</summary>
    private async Task NextFrames()
    {
        while (main.Dialog.IsLoading)
        {
            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        for (int frame = 0; frame < 2; frame++)
        {
            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>Checks that everything fits the screen, and takes a picture if there is a folder for it.</summary>
    /// <param name="whileMoving">Otherwise it waits until nobody is seen to walk any more.</param>
    private async Task Photograph(string name, bool whileMoving = false)
    {
        await NextFrames();
        await WaitUntil(() => whileMoving || main.World is not { Visible: true, IsMoving: true });

        // They may still think about places on the map while a battle is fought, and nothing of that shows there.
        await WaitUntil(() => main.HaveCaptainsAnswered || main is { CurrentBattle: not null, Dialog.Visible: false });

        // Whatever shows their answer does so one frame later.
        await NextFrames();
        await WaitUntil(() => !main.Dialog.IsOpening);
        Rect2 screen = main.GetViewport().GetVisibleRect();
        foreach (Control panel in main.Panels)
        {
            Check(panel.Size.Y > 10 && screen.Encloses(panel.GetGlobalRect()), $"{name}: the panel at {panel.GetGlobalRect()} fits the screen {screen}");
            Control? covered = main.Panels.FirstOrDefault(other => other != panel && other != main.Dialog.Panel && panel != main.Dialog.Panel && other.GetGlobalRect().Intersects(panel.GetGlobalRect()));
            Check(covered is null, $"{name}: the panels at {panel.GetGlobalRect()} and {covered?.GetGlobalRect()} do not cover each other");
        }

        if (main.CurrentBattle is { } battle)
        {
            Check(battle.ShowsEveryone, $"{name}: the view of the battle shows everybody by itself");
            Rect2[] bars = [.. main.Panels.Where(panel => panel != main.Dialog.Panel).Select(panel => panel.GetGlobalRect())];
            foreach (BattleFigure figure in battle.Battle.Figures.Where(figure => figure.IsAlive && !battle.Battle.SquadOf(figure.Id).HasEscaped && battle.IsInSight(battle.Battle.SquadOf(figure.Id))))
            {
                Vector2 feet = battle.ToScreen(figure.Position);
                Check(screen.HasPoint(feet) && !Array.Exists(bars, bar => bar.HasPoint(feet)), $"{name}: the figure at {feet} is on the screen, and no panel covers it");
            }
        }

        await SavePicture(name);
    }

    /// <summary>Takes the next picture as it is.</summary>
    private async Task SavePicture(string name)
    {
        if (pictures is null)
        {
            return;
        }

        await main.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using Image picture = main.GetViewport().GetTexture().GetImage();
        Error error = picture.SavePng(Path.Combine(pictures, name + ".png"));
        Check(error == Error.Ok, $"picture '{name}' could be saved");
        GD.Print($"{Time.GetTicksMsec() / 1000} s: {name}");
    }

    private async Task WaitUntil(Func<bool> isDone, [CallerArgumentExpression(nameof(isDone))] string condition = "")
    {
        ulong start = Time.GetTicksMsec();
        while (!isDone())
        {
            Check(Time.GetTicksMsec() - start < TimeLimitSeconds * 1000, $"this comes true within {TimeLimitSeconds} seconds: {condition}");
            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private static void Check(bool isTrue, string expectation)
    {
        if (!isTrue)
        {
            throw new InvalidOperationException($"Expected that {expectation}.");
        }
    }
}
