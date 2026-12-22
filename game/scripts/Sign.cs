using Godot;

namespace Covenant.Game;

internal enum SignShape
{
    Gold,
    Food,
    Drink,
    Armaments,
    Crystal,
    Fame,
    Followers,
    Guards,
    Strength,
    March,
    Noticed,

    /// <summary>A check mark.</summary>
    Done,

    /// <summary>A book.</summary>
    Spells,

    /// <summary>What spells cost.</summary>
    Mana,

    /// <summary>Levels that recruits begin with.</summary>
    Training,
}

/// <summary>A small picture of something that the game counts, drawn by the game itself.</summary>
internal sealed partial class Sign : Control
{
    /// <summary>All shapes below are drawn in a square of this size.</summary>
    private const float Side = 18;

    private static readonly Color Dark = new("14151a");
    private static readonly Color Gold = new("f2c94c");
    private readonly SignShape _shape;

    public Sign(SignShape shape)
    {
        _shape = shape;
        CustomMinimumSize = new Vector2(Side, Side);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        switch (_shape)
        {
            case SignShape.Gold:
                DrawCircle(new Vector2(11.5f, 6.5f), 5.5f, Dark, antialiased: true);
                DrawCircle(new Vector2(11.5f, 6.5f), 4.5f, new Color("c9922e"), antialiased: true);
                DrawCircle(new Vector2(7.5f, 10.5f), 6.7f, Dark, antialiased: true);
                DrawCircle(new Vector2(7.5f, 10.5f), 5.7f, Gold, antialiased: true);
                DrawCircle(new Vector2(7.5f, 10.5f), 3.6f, new Color("d9a22f"), antialiased: true);
                break;
            case SignShape.Food:
                // A loaf with three cuts.
                Shape(new Color("d59a4a"), new(1.6f, 11), new(3, 7), new(6.4f, 4.6f), new(11.6f, 4.6f), new(15, 7), new(16.4f, 11), new(15, 14.4f), new(3, 14.4f));
                foreach (float cut in (float[])[5.4f, 8.8f, 12.2f])
                {
                    DrawLine(new Vector2(cut + 1, 6), new Vector2(cut - 0.6f, 10), new Color("f3d79a"), 1.5f, antialiased: true);
                }

                break;
            case SignShape.Drink:
                // A barrel.
                Shape(new Color("a8713c"), new(5, 1.5f), new(13, 1.5f), new(15.5f, 6), new(15.5f, 12), new(13, 16.5f), new(5, 16.5f), new(2.5f, 12), new(2.5f, 6));
                DrawRect(new Rect2(3.6f, 4.4f, 10.8f, 1.8f), new Color("4a4e57"));
                DrawRect(new Rect2(3.6f, 11.8f, 10.8f, 1.8f), new Color("4a4e57"));
                DrawLine(new Vector2(7, 2), new Vector2(6.4f, 16), new Color("7d5229"), 0.9f, antialiased: true);
                DrawLine(new Vector2(11, 2), new Vector2(11.6f, 16), new Color("7d5229"), 0.9f, antialiased: true);
                break;
            case SignShape.Armaments:
                // A sword.
                Shape(new Color("dfe5ee"), new(14.2f, 1.4f), new(16.6f, 1.4f), new(16.6f, 3.8f), new(7.4f, 13), new(5, 10.6f));
                Shape(Gold, new(3.6f, 8.2f), new(5.2f, 6.8f), new(11.2f, 12.8f), new(9.8f, 14.4f));
                Shape(new Color("8a5a34"), new(5.4f, 11), new(7, 12.6f), new(3.4f, 16.4f), new(1.6f, 14.6f));
                break;
            case SignShape.Crystal:
                Shape(new Color("6fd3e8"), new(9, 0.8f), new(14.4f, 6), new(12.4f, 16.6f), new(5.6f, 16.6f), new(3.6f, 6));
                DrawColoredPolygon([new(9, 1.6f), new(9, 16.2f), new(6, 16.2f), new(4.2f, 6.2f)], new Color("b6f0fa"));
                DrawColoredPolygon([new(9, 7), new(14, 6.2f), new(12.2f, 16.2f), new(9, 16.2f)], new Color("3fa3c4"));
                break;
            case SignShape.Fame:
                Vector2[] star = [.. Enumerable.Range(0, 10).Select(corner =>
                    new Vector2(9, 9.6f) + (Vector2.FromAngle((corner * Mathf.Tau / 10) - (Mathf.Pi / 2)) * (corner % 2 == 0 ? 8.4f : 3.7f)))];
                Shape(Gold, star);
                break;
            case SignShape.Followers:
                Shape(new Color("9db2d1"), new(1.8f, 16.6f), new(3, 11.6f), new(6, 9.6f), new(12, 9.6f), new(15, 11.6f), new(16.2f, 16.6f));
                DrawCircle(new Vector2(9, 5.6f), 4.7f, Dark, antialiased: true);
                DrawCircle(new Vector2(9, 5.6f), 3.8f, new Color("e6b48c"), antialiased: true);
                break;
            case SignShape.Strength:
                // Two swords, one across the other.
                foreach (bool isMirrored in (bool[])[true, false])
                {
                    Vector2 At(float x, float y) => new(isMirrored ? Side - x : x, y);
                    Shape(new Color("dfe5ee"), At(14.6f, 1.2f), At(16.8f, 1.2f), At(16.8f, 3.4f), At(6.6f, 13.6f), At(4.4f, 11.4f));
                    Shape(Gold, At(2.8f, 9.8f), At(4.2f, 8.6f), At(9.4f, 13.8f), At(8.2f, 15.2f));
                }

                break;
            case SignShape.March:
                // A boot.
                Shape(new Color("a8713c"), new(4.4f, 1.6f), new(10.6f, 1.6f), new(10.6f, 8.8f), new(15.4f, 11), new(16.4f, 14.2f), new(4.4f, 14.2f));
                DrawRect(new Rect2(4, 14, 12.8f, 2.4f), new Color("4b3220"));
                DrawRect(new Rect2(4, 1.4f, 7, 2.4f), new Color("d3a468"));
                break;
            case SignShape.Noticed:
                // An eye.
                Shape(new Color("e8ecf2"), new(1, 9), new(5, 5), new(9, 3.8f), new(13, 5), new(17, 9), new(13, 13), new(9, 14.2f), new(5, 13));
                DrawCircle(new Vector2(9, 9), 3.8f, new Color("3f7fb5"), antialiased: true);
                DrawCircle(new Vector2(9, 9), 1.8f, Dark, antialiased: true);
                break;
            case SignShape.Done:
                Vector2[] mark = [new(3, 9.4f), new(7, 13.6f), new(15, 4.2f)];
                DrawPolyline(mark, Dark, 5, antialiased: true);
                DrawPolyline(mark, new Color("9fdc86"), 2.6f, antialiased: true);
                break;
            case SignShape.Spells:
                // An open book.
                Shape(new Color("8a4b3a"), new(0.8f, 4), new(17.2f, 4), new(17.2f, 15.6f), new(0.8f, 15.6f));
                DrawColoredPolygon([new(2.2f, 3.4f), new(6, 2.4f), new(9, 3.8f), new(9, 14.2f), new(6, 13), new(2.2f, 13.8f)], new Color("efe6cf"));
                DrawColoredPolygon([new(9, 3.8f), new(12, 2.4f), new(15.8f, 3.4f), new(15.8f, 13.8f), new(12, 13), new(9, 14.2f)], new Color("d9cdb0"));
                foreach (float line in (float[])[5.6f, 8, 10.4f])
                {
                    DrawLine(new Vector2(3.4f, line + 0.4f), new Vector2(7.6f, line + 0.2f), new Color("8c7f66"), 0.9f, antialiased: true);
                    DrawLine(new Vector2(10.4f, line + 0.2f), new Vector2(14.6f, line + 0.4f), new Color("8c7f66"), 0.9f, antialiased: true);
                }

                break;
            case SignShape.Mana:
                // A drop.
                Shape(new Color("5b7fe0"), new(9, 0.8f), new(12.6f, 6.4f), new(14.4f, 10.4f), new(13, 14.6f), new(9, 16.8f), new(5, 14.6f), new(3.6f, 10.4f), new(5.4f, 6.4f));
                DrawColoredPolygon([new(8.4f, 4.4f), new(8.2f, 13.6f), new(6, 12.4f), new(5.4f, 10)], new Color("b8caff"));
                break;
            case SignShape.Training:
                // Two steps up.
                foreach (float top in (float[])[8.4f, 2.4f])
                {
                    Shape(Gold, new(9, top), new(16, top + 5.4f), new(16, top + 8.6f), new(9, top + 3.4f), new(2, top + 8.6f), new(2, top + 5.4f));
                }

                break;
            default:
                // A shield.
                Shape(new Color("8793a8"), new(2.4f, 2.4f), new(9, 1), new(15.6f, 2.4f), new(15, 9.4f), new(9, 17), new(3, 9.4f));
                DrawColoredPolygon([new(9, 2), new(9, 15.8f), new(3.8f, 9), new(3.4f, 3.2f)], new Color("b9c4d6"));
                break;
        }
    }

    /// <summary>A shape with a dark line around it.</summary>
    private void Shape(Color color, params Vector2[] corners)
    {
        DrawPolyline([.. corners, corners[0], corners[1]], Dark, 2.4f, antialiased: true);
        DrawColoredPolygon(corners, color);
    }
}

/// <summary>A number beside a sign, which tells what it is and more while the mouse rests on it.</summary>
internal sealed partial class SignLabel : HBoxContainer
{
    private readonly Label _label = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _inBrackets = new() { MouseFilter = MouseFilterEnum.Ignore };

    public SignLabel(SignShape shape)
    {
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeConstantOverride("separation", 5);
        AddChild(new Sign(shape));
        AddChild(_label);
        AddChild(_inBrackets);
        _inBrackets.Hide();
    }

    /// <summary>Everything beside the sign.</summary>
    public string Text
    {
        get => _inBrackets.Visible ? $"{_label.Text} {_inBrackets.Text}" : _label.Text;
        set => _label.Text = value;
    }

    /// <summary>Shows what there is, and in brackets what comes or goes every turn.</summary>
    public void ShowStore(string amount, int change) => Show(amount, Widgets.Gilt, change, ColorOf(change));

    /// <summary>Shows what is left over or missing every turn, and in brackets what that is worth in gold.</summary>
    public void ShowBalance(int balance, int worth) => Show($"{balance:+0;-0;0}", ColorOf(balance), worth, Widgets.Gilt);

    private void Show(string text, Color color, int inBrackets, Color colorInBrackets)
    {
        _label.Text = text;
        _label.AddThemeColorOverride("font_color", color);
        _inBrackets.Text = $"({inBrackets:+0;-0;0})";
        _inBrackets.AddThemeColorOverride("font_color", colorInBrackets);
        _inBrackets.Show();
    }

    private static Color ColorOf(int change) => change switch { > 0 => new Color("9fdc8a"), < 0 => new Color("ff8a70"), _ => Colors.White };
}
