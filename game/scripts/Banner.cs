using Godot;

namespace Covenant.Game;

/// <summary>How those who hold a place compare with the army that would attack them.</summary>
internal enum Danger
{
    /// <summary>Nobody is there who would fight.</summary>
    None,

    /// <summary>There is no army to compare them with.</summary>
    Unknown,

    Weaker,
    Even,
    Stronger,
}

/// <summary>
/// The name of a place on a ribbon in the colour of its owner. Whoever has to be fought there shows as swords at its left end:
/// the more of them, the more dangerous. All sizes are in points of the map.
/// </summary>
internal sealed class Banner
{
    private const int LetterSize = 18;
    private const float Height = 21;

    /// <summary>From the top of the ribbon to the foot of the letters.</summary>
    private const float Foot = 15.5f;

    /// <summary>Between the letters and the ends of the ribbon, and how deep the ends are cut.</summary>
    private const float Margin = 11;
    private const float Notch = 5;

    /// <summary>Width of a sword, with the gap to the next one.</summary>
    private const float SwordWidth = 9;
    private const float PlateMargin = 4;

    private static readonly Color Night = new("14151a");
    private static readonly Color Mist = new("7d8694");
    private static readonly Color Letters = new("f4ecd9");

    private readonly Danger _danger;
    private readonly int _swords;
    private readonly int _letterSize;

    /// <summary>How much larger than usual it is, and how wide its plate with the swords.</summary>
    private readonly float _size;
    private readonly float _plate;

    /// <param name="top">The middle of its upper edge.</param>
    public Banner(string name, Danger danger, Vector2 top, float size = 1)
    {
        (Name, _danger, _swords) = (name, danger, danger switch { Danger.None => 0, Danger.Even => 2, Danger.Stronger => 3, _ => 1 });
        _letterSize = Mathf.RoundToInt(LetterSize * size);
        _size = _letterSize / (float)LetterSize;
        _plate = _swords == 0 ? 0 : ((_swords * SwordWidth) + (PlateMargin * 2)) * _size;
        float wide = Widgets.HeadingFont.GetStringSize(name, fontSize: _letterSize).X + (Margin * 2 * _size) + _plate;
        Box = new Rect2(top - new Vector2(wide / 2, 0), new Vector2(wide, Height * _size));
    }

    public string Name { get; }

    /// <summary>The colour of a banner whose place belongs to nobody. It is lighter than their flags, so that its edge shows.</summary>
    public static Color OfNobody { get; } = new("9aa0ab");

    public required Color Owner { get; init; }

    /// <summary>Nobody sees the place at the moment, so it is paler.</summary>
    public bool IsRemembered { get; init; }

    /// <summary>The mouse points at the place, so it is brighter.</summary>
    public bool IsLit { get; init; }

    /// <summary>All of it, with the swords.</summary>
    public Rect2 Box { get; private set; }

    /// <summary>The same colours wherever the game says how a fight would go.</summary>
    public static Color ColorOf(Danger danger) => danger switch
    {
        Danger.Weaker => new Color("86dc6c"),
        Danger.Even => new Color("f6b93f"),
        Danger.Stronger => new Color("ff6250"),
        _ => new Color("b4b9c2"),
    };

    /// <summary>Where a banner of the usual size ends that begins here.</summary>
    public static float EndBelow(float top) => top + Height + 2;

    /// <summary>Moves it below all others that it would cover.</summary>
    public void KeepClearOf(IReadOnlyCollection<Banner> others)
    {
        for (int tries = 0; tries < 6 && others.FirstOrDefault(other => other.Box.Grow(2).Intersects(Box)) is { } covered; tries++)
        {
            Box = Box with { Position = new Vector2(Box.Position.X, covered.Box.End.Y + 3) };
        }
    }

    public void PaintOn(Brush brush)
    {
        Color edge = IsLit ? Colors.White : IsRemembered ? Owner.Lerp(Mist, 0.55f) : Owner;
        Color cloth = IsRemembered ? Owner.Darkened(0.5f).Lerp(Mist.Darkened(0.45f), 0.6f) : Owner.Darkened(0.5f);
        cloth = IsLit ? cloth.Lightened(0.12f) : cloth;
        Rect2 ribbon = new(Box.Position + new Vector2(_plate, 0), Box.Size - new Vector2(_plate, 0));

        // The dark line around it keeps it apart from any land.
        Ribbon(ribbon.Grow(2.2f * _size), Night, Night, Night);
        Ribbon(ribbon.Grow(0.9f * _size), edge, edge, edge);
        Ribbon(ribbon.Grow(-0.6f * _size), cloth.Lightened(0.13f), cloth, cloth.Darkened(0.15f));
        if (_swords == 0)
        {
            return;
        }

        Color danger = IsRemembered ? ColorOf(_danger).Lerp(Mist, 0.35f) : ColorOf(_danger);
        Rect2 plate = new(Box.Position, new Vector2(_plate, Box.Size.Y));
        brush.Bar(plate.Grow(2.8f * _size), Night);
        brush.Bar(plate.Grow(1.5f * _size), edge);
        brush.Bar(plate, Night);
        for (int sword = 0; sword < _swords; sword++)
        {
            Sword(Box.Position + (new Vector2(PlateMargin + ((sword + 0.5f) * SwordWidth), Height / 2) * _size), danger);
        }

        void Ribbon(Rect2 box, Color top, Color middle, Color bottom)
        {
            // The plate lies on its left end.
            float left = _swords > 0 ? 0 : Notch * _size;
            Vector2 first = box.Position + new Vector2(left, box.Size.Y / 2);
            Vector2 last = box.Position + new Vector2(box.Size.X - (Notch * _size), box.Size.Y / 2);
            brush.Quad(box.Position, new Vector2(box.End.X, box.Position.Y), last, first, top, middle);
            brush.Quad(first, last, box.End, new Vector2(box.Position.X, box.End.Y), middle, bottom);
        }

        void Sword(Vector2 at, Color color)
        {
            // The sides of the blade are straight until just below the tip. Otherwise it looks like a fir tree.
            Color light = color.Lightened(0.35f);
            brush.Quad(At(0, -9), At(0, -9), At(1.5f, -6), At(-1.5f, -6), light, light);
            Part(-1.5f, -6, 1.5f, 2.6f, light);
            Part(0, -6, 1.5f, 2.6f, color);
            Part(-3.7f, 2.6f, 3.7f, 4.3f, color);
            Part(-0.8f, 4.3f, 0.8f, 7.2f, color.Darkened(0.3f));
            Part(-1.5f, 7, 1.5f, 9, color);

            void Part(float left, float top, float right, float bottom, Color shade) => brush.Bar(new Rect2(At(left, top), new Vector2(right - left, bottom - top) * _size), shade);

            Vector2 At(float x, float y) => at + (new Vector2(x, y) * _size);
        }
    }

    /// <summary>The letters go on top of everything that was painted.</summary>
    public void WriteOn(CanvasItem item)
    {
        Vector2 at = Box.Position + new Vector2(_plate + (Margin * _size), Foot * _size);
        item.DrawStringOutline(Widgets.HeadingFont, at, Name, fontSize: _letterSize, size: 3, modulate: new Color(0, 0, 0, 0.75f));
        item.DrawString(Widgets.HeadingFont, at, Name, fontSize: _letterSize, modulate: IsLit ? Colors.White : IsRemembered ? Letters.Lerp(Mist, 0.25f) : Letters);
    }
}
