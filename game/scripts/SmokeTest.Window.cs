using System.Runtime.InteropServices;
using Godot;

namespace Covenant.Game;

// What only a real window can show, so not even a virtual screen will do. It runs on Windows, without any pictures:
// HeroesOfTheCovenant.exe --rendering-driver dummy -- --window-test
internal sealed partial class SmokeTest
{
    /// <summary>The bit that says that a window has a frame with a title.</summary>
    private const long Caption = 0x00C00000;

    private static nint Handle => (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);

    /// <summary>Another program moves the window that fills the screen, as tiling window managers do.</summary>
    private async Task MoveTheWindow()
    {
        Check(DisplayServer.GetName() == "Windows", $"this test has a real window, not {DisplayServer.GetName()}");
        await BeAnOrdinaryWindow("at first");
        for (int round = 1; round <= 2; round++)
        {
            await Press(Key.F11);
            await Settle();
            Vector2I screen = DisplayServer.ScreenGetSize();

            // The engine makes it a little taller than the screen, so that Windows does not take it for a game that wants the screen alone.
            Check(Settings.IsFullScreen && Outside().Encloses(new Rect2I(Vector2I.Zero, screen)) && (Outside().Size - screen).Length() < 4,
                $"F11 fills the screen of {screen}, not {Outside()}");

            // Larger than before, like on a larger screen.
            Rect2I wanted = new(30, 20, screen.X + 300, screen.Y + 200);
            Check(SetWindowPos(Handle, 0, wanted.Position.X, wanted.Position.Y, wanted.Size.X, wanted.Size.Y, flags: 0x0014), "another program can move the window");
            await Settle();
            Rect2I now = Outside();
            Check(now.Size.X > screen.X && now.Size.Y > screen.Y, $"the window is larger than the screen of {screen} now, not {now}");
            Check(Cut() is not { } part || (part.Position == Vector2I.Zero && (now.Size - part.Size).Length() < 4), $"all of the window of {now} shows, not only {Cut()}");

            await Press(Key.F11);
            await Settle();
            Check(!Settings.IsFullScreen, "F11 goes back to the window");
            await BeAnOrdinaryWindow($"after round {round}");
        }
    }

    /// <summary>Windows draws the usual frame only around a window that nobody has cut.</summary>
    private async Task BeAnOrdinaryWindow(string when)
    {
        await Settle();
        Check((GetWindowLongPtr(Handle, index: -16) & Caption) == Caption, $"{when} the window has a frame");
        Check(Cut() is null, $"{when} nothing is cut off the window of {Outside()}, not {Cut()}");
    }

    /// <summary>The system tells the game about its window, and the game answers a little later.</summary>
    private async Task Settle()
    {
        for (int count = 0; count < 10; count++)
        {
            await NextFrames();
        }
    }

    private static Rect2I Outside()
    {
        Check(GetWindowRect(Handle, out Edges edges), "the window has a place on the screen");
        return edges.Area;
    }

    /// <summary>The part of the window that shows. Null if it is all of it.</summary>
    private static Rect2I? Cut() => GetWindowRgnBox(Handle, out Edges edges) == 0 ? null : edges.Area;

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Edges
    {
        private readonly int _left;
        private readonly int _top;
        private readonly int _right;
        private readonly int _bottom;

        public Rect2I Area => new(_left, _top, _right - _left, _bottom - _top);
    }

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool GetWindowRect(nint window, out Edges edges);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int GetWindowRgnBox(nint window, out Edges edges);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
