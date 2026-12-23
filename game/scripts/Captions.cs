using Godot;

namespace Covenant.Game;

/// <summary>
/// The places of all texts and signs that stand above squads in one picture of a battle. Whatever would lie on another one of
/// them, or on the banner of somebody else, moves up a few lines until it is free. All sizes are in points of the screen.
/// </summary>
internal sealed class Captions
{
    /// <summary>From one line to the next, so that their plates touch each other.</summary>
    public const int LineHeight = 20;

    /// <summary>Farther up nobody would know any more to which squad it belongs.</summary>
    private const int MostLines = 4;

    /// <summary>So much more room there has to be before something moves down again. Otherwise it would jump with every step of a squad.</summary>
    private const float Spare = 8;

    private readonly List<Rect2> _rooms = [];

    /// <summary>How many lines everything has moved up, in the picture before this one and in this one.</summary>
    private Dictionary<(int Squad, string Text), int> _before = [];
    private Dictionary<(int Squad, string Text), int> _lines = [];

    /// <summary>All places that are taken in this picture.</summary>
    public IReadOnlyList<Rect2> Rooms => _rooms;

    /// <summary>The plate behind a line of text.</summary>
    /// <param name="at">The left end of the line on which the letters stand.</param>
    /// <param name="size">Of the letters.</param>
    public static Rect2 PlateOf(Vector2 at, float wide, int size) => new(at.X - 4, at.Y - size - 1, wide + 8, size + 6);

    /// <summary>A new picture begins.</summary>
    public void Clear()
    {
        _rooms.Clear();
        (_before, _lines) = (_lines, _before);
        _lines.Clear();
    }

    /// <summary>
    /// Takes the closest free place for something, or the one that hides the least where nothing is free. Whatever comes first
    /// stays closest to its squad.
    /// </summary>
    /// <param name="wanted">Where it belongs.</param>
    /// <param name="highest">It never goes above this line.</param>
    /// <param name="hides">How much of the banners of others a place would hide.</param>
    /// <returns>How far it has to move.</returns>
    public Vector2 Take(Rect2 wanted, int squad, string text, float highest, Func<Rect2, float> hides)
    {
        int before = _before.GetValueOrDefault((squad, text));
        (int best, float least) = (0, float.MaxValue);
        for (int line = 0; line <= MostLines && (line == 0 || At(line).Position.Y >= highest); line++)
        {
            Rect2 room = line < before ? At(line).Grow(Spare) : At(line);
            float hidden = _rooms.Sum(other => other.Intersection(room).Area) + hides(room);
            if (hidden < least)
            {
                (best, least) = (line, hidden);
            }

            if (hidden == 0)
            {
                break;
            }
        }

        _lines[(squad, text)] = best;
        _rooms.Add(At(best));
        return At(best).Position - wanted.Position;

        Rect2 At(int line) => new(wanted.Position - new Vector2(0, line * LineHeight), wanted.Size);
    }
}
