using Covenant.Core.Campaigns;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Runs the real interface without a player: <c>godot --headless --path game -- --smoke-test</c>.
/// It walks to the nearest site, fights there on screen, saves and loads. The exit code says if it worked.
/// With <c>--screenshots=folder</c>, and without <c>--headless</c>, it also saves pictures on the way.
/// </summary>
internal static class SmokeTest
{
    private const double TimeLimitSeconds = 60;

    public static async void Run(Main main)
    {
        // An exception in an async void method would end the program without a useful exit code.
#pragma warning disable CA1031
        try
        {
            await Play(main);
            GD.Print("SMOKE TEST PASSED");
            main.GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr($"SMOKE TEST FAILED: {error}");
            main.GetTree().Quit(1);
        }
#pragma warning restore CA1031
    }

    private static async Task Play(Main main)
    {
        const string Option = "--screenshots=";
        if (DisplayServer.GetName() == "headless")
        {
            // Without a window the screen is tiny. Use the size of a small laptop to check the layout.
            main.GetTree().Root.Size = new Vector2I(1366, 768);
        }

        string? pictures = Array.Find(OS.GetCmdlineUserArgs(), argument => argument.StartsWith(Option, StringComparison.Ordinal))?[Option.Length..];
        GameSession session = GameSession.StartNew("first-steps", "base:order", seed: 1);
        main.StartSession(session);
        Campaign campaign = session.Campaign;
        Army army = campaign.State.Armies[0];
        Site target = campaign.State.Sites.MinBy(site => campaign.PlanTravel(army, site.Position)!.Path.TotalCost)!;
        main.ClickTile(target.Position);
        await Photograph(main, pictures, "world");
        main.StartSession(session);
        while (campaign.State.Pending is null)
        {
            main.ClickTile(target.Position);
            main.ClickTile(target.Position);
            if (campaign.State.Pending is null)
            {
                main.EndTurn();
                await WaitUntil(main, () => session.IsHumanTurn && !main.IsShowingComputerTurn);
            }
        }

        await Photograph(main, pictures, "offer");
        main.Choose("Fight");
        Check(!main.IsDialogOpen, "choosing to fight closes the dialog");
        BattleView view = main.CurrentBattle!;
        view.IsAutomatic = true;
        view.SetPaused(false);
        await WaitUntil(main, () => view.Battle.IsOver || view.Battle.Tick > 8 * Covenant.Core.Battles.Battle.TicksPerSecond);
        await Photograph(main, pictures, "battle");
        await WaitUntil(main, () => main.CurrentBattle is null);
        await Photograph(main, pictures, "result");
        main.Choose("Continue");
        Check(campaign.State.Pending is null, "the battle was written back");
        Check(campaign.State.BattleCount >= 1, "a battle was counted");

        ulong before = campaign.State.Hash();
        string save = ProjectSettings.GlobalizePath("user://saves/smoke-test.save.json");
        session.Save(save);
        Check(GameSession.Load(save).Campaign.State.Hash() == before, "a loaded game equals the saved one");

        main.NewGame();
        await Photograph(main, pictures, "new-game");
        main.Choose("Chaos, random world");
        await Photograph(main, pictures, "random-world");
    }

    /// <summary>Checks that everything fits the screen, and takes a picture if there is a folder for it.</summary>
    private static async Task Photograph(Main main, string? folder, string name)
    {
        // The first frames after a change may still show the old layout.
        for (int frame = 0; frame < 3; frame++)
        {
            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        Rect2 screen = main.GetViewport().GetVisibleRect();
        foreach (Control panel in main.Panels)
        {
            Check(panel.Size.Y > 10 && screen.Encloses(panel.GetGlobalRect()), $"{name}: the panel at {panel.GetGlobalRect()} fits the screen {screen}");
        }

        if (folder is null)
        {
            return;
        }

        await main.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Error error = main.GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png"));
        Check(error == Error.Ok, $"picture '{name}' could be saved");
    }

    private static async Task WaitUntil(Main main, Func<bool> isDone)
    {
        ulong start = Time.GetTicksMsec();
        while (!isDone())
        {
            Check(Time.GetTicksMsec() - start < TimeLimitSeconds * 1000, "the game kept going");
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
