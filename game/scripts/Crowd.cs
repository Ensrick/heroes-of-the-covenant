using Godot;

namespace Covenant.Game;

/// <summary>
/// Where people are drawn. Those who fight each other stand so close that from above one would hide the other, so the drawing
/// pushes them apart a little, mostly sideways as it is seen on the screen. No rule knows about it.
/// </summary>
/// <remarks>
/// Whoever stands is never moved: the place of a figure in the picture only shifts while it walks or is pushed by itself, and
/// never by more than half of that way. So nobody slides over the ground, nobody trembles, and nothing moves in a paused battle.
/// </remarks>
/// <param name="sides">Which side each of the figures is on.</param>
/// <param name="radii">How much room each of them takes up, in tiles.</param>
/// <param name="at">Where they stand in the beginning.</param>
/// <param name="rocks">The middles of the tiles on which nobody can stand.</param>
/// <param name="size">Of the battlefield.</param>
internal sealed class Crowd(int[] sides, float[] radii, Vector2[] at, Vector2[] rocks, Vector2 size)
{
    /// <summary>Nobody is drawn farther than this from where they are, in tiles.</summary>
    public const float Most = 0.5f;

    /// <summary>So much of the way that somebody walks may go to the side.</summary>
    private const float Share = 0.5f;

    /// <summary>Feet of people who fight each other should be so far apart in the picture, as a part of how wide the two are together.</summary>
    private const float Wanted = 1.5f;

    /// <summary>From above, one tile to the back looks half as long as one to the side.</summary>
    private const float Flat = 0.5f;
    private const float RockRadius = 0.42f;

    /// <summary>Whoever is farther away than this along one of the two edges of the field makes no difference to somebody.</summary>
    private const float Far = 3.5f;

    /// <summary>
    /// The field in squares that are as wide as that, with everybody and every rock that is in them. Nobody has to look beyond the
    /// squares around their own, or large battles would take a computer longer than one picture may take.
    /// </summary>
    private readonly int _columns = Mathf.FloorToInt(size.X / Far) + 1;
    private readonly List<int>[] _people = [.. Enumerable.Range(0, SquaresOf(size)).Select(_ => new List<int>())];
    private readonly Vector2[][] _rocks = [.. Enumerable.Range(0, SquaresOf(size)).Select(square => Array.FindAll(rocks, rock => SquareOf(rock, size) == square))];

    private Vector2[] _at = [.. at];
    private Vector2[] _aside = new Vector2[at.Length];
    private Vector2[] _step = new Vector2[at.Length];

    /// <summary>Whom the last call of <see cref="Move"/> left out. They hide nobody.</summary>
    private bool[] _isGone = new bool[at.Length];

    /// <summary>Where somebody is drawn.</summary>
    public Vector2 PlaceOf(int figure) => _at[figure] + _aside[figure];

    /// <summary>How far that is from where they stand.</summary>
    public Vector2 AsideOf(int figure) => _aside[figure];

    /// <summary>How far somebody has walked since the last picture.</summary>
    public Vector2 StepOf(int figure) => _step[figure];

    /// <summary>Takes in a squad that has come later. Its figures get the next numbers.</summary>
    /// <param name="places">Where they stand in the beginning.</param>
    public void Add(int side, float radius, IReadOnlyCollection<Vector2> places)
    {
        sides = [.. sides, .. places.Select(_ => side)];
        radii = [.. radii, .. places.Select(_ => radius)];
        _at = [.. _at, .. places];
        Array.Resize(ref _aside, _at.Length);
        Array.Resize(ref _step, _at.Length);
        Array.Resize(ref _isGone, _at.Length);
    }

    /// <param name="places">Where everybody is now.</param>
    /// <param name="isGone">Whoever has fallen or left.</param>
    public void Move(ReadOnlySpan<Vector2> places, Predicate<int> isGone)
    {
        Array.ForEach(_people, square => square.Clear());
        for (int figure = 0; figure < _at.Length; figure++)
        {
            _step[figure] = places[figure] - _at[figure];
            _at[figure] = places[figure];
            _isGone[figure] = isGone(figure);
            if (!_isGone[figure])
            {
                _people[SquareOf(_at[figure], size)].Add(figure);
            }
        }

        for (int figure = 0; figure < _at.Length; figure++)
        {
            float way = _step[figure].Length();
            if (way > 0 && !_isGone[figure])
            {
                _aside[figure] = (_aside[figure] + Shift(figure).LimitLength(way * Share)).LimitLength(Most);
            }
        }
    }

    /// <summary>Where the picture of somebody has to go, so that it hides nobody of the other side and is not farther away than it must be.</summary>
    private Vector2 Shift(int figure)
    {
        Vector2 place = PlaceOf(figure);

        // Without a reason it slowly comes back.
        Vector2 shift = _aside[figure] * -0.15f;
        int own = SquareOf(_at[figure], size);
        for (int down = -1; down <= 1; down++)
        {
            for (int across = -1; across <= 1; across++)
            {
                int square = own + (down * _columns) + across;
                int column = (own % _columns) + across;
                if (column < 0 || column >= _columns || square < 0 || square >= _people.Length)
                {
                    continue;
                }

                foreach (int other in _people[square])
                {
                    shift += other == figure ? Vector2.Zero : ShiftFrom(figure, place, other);
                }

                foreach (Vector2 rock in _rocks[square])
                {
                    shift += Away(place - rock, Math.Min(RockRadius + radii[figure], (_at[figure] - rock).Length()));
                }
            }
        }

        Vector2 edge = new(radii[figure], radii[figure]);
        return shift + place.Clamp(edge.Min(_at[figure]), (size - edge).Max(_at[figure])) - place;
    }

    /// <param name="place">Where the first of the two is drawn.</param>
    private Vector2 ShiftFrom(int figure, Vector2 place, int other)
    {
        Vector2 between = _at[figure] - _at[other];
        if (Math.Abs(between.X) > Far || Math.Abs(between.Y) > Far)
        {
            return Vector2.Zero;
        }

        Vector2 apart = place - PlaceOf(other);
        float touch = radii[figure] + radii[other];
        if (sides[figure] == sides[other])
        {
            // Friends come no closer to each other than they are.
            return Away(apart, Math.Min(touch, between.Length()));
        }

        // As it looks on the screen: to the right, and to the front.
        (float right, float front) = ((apart.X - apart.Y) / Mathf.Sqrt2, (apart.X + apart.Y) / Mathf.Sqrt2);
        float room = touch * Wanted;
        float missing = (room * room) - (front * Flat * front * Flat);
        if (missing <= right * right)
        {
            return Vector2.Zero;
        }

        int way = right != 0 ? Math.Sign(right) : figure > other ? 1 : -1;
        float more = 0.5f * ((MathF.Sqrt(missing) * way) - right);
        return new Vector2(more, -more) / Mathf.Sqrt2;
    }

    private static int SquaresOf(Vector2 size) => (Mathf.FloorToInt(size.X / Far) + 1) * (Mathf.FloorToInt(size.Y / Far) + 1);

    private static int SquareOf(Vector2 at, Vector2 size)
    {
        at = at.Clamp(Vector2.Zero, size);
        return (Mathf.FloorToInt(at.Y / Far) * (Mathf.FloorToInt(size.X / Far) + 1)) + Mathf.FloorToInt(at.X / Far);
    }

    /// <summary>The way out of something that is closer than this.</summary>
    private static Vector2 Away(Vector2 apart, float least)
    {
        float length = apart.Length();
        return length < least && length > 0.001f ? apart * ((least - length) / length) : Vector2.Zero;
    }
}
