using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>How calmly everybody moves in battle.</content>
internal sealed partial class SmokeTest
{
    private sealed class Track
    {
        public List<Vector2> At { get; } = [];
        public List<float> Facing { get; } = [];
        public List<float> Pace { get; } = [];
        public List<bool> Free { get; } = [];
    }

    private async Task MeasureMotion()
    {
        string[] kinds = ["base:light-infantry", "base:heavy-infantry", "base:archer", "base:light-cavalry", "base:heavy-cavalry", "base:skirmisher", "base:mounted-archer", "base:armoured-archer", "base:ranger"];
        UnitDef[] all = [.. GameSession.LoadContent().Units.Values.Where(unit => unit.Conventional).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
        GD.Print("MOTION units " + string.Join(" ", all.Select(unit => unit.Id)) + kinds.Length);
        foreach ((string name, string[] ours, string[] theirs) in ((string, string[], string[])[])[
            ("few", [.. all.Take(3).Select(unit => unit.Id)], [.. all.Take(3).Select(unit => unit.Id)]),
            ("many", [.. all.Select(unit => unit.Id)], [.. all.Select(unit => unit.Id)]),
            ("infantry", [.. Enumerable.Repeat(all.First(unit => unit.Role == UnitRole.Infantry).Id, 8)], [.. Enumerable.Repeat(all.First(unit => unit.Role == UnitRole.Infantry).Id, 8)])])
        {
            await Measure(name, ours, theirs);
        }
    }

    private async Task Measure(string name, string[] ours, string[] theirs)
    {
        const float Dt = 1 / 60f;
        GameSession session = await WalkIntoBattle("motion-world");
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(session.Truth.State.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            army.AddRange(ours.Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1)));
            guards.Clear();
            guards.AddRange(theirs.Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1)));
        });
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        double speed = Settings.BattleSpeed;
        view.SetProcess(false);
        Settings.BattleSpeed = 1;
        await Choose("Automatic");
        if (view.IsPaused)
        {
            await Press(Key.Space);
        }

        GD.Print($"MOTION {name} paused {view.IsPaused} automatic {view.IsAutomatic}");
        BattleActor[] actors = [.. view.Actors];
        Track[] tracks = [.. actors.Select(_ => new Track())];
        int frames = 0;
        for (; frames < 60 * 90 && !view.Battle.IsOver; frames++)
        {
            view._Process(Dt);
            for (int id = 0; id < actors.Length; id++)
            {
                BattleActor actor = actors[id];
                if (actor.IsDead || !actor.IsShown)
                {
                    continue;
                }

                tracks[id].At.Add(actor.At);
                tracks[id].Facing.Add(actor.Pose.Facing);
                tracks[id].Pace.Add(actor.Pose.Pace);
                tracks[id].Free.Add(!actor.Figure.IsInterrupted);
            }
        }

        GD.Print($"MOTION {name}: {frames / 60f:0.0} s, {actors.Length} figures, {actors.Count(actor => !actor.IsDead)} left, outcome {view.Battle.Outcome}");
        foreach (IGrouping<string, int> group in Enumerable.Range(0, actors.Length).GroupBy(id => actors[id].Squad.Unit.Id).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            (double seconds, int twitches, int stops, int jumps, double slides, int backs, double walks) = (0, 0, 0, 0, 0, 0, 0);
            float worstJump = 0;
            foreach (int id in group)
            {
                Track track = tracks[id];
                int count = track.At.Count;
                seconds += count * Dt;

                // A twitch: it turns by more than 50 degrees and back again within 0.8 seconds.
                for (int frame = 24; frame + 24 < count; frame++)
                {
                    float before = Mathf.AngleDifference(track.Facing[frame - 24], track.Facing[frame]);
                    float after = Mathf.AngleDifference(track.Facing[frame], track.Facing[frame + 24]);
                    if (Math.Abs(before) > 0.87f && Math.Abs(after) > 0.87f && Math.Sign(before) != Math.Sign(after))
                    {
                        twitches++;
                        frame += 48;
                    }
                }

                // Stop and go: the legs begin, stop and begin again within a second.
                int begun = -1000;
                bool goes = false;
                for (int frame = 0; frame < count; frame++)
                {
                    bool now = track.Pace[frame] > (goes ? 0.15f : 0.35f);
                    if (now && !goes)
                    {
                        if (frame - begun < 60)
                        {
                            stops++;
                        }

                        begun = frame;
                    }

                    goes = now;
                    walks += now ? Dt : 0;
                }

                for (int frame = 1; frame < count; frame++)
                {
                    float step = track.At[frame].DistanceTo(track.At[frame - 1]);
                    worstJump = Math.Max(worstJump, step);
                    jumps += step > 0.25f ? 1 : 0;
                }

                // Slides: it covers ground for half a second while its legs stand still.
                for (int frame = 0; frame + 30 < count; frame += 30)
                {
                    bool stands = Enumerable.Range(frame, 30).All(at => track.Pace[at] < 0.12f && track.Free[at]);
                    slides += stands && track.At[frame].DistanceTo(track.At[frame + 30]) > 0.25f ? 0.5 : 0;
                }

                // Back and forth: the way of a third of a second leads against that of the one before.
                for (int frame = 20; frame + 20 < count; frame += 20)
                {
                    Vector2 one = track.At[frame] - track.At[frame - 20];
                    Vector2 two = track.At[frame + 20] - track.At[frame];
                    backs += one.Length() > 0.15f && two.Length() > 0.15f && one.Dot(two) < 0 ? 1 : 0;
                }
            }

            GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"MOTION {name} {group.Key,-24} {seconds,6:0} s  per minute: twitches {60 * twitches / seconds,5:0.0}  stop-and-go {60 * stops / seconds,5:0.0}  back-and-forth {60 * backs / seconds,5:0.0}  slides {60 * slides / seconds,5:0.0} s  walks {60 * walks / seconds,5:0.0} s  jumps {jumps} (longest step {worstJump:0.00})"));
        }

        Settings.BattleSpeed = speed;
        view.SetProcess(true);
    }
}
