using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Those of a content pack who throw something of an element that bursts among the enemies.</summary>
internal sealed partial class SmokeTest
{
    private const string Ogre = "marsh:kettle-ogre";
    private const string Pots = "marsh:pot-thrower";

    /// <summary>
    /// Ogres whom a pack has pictures for throw pots of hot water into a crowd before they fight hand to hand. The pot leaves their
    /// hand and bursts like a spell. One of them has better armour, and the pictures for that show no throw. After that others throw
    /// smaller ones on dark ground, and the game draws them and what they throw.
    /// </summary>
    private async Task ThrowPots()
    {
        string own = GameSession.ContentFolder;
        string folder = FolderWithBase();
        WriteThrowers(Path.Combine(folder, "marsh"));
        TestSheets.Paint(Path.Combine(folder, "painted"), units: [], free: [], armoured: [Ogre], throwers: [Ogre]);
        GameSession.ContentFolder = folder;
        double before = Settings.BattleSpeed;
        await ThrowInPictures();

        // The game reads the packs of a folder only once, so what differs needs another one.
        string dark = FolderWithBase();
        WriteThrowers(Path.Combine(dark, "marsh"));
        DarkenTheLand(dark);
        GameSession.ContentFolder = dark;
        await ThrowWithoutPictures();
        Settings.BattleSpeed = before;
        GameSession.ContentFolder = own;
        Directory.Delete(folder, recursive: true);
        Directory.Delete(dark, recursive: true);
        BeginWithoutThem();
    }

    /// <summary>
    /// The map of a game that somebody leaves is there until the end of the frame, and may be drawn once more. Its captains only know
    /// the units of its own packs, so nobody may ask them about an army of the next game.
    /// </summary>
    private void BeginWithoutThem()
    {
        WorldView last = main.World;
        main.StartSession(NewGame("Order"));
        Check(main.World != last && main.World.Marching().Count > 0, "somebody is ready to march in the next game");
        Check(last.Attackers.All(squad => last.Session.HumanArmies.Any(army => army.Squads.Contains(squad))), "the map of the last game only knows the armies of that one");
    }

    private async Task ThrowInPictures()
    {
        BattleView view = await LetThemThrow("pots-world", Ogre, number: 2, new Kit(0, Armour: TestSheets.BetterArmour));
        await WaitUntil(() => view.HasSprites);
        SpriteDef usual = view.Session.Content.Sprites[new SpriteKey(Ogre)];
        Check(view.SpritePlayers.Count(player => player.Sprites.Armour is null) == 1 && view.SpritePlayers.Count(player => player.Sprites.Armour == TestSheets.BetterArmour) == 1, "one of two ogres looks like better armour");
        Check(view.SpritePlayers.All(player => player.Missile?.Sprites == usual), "and both throw what the usual pictures show");
        await ReadWhatTheyThrow(view);
        await WithTheLargestText(() => ReadWhatTheyThrow(view));
        await Choose("Automatic");
        int[] health = [.. view.Battle.Figures.Select(figure => figure.Health)];
        Dictionary<int, BattleEffects.Shot> first = [];
        BattleEffects.Shot[] halfway = [];
        await RunUntil(view, () => view.Battle.IsOver || (Watch() && first.Count == 2 && halfway.Length > 0));
        Check(first.Count == 2 && halfway.Length > 0, $"both of them throw before the fight is over, not {first.Count}");
        Vector2[] hands = [.. usual.Motions.Single(motion => motion.Action == SpriteAction.Shoot).Views.Select(sheet => new Vector2(sheet.From![0][0], sheet.From[0][1]))];
        foreach ((int armour, BattleEffects.Shot thrown) in first)
        {
            Vector2 feet = Ground.ToView(thrown.From.X, thrown.From.Y);
            Check(hands.Any(hand => thrown.At(0).DistanceTo(feet + hand) < 1), $"with armour +{armour} it leaves from the hand of the pictures, not {thrown.At(0) - feet} from the feet");
        }

        // Better armour with twice as many pixels to a point changes nothing about what comes from the usual pictures.
        SpriteMotion[] rest = [.. usual.Motions.Where(motion => motion.Action is not (SpriteAction.Shoot or SpriteAction.Shot))];
        SpritePlayer sharp = new(new UnitPictures(usual with { Scale = 2, Motions = rest }, Shot: usual, Hand: usual), view.Battle.Figures[0], view.Battle.Squads[0], facing: 0);
        Check(sharp.Hand == hands[0] && sharp.Missile?.Sprites.Scale == usual.Scale, $"what others lend stays as large as with them, and leaves from {hands[0]} and not from {sharp.Hand}");

        BattleEffects.Shot shot = halfway[0];
        Vector2 end = Ground.ToView(shot.To.X, shot.To.Y);
        Check(Math.Abs(shot.At(1).X - end.X) < 1 && shot.At(1).Y <= end.Y + 1, $"and comes down where it is meant to, at {end} and not at {shot.At(1)}");
        await Photograph("pots-throw");

        // The first one may miss everybody.
        await RunUntil(view, () => view.Battle.IsOver || (Hurt() >= 3 && view.Effects.SpellSeen > 0.3f));
        Check(!view.Battle.IsOver, "a pot that bursts hits several at once, and it can be seen");
        await Photograph("pots-burst");
        await LetThemFinish(view);

        bool IsHalfway(BattleEffects.Shot shot) => shot.Thrower is not null && shot.Age > 0.4 * shot.Life;

        // Remembers the first shot of each, by how good the armour is that shows on them, and the first ones that have come halfway. On a
        // slow computer they may have come down before the battle stands still.
        bool Watch()
        {
            foreach (BattleEffects.Shot thrown in view.Effects.Shots.Where(thrown => thrown.Thrower is not null))
            {
                first.TryAdd(thrown.Thrower!.Sprites.Armour ?? 0, thrown);
            }

            halfway = halfway.Length > 0 ? halfway : [.. view.Effects.Shots.Where(IsHalfway)];
            return true;
        }

        int Hurt() => view.Battle.Figures.Count(figure => view.Battle.SquadOf(figure.Id).Side != view.Side && figure.Health < health[figure.Id]);
    }

    /// <summary>Without pictures of their own the pots have the colour of their element, and nothing of them stays in the ground.</summary>
    private async Task ThrowWithoutPictures()
    {
        BattleView view = await LetThemThrow("small-pots-world", Pots, number: 1);
        Color ground = view.LandAround(0, 0).Color;
        Check(ground.Luminance < new Color(BlackSand).Luminance + 0.05f, $"they fight on dark ground, not on {ground.ToHtml(includeAlpha: false)}");
        await Choose("Automatic");
        BattleEffects.Shot[] thrown = [];
        await RunUntil(view, () => view.Battle.IsOver || thrown.Length >= 5 || (Slow() && (thrown = [.. view.Effects.Shots]).Length >= 5));
        Engine.TimeScale = 1;
        Color water = SpellPainter.GlowOf(view.Session.Content.Elements["base:water"]);
        Check(thrown.Length >= 5, $"all of them throw together, not {thrown.Length}");
        Check(thrown.All(shot => shot is { Thrower: null, Start: null, Stays: false } && shot.Glow == water), $"what the game draws has the colour of the element, not \"{string.Join(", ", thrown)}\"");
        await Photograph("pots-without-pictures");
        await RunUntil(view, () => view.Battle.IsOver || view.Effects.SpellSeen > 0.3f);
        await Photograph("small-pots-burst");
        Check(!view.Battle.IsOver && view.Effects.ShotsInTheGround == 0, $"a pot that has burst does not stick in the ground, but {view.Effects.ShotsInTheGround} do");
        await LetThemFinish(view);

        // As many of them are in the air together for one tick only, and a slow computer would not see that.
        bool Slow()
        {
            Engine.TimeScale = view.Effects.ShotsInTheAir > 0 ? 0.2 : 1;
            return true;
        }
    }

    /// <summary>The home of whoever plays lies on black sand then, as a pack can have it. What flies and bursts has to be seen there, too.</summary>
    /// <param name="folder">Has a copy of the open set.</param>
    private static void DarkenTheLand(string folder)
    {
        const string Culture = "\"id\": \"base:medieval-european\",";
        string file = Path.Combine(folder, "base", "cultures.json");
        string cultures = File.ReadAllText(file);
        Check(cultures.Contains(Culture, StringComparison.Ordinal), "the copy of the open set has the culture whose land gets darker");
        File.WriteAllText(file, cultures.Replace(Culture, $"{Culture} \"land\": {{ \"base:grass\": \"{BlackSand}\", \"base:forest\": \"2c3024\" }},", StringComparison.Ordinal));
    }

    /// <summary>Somebody who throws, and their lord, against three squads on foot. The battle has not begun yet.</summary>
    /// <param name="kit">What the last one of them carries instead of the usual things.</param>
    private async Task<BattleView> LetThemThrow(string picture, string unit, int number, Kit? kit = null)
    {
        GameSession session = await WalkIntoBattle(picture);
        CampaignState state = session.Truth.State;
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            army.AddRange(Enumerable.Range(0, number).Select(_ => Squad.Fresh(session.Content, state.TakeId(), unit, level: 1)));
            army[^1].Kit = kit;
            guards.Clear();
            guards.AddRange(Enumerable.Range(0, 3).Select(_ => Squad.Fresh(session.Content, state.TakeId(), "base:light-infantry", level: 1)));
        });
        Settings.BattleSpeed = 0.5;
        await Choose("Fight");
        return main.CurrentBattle!;
    }

    private async Task LetThemFinish(BattleView view)
    {
        Settings.BattleSpeed = Settings.FastestSpeed;
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
    }

    /// <summary>The card of a squad says what it throws, on one screen with everything else about it.</summary>
    private async Task ReadWhatTheyThrow(BattleView view)
    {
        Rect2 explanation = await RestMouseAt(main.Cards.Ours.Cards.First(card => card.Squad.Unit.Id == Ogre).Box.GetCenter(), "the card of somebody who throws");
        Rect2 screen = main.GetViewport().GetVisibleRect();
        Check(screen.Encloses(explanation), $"what a card says about somebody who throws fits the screen {screen}, not at {explanation}");
        string words = string.Join(' ', main.GetTree().Root.FindChildren("*", nameof(PopupPanel), recursive: true, owned: false).OfType<PopupPanel>()
            .Where(popup => popup.Visible).SelectMany(popup => popup.GetChildren().OfType<Label>()).Select(label => label.Text)).Replace('\n', ' ');
        const string Throws = "Throws 3 times: 400 damage of Water, 80% hit, up to 6 tiles, and 50% of that to every other enemy within 1 tile";
        Check(words.Contains(Throws, StringComparison.Ordinal), $"the card says \"{Throws}\", and not only \"{words}\"");

        // Whoever carries what a workshop makes does not carry the pots. But whoever needs a bow for them carries that.
        GameContent content = view.Session.Content;
        FactionDef owner = view.Session.FactionOf(view.Session.HumanPlayer)! with { Grip = Grip.Shield };
        UnitDef armed = content.Units[Ogre] with { Arms = new ArmsDef(Hands: true) };
        string carried = KitText.NameOf(content, armed, owner);
        Check(carried == "club and shield", $"nobody calls the pots javelins, not \"{carried}\"");
        carried = KitText.NameOf(content, armed with { Look = armed.Look! with { Shot = WeaponShape.Bow } }, owner);
        Check(carried == "club, shield and bow", $"whoever shoots such things with a bow carries one, not \"{carried}\"");
        await Photograph($"pots-card{(screen.Size.Y < 600 ? "-large" : string.Empty)}");

        // With larger text the screen has fewer points, so the card would lie at its edge, and there the mouse moves the view.
        await MoveMouse(new Vector2(60, 60), by: Vector2.One, held: 0);
    }

    /// <summary>The same two as in tests/packs/marsh, which the exported game does not have. But here the ogre takes better armour.</summary>
    private static void WriteThrowers(string pack)
    {
        Directory.CreateDirectory(Path.Combine(pack, "units"));
        File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "id": "marsh", "name": "Throwers of the marsh", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(pack, "units", "creatures.json"), $$"""
            [
              {
                "id": "{{Ogre}}", "like": "base:ogre", "name": "Kettle Ogre", "glyph": "Ko", "price": 240, "arms": {},
                "ranged": {
                  "attack": 400, "intervalMs": 3000, "range": 6000, "shots": 3, "projectileSpeed": 10000, "accuracy": 8000, "force": 2000,
                  "element": "base:water", "burst": { "radius": 1000, "share": 5000 }
                },
                "look": { "shot": "javelin" }
              },
              {
                "id": "{{Pots}}", "like": "base:skirmisher", "name": "Pot Thrower", "glyph": "Pt",
                "ranged": { "attack": 120, "element": "base:water", "burst": { "radius": 800, "share": 5000 } }
              }
            ]
            """);
    }
}
