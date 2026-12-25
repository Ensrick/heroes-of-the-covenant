using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// Gives the engine many things while another thread collects garbage all the time. If one of them gets lost on the way (see
    /// <see cref="HandOver"/>), the engine logs errors, and CI fails on those. Only an exported game can show it, because code for
    /// debugging lets go of nothing before a method ends.
    /// </summary>
    private async Task GiveUnderPressure()
    {
        // What runs often is compiled anew in the background, twice, and only then does it let go of things early.
        for (int round = 0; round < 4; round++)
        {
            GiveThings(1000);
            await main.ToSignal(main.GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
        }

        using CancellationTokenSource isDone = new();
        Task pressure = Task.Run(() =>
        {
            while (!isDone.IsCancellationRequested)
            {
                GC.Collect(0);

                // Without a pause nobody else gets much further on Linux.
                Thread.SpinWait(1000);
            }
        });
        GiveThings(20000);
        await isDone.CancelAsync();
        await pressure;
    }

    private static void GiveThings(int count)
    {
        Button button = new();
        Theme theme = new();
        for (int number = 0; number < count; number++)
        {
            button.SetBox($"{number}", new StyleBoxFlat());
            theme.SetBox($"{number}", nameof(Button), new StyleBoxFlat());
            if (number % 10 == 0)
            {
                Button child = new();
                child.SetIcon(Image.CreateEmpty(1, 1, useMipmaps: false, Image.Format.Rgba8));
                button.AddChild(child);
            }
        }

        // What it has lost it notices at the latest when it lets go of it, but not before the finalizers have run.
        GC.WaitForPendingFinalizers();
        button.Free();
        theme.Dispose();
    }
}
