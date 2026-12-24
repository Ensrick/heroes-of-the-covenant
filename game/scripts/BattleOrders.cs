using Covenant.Core.Battles;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Shows on the ground what the squads of the player have been told: a line of dashes to where they go or whom they go for.
/// It also answers every new order where it was given. All of it is only a picture.
/// </summary>
internal sealed class BattleOrders(Brush brush)
{
    private const float DashLength = 0.5f;
    private const float DashGap = 0.35f;
    private const float DashWidth = 0.11f;

    /// <summary>How fast the dashes move towards the goal, in tiles per second. So one sees who goes where, also while paused.</summary>
    private const float DashSpeed = 0.7f;

    /// <summary>The line leaves the figures at both of its ends alone.</summary>
    private const float RoomAroundASquad = 1.1f;
    private const float GoalRadius = 0.6f;
    private const float AnswerSeconds = 0.4f;

    private static readonly Color Edge = new(0.05f, 0.05f, 0.05f);
    private readonly List<(Vector2 At, BattleSquad? Squad, Color Color, float Age)> _answers = [];
    private float _wandered;

    /// <summary>How the field of the battle lies on the screen.</summary>
    public FieldTurn Turn { get; set; } = null!;

    /// <summary>How many orders are being answered at the moment.</summary>
    public int Answers => _answers.Count;

    /// <summary>White goes somewhere, orange fights on the way there, red attacks and gold casts.</summary>
    public static Color ColorOf(OrderKind order) => order switch
    {
        OrderKind.Advance => new Color("ff8a2a"),
        OrderKind.Attack => new Color("f0324a"),
        OrderKind.Cast => Colors.Gold,
        OrderKind.Retreat => new Color("b4b8bf"),
        _ => Colors.White,
    };

    /// <summary>Four wedges close in on what the player has clicked on.</summary>
    /// <param name="at">In tiles.</param>
    /// <param name="squad">Whom the order is about, or null for a point of the ground.</param>
    public void Answer(Vector2 at, BattleSquad? squad, OrderKind order) => _answers.Add((at, squad, ColorOf(order), 0));

    /// <param name="seconds">Of the player and not of the battle, because orders are given while it is paused.</param>
    public void Age(float seconds)
    {
        // On a slow computer an answer is still seen in several pictures.
        const float Longest = 0.05f;
        seconds = Math.Min(seconds, Longest);
        _wandered = Mathf.PosMod(_wandered + (seconds * DashSpeed), DashLength + DashGap);
        for (int index = 0; index < _answers.Count; index++)
        {
            _answers[index] = _answers[index] with { Age = _answers[index].Age + seconds };
        }

        _answers.RemoveAll(answer => answer.Age >= AnswerSeconds);
    }

    /// <param name="strength">From 0 to 1.</param>
    public void Draw(Battle battle, BattleSquad squad, float strength)
    {
        Vector2 from = Turn.TileOf(squad.Centre);
        Color color = ColorOf(squad.Order.Kind);
        switch (squad.Order.Kind)
        {
            case OrderKind.Move or OrderKind.Advance:
                Vector2 goal = Turn.TileOf(squad.Order.Destination);
                bool isAdvance = squad.Order.Kind == OrderKind.Advance;
                Dashes(from, goal, GoalRadius + 0.1f, color, strength, hasHeads: isAdvance);
                brush.Ring(goal, GoalRadius - 0.14f, GoalRadius + 0.05f, new Color(Edge, 0.35f * strength));
                brush.Ring(goal, GoalRadius - 0.09f, GoalRadius, new Color(color, strength));
                if (isAdvance)
                {
                    // Whoever gets there has their weapons ready.
                    Vector2 ahead = (goal - from).Normalized();
                    Wedge(goal - (ahead * 0.22f), ahead, 0.45f, color, strength);
                }

                break;
            case OrderKind.Attack or OrderKind.Cast when battle.Squads[squad.Order.TargetSquad] is { IsActive: true } target:
                Dashes(from, Turn.TileOf(target.Centre), RoomAroundASquad, color, strength, hasPoint: true);
                break;
            case OrderKind.Retreat:
                BattlePoint way = battle.Arena.EdgeOf(squad.Side).Select(BattlePoint.CentreOf).MinBy(squad.Centre.SquaredDistanceTo);
                Dashes(from, Turn.TileOf(way), 0, color, strength, hasPoint: true);
                break;
            default:
                break;
        }
    }

    /// <summary>On top of everybody, or a squad in the middle of a fight would hide what is said about it.</summary>
    public void DrawAnswers()
    {
        foreach ((Vector2 point, BattleSquad? squad, Color color, float age) in _answers)
        {
            if (squad is { IsActive: false })
            {
                continue;
            }

            float done = age / AnswerSeconds;
            (float far, float near) = squad is null ? (1.5f, 0.3f) : (2.6f, 1.4f);

            // Fast at first and slower at the end, and there they fade.
            float distance = Mathf.Lerp(near, far, (1 - done) * (1 - done));
            float strength = Math.Min(1, 3 * (1 - done));
            Vector2 at = squad is null ? point : Turn.TileOf(squad.Centre);
            for (int side = 0; side < 4; side++)
            {
                // Seen on the screen, they come from above, below, left and right.
                Vector2 way = Vector2.FromAngle((side + 0.5f) * Mathf.Pi / 2);
                Wedge(at + (way * distance), -way, 0.5f, color, strength);
            }
        }
    }

    /// <summary>A line of the player on the ground, that moves towards its goal.</summary>
    /// <param name="room">How far before the goal it ends, in tiles.</param>
    /// <param name="hasPoint">Whether it ends with a wedge that points at the goal.</param>
    /// <param name="hasHeads">Whether it is a row of arrowheads instead of dashes.</param>
    public void Dashes(Vector2 from, Vector2 to, float room, Color color, float strength, bool hasPoint = false, bool hasHeads = false)
    {
        Vector2 ahead = (to - from).Normalized();
        const float Point = 0.55f;
        float end = from.DistanceTo(to) - room;
        if (end < RoomAroundASquad + Point)
        {
            // They are there already.
            return;
        }

        if (hasPoint)
        {
            Wedge(from + (ahead * (end - Point)), ahead, Point, color, strength);
            end -= Point + 0.1f;
        }

        for (float start = RoomAroundASquad + _wandered - DashLength - DashGap; start < end; start += DashLength + DashGap)
        {
            (float first, float last) = (Math.Max(start, RoomAroundASquad), Math.Min(start + DashLength, end));
            if (hasHeads)
            {
                // A dash can begin or end in the middle, an arrowhead cannot.
                if (first == start && last < end)
                {
                    Wedge(from + (ahead * first), ahead, DashLength, color, strength);
                }
            }
            else if (last - first > 0.04f)
            {
                Stripe(first - 0.03f, last + 0.03f, DashWidth + 0.07f, new Color(Edge, 0.4f * strength));
                Stripe(first, last, DashWidth, new Color(color, strength));
            }
        }

        void Stripe(float first, float last, float width, Color paint)
        {
            Vector2 aside = ahead.Orthogonal() * width / 2;
            brush.Quad(View(from + (ahead * first) - aside), View(from + (ahead * first) + aside), View(from + (ahead * last) + aside), View(from + (ahead * last) - aside), paint, paint);
        }
    }

    /// <summary>How far somebody can cast a spell.</summary>
    public void Reach(Vector2 centre, float radius, Color color)
    {
        const int Steps = 90;
        const float Half = 0.035f;
        for (int step = 0; step < Steps; step++)
        {
            (Vector2 from, Vector2 to) = (Vector2.FromAngle(step * Mathf.Tau / Steps), Vector2.FromAngle((step + 1) * Mathf.Tau / Steps));
            Piece(from, to, Half + 0.035f, new Color(Edge, 0.35f));
            Piece(from, to, Half, new Color(color, 0.9f));
        }

        void Piece(Vector2 from, Vector2 to, float half, Color paint) => brush.Quad(
            View(centre + (from * (radius - half))), View(centre + (from * (radius + half))), View(centre + (to * (radius + half))), View(centre + (to * (radius - half))), paint, paint);
    }

    /// <param name="end">The middle of its blunt end.</param>
    private void Wedge(Vector2 end, Vector2 ahead, float length, Color color, float strength)
    {
        Triangle(end - (ahead * 0.06f), length + 0.16f, length + 0.14f, new Color(Edge, 0.45f * strength));
        Triangle(end, length, length, new Color(color, strength));

        void Triangle(Vector2 middle, float high, float wide, Color paint)
        {
            // Flat on the tilted ground it would lean to one side, and nobody could see where it points.
            Vector2 back = View(middle);
            Vector2 tip = View(middle + (ahead * high));
            Vector2 aside = (tip - back).Orthogonal() * (wide / high * 0.42f);
            brush.Quad(back - aside, back + aside, tip, tip, paint, paint);
        }
    }

    private static Vector2 View(Vector2 tile) => Ground.ToView(tile.X, tile.Y);
}
