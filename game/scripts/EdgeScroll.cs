using Godot;

namespace Covenant.Game;

/// <summary>
/// Which way a view moves because the mouse rests at the edge of the screen. It is a child of that view, so it stops with it.
/// </summary>
public partial class EdgeScroll : Node
{
    /// <summary>How close to the edge counts. The mouse cannot get farther than the last pixel, so a hard push always works.</summary>
    private const float Margin = 6;

    /// <summary>Unknown until the mouse moves, and while a button is held, because then it draws or drags.</summary>
    private Vector2? _mouse;

    /// <summary>One long, or zero.</summary>
    public Vector2 Direction => _mouse is not { } at ? Vector2.Zero : DirectionAt(at, GetViewport().GetVisibleRect().Size);

    /// <summary>It hears of the mouse before the panels do, because they lie along the edges.</summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouse mouse)
        {
            _mouse = mouse.ButtonMask == 0 ? mouse.Position : null;
        }
    }

    public override void _Notification(int what)
    {
        if ((long)what is NotificationWMMouseExit or NotificationWMWindowFocusOut or NotificationDisabled)
        {
            _mouse = null;
        }
    }

    private static Vector2 DirectionAt(Vector2 at, Vector2 size) => new Vector2(Side(at.X, size.X), Side(at.Y, size.Y)).Normalized();

    private static float Side(float at, float length) => at < Margin ? -1 : at >= length - Margin ? 1 : 0;
}
