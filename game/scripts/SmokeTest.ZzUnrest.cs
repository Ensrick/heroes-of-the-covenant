using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Never committed: how often words come, go and jump, in the same way on two branches.</summary>
internal sealed partial class SmokeTest
{
    private async Task MeasureTheUnrest()
    {
        await Unrest("12", 12);
        await Unrest("30", 30);
        await WithTheLargestText(() => Unrest("large 12", 12));
    }

    private async Task Unrest(string where, int squads)
    {
        await AttackAnArmy(new GridPoint(1, -1), squads);
        GameSession session = main.Session!;
        Army ours = session.HumanArmies.Single();
        Army theirs = RivalOf(session);
        Arrange(session, () =>
        {
            foreach (List<Squad> army in (List<Squad>[])[ours.Squads, theirs.Squads])
            {
                for (int number = 1; number < army.Count; number++)
                {
                    string unit = (number % 6) switch { 0 => "base:captain", 1 => "base:light-cavalry", 2 => "base:archer", _ => "base:heavy-infantry" };
                    army[number] = Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 5);
                }
            }
        });
        double speed = Settings.BattleSpeed;
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Settings.BattleSpeed = 1;
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Squads.Count(squad => squad.Figures.Any(figure => figure.IsAlive && figure.Victim >= 0)) > squads / 2);
        foreach (BattleSquad squad in view.Battle.Squads.Where(squad => squad.IsActive))
        {
            for (int number = 0; number < squad.Abilities.Count; number++)
            {
                if (view.Battle.HurdleFor(squad, number) == AbilityHurdle.None)
                {
                    view.Battle.Give(new AbilityCall(squad.Side, squad.Index, number));
                }
            }
        }

        List<Rect2> before = [];
        int pictures = 0, words = 0, comes = 0, goes = 0, covered = 0;
        await Press(Key.Space);
        ulong start = Time.GetTicksUsec(), last = start;
        while (!view.Battle.IsOver && last - start < 12_000_000)
        {
            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
            last = Time.GetTicksUsec();
            pictures++;
            if (view.IsPaused)
            {
                await Press(Key.Space);
            }

            List<Rect2> now = [.. view.Written];
            words += now.Count;
            covered += now.Index().Count(one => now.Where((_, other) => other != one.Index).Any(other => other.Intersects(one.Item)));
            comes += now.Count(room => !before.Exists(other => IsNear(room, other)));
            goes += before.Count(room => !now.Exists(other => IsNear(room, other)));
            before = now;
        }

        double seconds = (last - start) / 1_000_000.0;
        GD.Print($"BREAK unrest {where}: {pictures} pictures in {seconds:F1} s, {words / (double)pictures:F1} words in each, {covered / (double)pictures:F1} of them on others, {comes / seconds:F1} come or jump in a second, {goes / seconds:F1} go or jump");
        Settings.BattleSpeed = Settings.FastestSpeed;
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
        Settings.BattleSpeed = speed;

        static bool IsNear(Rect2 one, Rect2 other) => (one.Size - other.Size).Length() < 0.5f && (one.Position - other.Position).Length() < 14;
    }
}
