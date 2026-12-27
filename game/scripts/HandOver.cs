using Godot;

namespace Covenant.Game;

/// <summary>Gives the engine something new that nobody else keeps. BannedSymbols.txt forbids the direct calls.</summary>
/// <remarks>
/// An exported game lets go of an object as soon as it has passed it on. If garbage is collected in that moment, because of any other
/// thread, the object can be gone while the engine still takes it over. Then the engine reads memory that is no longer there, and the
/// game ends. Or it keeps a link to nothing, and logs "Handle is not initialized" the next time that it follows it, far away from the
/// cause (godotengine/godot#125198). The same goes for names that it does not know yet. So everything here stays until the engine has it.
/// Whatever a field or a using keeps is safe anyway.
/// </remarks>
internal static class HandOver
{
#pragma warning disable RS0030 // These are the calls that keep what they pass on.
    public static void SetBox(this Control control, string state, StyleBox box)
    {
        using StringName name = state;
        control.AddThemeStyleboxOverride(name, box);
        GC.KeepAlive(box);
    }

    public static void SetBox(this Theme theme, string state, string type, StyleBox box)
    {
        using StringName name = state;
        using StringName wearer = type;
        theme.SetStylebox(name, wearer, box);
        GC.KeepAlive(box);
    }

    public static void SetIcon(this Button button, Image picture)
    {
        ImageTexture icon = ImageTexture.CreateFromImage(picture);
        GC.KeepAlive(picture);
        button.Icon = icon;
        GC.KeepAlive(icon);
    }

    /// <summary>What the mouse or the keys of a player would send. The self-test needs it, and whoever passes a click on.</summary>
    /// <param name="inLocalCoords">Whether the place of the mouse is one in the picture of the game, and not one in the window.</param>
    public static void Push(this Viewport screen, InputEvent input, bool inLocalCoords = false)
    {
        screen.PushInput(input, inLocalCoords);
        GC.KeepAlive(input);
    }
#pragma warning restore RS0030
}
