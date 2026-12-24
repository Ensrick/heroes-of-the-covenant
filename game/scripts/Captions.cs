using Godot;

namespace Covenant.Game;

/// <summary>
/// The places of all texts and signs that stand above squads in one picture of a battle. Whatever would lie on another one of
/// them, or on the banner of somebody else, moves up a few lines until it is free. At the upper edge of the field it moves down
/// instead. All sizes are in points of the screen.
/// </summary>
internal sealed class Captions
{
    /// <summary>From one line to the next, so that their plates touch each other.</summary>
    public const int LineHeight = 20;

    /// <summary>Farther away nobody would know any more to which squad it belongs.</summary>
    private const int MostLines = 4;

    /// <summary>So much more room there has to be before something moves back again. Otherwise it would jump with every step of a squad.</summary>
    private const float Spare = 8;

    private readonly List<Rect2> _rooms = [];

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
        (_before, _tried) = (_tried, _before);
        _tried.Clear();
    }

    /// <summary>Takes exactly this place, for something that never moves. Whatever comes later goes around it.</summary>
    public void Keep(Rect2 room) => _rooms.Add(room);

    /// <summary>
    /// Takes the closest free place for something, or the one that hides the least where nothing is free. Whatever comes first
    /// stays closest to its squad.
    /// </summary>
    /// <param name="wanted">Where it belongs.</param>
    /// <param name="highest">It never goes above this line.</param>
    /// <param name="hides">How much of the banners a place would hide. Below where it belongs the banner of the squad itself counts too.</param>
    /// <returns>How far it has to move.</returns>
    public Vector2 Take(Rect2 wanted, int squad, string text, float highest, Func<Rect2, bool, float> hides)
    {
        int above = 0;
        while (above < MostLines && At(above + 1).Position.Y >= highest)
        {
            above++;
        }

        int last = above == MostLines ? above : above + MostLines;
        int before = _before.GetValueOrDefault((squad, text));
        (int best, float least) = (0, float.MaxValue);
        for (int number = 0; number <= last; number++)
        {
            Rect2 room = number < before ? PlaceOf(number).Grow(Spare) : PlaceOf(number);
            float hidden = _rooms.Sum(other => other.Intersection(room).Area) + hides(room, number > above);
            if (hidden < least)
            {
                (best, least) = (number, hidden);
            }

            if (hidden == 0)
            {
                break;
            }
        }

        _tried[(squad, text)] = best;
        _rooms.Add(PlaceOf(best));
        return PlaceOf(best).Position - wanted.Position;

        Rect2 PlaceOf(int number) => At(number <= above ? number : above - number);

        Rect2 At(int line) => new(wanted.Position - new Vector2(0, line * LineHeight), wanted.Size);
    }
}
