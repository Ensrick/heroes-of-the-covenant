using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What becomes of a mount whose rider has died.</summary>
internal sealed partial class SmokeTest
{
    private const string Riders = "base:light-cavalry";

    /// <summary>So many mounts without riders at once make a picture that is worth a look.</summary>
    private const int EnoughMounts = 4;

    /// <summary>
    /// Riders fall to people on foot, to arrows, to a charge and to a giant. Only the giant leaves no mount alive. All of them come from
    /// the open set, because another pack can have pictures of them that show no mount alone, and then the two fall together.
    /// </summary>
    private async Task LetMountsGo()
    {
        string own = GameSession.ContentFolder;
        string folder = FolderWithBase();
        GameSession.ContentFolder = folder;
        await FollowAMount(await RideAgainst("on-foot", "base:heavy-infantry", 8));

        // Arrows kill one after the other, so there are never many mounts at once.
        foreach ((string picture, string foes, int squads, int enough) in ((string, string, int, int)[])[("arrows", "base:archer", 24, EnoughMounts / 2), ("charge", "base:heavy-cavalry", 8, EnoughMounts)])
        {
            BattleView view = await RideAgainst(picture, foes, squads);
            await RunUntil(view, () => view.Battle.IsOver || view.Mounts.Count(mount => mount.Age > 1) >= enough);
            Check(view.MountsAlive > 0, $"mounts go off alone in a fight against {foes}, but {RidersDown(view)} riders have died and left none");
            await Photograph($"loose-mounts-{picture}");
        }

        BattleView crushed = await RideAgainst("giant", "base:giant", 5);
        bool hasOne = false;
        await RunUntil(crushed, () => (hasOne |= crushed.Mounts.Count > 0) || crushed.Battle.IsOver || RidersDown(crushed) >= 8);
        Check(!hasOne && RidersDown(crushed) >= EnoughMounts, $"no mount outlives a rider whom a giant has killed, and {RidersDown(crushed)} have died");
        await Photograph("mounts-under-a-giant");
        GameSession.ContentFolder = own;
        Directory.Delete(folder, recursive: true);
    }

    /// <summary>A pack can have pictures of a mount without its rider. Then the two part in pictures as they do in what the game draws.</summary>
    /// <param name="folder">Content with such pictures in it.</param>
    private async Task LetPaintedMountsGo(string folder)
    {
        string own = GameSession.ContentFolder;
        GameSession.ContentFolder = folder;
        BattleView view = await RideAgainst("painted", "base:heavy-infantry", 10, TestSheets.Riders);
        GameSession.ContentFolder = own;
        await WaitUntil(() => view.HasSprites);
        HashSet<LooseMount> seen = [];
        await RunUntil(view, () => view.Battle.IsOver || Look().Count(mount => mount.Age > 1) >= EnoughMounts);
        await Photograph("loose-mounts-painted");
        Check(seen.Count > 0 && seen.All(mount => mount.Sprite is { Sprites.Unit: TestSheets.Pony, Shown: not null }), "a mount goes on in the pictures of a pack");
        BattleActor[] fallen = [.. view.Dead.Where(actor => seen.Any(mount => mount.Figure == actor.Figure.Id))];
        Check(Array.TrueForAll(fallen, actor => actor.Sprite?.Sprites.Unit == TestSheets.Fallen), "its rider lies there in those of somebody on foot");
        await RunUntil(view, () => view.Battle.IsOver || Look().Count < seen.Count);
        await Photograph("loose-mounts-painted-later");
        await RunUntil(view, () =>
        {
            Look();
            return view.Battle.IsOver;
        });
        GD.Print($"{view.MountsAlive} mounts outlived their riders, and pictures showed {seen.Count} of them.");
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
        CheckTheDead();

        IReadOnlyList<LooseMount> Look()
        {
            seen.UnionWith(view.Mounts);
            return view.Mounts;
        }
    }

    /// <summary>How many of the riders lie there by now.</summary>
    private static int RidersDown(BattleView view) => view.Dead.Count(actor => actor.Squad.Side == view.Side && actor.Squad.Unit.Role == UnitRole.Cavalry && actor.LiesDead);

    /// <summary>Eight squads of riders against so many others, who have fought before and win. Both fight by themselves.</summary>
    private async Task<BattleView> RideAgainst(string picture, string foes, int squads, string riders = Riders)
    {
        GameSession session = await WalkIntoBattle($"loose-mounts-{picture}-world");
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(session.Truth.State.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            army.AddRange(Many(riders, 8, level: 1));
            guards.Clear();
            guards.AddRange(Many(foes, squads, level: 4));
        });
        await Choose("Fight");
        await Choose("Automatic");
        return main.CurrentBattle!;

        IEnumerable<Squad> Many(string unit, int count, int level) => Enumerable.Range(0, count).Select(_ => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level));
    }

    /// <summary>
    /// Mounts find their way off the field from everywhere beside its rocks, and none of them treads on the spot there for long. A battle
    /// has too few of them to show that.
    /// </summary>
    private static void CheckTheWayOut(BattleView view)
    {
        const float Step = 0.1f;
        const int Longest = 40;
        Arena arena = view.Battle.Arena;
        Vector2[] rocks = [.. Enumerable.Range(0, arena.Width * arena.Height).Select(arena.CellAt).Where(cell => !arena.IsOpen(cell)).Select(cell => view.Turn.TileOf(BattlePoint.CentreOf(cell)))];
        Vector2[] places =
        [
            .. rocks.SelectMany(rock => Enumerable.Range(0, 8).Select(side => rock + Vector2.FromAngle(side * Mathf.Tau / 8)))
                .Where(place => new Rect2(Vector2.Zero, view.Turn.Size).HasPoint(place) && Array.TrueForAll(rocks, rock => rock.DistanceTo(place) > 0.95f)),
        ];
        BattleActor[] fallen = [.. view.Dead];
        LooseMounts mounts = new(view.Turn.Size, rocks);
        foreach ((int number, Vector2 place) in places.Index())
        {
            mounts.Add(fallen[number % fallen.Length], place);
        }

        // Whoever goes less than a tenth of their usual way in a second is held up.
        Dictionary<LooseMount, (Vector2 At, float Held)> before = mounts.All.ToDictionary(mount => mount, mount => (mount.At, 0f));
        HashSet<LooseMount> stuck = [];
        for (float passed = 0; passed < Longest; passed += Step)
        {
            mounts.Move(Step);
            foreach (LooseMount mount in mounts.All)
            {
                (Vector2 at, float held) = before[mount];
                held = mount.At.DistanceTo(at) < 0.015f ? held + Step : 0;
                before[mount] = (mount.At, held);
                if (held > 1)
                {
                    stuck.Add(mount);
                }
            }
        }

        Check(places.Length > 0 && mounts.All.Count == 0, $"every mount is off the field after {Longest} seconds, but {mounts.All.Count} of {places.Length} are not");
        Check(stuck.Count * 20 <= places.Length, $"mounts get past rocks, but {stuck.Count} of {places.Length} were held up by one for more than a second");
    }

    /// <summary>It walks to the edge and is gone there. Nobody can click on it, and it waits as long as the battle does.</summary>
    private async Task FollowAMount(BattleView view)
    {
        HashSet<LooseMount> seen = [];
        await RunUntil(view, () => view.Battle.IsOver || Look().Count(mount => mount.Age > 1) >= EnoughMounts);
        Check(!view.Battle.IsOver, $"mounts go off alone while the others still fight, but of {RidersDown(view)} dead riders only {seen.Count} left one");
        await Photograph("loose-mounts");

        LooseMount first = view.Mounts[0];
        BattleActor rider = view.Dead.Single(actor => actor.Figure.Id == first.Figure);
        Check(rider.Look.Mount is null && first.Look.Mount is not null, "the rider lies there without the mount");
        Vector2 before = first.At;
        await NextFrames();
        Check(first.At == before, "a mount stands still while the battle does");

        LooseMount? alone = null;
        await RunUntil(view, () => view.Battle.IsOver || (alone = Look().FirstOrDefault(IsAlone)) is not null);
        Check(alone is not null, "some mount gets away from everybody");
        await Click(main.Cards.Ours.Cards.First(card => card.Squad.IsActive).Box.GetCenter());
        Check(view.SelectedSquads.Count == 1, "somebody is selected before the click on a mount");
        await Click(SpotOf(alone!));
        Check(view.SelectedSquads.Count == 0, "a click on a mount without a rider selects nobody");

        await RunUntil(view, () => view.Battle.IsOver || Look().Count < seen.Count);
        await Photograph("loose-mounts-later");
        LooseMount[] gone = [.. seen.Except(view.Mounts)];
        Check(gone.Length > 0 || view.Battle.IsOver, "a mount leaves the field");
        Check(Array.TrueForAll(gone, mount => !new Rect2(Vector2.Zero, view.Turn.Size).HasPoint(mount.At)), "no mount disappears before it is over the edge");
        GD.Print($"{seen.Count} mounts went off alone, and {gone.Length} of them have left the field.");
        CheckTheWayOut(view);

        IReadOnlyList<LooseMount> Look()
        {
            seen.UnionWith(view.Mounts);
            return view.Mounts;
        }

        bool IsAlone(LooseMount mount)
        {
            Vector2 spot = SpotOf(mount);
            return view.FreeArea().Grow(-20).HasPoint(spot)
                && !view.Battle.Squads.Any(squad => view.BannerOf(squad)?.Cloth.Grow(4).HasPoint(spot) == true)
                && !view.Battle.Figures.Any(figure => figure.IsAlive && view.Turn.TileOf(figure.Position).DistanceTo(mount.At) < 2);
        }

        Vector2 SpotOf(LooseMount mount) => view.ToScreen(view.Turn.PointAt(mount.At)) - new Vector2(0, 6);
    }
}
