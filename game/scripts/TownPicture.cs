using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>A district as the picture of a town shows it.</summary>
internal sealed record TownLot(string Name, DistrictShape Shape, IReadOnlyList<Plot> Plots);

/// <summary>
/// The picture of a town: what stands in its districts, and who lives there. A click on a lot or on its name chooses the
/// district, and whatever stands there explains itself. It takes the width that it gets, and says how high it is.
/// </summary>
internal sealed partial class TownPicture : Control
{
    /// <summary>More lots than this in a row would be too small to see what stands on them.</summary>
    private const int MostColumns = 4;
    private const float LeastLotWidth = 180;
    private const float NameGap = 14;

    /// <summary>Everybody else is somewhere in the houses.</summary>
    private const int MostPeople = 12;

    private readonly TownPainter _painter = new();
    private readonly List<Button> _names = [];
    private IReadOnlyList<TownLot> _lots = [];
    private IReadOnlyList<LookDef> _people = [];
    private IReadOnlyList<LookDef> _guards = [];
    private Color _owner;
    private bool _hasKeep;
    private int _chosen = -1;
    private int _pointedAt = -1;
    private TownPlan _plan = new(1, TownPainter.LeastRowHeight);
    private float _scale = 1;
    private Vector2 _origin;
    private float _width;

    /// <summary>What happens when the player chooses a district, by its number.</summary>
    public Action<int> Choose { get; set; } = null!;

    /// <summary>What a building is and does, by the number of its district and its own.</summary>
    public Func<int, int, string> Explain { get; set; } = null!;

    public override void _Ready()
    {
        ClipContents = true;

        // The wheel still scrolls the town.
        MouseFilter = MouseFilterEnum.Pass;
        MouseExited += () => PointAt(-1);
    }

    /// <param name="chosen">Number of the district that the player has chosen, or -1.</param>
    /// <param name="owner">Colour of whoever owns the town.</param>
    /// <param name="hasKeep">Whether it is a capital.</param>
    /// <param name="followers">How many people live here. Some of them stand around.</param>
    /// <param name="guards">What those who stand guard look like.</param>
    public void Show(IReadOnlyList<TownLot> lots, int chosen, Color owner, bool hasKeep, int followers, IReadOnlyList<LookDef> guards)
    {
        (_lots, _chosen, _owner, _hasKeep, _guards) = (lots, chosen, owner, hasKeep, guards);
        _people = [.. Enumerable.Range(0, Math.Min(followers, MostPeople)).Select(LookOfTownsman)];
        foreach (Button name in _names)
        {
            RemoveChild(name);
            name.QueueFree();
        }

        _names.Clear();
        _pointedAt = -1;
        for (int number = 0; number < lots.Count; number++)
        {
            int own = number;
            Button name = Widgets.Toggle(lots[number].Name, () => Choose(own));
            name.ButtonPressed = number == chosen;
            name.MouseEntered += () => PointAt(own);
            name.MouseExited += () => PointAt(-1);
            AddChild(name);
            _names.Add(name);
        }

        Fit(_width);
    }

    /// <summary>Puts as many lots into a row as there is room for, and paints everything as large as fits.</summary>
    public void Fit(float width)
    {
        _width = width;
        if (_lots.Count == 0 || width <= 0)
        {
            CustomMinimumSize = Vector2.Zero;
            return;
        }

        Vector2 largest = _names.Select(name => name.GetCombinedMinimumSize()).Aggregate((one, other) => one.Max(other));
        float least = Math.Max(LeastLotWidth, largest.X + NameGap);
        int columns = Math.Clamp((int)((width / least) - 0.5f), 1, Math.Min(MostColumns, _lots.Count));

        // Every second row begins half a lot further to the right.
        float all = (columns + (_lots.Count > columns ? 0.5f : 0)) * TownPainter.LotWidth;
        _scale = Math.Min(1, width / all);

        // Names stay as large as all other text, so the smaller the lots, the more of the street they need.
        const float Usual = 60;
        _plan = new TownPlan(columns, Math.Max(TownPainter.LeastRowHeight, Usual + (largest.Y / _scale)));
        _origin = new Vector2((width - (all * _scale)) / 2, TownPainter.Above * _scale);
        _painter.Paint(_origin, _scale, new Vector2(-_origin.X, width - _origin.X) / _scale, _plan, [.. _lots.Select(lot => (lot.Shape, lot.Plots))], _owner, _hasKeep, _people, _guards);
        float bottom = _origin.Y + (_plan.BottomOf(_lots.Count) * _scale);
        for (int number = 0; number < _names.Count; number++)
        {
            Button name = _names[number];
            name.Size = name.GetCombinedMinimumSize();
            name.Position = (OnScreen(_plan.CornersOf(number)[2]) - new Vector2(name.Size.X / 2, 6)).Round();
            bottom = Math.Max(bottom, name.Position.Y + name.Size.Y + 6);
        }

        CustomMinimumSize = new Vector2(0, MathF.Ceiling(bottom));
        QueueRedraw();
    }

    public override void _Draw()
    {
        _painter.Under.DrawOn(this);
        Frame(_pointedAt, new Color(1, 1, 1, 0.55f), 1.5f);
        Frame(_chosen, Colors.White, 3);
        _painter.Over.DrawOn(this);
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                PointAt(LotAt(motion.Position));
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click when LotAt(click.Position) is >= 0 and int lot:
                AcceptEvent();
                Choose(lot);
                break;
        }
    }

    public override string _GetTooltip(Vector2 atPosition) =>
        _painter.PlotAt(atPosition) is { } at ? Explain(at.Lot, at.Plot) : string.Empty;

    /// <summary>
    /// It is asked for when it is needed. To set it while the mouse enters or leaves something would make the engine send
    /// another motion of the mouse in the middle of that one, and the click of a button could be lost.
    /// </summary>
    public override int _GetCursorShape(Vector2 atPosition) => (int)(LotAt(atPosition) < 0 ? CursorShape.Arrow : CursorShape.PointingHand);

    /// <summary>The middle of a plot on the screen.</summary>
    internal Vector2 PlotOnScreen(int lot, int plot) => GetGlobalTransformWithCanvas() * OnScreen(_plan.PlotCentre(lot, plot, _lots[lot].Plots.Count));

    /// <summary>People of a town have no weapons, and all kinds of clothes and hair.</summary>
    private static LookDef LookOfTownsman(int number)
    {
        string[] clothes = ["7a6a4a", "8a5a44", "5d6b57", "6a5a78", "9a8a62"];
        string[] hair = ["4a3526", "2f241c", "8a6a3a", "9a9590"];
        return new LookDef(Cloth: clothes[number % clothes.Length], Hair: hair[(number * 3 / 2) % hair.Length], Size: 9400 + (number * 367 % 900), Mane: number % 4 == 1);
    }

    private Vector2 OnScreen(Vector2 view) => _origin + (view * _scale);

    /// <summary>What stands on a lot can reach over the one behind it.</summary>
    private int LotAt(Vector2 point)
    {
        if (_painter.PlotAt(point) is { } built)
        {
            return built.Lot;
        }

        for (int lot = 0; lot < _lots.Count; lot++)
        {
            if (Geometry2D.IsPointInPolygon((point - _origin) / _scale, _plan.CornersOf(lot)))
            {
                return lot;
            }
        }

        return -1;
    }

    private void PointAt(int lot)
    {
        if (lot != _pointedAt)
        {
            _pointedAt = lot;
            QueueRedraw();
        }
    }

    private void Frame(int lot, Color color, float width)
    {
        if (lot < 0 || lot >= _lots.Count)
        {
            return;
        }

        Vector2[] corners = [.. _plan.CornersOf(lot).Select(OnScreen)];
        DrawPolyline([.. corners, corners[0]], color, width, antialiased: true);
    }
}
