using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What becomes of a mount whose rider has died.</summary>
internal sealed partial class SmokeTest
{
    private const string Riders = "base:light-cavalry";

    /// <summary>Riders fall to people on foot, to arrows, to a charge and to a giant. Only the giant leaves no mount alive.</summary>
    private async Task LetMountsGo()
    {
        await FollowAMount(await RideAgainst("on-foot", "base:light-infantry", 8));
        foreach ((string picture, string foes) in ((string, string)[])[("arrows", "base:archer"), ("charge", "base:heavy-cavalry")])
        {
            BattleView view = await RideAgainst(picture, foes, 8);
            await RunUntil(view, () => view.Battle.IsOver || view.Mounts.Count(mount => mount.Age > 1) >= 3);
            Check(view.Mounts.Count > 0, $"mounts go off alone after a fight against {foes}");
            await Photograph($"loose-mounts-{picture}");
        }

        BattleView crushed = await RideAgainst("giant", "base:giant", 2);
        bool hasOne = false;
        await RunUntil(crushed, () => (hasOne |= crushed.Mounts.Count > 0) || crushed.Battle.IsOver || crushed.Dead.Count(actor => actor.LiesDead) >= 6);
        Check(!hasOne && crushed.Dead.Any(), $"no mount outlives a rider whom a giant has killed, and {crushed.Dead.Count()} have died");
        await Photograph("mounts-under-a-giant");
    }

    /// <summary>A pack can have pictures of a mount without its rider. Then the two part in pictures as they do in what the game draws.</summary>
    /// <param name="folder">Content with such pictures in it.</param>
    private async Task LetPaintedMountsGo(string folder)
    {
        string own = GameSession.ContentFolder;
        GameSession.ContentFolder = folder;
        BattleView view = await RideAgainst("painted", "base:light-infantry", 8);
        GameSession.ContentFolder = own;
        await WaitUntil(() => view.HasSprites);
        HashSet<LooseMount> seen = [];
        await RunUntil(view, () => view.Battle.IsOver || Look().Count(mount => mount.Age > 1) >= 3);
        await Photograph("loose-mounts-painted");
        Check(seen.Count > 0 && seen.All(mount => mount.Sprite is { Sprites.Unit: TestSheets.Pony, Shown: not null }), "a mount goes on in the pictures of a pack");
        BattleActor[] fallen = [.. view.Dead.Where(actor => seen.Any(mount => mount.Figure == actor.Figure.Id))];
        Check(Array.TrueForAll(fallen, actor => actor.Sprite?.Sprites.Unit == TestSheets.Fallen), "its rider lies there in those of somebody on foot");
        await RunUntil(view, () => view.Battle.IsOver || Look().Count < seen.Count);
        await Photograph("loose-mounts-painted-later");
        await RunUntil(view, () => view.Battle.IsOver);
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

    /// <summary>Eight squads of riders against so many others, who fight by themselves.</summary>
    private async Task<BattleView> RideAgainst(string picture, string foes, int squads)
    {
        GameSession session = await WalkIntoBattle($"loose-mounts-{picture}-world");
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(session.Truth.State.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            army.AddRange(Many(Riders, 8));
            guards.Clear();
            guards.AddRange(Many(foes, squads));
        });
        await Choose("Fight");
        await Choose("Automatic");
        return main.CurrentBattle!;

        IEnumerable<Squad> Many(string unit, int count) => Enumerable.Range(0, count).Select(_ => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1));
    }

    /// <summary>It walks to the edge and is gone there. Nobody can click on it, and it waits as long as the battle does.</summary>
    private async Task FollowAMount(BattleView view)
    {
        HashSet<LooseMount> seen = [];
        await RunUntil(view, () => view.Battle.IsOver || Look().Count(mount => mount.Age > 1) >= 3);
        Check(!view.Battle.IsOver, "mounts go off alone while the others still fight");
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
