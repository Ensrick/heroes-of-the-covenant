using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// Makes rows, cards, buttons and frames while another thread collects garbage all the time. If the engine loses one of them on
    /// the way, it logs errors, and CI fails on those. Only an exported game can show it, because code for debugging lets go of nothing
    /// before a method ends.
    /// </summary>
    private async Task MakeControlsUnderPressure()
    {
        Control hidden = new() { Visible = false };
        main.GetTree().Root.AddChild(hidden);
        TurnList list = new() { FreeArea = () => new Rect2(Vector2.Zero, SmallScreen) };
        hidden.AddChild(list);
        using CancellationTokenSource isDone = new();
        Task pressure = Task.Run(() =>
        {
            while (!isDone.IsCancellationRequested)
            {
                GC.Collect(0);
            }
        });
        try
        {
            for (int round = 0; round < 100; round++)
            {
                string name = $"Round {round}";
                list.Show([.. Enumerable.Range(0, 5).Select(row => new TurnRow(TurnRowKind.Goal, $"{name}, row {row}", string.Empty, Pressed: null))]);
                hidden.AddChild(new SquadCard(isChoice: true, isLarge: false));
                hidden.AddChild(Widgets.LowButton(name, () => { }));
                hidden.AddChild(Widgets.Panel());
            }
        }
        finally
        {
            await isDone.CancelAsync();
            await pressure;
        }

        // It also logs an error when it lets go of something that it has lost.
        hidden.QueueFree();
        await NextFrames();
    }
}
