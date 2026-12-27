using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>A district as the picture of a town shows it.</summary>
internal sealed record TownLot(string Name, DistrictShape Shape, IReadOnlyList<Plot> Plots);

/// <summary>
/// The picture of a town: what stands in its districts, and who lives there. A click on a lot or on its name chooses the
/// district. A click on a plot also shows a plate with what it is, and one more click on a plot with a rope builds there. Where
/// something is being built, a small sign always says for how long. The picture always shows the whole town, as large as it has
/// room for.
/// </summary>
internal sealed partial class TownPicture : Control
{
    private const float LargestScale = 1.5f;

    /// <summary>With less room than this in a small lot, names are written smaller.</summary>
    private const float RoomForNames = 220;
    private const int SmallText = 12;

    /// <summary>A name that moves so far away from its usual place loses as much as if a building covered all of it.</summary>
    private const float FarAway = 240;

    /// <summary>Between the lots and the sides, in points of the screen.</summary>
    private const float Beside = 10;

    /// <summary>Everybody else is somewhere in the houses.</summary>
    private const int MostPeople = 12;
    private static readonly Color Pointed = new(1, 1, 1, 0.6f);

    /// <summary>How a sign can move away from others, the shortest way first. With the largest text and everything under way, one needs 48 points.</summary>
    private static readonly Vector2[] Ways =
    [
        .. Enumerable.Range(-32, 65).SelectMany(across => Enumerable.Range(-32, 65).Select(down => new Vector2(across, down) * 2)).OrderBy(way => way.LengthSquared()),
    ];

    private readonly TownPainter _painter = new();
    private readonly List<Button> _names = [];

    /// <summary>The small signs, each with its plot.</summary>
    private readonly List<((int Lot, int Plot) At, PanelContainer Sign)> _notes = [];
    private readonly PlotPlate _plate = new();
    private IReadOnlyList<TownLot> _lots = [];
    private IReadOnlyList<LookDef> _people = [];
    private IReadOnlyList<Person> _guards = [];
    private Color _owner;
    private BuildStyle _houses;
    private LandTint? _tint;
    private PlaceShape _shape;
    private int _followers;
    private int _chosen = -1;
    private int _pointedAt = -1;

    /// <summary>The plot under the mouse, here or in the list beside the picture.</summary>
    private (int Lot, int Plot)? _pointedPlot;

    /// <summary>The plot that the player has clicked on. One more click builds there, or calls off what is being built.</summary>
    private (int Lot, int Plot)? _asked;
    private TownPlan _plan = new([]);
    private float _scale = 1;
    private Vector2 _origin;

    /// <summary>What happens when the player chooses a district, by its number.</summary>
    public Action<int> Choose { get; set; } = null!;

    /// <summary>What stands on a plot or can stand there, and what that does, by the numbers of its district and its own.</summary>
    public Func<int, int, string> Explain { get; set; } = null!;

    /// <summary>The name of what a click on a plot is about, in a few words what it costs or waits for, and what one more click does or why it does nothing.</summary>
    public Func<int, int, (string Name, string State, string Next)> Describe { get; set; } = null!;

    /// <summary>What happens when the player builds on a plot.</summary>
    public Action<int, int> Build { get; set; } = null!;

    /// <summary>What happens when the player does not want something any more that is being built on a plot.</summary>
    public Action<int, int> CallOff { get; set; } = null!;

    /// <summary>Hears which plot the mouse is over, or that it is over none.</summary>
    public Action<(int Lot, int Plot)?> Points { get; set; } = null!;

    /// <summary>What the plate says about the plot that the player has clicked on, or nothing while it does not show.</summary>
    internal string Plate => _plate.Visible ? _plate.Words : string.Empty;

    /// <summary>Where the plate is on the screen.</summary>
    internal Rect2 PlaceOfPlate => _plate.GetGlobalRect();

    /// <summary>The middle of the plot that it is about, on the screen.</summary>
    internal Vector2? Asked => _asked is { } asked ? PlotOnScreen(asked.Lot, asked.Plot) : null;

    /// <summary>What each building covers of the screen.</summary>
    internal IEnumerable<Rect2> Buildings => _painter.Buildings.Select(building => new Rect2(GlobalPosition + building.Place.Position, building.Place.Size));

    /// <summary>The pictures of a content pack that show guards.</summary>
    internal IEnumerable<Still> Stills => _painter.Stills;

    /// <summary>The names of all districts, in the order of their numbers.</summary>
    internal IReadOnlyList<Button> Names => _names;

    /// <summary>What the small signs say, with their places on the screen.</summary>
    internal IEnumerable<(string Text, Rect2 Place)> Notes => _notes.Select(note => (note.Sign.GetChild<Label>(0).Text, note.Sign.GetGlobalRect()));

    public override void _Ready()
    {
        ClipContents = true;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        MouseExited += () => PointAt(-1, null);
        Resized += Fit;
        AddChild(_plate);
        _plate.Hide();
    }

    /// <param name="chosen">Number of the district that the player has chosen, or -1.</param>
    /// <param name="style">How its people build and dress.</param>
    /// <param name="tint">How the land around it differs, or null.</param>
    /// <param name="owner">Colour of whoever owns the town.</param>
    /// <param name="shape">Whether it is a village, a town or a capital.</param>
    /// <param name="followers">How many people live here. Some of them stand around.</param>
    /// <param name="guards">What those who stand guard look like.</param>
    public void Show(IReadOnlyList<TownLot> lots, int chosen, CultureStyle style, LandTint? tint, Color owner, PlaceShape shape, int followers, IReadOnlyList<Person> guards)
    {
        (_lots, _chosen, _houses, _tint, _owner, _shape, _followers, _guards) = (lots, chosen, style.Building, tint, owner, shape, followers, guards);
        _people = [.. Enumerable.Range(0, Math.Min(followers, MostPeople)).Select(number => LookOfTownsman(number) with { Dress = style.Dress })];
        foreach (Button name in _names)
        {
            RemoveChild(name);
            name.QueueFree();
        }

        foreach ((_, PanelContainer sign) in _notes)
        {
            RemoveChild(sign);
            sign.QueueFree();
        }

        _names.Clear();
        _notes.Clear();
        _pointedAt = -1;
        for (int number = 0; number < lots.Count; number++)
        {
            int own = number;
            Button name = Widgets.Toggle(lots[number].Name, () => ChooseLot(own));
            name.ButtonPressed = number == chosen;
            name.MouseEntered += () => PointAt(own, null);
            name.MouseExited += () => PointAt(-1, null);
            AddChild(name);
            _names.Add(name);
            foreach ((int plot, Plot shown) in lots[number].Plots.Index().Where(entry => entry.Item.Note.Length > 0))
            {
                PanelContainer sign = SignWith(shown.Note);
                AddChild(sign);
                _notes.Add(((number, plot), sign));
            }
        }

        MoveChild(_plate, -1);
        Fit();
    }

    /// <summary>Forgets on which plot the player has clicked, because this is another town.</summary>
    public void Forget() => (_asked, _pointedPlot) = (null, null);

    /// <summary>Marks a plot and says what it costs to build there, as if the player had clicked on it once. Null for none.</summary>
    public void Ask((int Lot, int Plot)? plot)
    {
        _asked = plot;
        Fit();
    }

    /// <summary>Shows where something stands or would stand, while the mouse is on its button in the list.</summary>
    public void PointAt((int Lot, int Plot)? plot)
    {
        if (_pointedPlot != plot)
        {
            _pointedPlot = plot;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        _painter.Under.DrawOn(this);
        Frame(_pointedAt < 0 ? [] : _plan.CornersOf(_pointedAt), Pointed, 1.5f);
        Frame(_chosen < 0 ? [] : _plan.CornersOf(_chosen), Colors.White, 3);
        if (_pointedPlot is { } pointed)
        {
            Frame(_plan.CornersOf(pointed.Lot, pointed.Plot), Colors.White, 2.5f);
        }

        if (_asked is { } asked)
        {
            Frame(_plan.CornersOf(asked.Lot, asked.Plot), Widgets.Gilt, 4);
        }

        _painter.DrawOver(this);
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                PointAt(LotAt(motion.Position), _painter.PlotAt(motion.Position));
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click:
                AcceptEvent();
                Press(click);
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
    internal Vector2 PlotOnScreen(int lot, int plot) => GetGlobalTransformWithCanvas() * OnScreen(_plan.PlotsOf(lot)[plot]);

    /// <summary>Where a click reaches a plot: in its middle, or as close to it as possible where a building in front covers that. Null if all of it is covered.</summary>
    internal Vector2? OpenSpotOf(int lot, int plot)
    {
        const int Farthest = 60;
        const int Step = 3;
        Vector2 middle = OnScreen(_plan.PlotsOf(lot)[plot]);
        int[] steps = [.. Enumerable.Range(-Farthest / Step, (2 * Farthest / Step) + 1)];
        Vector2[] open = [.. steps.SelectMany(x => steps.Select(y => new Vector2(x, y) * Step)).OrderBy(away => away.LengthSquared()).Where(away => _painter.PlotAt(middle + away) == (lot, plot)).Take(1)];
        return open.Length == 0 ? null : GetGlobalTransformWithCanvas() * (middle + open[0]);
    }

    /// <summary>People of a town have no weapons, and all kinds of clothes and hair.</summary>
    private static LookDef LookOfTownsman(int number)
    {
        string[] clothes = ["7a6a4a", "8a5a44", "5d6b57", "6a5a78", "9a8a62"];
        string[] hair = ["4a3526", "2f241c", "8a6a3a", "9a9590"];
        return new LookDef(Cloth: clothes[number % clothes.Length], Hair: hair[(number * 3 / 2) % hair.Length], Size: 9400 + (number * 367 % 900), Mane: number % 4 == 1);
    }

    private Vector2 OnScreen(Vector2 view) => _origin + (view * _scale);

    /// <summary>Shows the whole town as large as it fits. Where the room is high, the rows of lots stand farther apart.</summary>
    private void Fit()
    {
        if (_lots.Count == 0 || Size.X <= 0 || Size.Y <= 0)
        {
            return;
        }

        int[] plots = [.. _lots.Select(lot => lot.Plots.Count)];
        _plan = new TownPlan(plots);
        float high = _plan.Heights.Bottom - _plan.Heights.Top;
        _scale = Math.Min(LargestScale, Math.Min((Size.X - (2 * Beside)) / _plan.Width, Size.Y / high));
        if (_plan.Rows > 0)
        {
            const float MostSpare = 80;
            _plan = new TownPlan(plots, Math.Clamp(((Size.Y / _scale) - high) / _plan.Rows, 0, MostSpare));
        }

        float bottom = _plan.Heights.Bottom;

        // What is left over shows more of the land behind the town.
        _origin = new Vector2(Size.X / 2, Size.Y - (bottom * _scale)).Round();
        Rect2 view = new(-_origin / _scale, Size / _scale);
        _painter.Paint(_origin, _scale, view, _plan, [.. _lots.Select(lot => (lot.Shape, lot.Plots))], _houses, _tint, _owner, _shape, _followers, _people, _guards);
        for (int number = 0; number < _names.Count; number++)
        {
            PlaceName(number);
        }

        List<Rect2> taken = [.. _names.Select(name => name.GetRect())];
        foreach (((int lot, int plot), PanelContainer sign) in _notes)
        {
            PlaceSign(sign, OnScreen(_plan.PlotsOf(lot)[plot]), taken);
            taken.Add(sign.GetRect());
        }

        for (int number = 0; number < _names.Count; number++)
        {
            MoveAside(number);
        }

        ShowPlate();
        QueueRedraw();
    }

    /// <summary>The name of a district stands in the front corner of its lot, or below it where a building needs the corner.</summary>
    private void PlaceName(int lot)
    {
        Button name = _names[lot];
        if (_plan.ReachOf(lot) * Ground.TileWidth * 2 * _scale < RoomForNames)
        {
            name.AddThemeFontSizeOverride("font_size", SmallText);
        }
        else
        {
            // The window can have grown since.
            name.RemoveThemeFontSizeOverride("font_size");
        }

        name.Size = name.GetCombinedMinimumSize();
        Vector2 middle = OnScreen(_plan.CentreOf(lot));
        float half = TownPlan.PlotReach * _plan.SizeOn(lot) * Ground.TileWidth * _scale;
        float free = _plan.PlotsOf(lot).Select(OnScreen)
            .Max(plot => plot.Y + (half / 2 * Math.Max(0, 1 - (Math.Max(0, Math.Abs(plot.X - middle.X) - (name.Size.X / 2)) / half))));
        float corner = OnScreen(_plan.CornersOf(lot)[2]).Y;
        name.Position = new Vector2(middle.X - (name.Size.X / 2), Math.Max(free + 1, ((free + corner) / 2) - (name.Size.Y / 2))).Round();
    }

    /// <summary>
    /// A sign stands in the middle of its plot, or as close to it as it can without hiding a name or another sign. Where a whole
    /// district is being built at once, its plots lie closer together than these words are wide.
    /// </summary>
    private void PlaceSign(PanelContainer sign, Vector2 plot, List<Rect2> taken)
    {
        sign.Size = sign.GetCombinedMinimumSize();
        Vector2 usual = (plot - (sign.Size / 2)).Round();
        Rect2 shown = new(Vector2.Zero, Size);
        sign.Position = usual + Ways.FirstOrDefault(way => shown.Encloses(Moved(way)) && !taken.Exists(other => other.Intersects(Moved(way))));

        Rect2 Moved(Vector2 way) => new(usual + way, sign.Size);
    }

    /// <summary>
    /// A tower on the lot in front can reach up behind a name, and would look as if it were called that. Then the name moves
    /// to the nearest place on its lot where less stands behind it, and never stays on one building if there is another place.
    /// </summary>
    private void MoveAside(int lot)
    {
        Button name = _names[lot];
        Rect2 usual = name.GetRect();
        if (_painter.Buildings.All(building => building.Place.Intersection(usual).Area <= usual.Area / 5))
        {
            return;
        }

        const int Step = 4;
        const int MostUp = 4;
        const int MostDown = 6;
        int most = (int)(_plan.ReachOf(lot) * Ground.TileWidth * _scale / 2 / Step);
        Rect2 shown = new(Vector2.Zero, Size);
        Rect2[] others = [.. _names.Where(other => other != name).Select(other => other.GetRect()), .. _notes.Select(note => note.Sign.GetRect())];
        name.Position = Enumerable.Range(-most, (2 * most) + 1)
            .SelectMany(across => Enumerable.Range(-MostUp, MostUp + MostDown + 1).Select(down => new Vector2(across, down) * Step))
            .Where(way => shown.Encloses(Moved(way)) && !Array.Exists(others, other => other.Intersects(Moved(way))))
            .Append(Vector2.Zero)
            .MinBy(way => (IsLikeASign(Moved(way)), _painter.Buildings.Sum(building => building.Place.Intersection(Moved(way)).Area) + (way.Length() * usual.Area / FarAway))) + usual.Position;

        bool IsLikeASign(Rect2 name) => _painter.Buildings.Any(building => building.Place.Intersection(name).Area > 0.3f * name.Area);

        Rect2 Moved(Vector2 way) => new(usual.Position + way, usual.Size);
    }

    private void Press(InputEventMouseButton click)
    {
        if (_painter.PlotAt(click.Position) is not { } plot)
        {
            if (LotAt(click.Position) is >= 0 and int lot)
            {
                ChooseLot(lot);
            }

            return;
        }

        PlotState state = _lots[plot.Lot].Plots[plot.Plot].Next;
        if (_asked != plot || state is not (PlotState.Offered or PlotState.UnderWay))
        {
            _asked = plot;
            Choose(plot.Lot);
        }
        else if (!click.DoubleClick)
        {
            // Whoever clicks twice without a pause has not read yet what it costs.
            _asked = null;
            (state == PlotState.Offered ? Build : CallOff)(plot.Lot, plot.Plot);
        }

        // The list has new buttons now, and the mouse has not moved.
        Points(_pointedPlot);
    }

    private void ChooseLot(int lot)
    {
        _asked = null;
        Choose(lot);
    }

    /// <summary>
    /// Beside the plot that the player has clicked on, where it hides no name and as little as possible of what stands around.
    /// The explanation of the plot opens below the mouse and to its right, so these sides come last. With large text there can be no
    /// room at all beside it. Then the plate goes as close as it can.
    /// </summary>
    private void ShowPlate()
    {
        _plate.Visible = _asked is not null;
        if (_asked is not { } asked)
        {
            return;
        }

        (string name, string state, string next) = Describe(asked.Lot, asked.Plot);
        _plate.Say(name, state, next);
        Vector2 size = _plate.GetCombinedMinimumSize();
        _plate.Size = size;
        Vector2[] corners = [.. _plan.CornersOf(asked.Lot, asked.Plot).Select(OnScreen)];

        // The ground with its stakes and what stands on it.
        Rect2 plot = new(corners[3].X, corners[0].Y - 14, corners[1].X - corners[3].X, corners[2].Y - corners[0].Y + 14);
        foreach ((int _, int _, Rect2 place) in _painter.Buildings.Where(building => (building.Lot, building.Plot) == asked))
        {
            plot = plot.Merge(place);
        }

        // It can slide along each side of the plot and past its corners, but stays in the middle if nothing is in the way there.
        const float Gap = 4;
        const int Steps = 12;

        // With many districts and large text the only free places can be narrow, so the whole picture is searched in smaller steps.
        const int SmallSteps = 40;
        Vector2 middle = plot.GetCenter() - (size / 2);
        Vector2 slide = (plot.Size + size) * 0.7f / Steps;
        Vector2 edge = new(2, 2);

        // The names of the lots behind can stand so close above a plot that there is only room above them.
        float higher = _names[asked.Lot].Size.Y + Gap;
        (Vector2 At, float Last)[] beside = [.. Enumerable.Range(-Steps, (2 * Steps) + 1)
            .SelectMany(step => ((Vector2 At, float Last)[])
            [
                (new Vector2(middle.X + (step * slide.X), plot.Position.Y - size.Y - Gap), MathF.Abs(step) * 0.01f),
                (new Vector2(middle.X + (step * slide.X), plot.Position.Y - size.Y - higher), 0.15f + (MathF.Abs(step) * 0.01f)),
                (new Vector2(plot.Position.X - size.X - Gap, middle.Y + (step * slide.Y)), MathF.Abs(step) * 0.01f),
                (new Vector2(plot.End.X + Gap, middle.Y + (step * slide.Y)), 0.25f + (MathF.Abs(step) * 0.01f)),
                (new Vector2(middle.X + (step * slide.X), plot.End.Y + Gap), 0.5f + (MathF.Abs(step) * 0.01f)),
            ])
            .Select(place => (place.At.Clamp(edge, (Size - size - edge).Max(edge)).Round(), place.Last))];
        Vector2 best = BestOf(beside);
        if (Lost(best) > 0)
        {
            Vector2 free = (Size - size - (2 * edge)).Max(Vector2.Zero);
            best = BestOf([.. beside, .. Enumerable.Range(0, (SmallSteps + 1) * (SmallSteps + 1))
                .Select(number => (edge + (free * new Vector2(number % (SmallSteps + 1), number / (SmallSteps + 1)) / SmallSteps)).Round())
                .Select(at => (at, 0.3f + (at.DistanceTo(middle) / Size.Length())))]);
        }

        _plate.Position = best;

        // Whatever hides nothing that would be lost comes first, however much of the houses it covers.
        Vector2 BestOf((Vector2 At, float Last)[] places) => places.MinBy(place => (Lost(place.At), Hidden(place.At) + (place.Last * size.X * size.Y))).At;

        // Names are small, but a district without its name is lost, and so is a plot that nobody can see.
        float Lost(Vector2 at)
        {
            Rect2 plate = new(at, size);
            return plate.Intersection(plot).Area + _names.Concat<Control>(_notes.Select(note => note.Sign)).Sum(label => plate.Intersection(label.GetRect()).Area);
        }

        float Hidden(Vector2 at) => _painter.Buildings.Sum(building => new Rect2(at, size).Intersection(building.Place).Area);
    }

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

    private void PointAt(int lot, (int Lot, int Plot)? plot)
    {
        if (lot != _pointedAt || plot != _pointedPlot)
        {
            (_pointedAt, _pointedPlot) = (lot, plot);
            Points(plot);
            QueueRedraw();
        }
    }

    private void Frame(Vector2[] around, Color color, float width)
    {
        if (around.Length > 0)
        {
            Vector2[] corners = [.. around.Select(OnScreen)];
            DrawPolyline([.. corners, corners[0], corners[1]], color, width, antialiased: true);
        }
    }

    /// <summary>A few words on a plot, like a small one of the plates that open beside it. It lets every click through.</summary>
    private static PanelContainer SignWith(string text)
    {
        PanelContainer sign = new() { MouseFilter = MouseFilterEnum.Ignore };
        sign.SetBox("panel", Board(4, 1));
        Label words = new() { Text = text, MouseFilter = MouseFilterEnum.Ignore };
        words.AddThemeFontSizeOverride("font_size", SmallText);
        sign.AddChild(words);
        return sign;
    }

    /// <summary>What the words on a plate stand on.</summary>
    private static StyleBoxFlat Board(float beside, float above)
    {
        StyleBoxFlat ground = new() { BgColor = new Color(0.09f, 0.09f, 0.11f), BorderColor = new Color("a5854c") };
        ground.SetBorderWidthAll(1);
        ground.SetCornerRadiusAll(4);
        ground.ContentMarginLeft = ground.ContentMarginRight = beside;
        ground.ContentMarginTop = ground.ContentMarginBottom = above;
        return ground;
    }

    /// <summary>A small sign beside a plot. It lies in front of everything and lets every click through.</summary>
    private sealed partial class PlotPlate : PanelContainer
    {
        private readonly Label _name = Widgets.Heading(20);
        private readonly Label _state = new() { HorizontalAlignment = HorizontalAlignment.Center };
        private readonly Label _next = new() { HorizontalAlignment = HorizontalAlignment.Center };

        public PlotPlate()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            this.SetBox("panel", Board(12, 5));
            VBoxContainer lines = new() { MouseFilter = MouseFilterEnum.Ignore };
            lines.AddThemeConstantOverride("separation", 0);
            _name.HorizontalAlignment = HorizontalAlignment.Center;
            _next.AddThemeColorOverride("font_color", Widgets.Gilt);
            foreach (Label line in (Label[])[_name, _state, _next])
            {
                line.MouseFilter = MouseFilterEnum.Ignore;
                lines.AddChild(line);
            }

            AddChild(lines);
        }

        public string Words => string.Join('\n', ((Label[])[_name, _state, _next]).Where(line => line.Visible).Select(line => line.Text));

        /// <param name="next">What one more click does, or why it does nothing. May be empty.</param>
        public void Say(string name, string state, string next)
        {
            (_name.Text, _state.Text, _next.Text) = (name, state, next);
            _next.Visible = next.Length > 0;
        }
    }
}
