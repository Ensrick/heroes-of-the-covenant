using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>The dead stay where they fell, whole and to be recognized, for as long as the battlefield can be seen.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>The battle whose dead the test watches, and what showed each of them when they had reached the ground.</summary>
    private BattleView? _watched;
    private readonly Dictionary<int, Appearance> _fallen = [];

    /// <summary>
    /// Where each of them is by the rules, and since which tick. Something large throws whoever it kills, also those who lay on the
    /// ground before. Such a flight becomes half as fast with every tick, so none is left after this many.
    /// </summary>
    private readonly Dictionary<int, (BattlePoint Place, int Since)> _resting = [];
    private const int Rest = 15;

    /// <summary>How many dead bodies it has looked at, and the first of them with which something was wrong.</summary>
    private int _bodies;
    private string? _lost;

    /// <summary>While the test finds out how long a picture takes, it only looks at the clock.</summary>
    private bool _isMeasuring;

    /// <summary>
    /// Looks at everybody who is dead in every picture of every battle that the test plays, whatever it does there meanwhile.
    /// An exception would only stand in the log here, so <see cref="CheckTheDead"/> has to ask for what it has found.
    /// </summary>
    private void WatchTheDead()
    {
        if (main.CurrentBattle is not { } view || _isMeasuring)
        {
            return;
        }

        if (_watched != view)
        {
            _watched = view;
            _fallen.Clear();
            _resting.Clear();
        }

        foreach (BattleActor actor in view.Dead)
        {
            if (WrongWith(view, actor) is { } wrong)
            {
                _lost ??= $"{actor.Squad.Unit.Name} {actor.Figure.Id} on tick {view.Battle.Tick}: {wrong}";
            }
        }
    }

    /// <summary>What a player could take for a body that has disappeared, or null if everything is as it should be.</summary>
    private string? WrongWith(BattleView view, BattleActor actor)
    {
        int body = actor.Figure.Id;
        if (view.AppearanceOf(actor.Figure) is not { } seen)
        {
            return view.FreeArea().HasPoint(view.ToScreen(actor.Figure.Position)) ? "nothing shows them" : null;
        }

        if (seen.Light < 0.7f)
        {
            return $"they are only {seen.Light:F2} as bright as their picture";
        }

        if (!actor.LiesDead)
        {
            return _fallen.ContainsKey(body) ? "they have got up again" : null;
        }

        BattlePoint place = actor.Figure.Position;
        if (!_resting.TryGetValue(body, out (BattlePoint Place, int Since) rest) || (rest.Place != place && !_fallen.ContainsKey(body)))
        {
            rest = _resting[body] = (place, view.Battle.Tick);
        }

        // Whoever was struck down before may still be on the last bit of their way when they die.
        if (view.PlaceOf(actor.Figure).Real != view.Turn.TileOf(place))
        {
            return null;
        }

        if (_fallen.TryGetValue(body, out Appearance before) && before.At.DistanceTo(seen.At) > 0.5f)
        {
            return $"they lay at {before.At} and now at {seen.At}";
        }

        if (view.Battle.IsOver || view.Battle.Tick - rest.Since >= Rest)
        {
            _bodies += _fallen.ContainsKey(body) ? 0 : 1;
            _fallen[body] = seen;
        }

        if (actor.Sprite is not { } sprite)
        {
            return null;
        }

        // Right after the battle has begun, their picture may not be there yet. Once it is, nothing else ever takes its place.
        SpriteMotion death = sprite.Sprites.Motions.First(motion => motion.Action == SpriteAction.Die);
        return LiesIn(seen) ? null
            : LiesIn(before) ? "something else shows them than before"
            : view.HasBodies ? "their picture is there, and something else shows them"
            : null;

        bool LiesIn(Appearance shown) => shown.Picture is { } picture && death.Views.Contains(picture.Sheet) && picture.Frame >= SpritePlayer.LandingOf(death);
    }

    private void CheckTheDead()
    {
        Check(_lost is null, $"the dead stay where they fell and can be seen, but not {_lost}");
        GD.Print($"Watched {_bodies} bodies.");
    }

    /// <summary>
    /// A battle in which there is hardly any memory for sheets, so that each of them has to go as soon as nobody needs it. Whoever
    /// looks away from the dead for a while and comes back still finds them in the very first picture. The sheets of all blows are
    /// broken there. The start of the game does not find that in every case, and the battle has to go on without them.
    /// </summary>
    /// <param name="folder">Content with pictures of units in it.</param>
    private async Task LookBackAtTheDead(string folder)
    {
        string own = GameSession.ContentFolder;
        GameSession.ContentFolder = folder;
        BattleView.RoomForSheets = 0;
        GameContent content = GameSession.LoadContent();
        CheckTheCuts(content);
        SpriteSheet[] blows = [.. content.Sprites.Values.SelectMany(sprites => sprites.Motions).Where(motion => motion.Action == SpriteAction.Attack).SelectMany(motion => motion.Views).DistinctBy(sheet => sheet.File)];
        byte[][] whole = [.. blows.Select(sheet => File.ReadAllBytes(sheet.File))];
        Break(blows);
        await WalkIntoBattle("look-back-world");
        GameSession.ContentFolder = own;
        await Choose("Fight");
        BattleView.RoomForSheets = SpriteStore.UsualRoom;
        BattleView view = main.CurrentBattle!;
        await Choose("Automatic");
        bool isAnybodyStriking = false;
        await RunUntil(view, () =>
        {
            isAnybodyStriking |= view.SpritePlayers.Any(player => player.Motion.Action == SpriteAction.Attack);
            return view.Battle.IsOver || Bodies().Length >= 3;
        });
        Check(!view.Battle.IsOver, "somebody falls before the battle is over");
        Check(isAnybodyStriking && !Array.Exists(blows, view.HasSheet), "a battle goes on without the sheets that are broken");
        BattleActor[] bodies = Bodies();
        Appearance?[] before = Seen();
        Check(Array.TrueForAll(before, seen => seen?.Picture is not null), "the dead lie there in the pictures of the pack");
        await Photograph("the-dead");

        // As far to the left as the field goes, and so close that nobody of them is in sight.
        Vector2 corner = view.FreeArea().Position + new Vector2(20, 60);
        view.MoveCamera(new Vector2(-100_000, 0));
        for (int turn = 0; turn < 12; turn++)
        {
            await Click(corner, MouseButton.WheelUp);
            view.MoveCamera(new Vector2(-100_000, 0));
        }

        await NextFrames();
        Check(Array.TrueForAll(Seen(), seen => seen is null), "nobody of them is in sight");
        await WaitUntil(() => !Array.Exists(before, seen => view.HasSheet(seen!.Value.Picture!.Value.Sheet)));
        await Press(Key.Home);
        Check(Seen().SequenceEqual(before), $"the dead still lie there when the view comes back, and not {string.Join(", ", Seen())}");
        await Photograph("the-dead-again");
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
        CheckTheDead();
        foreach ((SpriteSheet sheet, byte[] file) in blows.Zip(whole))
        {
            File.WriteAllBytes(sheet.File, file);
        }

        // Those who have come to rest, and not whoever still falls.
        BattleActor[] Bodies() => [.. view.Dead.Where(actor => actor is { LiesDead: true, Sprite: { } sprite } && view.AppearanceOf(actor.Figure)?.Picture?.Frame == sprite.Motion.Frames - 1)];

        Appearance?[] Seen() => [.. bodies.Select(body => view.AppearanceOf(body.Figure))];
    }

    /// <summary>Says in each file that it is wider than it is. A pressed one keeps its length, so that only whoever opens it can see that.</summary>
    private static void Break(SpriteSheet[] sheets)
    {
        // Both kinds of files have their width here.
        const int Width = 17;
        foreach (SpriteSheet sheet in sheets)
        {
            byte[] file = File.ReadAllBytes(sheet.File);
            file[Width] ^= 1;
            File.WriteAllBytes(sheet.File, file);
            Check(SpriteStore.Read(sheet) is null, $"{Path.GetFileName(sheet.File)} cannot be shown any more");
        }
    }

    /// <summary>A single frame out of a sheet is the same picture as in the sheet, whether that is pressed or not.</summary>
    private static void CheckTheCuts(GameContent content)
    {
        foreach (SpriteMotion death in content.Sprites.Values.SelectMany(sprites => sprites.Motions).Where(motion => motion.Action == SpriteAction.Die).DistinctBy(motion => motion.Views[0].File))
        {
            foreach (SpriteSheet sheet in death.Views)
            {
                using Image whole = SpriteStore.Read(sheet)!;
                Rect2I place = SheetPress.PlaceOf(sheet, death.Frames - 1);
                using Image cut = SheetPress.Cut(whole, place)!;
                Check(!whole.IsCompressed() || whole.Decompress() == Error.Ok, $"{sheet.File} can be unpacked");
                whole.Convert(Image.Format.Rgba8);
                bool isSame = cut.GetSize() == place.Size && cut.HasMipmaps()
                    && Enumerable.Range(0, place.Size.X * place.Size.Y / 7).Select(step => new Vector2I(step * 7 % place.Size.X, step * 7 / place.Size.X)).All(pixel => cut.GetPixelv(pixel) == whole.GetPixelv(place.Position + pixel));
                Check(isSame, $"the last frame of {Path.GetFileName(sheet.File)} is the same picture when it is cut out");
            }
        }
    }
}
