using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What stands on a banner beside the colour of the side.</summary>
internal enum SquadRank
{
    None,
    Champion,
    Lord,
}

/// <summary>
/// A small banner above every squad in the colour of its side, so that one sees at a glance who belongs to whom. Every way to
/// build has a cut of its own, and creatures and bandits carry a torn cloth. All sizes are in points of the screen.
/// </summary>
internal sealed class SquadBanners(Brush brush)
{
    /// <summary>From the head to the cloth. The bar of a squad that is hurt fits in between.</summary>
    private const float Pole = 11;

    /// <summary>What that bar needs below the cloth, and how wide it is for the cloth.</summary>
    private const float BarRoom = 9;
    private const float BarWidth = 1.25f;

    /// <summary>What the shield of a squad that holds its place needs above the banner.</summary>
    private const float ShieldRoom = 21;

    /// <summary>One banner that is this much closer to the back of the squad takes over from another one.</summary>
    private const float Better = 26;
    private static readonly Color Dark = new("15120f");
    private static readonly Color Wood = new("6e5236");
    private static readonly Color Gold = new("f2c94c");
    private static readonly Vector2[] Crown = [new(-7, 0), new(-8.5f, -8), new(-3.5f, -4), new(0, -10), new(3.5f, -4), new(8.5f, -8), new(7, 0)];

    /// <summary>Those that are seen, by their squads.</summary>
    private readonly Dictionary<int, Banner> _banners = [];

    /// <summary>Where the pole of a banner begins, how large its cloth is, and how high everything is that stands there.</summary>
    /// <param name="Top">Of the cloth or the sign over it, in its middle.</param>
    /// <param name="Bar">Where a squad that is hurt has the bar with its health. No other banner stands there.</param>
    internal readonly record struct Shown(Vector2 Head, Rect2 Cloth, Vector2 Top, Rect2? Bar)
    {
        /// <summary>The cloth together with the sign over it.</summary>
        public Rect2 Flag => new(Cloth.Position.X, Top.Y, Cloth.Size.X, Cloth.End.Y - Top.Y);
    }

    /// <summary>How the cloth of a side is cut. Null is for those who belong to nobody.</summary>
    internal static readonly HouseShape?[] Cuts = [HouseShape.Gabled, HouseShape.Longhouse, HouseShape.Roundhouse, null];

    /// <summary>The banner of a squad as it was drawn last, or null if it is not seen.</summary>
    public Shown? Of(int squad) => _banners.TryGetValue(squad, out Banner? banner) ? banner.Place : null;

    /// <summary>The squads whose banners are seen. Each one is drawn over those before it.</summary>
    public IEnumerable<int> InOrder => _banners.OrderBy(pair => pair.Value.Head.Y).ThenBy(pair => pair.Key).Select(pair => pair.Key);

    /// <summary>Whose banner is seen at a point of the screen, or null.</summary>
    /// <param name="near">A point so close beside it counts too.</param>
    public int? At(Vector2 screen, Predicate<int> isWanted, float near = 0) =>
        InOrder.Reverse().Where(squad => isWanted(squad) && _banners[squad].Place.Flag.Grow(near).HasPoint(screen)).Select(squad => (int?)squad).FirstOrDefault();

    /// <summary>How much of a part of the screen the banners cover with their bars, in points.</summary>
    /// <param name="except">The squad whose banner does not count, or null.</param>
    public float CoveredBy(Rect2 box, int? except) => _banners.Where(pair => pair.Key != except).Select(pair => pair.Value.Place)
        .Sum(banner => banner.Flag.Intersection(box).Area + (banner.Bar?.Intersection(box).Area ?? 0));

    /// <summary>Finds places for all banners, each above somebody of its squad and none on another one.</summary>
    /// <param name="squads">
    /// The heads of whoever is left of each squad, on the screen, how it is ranked, whether it has lost health, and whether
    /// a shield stands above its banner.
    /// </param>
    /// <param name="area">In it everything has to stay.</param>
    /// <param name="size">1 for the usual size.</param>
    /// <param name="seconds">Of the player, since the last picture.</param>
    public void Place(IReadOnlyList<(int Squad, SquadRank Rank, bool IsHurt, bool HasShield, IReadOnlyList<(int Figure, Vector2 Head)> Heads)> squads, Rect2 area, float size, float seconds)
    {
        Rect2 near = area.Grow(30);
        foreach ((int squad, SquadRank rank, bool isHurt, bool hasShield, IReadOnlyList<(int Figure, Vector2 Head)> all) in squads)
        {
            // Close by only a part of the squad may be seen, and then one of those carries it.
            (int Figure, Vector2 Head)[] heads = [.. all.Where(one => near.HasPoint(one.Head))];
            if (heads.Length == 0)
            {
                _banners.Remove(squad);
                continue;
            }

            if (!_banners.TryGetValue(squad, out Banner? banner))
            {
                _banners.Add(squad, banner = new Banner());
            }

            banner.Follow(heads, seconds);
            banner.High = (22 * size) + (rank == SquadRank.None ? 0 : 15 * size);
            banner.HasBar = isHurt;
            banner.HasShield = hasShield;
        }

        // Whoever stands in front keeps the lowest place, and the poles of the others grow above it.
        Vector2 cloth = new(24 * size, 22 * size);
        List<Rect2> placed = [];
        foreach (Banner banner in _banners.Values.OrderByDescending(banner => banner.Head.Y + (banner.Head.X * 0.001f)))
        {
            // The bar has a black edge.
            float wide = BarWidth * cloth.X;
            float shield = banner.HasShield ? ShieldRoom : 0;
            Vector2 needed = new(banner.HasBar ? wide + 2 : cloth.X, shield + banner.High + (banner.HasBar ? BarRoom : 0));
            Rect2 usual = new(banner.Head - new Vector2(needed.X / 2, Pole + needed.Y), needed);
            Rect2 wanted = Free(usual, isLeft: banner.Shift.X < 0);
            placed.Add(wanted);
            banner.MoveTo(wanted.Position - usual.Position, seconds);

            Rect2 room = Inside(new Rect2(usual.Position + banner.Shift, needed));
            Vector2 top = new(room.GetCenter().X, room.Position.Y + shield);
            Rect2 flag = new(top.X - (cloth.X / 2), top.Y + banner.High - cloth.Y, cloth);
            banner.Place = new Shown(banner.Head, flag, top, banner.HasBar ? new Rect2(top.X - (wide / 2), flag.End.Y + 3, wide, 4) : null);
        }

        // Above whatever is in the way. Where that ends at the upper edge, a banner leans aside, as little as possible, and rather
        // to the side where it leans already.
        Rect2 Free(Rect2 usual, bool isLeft)
        {
            const int Most = 24;
            for (int number = 0; number <= Most; number++)
            {
                // 0, then one step to each side, then two.
                bool isFirst = number % 2 == 1;
                float aside = (number + 1) / 2 * (cloth.X / 2) * (isFirst == isLeft ? -1 : 1);
                Rect2 place = Inside(new Rect2(usual.Position + new Vector2(aside, 0), usual.Size));
                while (placed.FindIndex(other => place.Intersects(other)) is >= 0 and var hit)
                {
                    place.Position = new Vector2(place.Position.X, placed[hit].Position.Y - place.Size.Y - 1);
                }

                if (Inside(place) == place)
                {
                    return place;
                }
            }

            return Inside(usual);
        }

        Rect2 Inside(Rect2 room)
        {
            Vector2 first = area.Position + new Vector2(3, 3);
            return new Rect2(room.Position.Clamp(first, (area.End - room.Size - new Vector2(3, 3)).Max(first)), room.Size);
        }
    }

    /// <param name="edge">Of the cloth, or null for the usual one.</param>
    /// <param name="strength">From 0 to 1.</param>
    public void Draw(int squad, SquadRank rank, HouseShape? cut, Color color, Color? edge, float strength)
    {
        if (Of(squad) is not { } shown)
        {
            return;
        }

        float size = shown.Cloth.Size.X / 24;
        Vector2 middle = shown.Cloth.GetCenter();

        // The pole ends at the head, and stands a little beside the cloth if that carries a flag.
        float pole = cut is HouseShape.Gabled ? 0 : -9 * size;
        Vector2 foot = new(shown.Head.X, Math.Max(shown.Head.Y - 1, shown.Cloth.End.Y));
        Vector2 top = new(middle.X + pole, shown.Cloth.Position.Y - (1 * size));
        Line(foot, top, 4, new Color(Dark, 0.85f * strength));
        Line(foot, top, 2, new Color(Wood.Lightened(0.2f), strength));
        Cloth(middle, size, cut, color, edge, strength);
        if (rank != SquadRank.None)
        {
            Sign(new Vector2(middle.X, shown.Cloth.Position.Y - (2 * size)), size, rank, strength);
        }
    }

    /// <summary>The ring around the feet of somebody, with a dark edge, so that it is seen on every ground. Those of nobody are broken.</summary>
    /// <param name="at">In tiles.</param>
    public static void Ring(Brush brush, Vector2 at, float radius, Color color, bool isBroken, float strength)
    {
        brush.Ring(at, radius - 0.125f, radius + 0.03f, new Color(0.05f, 0.04f, 0.03f, 0.62f * strength));
        if (!isBroken)
        {
            brush.Ring(at, radius - 0.1f, radius, new Color(color, strength));
            return;
        }

        const int Pieces = 6;
        color = new Color(color.Lightened(0.25f), strength);
        for (int piece = 0; piece < Pieces; piece++)
        {
            for (int step = 0; step < 3; step++)
            {
                Vector2 from = Vector2.FromAngle((piece + (step * 0.21f)) * Mathf.Tau / Pieces);
                Vector2 to = Vector2.FromAngle((piece + ((step + 1) * 0.21f)) * Mathf.Tau / Pieces);
                brush.Quad(On(from, radius - 0.1f), On(from, radius), On(to, radius), On(to, radius - 0.1f), color, color);
            }
        }

        Vector2 On(Vector2 way, float far) => Ground.ToView(at.X + (way.X * far), at.Y + (way.Y * far));
    }

    /// <summary>A crown for the lord and a star for every other champion.</summary>
    /// <param name="foot">The middle of its lower edge.</param>
    public void Sign(Vector2 foot, float size, SquadRank rank, float strength)
    {
        Color dark = new(Dark, strength);
        Color gold = new(Gold, strength);
        if (rank == SquadRank.Lord)
        {
            // Fans need a point from which all of the edge is seen.
            foreach ((float larger, Color color, Color high) in ((float, Color, Color)[])[(1.3f, dark, dark), (1, gold, new Color(Gold.Lightened(0.45f), strength))])
            {
                Vector2 middle = foot + new Vector2(0, -3 * size);
                brush.Fan(middle, high, [.. Crown.Select(point => (middle + ((point + new Vector2(0, 3)) * size * larger), color))]);
            }

            return;
        }

        Vector2 centre = foot - new Vector2(0, 6 * size);
        foreach ((float larger, Color color, Color high) in ((float, Color, Color)[])[(1.35f, dark, dark), (1, gold, new Color(Gold.Lightened(0.5f), strength))])
        {
            brush.Fan(centre, high, [.. Enumerable.Range(0, 10).Select(corner =>
                (centre + (Vector2.FromAngle((corner * Mathf.Tau / 10) - (Mathf.Pi / 2)) * size * larger * (corner % 2 == 0 ? 7.2f : 3.1f)), color))]);
        }
    }

    private void Cloth(Vector2 middle, float size, HouseShape? cut, Color color, Color? edge, float strength)
    {
        // Each of these is seen as a whole from the middle of the cloth. All of them are 24 wide and 22 high.
        Vector2[] shape = cut switch
        {
            // Hangs from a bar and ends in two points.
            HouseShape.Gabled => [new(-9, -10), new(9, -10), new(9, 3), new(8, 10.5f), new(4, 7), new(0, 3.5f), new(-4, 7), new(-8, 10.5f), new(-9, 3)],

            // A long triangle that flies to the side.
            HouseShape.Longhouse => [new(-9, -10), new(0, -8.5f), new(12, -5), new(7, 0), new(3, 4), new(-3, 8), new(-9, 10)],

            // Round, with two streamers.
            HouseShape.Roundhouse => [new(-9, -10), new(2, -10), new(6, -8), new(8.5f, -4), new(12, -1), new(8, 1.5f), new(11, 6), new(5, 6), new(1, 8), new(-9, 8.5f)],

            // Torn.
            _ => [new(-9, -10), new(-1, -8.5f), new(10, -9.5f), new(7, -5), new(11, -1), new(6, 1), new(9, 7), new(3, 5), new(0, 10), new(-3, 6), new(-9, 9)],
        };
        Color light = new(edge ?? color.Lightened(0.42f), strength);
        Layer(2.4f, new Color(Dark, strength), new Color(Dark, strength));
        Layer(edge is null ? 0.5f : 1.1f, light, light);
        Layer(-1.4f, new Color(color.Lightened(0.08f), strength), new Color(color.Darkened(0.16f), strength));
        if (cut is HouseShape.Gabled)
        {
            Vector2 bar = middle + (new Vector2(0, -10.5f) * size);
            Line(bar - new Vector2(11.5f * size, 0), bar + new Vector2(11.5f * size, 0), 4.4f, new Color(Dark, strength));
            Line(bar - new Vector2(10.5f * size, 0), bar + new Vector2(10.5f * size, 0), 2.2f, new Color(Wood.Lightened(0.35f), strength));
        }

        // Folds, so that it looks like cloth.
        Color fold = new(0, 0, 0, 0.16f * strength);
        Line(middle + (new Vector2(-3.2f, -7.5f) * size), middle + (new Vector2(-3.8f, 5) * size), 2 * size, fold);
        Line(middle + (new Vector2(2.6f, -7) * size), middle + (new Vector2(2.2f, 2.5f) * size), 1.6f * size, fold);

        void Layer(float wider, Color inner, Color outer)
        {
            Vector2 centre = new(-1, -2.5f);
            brush.Fan(middle + (centre * size), inner, [.. shape.Select(corner => (middle + ((corner + ((corner - centre).Normalized() * wider)) * size), outer))]);
        }
    }

    private void Line(Vector2 from, Vector2 to, float wide, Color color)
    {
        Vector2 aside = (to - from).Normalized().Orthogonal() * wide / 2;
        brush.Quad(from - aside, from + aside, to + aside, to - aside, color, color);
    }

    /// <summary>Follows the head that is seen highest near the middle of the squad, so that it covers nobody of its own.</summary>
    private sealed class Banner
    {
        private int _bearer = -1;
        private Vector2 _lag;
        private bool _isNew = true;

        public Vector2 Head { get; private set; }

        public float High { get; set; }

        public bool HasBar { get; set; }

        public bool HasShield { get; set; }

        /// <summary>From right above the head to where it is now, because another one stands in the way, or the edge of the field.</summary>
        public Vector2 Shift { get; private set; }

        public Shown Place { get; set; }

        /// <summary>It moves there within a moment. Whoever has just come stands there at once.</summary>
        public void MoveTo(Vector2 shift, float seconds)
        {
            Shift = _isNew ? shift : Shift.Lerp(shift, 1 - MathF.Exp(-9 * seconds));
            _isNew = false;
        }

        public void Follow((int Figure, Vector2 Head)[] heads, float seconds)
        {
            float middle = heads.Average(one => one.Head.X);
            (int Figure, Vector2 Head) best = heads.MinBy(one => ValueOf(one.Head));
            int now = -1;
            for (int number = 0; number < heads.Length; number++)
            {
                now = heads[number].Figure == _bearer ? number : now;
            }

            if (now < 0 || ValueOf(heads[now].Head) > ValueOf(best.Head) + Better)
            {
                // It goes over to somebody else within a moment, and does not jump.
                _lag = _bearer < 0 ? Vector2.Zero : Head - best.Head;
                _bearer = best.Figure;
            }
            else
            {
                best = heads[now];
            }

            _lag *= MathF.Exp(-7 * seconds);
            Head = best.Head + _lag;

            float ValueOf(Vector2 head) => head.Y + (0.6f * Math.Abs(head.X - middle));
        }
    }
}
