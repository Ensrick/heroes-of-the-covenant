using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>A creature of a content pack that breathes at everybody in front of it, and strikes in turn with its feet and its mouth.</summary>
internal sealed partial class SmokeTest
{
    private const string Toad = "marsh:steam-toad";
    private static readonly string[] BlowsOfAToad = ["right-foot", "left-foot", "bite"];

    /// <summary>
    /// A toad of the player breathes on enemies in the pictures of a pack, while friends walk through its steam. Then one of the enemy
    /// does so on dark ground, without a single picture.
    /// </summary>
    private async Task FaceABreath()
    {
        string own = GameSession.ContentFolder;
        double before = Settings.BattleSpeed;
        string folder = FolderWithBase();
        WriteToad(Path.Combine(folder, "marsh"));
        TestSheets.PaintToad(Path.Combine(folder, "painted"), Toad, BlowsOfAToad);
        GameSession.ContentFolder = folder;
        await BreatheInPictures();

        // The game reads the packs of a folder only once, so what differs needs another one.
        string dark = FolderWithBase();
        WriteToad(Path.Combine(dark, "marsh"));
        DarkenTheLand(dark);
        GameSession.ContentFolder = dark;
        await BreatheWithoutPictures();
        Settings.BattleSpeed = before;
        GameSession.ContentFolder = own;
        Directory.Delete(folder, recursive: true);
        Directory.Delete(dark, recursive: true);
        BeginWithoutThem();
    }

    private async Task BreatheInPictures()
    {
        SayWhatItBurnt();
        BattleView view = await MeetAToad("toad-world", isOurs: true);
        await WaitUntil(() => view.HasSprites);
        await ReadAboutAToad(view);
        await WithTheLargestText(() => ReadAboutAToad(view));

        // Away from the middle, where the name of whoever comes by would stand above them.
        await MoveMouse(new Vector2(200, 700), by: Vector2.One, held: 0);
        Battle battle = view.Battle;
        BattleFigure toad = ToadIn(battle);
        BattleSquad friends = battle.Squads.Single(squad => squad.Side == view.Side && squad.Unit.Id == "base:light-infantry");
        SpritePlayer sprite = view.SpritePlayers.Single(player => player.Sprites.Unit == Toad);
        BreathDef def = battle.SquadOf(toad.Id).Unit.Breath!;
        List<string> wrong = [];
        HashSet<string> struck = [];

        // Friends walk beside it. As soon as it draws breath they go into the way, because nobody warns them.
        await RunUntilItDrawsBreath(view, toad, () => Lead() && Watch());
        SpellPainter.Breathing drawn = view.Effects.Breaths.Single();
        Check(drawn is { Drawn: > 0.3f and < 1, Places.Length: 0 } && !SpellPainter.SpellsOf(drawn).Any(), $"while it draws breath nothing burns yet: {drawn}");
        Check(sprite.Motion.Action == SpriteAction.Breathe && sprite.Frame < sprite.Motion.Contact, $"the pictures show that it draws breath, not {sprite.Motion.Action} at {sprite.Frame}");
        await Photograph("breath-drawn");

        (HashSet<int> inIt, int[] health) = ([], [.. battle.Figures.Select(figure => figure.Health)]);
        await RunUntil(view, () => battle.IsOver || (Lead() && toad.Breath!.IsBurning));
        int begun = def.LastsMs - toad.Breath!.LastsMs;
        Check(begun > 200 || sprite.Frame == sprite.Motion.Contact, $"it begins to hurt in the frame that the pack says, not in {sprite.Frame} after {begun} ms");
        await WatchItBurn(view, toad, inIt, () => Lead() && LookAtTheMouth());
        await RunUntil(view, () => battle.IsOver || !toad.Breath.IsBurning);
        Check(view.Effects.Breaths.Count == 0, "nothing burns any more once nobody is hurt any more");
        string words = await ReadWhatItDid(view, "Hot steam: ");
        CheckTheNumber(battle, words, inIt, health);
        await Photograph("breath-words");

        // It may take more than one breath until friends are in the way, and some time until it has struck with everything.
        Settings.BattleSpeed = 2;
        await RunUntil(view, () => battle.IsOver || (Lead() && Watch() && view.Effects.Tellings.Any(telling => telling.Text.StartsWith("Hot steam: ", StringComparison.Ordinal) && telling.Text.Contains("friend", StringComparison.Ordinal))));
        Check(!battle.IsOver, "friends are hurt as well, and the words say so");
        await Photograph("breath-hurts-friends");
        await RunUntil(view, () => battle.IsOver || (Watch() && struck.Count == BlowsOfAToad.Length));
        Check(struck.SetEquals(BlowsOfAToad), $"it is seen to strike with both feet and to bite, not only with {string.Join(", ", struck)}");
        Check(wrong.Count == 0, $"every blow shows its own motion: {string.Join("; ", wrong.Distinct())}");
        await LetThemFinish(view);

        // Sends the friends beside the toad, and into the strip once it is clear where that is.
        bool Lead()
        {
            if (battle.IsOver || !friends.IsActive || !toad.IsAlive)
            {
                return true;
            }

            (int X, int Y) way = toad.Heading is (0, 0) ? (view.Side == Battle.Attacker ? BattlePoint.Tile : -BattlePoint.Tile, 0) : toad.Heading;
            bool isNow = Battle.IsBreathing(toad);
            BattlePoint goal = isNow ? new BattlePoint(toad.Position.X + (way.X * 2), toad.Position.Y + (way.Y * 2)) : new BattlePoint(toad.Position.X - (way.Y * 2), toad.Position.Y + (way.X * 2));
            if (friends.Order.Kind != OrderKind.Move || friends.Order.Destination.SquaredDistanceTo(goal) > (long)BattlePoint.Tile * BattlePoint.Tile)
            {
                GroupOrder.Move(battle, [friends], goal);
            }

            BattleSquad creature = battle.SquadOf(toad.Id);
            if (creature.Order.Kind != OrderKind.Attack && battle.Squads.Where(squad => squad.Side != view.Side && squad.IsActive).MinBy(squad => squad.Centre.SquaredDistanceTo(toad.Position)) is { } enemy)
            {
                GroupOrder.Attack(battle, [creature], enemy);
            }

            return true;
        }

        // Before a blow strikes, the pictures show the next one, and afterwards the last one.
        bool Watch()
        {
            if (toad.IsAlive && sprite.Motion is { Action: SpriteAction.Attack, Blow: { } shown } motion && !battle.IsOver)
            {
                (string next, string last) = (BlowsOfAToad[toad.BlowsStruck % 3], BlowsOfAToad[Math.Max(0, toad.BlowsStruck - 1) % 3]);
                if (sprite.Frame >= motion.Contact)
                {
                    struck.Add(shown);
                }

                if (shown != last && (sprite.Frame >= motion.Contact || shown != next))
                {
                    wrong.Add($"{shown} at {sprite.Frame} after {toad.BlowsStruck} blows");
                }
            }

            return true;
        }

        bool LookAtTheMouth()
        {
            if (view.Effects.Breaths.SingleOrDefault() is { Drawn: >= 1 } breath && sprite.Shown is not null)
            {
                Vector2 feet = Ground.ToView(view.PlaceOf(toad).Drawn.X, view.PlaceOf(toad).Drawn.Y);
                Check(sprite.Frame <= TestSheets.BreathEnds && sprite.Mouth is { } mouth && breath.Mouth.DistanceTo(feet + mouth) < 1, $"it comes from the mouth in frame {sprite.Frame}, at {sprite.Mouth} and not at {breath.Mouth - feet}");
            }

            return true;
        }
    }

    /// <summary>The game draws the toad, and whoever plays sees what one of the enemy does to its own people as well.</summary>
    private async Task BreatheWithoutPictures()
    {
        BattleView view = await MeetAToad("toad-in-the-dark", isOurs: false);
        Color ground = view.LandAround(0, 0).Color;
        Check(ground.Luminance < new Color(BlackSand).Luminance + 0.05f, $"they fight on dark ground, not on {ground.ToHtml(includeAlpha: false)}");
        await Choose("Automatic");
        Battle battle = view.Battle;
        BattleFigure toad = ToadIn(battle);
        await RunUntilItDrawsBreath(view, toad, () => true);
        Check(view.Effects.Breaths.Single() is { Drawn: < 1 }, "a toad of the enemy draws breath");
        await Photograph("breath-drawn-in-the-dark");
        (HashSet<int> inIt, int[] health) = ([], [.. battle.Figures.Select(figure => figure.Health)]);
        await RunUntil(view, () => battle.IsOver || toad.Breath!.IsBurning);
        await WatchItBurn(view, toad, inIt, () => true, "-in-the-dark");
        await RunUntil(view, () => battle.IsOver || !toad.Breath!.IsBurning);
        CheckTheNumber(battle, await ReadWhatItDid(view, "Hot steam: "), inIt, health);
        await Photograph("breath-words-in-the-dark");
        await LetThemFinish(view);
    }

    /// <summary>On a slow computer it may breathe before the battle stands still. Then the next breath has to do.</summary>
    private async Task RunUntilItDrawsBreath(BattleView view, BattleFigure toad, Func<bool> look)
    {
        do
        {
            Settings.BattleSpeed = 2;
            await RunUntil(view, () => view.Battle.IsOver || (look() && Slow() && toad.Breath is { IsDrawing: true, WindUpMs: < 400 }));
        }
        while (!view.Battle.IsOver && !toad.Breath!.IsDrawing);
        Check(!view.Battle.IsOver, "a toad meets enemies and draws breath before the battle is over");

        bool Slow()
        {
            Settings.BattleSpeed = toad.Breath!.IsDrawing ? 0.5 : 2;
            return true;
        }
    }

    /// <summary>Looks at every picture of a breath: it burns as long as it hurts, and only where it does.</summary>
    /// <param name="inIt">Everybody who is seen in the strip while it burns.</param>
    /// <param name="look">Whatever else has to be true at every moment.</param>
    private async Task WatchItBurn(BattleView view, BattleFigure toad, HashSet<int> inIt, Func<bool> look, string where = "")
    {
        Battle battle = view.Battle;
        BreathDef def = battle.SquadOf(toad.Id).Unit.Breath!;
        await RunUntil(view, () => battle.IsOver || (Burns() && look() && (toad.Breath!.LastsMs < def.LastsMs * 6 / 10 || !toad.Breath.IsBurning)));
        Check(!battle.IsOver && toad.Breath!.IsBurning, "one breath can be watched to its end");
        await Photograph($"breath-burns{where}");
        await RunUntil(view, () => battle.IsOver || (Burns() && look() && !toad.Breath!.IsBurning));

        bool Burns()
        {
            if (!toad.Breath!.IsBurning || battle.IsOver)
            {
                return true;
            }

            SpellPainter.Breathing? breath = view.Effects.Breaths.Count == 1 ? view.Effects.Breaths[0] : null;
            inIt.UnionWith(battle.Figures.Where(figure => figure != toad && figure.IsAlive && battle.SquadOf(figure.Id).IsActive
                && battle.IsInBreath(toad, figure.Position, battle.SquadOf(figure.Id).Unit.Radius)).Select(figure => figure.Id));

            // The picture of this moment may still be that of the moment in which it drew breath.
            if (breath is { Drawn: >= 1 } seen)
            {
                Check(SpellPainter.SpellsOf(seen).Any(), $"it is seen to burn after {seen.Passed} s of {seen.Lasts} s");
                Check(seen.Places.Length > 0 && seen.Places.All(place => battle.IsInBreath(toad, view.Turn.PointAt(place), radius: 0)), $"it burns only where it hurts, not at {string.Join(", ", seen.Places)}");
            }

            return true;
        }
    }

    /// <summary>What stands above a squad after a breath.</summary>
    private async Task<string> ReadWhatItDid(BattleView view, string begins)
    {
        await RunUntil(view, () => view.Battle.IsOver || view.Effects.Tellings.Any(telling => telling.Text.StartsWith(begins, StringComparison.Ordinal)));
        string[] words = [.. view.Effects.Tellings.Select(telling => telling.Text).Where(text => text.StartsWith(begins, StringComparison.Ordinal))];
        Check(words.Length == 1, $"after a breath one text says what it has done, not \"{string.Join("; ", words)}\"");
        return words[0];
    }

    /// <summary>Whoever stood in it is counted, and nobody who is as healthy as before.</summary>
    private static void CheckTheNumber(Battle battle, string words, HashSet<int> inIt, int[] health)
    {
        string[] parts = words.Split(": ")[1].Split(", ");
        int told = parts.Where(part => part.EndsWith(" fallen", StringComparison.Ordinal) || part.EndsWith(" hurt", StringComparison.Ordinal)).Sum(part => int.Parse(part.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture));
        int hurt = battle.Figures.Count(figure => figure.Health < health[figure.Id]);
        Check(told >= inIt.Count && told <= hurt && told > 0, $"\"{words}\" counts everybody of the {inIt.Count} who stood in it, and nobody but the {hurt} who are hurt");
    }

    /// <summary>Whoever reads it has to know who was hurt, whosever creature it was.</summary>
    private static void SayWhatItBurnt()
    {
        BreathDef steam = new("Hot steam", "base:fire", Damage: 800, Range: 4500, Width: 1500, WindUpMs: 600, LastsMs: 1200, PauseMs: 40_000, Enemies: 3);
        (int Fallen, int Hurt, int Friends, bool IsOurs, string Expected)[] cases =
        [
            (2, 5, 0, true, "Hot steam: 2 fallen, 5 hurt"),
            (2, 5, 1, true, "Hot steam: 2 fallen, 5 hurt, 1 of them a friend"),
            (0, 5, 2, true, "Hot steam: 5 hurt, 2 of them friends"),
            (3, 0, 1, false, "Hot steam: 3 fallen, 1 of them on its own side"),
            (0, 1, 1, true, "Hot steam: 1 hurt, a friend"),
            (1, 1, 2, false, "Hot steam: 1 fallen, 1 hurt, all of them on its own side"),
            (0, 0, 0, true, "Hot steam: nobody hurt"),
        ];
        foreach ((int fallen, int hurt, int friends, bool isOurs, string expected) in cases)
        {
            string text = EffectText.Burnt(steam, fallen, hurt, friends, isOurs);
            Check(text == expected, $"after a breath it says \"{expected}\", not \"{text}\"");
        }
    }

    private static BattleFigure ToadIn(Battle battle) => battle.Squads.Single(squad => squad.Unit.Id == Toad).Figures[0];

    /// <summary>A toad on one side, and three squads on foot on the other. Whoever has it also has one squad who can get into its way. The battle has begun.</summary>
    private async Task<BattleView> MeetAToad(string picture, bool isOurs)
    {
        GameSession session = await WalkIntoBattle(picture);
        CampaignState state = session.Truth.State;
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            guards.Clear();
            (isOurs ? army : guards).AddRange([Fresh(Toad, 3), Fresh("base:light-infantry", 3)]);
            (isOurs ? guards : army).AddRange(Enumerable.Range(0, 3).Select(_ => Fresh("base:light-infantry", 3)));

            Squad Fresh(string unit, int level) => Squad.Fresh(session.Content, state.TakeId(), unit, level);
        });
        Settings.BattleSpeed = 0.5;
        await Choose("Fight");
        return main.CurrentBattle!;
    }

    /// <summary>The card of a toad says what comes out of it and what helps against that, on one screen with everything else about it.</summary>
    private async Task ReadAboutAToad(BattleView view)
    {
        Rect2 explanation = await RestMouseAt(main.Cards.Ours.Cards.First(card => card.Squad.Unit.Id == Toad).Box.GetCenter(), "the card of a toad");
        Rect2 screen = main.GetViewport().GetVisibleRect();
        Check(screen.Encloses(explanation), $"what a card says about a toad fits the screen {screen}, not at {explanation}");
        string words = string.Join(' ', main.GetTree().Root.FindChildren("*", nameof(PopupPanel), recursive: true, owned: false).OfType<PopupPanel>()
            .Where(popup => popup.Visible).SelectMany(popup => popup.GetChildren().OfType<Label>()).Select(label => label.Text)).Replace('\n', ' ');

        // Large text has no room for what matters less.
        bool isLow = screen.Size.Y < 600;
        foreach (string part in (string[])
            ["Steam Toad: hot steam, hits several, breaks out", "Hot steam when 3 enemies stand in front", "friends too", "To avoid it: spread out, step aside", .. isLow ? (string[])[] : ["Strike in turn: right foot, left foot, bite"]])
        {
            Check(words.Contains(part, StringComparison.Ordinal), $"the card says \"{part}\", and not only \"{words}\"");
        }

        await Photograph($"breath-card{(isLow ? "-large" : string.Empty)}");

        // With larger text the screen has fewer points, so the card would lie at its edge, and there the mouse moves the view.
        await MoveMouse(new Vector2(60, 60), by: Vector2.One, held: 0);
    }

    /// <summary>The same as in tests/packs/marsh, which the exported game does not have. But here it strikes and breathes more often, so that nobody waits for it.</summary>
    private static void WriteToad(string pack)
    {
        Directory.CreateDirectory(Path.Combine(pack, "units"));
        File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "id": "marsh", "name": "Toads of the marsh", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(pack, "units", "toads.json"), $$"""
            [
              {
                "id": "{{Toad}}", "like": "base:giant", "name": "Steam Toad", "glyph": "St", "price": 295, "mass": 1500, "worstStagger": "heavy",
                "melee": {
                  "intervalMs": 1500, "force": 1700, "sweep": { "arc": 100, "targets": 4 },
                  "blows": [
                    { "name": "right-foot", "attack": 8500 },
                    { "name": "left-foot", "attack": 8500 },
                    { "name": "bite", "attack": 13000, "force": 500, "sweeps": false }
                  ]
                },
                "breath": {
                  "name": "Hot steam", "element": "base:fire", "damage": 800, "range": 4500, "width": 1500,
                  "windUpMs": 600, "lastsMs": 1200, "pauseMs": 5000, "enemies": 3
                },
                "look": { "body": "hound", "size": 18000, "girth": 20000, "skin": "8d6bb0", "snout": "muzzle" }
              }
            ]
            """);
    }
}
