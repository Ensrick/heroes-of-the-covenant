using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// What is seen for a moment when something happens in a battle: sparks where a blow lands, dust where somebody falls, arrows,
/// and what spells do. All of it is only a picture, and the battle never asks for it.
/// </summary>
internal sealed class BattleEffects(Brush brush)
{
    /// <summary>A fast battle has more blows than anyone can see. The oldest ones go first.</summary>
    private const int MostBursts = 150;
    private const int MostShotsInTheGround = 80;

    /// <summary>In a faster battle, effects still pass only this many times as fast as at its usual speed, or nobody could see them.</summary>
    private const float FastestEffects = 3;

    /// <summary>In seconds. On a slow computer an effect is still seen in several pictures.</summary>
    private const float LongestStep = 0.05f;
    private const float SpellSeconds = 0.8f;

    /// <summary>Many blows on one victim at the same time are seen as one, or nobody could see the victim.</summary>
    private const float NextBlowSeconds = 0.12f;
    private const float TellingSeconds = 2;

    /// <summary>How long arrows and javelins are, in tiles.</summary>
    private const float ArrowLength = 0.6f;
    private const float JavelinLength = 0.95f;
    private const float TrailLength = 0.7f;

    /// <summary>How high above the ground a shot begins, and how high it hits.</summary>
    private const float ShotFrom = 1.1f;
    private const float ShotTo = 0.8f;

    private static readonly Color Edge = new("1c1814");
    private static readonly Color Shaft = new("d8c79a");
    private static readonly Color Feather = new("f6f1e3");
    private static readonly Color Steel = new("c3cad2");

    private readonly List<Burst> _bursts = [];
    private readonly List<Shot> _shots = [];
    private readonly List<(Vector2 Tip, Vector2 Way, bool IsJavelin)> _inTheGround = [];
    private readonly List<Miracle> _spells = [];
    private readonly List<Telling> _tellings = [];
    private int _seed;

    private enum BurstKind
    {
        /// <summary>A blow that hurts somebody without armour.</summary>
        Wound,

        /// <summary>A blow that hurts somebody in armour.</summary>
        Sparks,
        Parry,
        Throw,
        Fall,
    }

    /// <summary>Colour of the dust of this ground.</summary>
    public Color Dust { get; set; }

    /// <summary>How large a pixel is, in points of the view.</summary>
    public float Pixel { get; set; } = 1;

    /// <summary>How many blows, parries and falls are seen now.</summary>
    public int Bursts => _bursts.Count;

    public int ShotsInTheAir => _shots.Count;

    public int ShotsInTheGround => _inTheGround.Count;

    /// <summary>From 0 to 1, how much of the last spell has been seen. 0 if there is none now.</summary>
    public float SpellSeen => _spells.Count > 0 ? _spells[^1].Age / SpellSeconds : 0;

    /// <summary>What the last spells have done, in words.</summary>
    public IEnumerable<Telling> Tellings => _tellings;

    /// <summary>Gold for spells that help and violet for those that hurt or weaken, like their buttons.</summary>
    public static Color ColorOf(SpellDef spell) => spell.Target == SpellTarget.Friend ? Colors.Gold : Colors.MediumPurple.Lightened(0.15f);

    /// <param name="at">Where the blow has landed, in tiles from the feet of the victim.</param>
    /// <param name="way">Where it went, on the ground.</param>
    public void Hurt(BattleActor victim, Vector3 at, Vector2 way) => Add(victim.Look.Armoured ? BurstKind.Sparks : BurstKind.Wound, at, way, victim);

    /// <param name="at">Where it has met the blow, in tiles from its feet.</param>
    public void Parry(BattleActor victim, Vector3 at) => Add(BurstKind.Parry, at, default, victim);

    /// <summary>Somebody is thrown back or off their feet.</summary>
    public void Throw(Vector2 at) => Add(BurstKind.Throw, new Vector3(at.X, at.Y, 0), default);

    /// <summary>Somebody hits the ground.</summary>
    public void Fall(Vector2 at) => Add(BurstKind.Fall, new Vector3(at.X, at.Y, 0), default);

    /// <param name="victim">Who will be hit, wherever they go until then. Null for a shot that misses.</param>
    /// <param name="to">Where it goes, in tiles.</param>
    public void Shoot(Vector2 from, Vector2 to, BattleActor? victim, double seconds, bool isJavelin) => _shots.Add(new Shot(from, to, victim, 0, seconds, isJavelin));

    /// <param name="middles">Of the squads that it reaches, in tiles.</param>
    /// <param name="feet">Where everybody stands whom it reaches.</param>
    public void Cast(SpellDef spell, Vector2[] middles, Vector2[] feet) => _spells.Add(new Miracle(spell, middles, feet, _seed++, 0));

    /// <summary>Says above a squad what has happened to it.</summary>
    /// <param name="at">Where it was, if nobody of it is left.</param>
    public void Tell(BattleSquad squad, Vector2 at, string text, Color color)
    {
        _tellings.RemoveAll(telling => telling.Squad == squad);
        _tellings.Add(new Telling(squad, at, text, color, 0));
    }

    /// <param name="battle">Seconds that have passed in the battle. None while it is paused, and everything stays as it is.</param>
    /// <param name="player">Seconds that have passed for the player.</param>
    public void Age(double battle, double player)
    {
        if (battle <= 0)
        {
            return;
        }

        for (int index = _shots.Count - 1; index >= 0; index--)
        {
            Shot shot = _shots[index];
            shot = shot with { Age = shot.Age + battle, To = shot.Victim?.At ?? shot.To };
            _shots[index] = shot;
            if (shot.Age >= shot.Life)
            {
                _shots.RemoveAt(index);
                if (shot.Victim is null)
                {
                    _inTheGround.Add((shot.To, (shot.To - shot.From).Normalized(), shot.IsJavelin));
                }
            }
        }

        if (_inTheGround.Count > MostShotsInTheGround)
        {
            _inTheGround.RemoveRange(0, _inTheGround.Count - MostShotsInTheGround);
        }

        float step = (float)Math.Min(battle, Math.Min(player * FastestEffects, LongestStep));
        for (int index = 0; index < _bursts.Count; index++)
        {
            _bursts[index] = _bursts[index] with { Age = _bursts[index].Age + step };
        }

        _bursts.RemoveAll(burst => burst.Age >= LifeOf(burst.Kind));
        for (int index = 0; index < _spells.Count; index++)
        {
            _spells[index] = _spells[index] with { Age = _spells[index].Age + step };
        }

        _spells.RemoveAll(spell => spell.Age >= SpellSeconds);
        for (int index = 0; index < _tellings.Count; index++)
        {
            _tellings[index] = _tellings[index] with { Age = _tellings[index].Age + (float)player };
        }

        _tellings.RemoveAll(telling => telling.Age >= TellingSeconds);
    }

    /// <summary>From 0 to 1. A text rises a little and fades at its end.</summary>
    public static (float Rise, float Strength) ShapeOf(Telling telling) => (telling.Age / TellingSeconds, Math.Clamp((TellingSeconds - telling.Age) / 0.4f, 0, 1));

    /// <summary>What lies on the ground, below everybody.</summary>
    public void DrawBelow()
    {
        foreach ((Vector2 tip, Vector2 way, bool isJavelin) in _inTheGround)
        {
            Vector2 back = tip - (way * (isJavelin ? 0.45f : 0.26f));
            brush.Quad(View(tip, 0), View(tip + new Vector2(0.03f, -0.03f), 0), View(back + new Vector2(0.3f, -0.05f), 0), View(back + new Vector2(0.25f, 0), 0), new Color(0, 0, 0, 0.3f), new Color(0, 0, 0, 0));
            Arrow(View(back, isJavelin ? 0.62f : 0.42f), View(tip, 0), isJavelin, isInTheGround: true);
        }

        foreach (Burst burst in _bursts.Where(burst => burst.Kind is BurstKind.Throw or BurstKind.Fall))
        {
            Cloud(burst, burst.Age / LifeOf(burst.Kind));
        }

        foreach (Miracle spell in _spells)
        {
            float done = spell.Age / SpellSeconds;
            Color color = ColorOf(spell.Spell);
            foreach (Vector2 middle in spell.Middles)
            {
                brush.Disc(middle, 1.9f, new Color(color, 0.6f * (1 - done)), new Color(color, 0));
                if (spell.Spell.Damage > 0)
                {
                    brush.Disc(middle, 1.5f, new Color(1, 1, 1, Math.Max(0, 0.9f - (3 * done))), new Color(color, 0));
                }

                // What helps or hurts spreads, and what weakens closes in.
                float radius = 1.9f * (IsWeakening(spell.Spell) ? 1 - done : MathF.Sqrt(done));
                brush.Ring(middle, radius, radius + 0.12f, new Color(color, 1 - done));
            }
        }
    }

    /// <summary>What is in the air, on top of everybody.</summary>
    public void DrawAbove()
    {
        foreach (Shot shot in _shots)
        {
            Draw(shot);
        }

        foreach (Burst burst in _bursts)
        {
            float done = burst.Age / LifeOf(burst.Kind);

            // In a fast battle the victim would otherwise run away from it.
            Vector2 at = Ground.ToView(burst.At + (burst.Victim is { } victim ? new Vector3(victim.At.X, victim.At.Y, 0) : Vector3.Zero));
            switch (burst.Kind)
            {
                case BurstKind.Wound:
                    Splash(burst, at, done, new Color("e2452f"), new Color("ffd8bd"));
                    break;
                case BurstKind.Sparks:
                    Splash(burst, at, done, new Color("ffdf80"), Colors.White);
                    break;
                case BurstKind.Parry:
                    Puff(at, 15, new Color(1, 0.95f, 0.75f, 0.5f * (1 - done)));
                    Star(at, 17 * (0.6f + (0.4f * done)), Mathf.Pi / 4, new Color(1, 1, 1, 1 - (done * done)));
                    break;
            }
        }

        foreach (Miracle spell in _spells)
        {
            if (spell.Spell.Damage > 0)
            {
                Bolts(spell);
            }
            else
            {
                Streaks(spell);
            }
        }
    }

    private static bool IsWeakening(SpellDef spell) => spell.Target == SpellTarget.Foe && spell.Damage == 0;

    private static float LifeOf(BurstKind kind) => kind switch
    {
        BurstKind.Throw => 0.4f,
        BurstKind.Fall => 0.5f,
        _ => 0.24f,
    };

    private void Add(BurstKind kind, Vector3 at, Vector2 way, BattleActor? victim = null)
    {
        if (victim is not null && _bursts.Exists(burst => burst.Victim == victim && burst.Age < NextBlowSeconds))
        {
            return;
        }

        if (_bursts.Count >= MostBursts)
        {
            _bursts.RemoveAt(0);
        }

        _bursts.Add(new Burst(kind, at, way, victim, _seed++, 0));
    }

    /// <summary>A bright point where the blow lands, and drops or sparks that fly from there.</summary>
    private void Splash(Burst burst, Vector2 at, float done, Color color, Color light)
    {
        if (done < 0.6f)
        {
            Star(at, 12 * (1 - (done / 0.6f)) + 3, 0.4f + Part(burst.Seed, 0), new Color(light, 0.95f));
        }

        Vector2 back = burst.Way == Vector2.Zero ? Vector2.Up : -(View(burst.Way, 0)).Normalized();
        for (int spark = 0; spark < 7; spark++)
        {
            // Most of them fly back to where the blow came from, and all of them come down again.
            Vector2 way = (back.Rotated((Part(burst.Seed, spark + 1) - 0.5f) * 2.6f) + (Vector2.Up * 0.55f)).Normalized();
            float far = (10 + (24 * Part(burst.Seed, spark + 11))) * (1 - ((1 - done) * (1 - done)));
            Vector2 head = at + (way * far) + new Vector2(0, 13 * done * done);
            Vector2 aside = way.Orthogonal() * (0.7f + (1.5f * (1 - done)));
            Vector2 tail = head - (way * (4 + (8 * (1 - done))));
            Color paint = new(color, 1 - (done * done));
            brush.Quad(tail, tail, head + aside, head - aside, new Color(paint, 0), paint);
        }
    }

    /// <summary>Dust that rolls away from somebody who falls or is thrown back.</summary>
    private void Cloud(Burst burst, float done)
    {
        const int Puffs = 9;
        float far = Mathf.Lerp(0.25f, burst.Kind == BurstKind.Throw ? 1.15f : 0.9f, 1 - ((1 - done) * (1 - done)));
        for (int puff = 0; puff < Puffs; puff++)
        {
            Vector2 at = new Vector2(burst.At.X, burst.At.Y) + (Vector2.FromAngle((puff + Part(burst.Seed, puff)) * Mathf.Tau / Puffs) * far);
            Puff(View(at, 0.08f + (0.18f * done)), 9 + (11 * done) + (5 * Part(burst.Seed, puff + 9)), new Color(Dust, 0.6f * (1 - done)));
        }
    }

    /// <summary>An arrow or a javelin flies in an arc, with its shadow below it and a trail behind it.</summary>
    private void Draw(Shot shot)
    {
        float distance = Math.Max(0.1f, shot.From.DistanceTo(shot.To));
        float end = shot.Victim is null ? 0 : ShotTo;
        float part = (float)(shot.Age / shot.Life);
        float length = (shot.IsJavelin ? JavelinLength : ArrowLength) / distance;
        float half = Math.Max(1, 0.8f * Pixel);
        Vector2 aside = OnTheGround(part) - OnTheGround(part - length);
        aside = aside.Normalized().Orthogonal() * half * 1.3f;
        brush.Quad(OnTheGround(part - length) - aside, OnTheGround(part - length) + aside, OnTheGround(part) + aside, OnTheGround(part) - aside, new Color(0, 0, 0, 0.12f), new Color(0, 0, 0, 0.32f));

        const int Steps = 4;
        float trail = TrailLength / distance / Steps;
        for (int step = 0; step < Steps; step++)
        {
            (Vector2 near, Vector2 far) = (At(part - (length * 0.8f) - (step * trail)), At(part - (length * 0.8f) - ((step + 1) * trail)));
            Vector2 wide = (near - far).Normalized().Orthogonal() * half * 1.2f;
            brush.Quad(near - wide, near + wide, far + wide, far - wide, Pale(step), Pale(step + 1));
        }

        Arrow(At(part - length), At(part), shot.IsJavelin, isInTheGround: false);

        Vector2 OnTheGround(float along) => View(shot.From.Lerp(shot.To, Math.Clamp(along, 0, 1)), 0);

        Vector2 At(float along)
        {
            // Nothing of it is seen behind the shooter.
            along = Math.Max(along, 0);
            return View(shot.From.Lerp(shot.To, along), Mathf.Lerp(ShotFrom, end, along) + (distance * 0.5f * along * (1 - along)));
        }

        static Color Pale(int step) => new(1, 0.97f, 0.86f, 0.5f * (1 - ((float)step / Steps)));
    }

    /// <summary>A light shaft with a dark edge, so that it can be seen on any ground.</summary>
    private void Arrow(Vector2 tail, Vector2 head, bool isJavelin, bool isInTheGround)
    {
        Vector2 way = head - tail;
        if (way.LengthSquared() < 1)
        {
            return;
        }

        Vector2 ahead = way.Normalized();
        float half = Math.Max(1, 0.8f * Pixel) * (isJavelin ? 1.25f : 1);
        Vector2 aside = ahead.Orthogonal();
        Stripe(tail - ahead, head + ahead, half + Math.Max(0.9f, 0.8f * Pixel), Edge);
        Stripe(tail, head, half, Shaft);
        if (!isInTheGround)
        {
            Vector2 neck = head - (ahead * (isJavelin ? 11 : 7));
            Vector2 tip = head + (ahead * 3);
            brush.Quad(neck - (aside * half * 3), neck + (aside * half * 3), tip, tip, Edge, Edge);
            brush.Quad(neck - (aside * half * 1.9f) + ahead, neck + (aside * half * 1.9f) + ahead, tip - ahead, tip - ahead, Steel, Steel);
        }

        if (!isJavelin)
        {
            Vector2 front = tail + (ahead * 9);
            foreach (int side in (int[])[-1, 1])
            {
                Vector2 out1 = aside * side * half;
                Vector2 out2 = aside * side * half * 3.6f;
                brush.Quad(front + out1, front + out1, tail - (ahead * 3) + out2, tail + out1, Edge, Edge);
                brush.Quad(front - (ahead * 1.5f) + out1, front - (ahead * 1.5f) + out1, tail - (ahead * 1.6f) + (out2 * 0.8f), tail + (ahead * 0.6f) + out1, Feather, Feather);
            }
        }

        void Stripe(Vector2 from, Vector2 to, float wide, Color paint) => brush.Quad(from - (aside * wide), from + (aside * wide), to + (aside * wide), to - (aside * wide), paint, paint);
    }

    /// <summary>Jagged light from above strikes a few of those whom the spell reaches.</summary>
    private void Bolts(Miracle spell)
    {
        const float High = 260;
        const float Longest = 0.42f;
        const int Turns = 9;
        Color glow = ColorOf(spell.Spell);
        for (int bolt = 0; bolt < 3 * spell.Middles.Length; bolt++)
        {
            float age = spell.Age - (bolt % 3 * 0.1f);
            if (age < 0 || age > Longest)
            {
                continue;
            }

            // It flickers: every moment it takes another way to the same victim.
            float strength = 1 - (age / Longest * (age / Longest));
            int shape = spell.Seed + (100 * bolt) + (1000 * (int)(age / 0.07f));
            Vector2 foot = spell.Feet.Length == 0 ? spell.Middles[bolt / 3] : spell.Feet[(int)(Part(spell.Seed, bolt) * spell.Feet.Length)];
            Vector2 below = View(foot, 0.1f);
            Vector2 lean = new((Part(spell.Seed, bolt + 50) - 0.5f) * 150, -High);
            Vector2 before = below;
            for (int turn = 1; turn <= Turns; turn++)
            {
                float up = (float)turn / Turns;
                Vector2 next = below + (lean * up) + new Vector2((Part(shape, turn) - 0.5f) * 44, 0);

                // Only its upper end fades into the sky.
                float clear = strength * Math.Min(1, 2.2f * (1.05f - up));
                Glow(before, next, 15, new Color(glow, 0.55f * clear));
                Ray(before, next, 3.4f, new Color(glow, clear));
                Ray(before, next, 1.9f, new Color(1, 1, 1, clear));
                if (turn % 3 == 1)
                {
                    Vector2 end = before + new Vector2((Part(shape, turn + 60) - 0.5f) * 120, 30);
                    Ray(before, end, 1.3f, new Color(glow.Lightened(0.6f), 0.9f * clear));
                }

                before = next;
            }

            Puff(View(foot, 0.5f), 30 * strength, new Color(glow.Lightened(0.6f), 0.8f * strength));
        }

        void Glow(Vector2 from, Vector2 to, float half, Color paint)
        {
            Vector2 aside = (to - from).Normalized().Orthogonal() * half;
            brush.Quad(from, to, to + aside, from + aside, paint, new Color(paint, 0));
            brush.Quad(from, to, to - aside, from - aside, paint, new Color(paint, 0));
        }

        void Ray(Vector2 from, Vector2 to, float half, Color paint)
        {
            Vector2 aside = (to - from).Normalized().Orthogonal() * half;
            brush.Quad(from - aside, from + aside, to + aside, to - aside, paint, paint);
        }
    }

    /// <summary>Light that rises from everybody whom a spell helps, and sinks onto those whom it weakens.</summary>
    private void Streaks(Miracle spell)
    {
        float done = spell.Age / SpellSeconds;
        Color color = ColorOf(spell.Spell).Lightened(0.35f);
        for (int number = 0; number < spell.Feet.Length; number++)
        {
            for (int streak = 0; streak < 4; streak++)
            {
                int seed = spell.Seed + (number * 7);
                float own = Math.Clamp((done * 1.5f) - (0.5f * Part(seed, streak)), 0, 1);
                float strength = MathF.Sin(own * Mathf.Pi);
                Vector2 at = spell.Feet[number] + (Vector2.FromAngle((streak + Part(seed, streak + 5)) * Mathf.Tau / 4) * 0.34f);
                float low = 1.7f * (IsWeakening(spell.Spell) ? 1 - own : own);
                Vector2 wide = new(1.7f, 0);
                Color paint = new(color, strength);
                (Vector2 bottom, Vector2 top) = (View(at, low), View(at, low + 0.55f));
                (Color first, Color last) = IsWeakening(spell.Spell) ? (paint, new Color(paint, 0)) : (new Color(paint, 0), paint);
                brush.Quad(bottom - wide, bottom + wide, top + wide, top - wide, first, last);
            }
        }
    }

    /// <summary>Four long points.</summary>
    private void Star(Vector2 at, float size, float turn, Color color)
    {
        for (int point = 0; point < 4; point++)
        {
            Vector2 way = Vector2.FromAngle(turn + (point * Mathf.Pi / 2));
            Vector2 aside = way.Orthogonal() * size * 0.16f;
            brush.Quad(at - aside, at + aside, at + (way * size), at + (way * size), color, color);
        }
    }

    /// <summary>A round spot that fades out, upright on the screen.</summary>
    private void Puff(Vector2 at, float radius, Color color)
    {
        const int Corners = 10;
        Span<(Vector2 At, Color Color)> rim = stackalloc (Vector2, Color)[Corners];
        for (int corner = 0; corner < Corners; corner++)
        {
            Vector2 way = Vector2.FromAngle(corner * Mathf.Tau / Corners);
            rim[corner] = (at + new Vector2(way.X * radius, way.Y * radius * 0.75f), new Color(color, 0));
        }

        brush.Fan(at, color, rim);
    }

    private static Vector2 View(Vector2 tile, float above) => Ground.ToView(tile.X, tile.Y, above);

    /// <summary>From 0 to almost 1, and always the same for the same numbers.</summary>
    private static float Part(int seed, int number) => LandPainter.HashOf(seed, number) % 997 / 997f;

    /// <param name="Age">Seconds since it was said.</param>
    internal readonly record struct Telling(BattleSquad Squad, Vector2 At, string Text, Color Color, float Age);

    /// <param name="At">In tiles, from the feet of the victim if there is one.</param>
    private readonly record struct Burst(BurstKind Kind, Vector3 At, Vector2 Way, BattleActor? Victim, int Seed, float Age);

    private readonly record struct Shot(Vector2 From, Vector2 To, BattleActor? Victim, double Age, double Life, bool IsJavelin);

    private readonly record struct Miracle(SpellDef Spell, Vector2[] Middles, Vector2[] Feet, int Seed, float Age);
}
