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

        await KeepTheMouse();
    }

    /// <summary>The mouse stays inside while an edge moves the view, in a window and on a full screen, and is free everywhere else.</summary>
    private async Task KeepTheMouse()
    {
        // Smaller than any screen, so that it is plain whether the mouse may leave it.
        Check(SetWindowPos(Handle, 0, 60, 60, 900, 600, flags: 0x0014), "the window can be small");
        await Settle();
        Check(IsMouseFree(), $"the tests leave the mouse alone, and it can go to all of {Kept()}, not only to {Inside()}");
        Settings.KeepsMouse = true;
        main.StartSession(NewGame("Order"));
        main.GetWindow().GrabFocus();
        await WaitUntil(() => main.GetWindow().HasFocus() && !main.Dialog.Visible, "the player is in the game");
        await PutMouse(DisplayServer.WindowGetPosition() + new Vector2I(50, -10));
        await Settle();
        Check(IsMouseFree(), $"the mouse can move the window by its title, not only go to {Kept()}");
        await BeCaught("in a window");

        Rect2I area = Outside();
        Check(SetWindowPos(Handle, 0, area.Position.X + 40, area.Position.Y + 30, area.Size.X, area.Size.Y, flags: 0x0014), "the window can move");
        await WaitUntil(IsMouseKept, "the mouse stays in a window that has moved");

        // Any program may do that, and Windows does it now and then.
        Check(ClipCursor(0), "the computer forgets the hold");
        await PutMouse(DisplayServer.WindowGetPosition() - new Vector2I(20, 20));
        await Settle();
        await BeCaught("after it got out");

        await Press(Key.Escape);
        await WaitUntil(() => main.Dialog.Visible && IsMouseFree(), "a menu sets the mouse free");
        await Press(Key.Escape);
        await BeCaught("after the menu");
        await Press(Key.F11);
        await Settle();
        await BeCaught("on a full screen");
        await Press(Key.F11);
        await Settle();
        Settings.KeepsMouse = false;
        await WaitUntil(IsMouseFree, "the option turns it off");
    }

    /// <summary>The mouse comes into the game and does not get out any more.</summary>
    private async Task BeCaught(string when)
    {
        await PutMouse(DisplayServer.WindowGetPosition() + (DisplayServer.WindowGetSize() / 2));
        await WaitUntil(IsMouseKept, $"the mouse stays inside {when}");
        await PutMouse(DisplayServer.WindowGetPosition() + new Vector2I(-200, 100));
        Check(GetCursorPos(out Spot at) && Inside().HasPoint(at.Place), $"nothing gets the mouse out {when}, not even to {at.Place}");
    }

    private async Task PutMouse(Vector2I at)
    {
        Check(SetCursorPos(at.X, at.Y), $"the mouse goes to {at}");
        await NextFrames();
    }

    /// <summary>What the game draws on, without the frame.</summary>
    private static Rect2I Inside() => new(DisplayServer.WindowGetPosition(), DisplayServer.WindowGetSize());

    /// <summary>The engine may leave out the pixels by which its full screen is larger than the screen.</summary>
    private static bool IsMouseKept()
    {
        Rect2I kept = Kept();
        return Inside().Encloses(kept) && (Inside().Size - kept.Size).Length() < 4;
    }

    private static bool IsMouseFree() => !Inside().Encloses(Kept());

    private static Rect2I Kept()
    {
        Check(GetClipCursor(out Edges edges), "Windows says where the mouse can go");
        return edges.Area;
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

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Spot
    {
        private readonly int _x;
        private readonly int _y;

        public Vector2I Place => new(_x, _y);
    }

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool GetClipCursor(out Edges edges);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool ClipCursor(nint edges);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool GetCursorPos(out Spot at);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool SetCursorPos(int x, int y);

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
