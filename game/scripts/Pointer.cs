using Godot;

namespace Covenant.Game;

/// <summary>What the mouse pointer looks like over the land, where no button or panel decides that.</summary>
internal static class Pointer
{
    private static Input.CursorShape _shape = Input.CursorShape.Arrow;

    public static Input.CursorShape Shape
    {
        get => _shape;
        set
        {
            if (_shape == value)
            {
                return;
            }

            _shape = value;

            // The engine tells everybody again where the mouse of the computer is, and the one of the test is somewhere else.
            if (!Settings.IsTest)
            {
                Input.SetDefaultCursorShape(value);
            }
        }
    }
}
