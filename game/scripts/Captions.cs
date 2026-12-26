using Godot;

namespace Covenant.Game;

/// <summary>
/// The places of all texts and signs that stand above squads in one picture of a battle. Whatever would lie on another one of
/// them, or on the banner of somebody else, moves up a few lines until it is free. At the upper edge of the field it moves down
/// instead. No text ever lies on another one: where there is no room left, those that come last are not written, and squads beside
/// each other can share a text that says the same about them. All sizes are in points of the screen.
/// </summary>
internal sealed class Captions
{
    /// <summary>From one line to the next, so that their plates touch each other.</summary>
    public const int LineHeight = 20;

    /// <summary>Farther away nobody would know any more to which squad it belongs.</summary>
    private const int MostLines = 4;

    /// <summary>So much more room there has to be before something moves back again. Otherwise it would jump with every step of a squad.</summary>
    private const float Spare = 8;

    /// <summary>
    /// So many lines above and below, and as far to both sides, a text looks for a place that has to be read whatever happens. A long
    /// one looks at least so many times its own width to both sides.
    /// </summary>
    private const int FarLines = 12;
    private const int FarColumns = 2;

    private readonly List<Rect2> _rooms = [];

    /// <summary>What each side has written in this picture that others of it can share.</summary>
    private readonly List<(int Side, string Text, Rect2 Room)> _shared = [];

    /// <summary>Where one reads something about a squad in this picture, above itself or above somebody beside it.</summary>
    private readonly Dictionary<(int Squad, string Text), Rect2> _read = [];

    /// <summary>How many places everything has tried before the one that it has taken, in the picture before this one and in this one.</summary>
    private Dictionary<(int Squad, string Text), int> _before = [];
    private Dictionary<(int Squad, string Text), int> _tried = [];

    /// <summary>All places that are taken in this picture.</summary>
    public IReadOnlyList<Rect2> Rooms => _rooms;

    /// <summary>The plate behind a line of text.</summary>
    /// <param name="at">The left end of the line on which the letters stand.</param>
    /// <param name="size">Of the letters.</param>
    public static Rect2 PlateOf(Vector2 at, float wide, int size) => new(at.X - 4, at.Y - size, wide + 8, size + 5);

    /// <summary>A new picture begins.</summary>
    public void Clear()
    {
        _rooms.Clear();
        _shared.Clear();
        _read.Clear();
        (_before, _tried) = (_tried, _before);
        _tried.Clear();
    }

    /// <summary>Takes exactly this place, for something that never moves. Whatever comes later goes around it.</summary>
    public void Keep(Rect2 room) => _rooms.Add(room);

    /// <summary>Where one reads a text about a squad in this picture, or null if there was no room for it.</summary>
    public Rect2? ReadAt(int squad, string text) => _read.TryGetValue((squad, text), out Rect2 room) ? room : null;

    /// <summary>
    /// Takes the closest place for a text that is free of others, and of those places one that hides no banner, or as little of them
    /// as it can. Whatever comes first stays closest to its squad.
    /// </summary>
    /// <param name="wanted">Where it belongs.</param>
    /// <param name="stage">It never goes above its upper edge.</param>
    /// <param name="hides">How much of the banners a place would hide. Below where it belongs the banner of the squad itself counts too.</param>
    /// <param name="side">Whose squads can share it if they stand beside each other. Null if every squad needs its own.</param>
    /// <param name="isNeeded">
    /// Whether it has to be read whatever happens. Then it also goes farther away, and to the sides. It is only shared where even that is full.
    /// </param>
    /// <returns>How far it has to move. Null if it is not written, because there is no room or because a squad beside this one says it already.</returns>
    public Vector2? Take(Rect2 wanted, int squad, string text, Rect2 stage, Func<Rect2, bool, float> hides, int? side = null, bool isNeeded = false)
    {
        int above = 0;
        while (above < MostLines && At(above + 1).Position.Y >= stage.Position.Y)
        {
            above++;
        }

        int last = above == MostLines ? above : above + MostLines;
        int before = _before.GetValueOrDefault((squad, text));

        // Whatever had no place in the last picture only comes back where there is room to spare. All others rather stand close than go.
        int? best = Closest(needsSpare: true, out Rect2? beside);
        if (beside is { } same)
        {
            (_tried[(squad, text)], _read[(squad, text)]) = (1, same);
            return null;
        }

        best ??= before <= last ? Closest(needsSpare: false, out _) : null;
        _tried[(squad, text)] = best ?? last + 1;
        if (best is null && !isNeeded)
        {
            return null;
        }

        if ((best is { } number ? PlaceOf(number) : AnywhereAround(wanted, stage)) is not { } room)
        {
            // So many have to be read that all around is full of them. One more on top would only make two unreadable.
            if (side is { } own && SaidWithin(own, ColumnsFor(wanted), FarLines) is { } nearby)
            {
                _read[(squad, text)] = nearby;
            }

            return null;
        }

        _rooms.Add(room);
        _read[(squad, text)] = room;
        if (side is { } whose)
        {
            _shared.Add((whose, text, room));
        }

        return room.Position - wanted.Position;

        // The first place that hides nothing, or the one that hides the least. Null if words lie on all of them. If the text cannot stand
        // where it belongs, but beside that somebody of the same side says it already, that one is enough.
        int? Closest(bool needsSpare, out Rect2? saidBeside)
        {
            saidBeside = null;
            (int? closest, float least) = (null, float.MaxValue);
            for (int place = 0; place <= last && least > 0; place++)
            {
                Rect2 tried = needsSpare && place < before ? PlaceOf(place).Grow(Spare) : PlaceOf(place);
                bool isFree = !_rooms.Exists(other => other.Intersects(tried));
                float hidden = isFree ? hides(tried, place > above) : float.MaxValue;
                if (hidden < least)
                {
                    (closest, least) = (place, hidden);
                }

                if (place == 0 && hidden > 0 && !isNeeded && side is { } mine && SaidWithin(mine, 0.5f, 2) is { } said)
                {
                    saidBeside = said;
                    return null;
                }
            }

            return closest;
        }

        Rect2? SaidWithin(int mine, float columns, int lines)
        {
            Rect2 around = wanted.GrowIndividual(columns * wanted.Size.X, lines * LineHeight, columns * wanted.Size.X, lines * LineHeight);
            return _shared.Where(other => other.Side == mine && other.Text == text && other.Room.Intersects(around)).Select(other => (Rect2?)other.Room).FirstOrDefault();
        }

        Rect2 PlaceOf(int number) => At(number <= above ? number : above - number);

        Rect2 At(int line) => new(wanted.Position - new Vector2(0, line * LineHeight), wanted.Size);
    }

    /// <summary>The closest place on the field that nothing else has taken, or null.</summary>
    private Rect2? AnywhereAround(Rect2 wanted, Rect2 stage) => Enumerable.Range(-FarLines, (2 * FarLines) + 1)
        .SelectMany(line => Enumerable.Range(-ColumnsFor(wanted), (2 * ColumnsFor(wanted)) + 1).Select(column => new Vector2(column * (wanted.Size.X + 2), line * LineHeight)))
        .OrderBy(away => away.LengthSquared())
        .Select(away => new Rect2(wanted.Position + away, wanted.Size))
        .Where(room => stage.Encloses(room) && !_rooms.Exists(other => other.Intersects(room)))
        .Select(room => (Rect2?)room)
        .FirstOrDefault();

    private static int ColumnsFor(Rect2 wanted) => Math.Max(FarColumns, (int)(FarLines * LineHeight / (wanted.Size.X + 2)));
}
