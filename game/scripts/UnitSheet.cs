using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Units side by side, all at the same scale and each with its name, for a picture of the smoke test. So people can judge at a
/// glance who looks too much like somebody else.
/// </summary>
internal sealed partial class UnitSheet : Control
{
    private const int Columns = 9;
    private const int NameHeight = 28;
    private const int NameSize = 16;

    /// <summary>Points of the screen for one of the view. Even a giant still fits.</summary>
    private const float Large = 0.9f;

    private static readonly Color Grass = new("66733f");

    /// <summary>Of a side that nobody in the open set has, so that everything that is dyed can be told from what is not.</summary>
    private static readonly Color Side = new("2f55c8");

    private readonly PortraitPainter _painter = new();
    private readonly UnitDef[] _units;

    public UnitSheet(IEnumerable<UnitDef> units)
    {
        _units = [.. units];
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Grass);
        Vector2 cell = Size / new Vector2(Columns, Mathf.CeilToInt((float)_units.Length / Columns));
        for (int number = 0; number < _units.Length; number++)
        {
            UnitDef unit = _units[number];
            Vector2 corner = cell * new Vector2(number % Columns, number / Columns);
            _painter.Paint(new Person(unit.Look ?? LookDef.Of(unit.Role), Side), new Rect2(corner, cell - new Vector2(0, NameHeight)), Large);
            _painter.DrawOn(this);
            DrawString(GetThemeDefaultFont(), corner + new Vector2(0, cell.Y - 10), $"{unit.Name} ({unit.Figures})", HorizontalAlignment.Center, cell.X, NameSize);
        }
    }
}
