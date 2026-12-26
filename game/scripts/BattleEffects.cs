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

    /// <summary>A crowd that throws can have more shots burst at once than anyone can see. Nobody casts that many spells.</summary>
    private const int MostSpells = 40;

    /// <summary>In a faster battle, effects still pass only this many times as fast as at its usual speed, or nobody could see them.</summary>
    private const float FastestEffects = 3;

    /// <summary>In seconds. On a slow computer an effect is still seen in several pictures.</summary>
    private const float LongestStep = 0.05f;

    /// <summary>Many blows on one victim at the same time are seen as one, or nobody could see the victim.</summary>
    private const float NextBlowSeconds = 0.12f;
    private const float TellingSeconds = 2;

    /// <summary>How long the damage of a critical hit can be read, and of how many at once.</summary>
    private const float SpikeSeconds = 1;
    private const int MostSpikes = 12;

    /// <summary>How long arrows, javelins and the bolts of crossbows are, in tiles.</summary>
    private const float ArrowLength = 0.6f;
    private const float JavelinLength = 0.95f;
    private const float BoltLength = 0.45f;

    /// <summary>How many times a throwing axe turns over in a second.</summary>
    private const float TurnsOfAnAxe = 2.5f;
    private const float TrailLength = 0.7f;

    /// <summary>How high above the ground a shot begins, and how high it hits.</summary>
    private const float ShotFrom = 1.1f;
    private const float ShotTo = 0.8f;

    private static readonly Color Edge = new("1c1814");
    private static readonly Color Trail = new(1, 0.97f, 0.86f);
    private static readonly Color Shaft = new("d8c79a");
    private static readonly Color Feather = new("f6f1e3");
    private static readonly Color Steel = new("c3cad2");

    private readonly List<Burst> _bursts = [];
    private readonly List<Shot> _shots = [];
    private readonly List<(Vector2 Tip, Vector2 Way, WeaponShape From)> _inTheGround = [];
    private readonly List<SpellPainter.Miracle> _spells = [];
    private readonly SpellPainter _painter = new(brush);
    private readonly List<Telling> _tellings = [];
    private readonly List<Spike> _spikes = [];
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

    /// <summary>Draws a picture of what somebody has thrown.</summary>
    /// <param name="view">Number of the direction in which it flies.</param>
    /// <param name="seconds">For how long it has been flying.</param>
    /// <param name="at">Where it is, in points of the view.</param>
    /// <returns>Whether there is one. Otherwise the game draws what flies.</returns>
    internal delegate bool MissilePainter(SpritePlayer thrower, Pictured missile, int view, double seconds, Vector2 at);

    /// <summary>Colour of the dust of this ground.</summary>
    public Color Dust { get; set; }

    /// <summary>How large a pixel is, in points of the view.</summary>
    public float Pixel { get; set; } = 1;

    /// <summary>How many blows, parries and falls are seen now.</summary>
    public int Bursts => _bursts.Count;

    public int ShotsInTheAir => _shots.Count;

    public IReadOnlyList<Shot> Shots => _shots;

    public int ShotsInTheGround => _inTheGround.Count;

    /// <summary>
    /// Creatures that breathe at others in this moment. Whoever shows the battle says it anew for every picture, because a breath ends
    /// as soon as something stops the creature.
    /// </summary>
    public IReadOnlyList<SpellPainter.Breathing> Breaths { get; set; } = [];

    /// <summary>From 0 to 1, how much of the last spell has been seen. 0 if there is none now.</summary>
    public float SpellSeen => _spells.Count > 0 ? _spells[^1].Age / SpellPainter.Seconds : 0;

    /// <summary>What the last spells have done, in words.</summary>
    public IEnumerable<Telling> Tellings => _tellings;

    /// <summary>What the last critical hits have done.</summary>
    public IEnumerable<Spike> Spikes => _spikes;

    /// <summary>Whom a spell would reach: gold for spells that help and violet for those that hurt or weaken, like their buttons.</summary>
    public static Color ColorOf(SpellDef spell) => spell.Target == SpellTarget.Friend ? Colors.Gold : Colors.MediumPurple.Lightened(0.15f);

    /// <param name="at">Where the blow has landed, in tiles from the feet of the victim.</param>
    /// <param name="way">Where it went, on the ground.</param>
    public void Hurt(BattleActor victim, Vector3 at, Vector2 way) => Add(victim.Look.Armoured ? BurstKind.Sparks : BurstKind.Wound, at, way, victim);

    /// <summary>
    /// A blow or a shot that does several times its damage. Nobody should miss that, so its damage stands above the victim, in the
    /// letters of a spell. That is a stand-in until somebody has designed how a critical hit looks.
    /// </summary>
    /// <param name="aside">How far from the victim its damage has to stand so that it covers nothing else, on the screen.</param>
    public void Tell(BattleActor victim, int damage, Vector2 aside)
    {
        if (_spikes.Count >= MostSpikes)
        {
            _spikes.RemoveAt(0);
        }

        _spikes.Add(new Spike(HeadOf(victim), damage, aside, 0));
    }

    /// <summary>The damage of some critical hits goes at once.</summary>
    public void Forget(Predicate<Spike> spikes) => _spikes.RemoveAll(spikes);

    /// <summary>Asks for each critical hit where its damage has to stand from now on, and for the newest one first.</summary>
    /// <param name="asideOf">How far from the victim, on the screen. Null if there is no room for it any more, and then it goes.</param>
    public void MoveAside(Func<Spike, Vector2?> asideOf)
    {
        for (int number = _spikes.Count - 1; number >= 0; number--)
        {
            if (asideOf(_spikes[number]) is { } aside)
            {
                _spikes[number] = _spikes[number] with { Aside = aside };
            }
            else
            {
                _spikes.RemoveAt(number);
            }
        }
    }

    /// <param name="at">Where it has met the blow, in tiles from its feet.</param>
    public void Parry(BattleActor victim, Vector3 at) => Add(BurstKind.Parry, at, default, victim);

    /// <summary>Somebody is thrown back or off their feet.</summary>
    public void Throw(Vector2 at) => Add(BurstKind.Throw, new Vector3(at.X, at.Y, 0), default);

    /// <summary>Somebody hits the ground.</summary>
    public void Fall(Vector2 at) => Add(BurstKind.Fall, new Vector3(at.X, at.Y, 0), default);

    /// <param name="by">Its weapon and its pictures say what flies, and its pictures also from where.</param>
    /// <param name="victim">Who will be hit, wherever they go until then. Null for a shot that misses.</param>
    /// <param name="to">Where it goes, in tiles.</param>
    /// <param name="element">Of the shot, or null if it is only of wood and steel.</param>
    public void Shoot(BattleActor by, BattleActor? victim, Vector2 from, Vector2 to, double seconds, ElementDef? element)
    {
        // What the pictures say about the hand counts only where they show.
        SpritePlayer? thrower = by.Sprite is { Shown: not null } sprite ? sprite : null;
        Vector2? start = thrower?.Hand is { } hand ? View(from, 0) + hand : null;
        bool stays = element is null && by.Squad.Unit.Ranged?.Burst is null && by.Sprite?.Missile is null;
        _shots.Add(new Shot(from, to, victim, 0, seconds, by.Look.Shot, start, element is null ? null : SpellPainter.GlowOf(element), by.Sprite?.Missile is null ? null : by.Sprite, stays));
    }

    /// <param name="middles">Of the squads that it reaches, in tiles.</param>
    /// <param name="feet">Where everybody stands whom it reaches.</param>
    public void Cast(SpellDef spell, ElementDef element, Vector2[] middles, Vector2[] feet) =>
        Add(new SpellPainter.Miracle(element, spell.Damage > 0, spell.Healing > 0, spell.Target == SpellTarget.Foe && spell.Damage == 0, Size: 1, middles, feet, _seed++, 0));

    /// <summary>A shot that bursts has come down. With an element it looks like a spell of that element that hurts, and otherwise like a fall.</summary>
    /// <param name="at">Where, in tiles.</param>
    /// <param name="radius">How far it reaches, in tiles.</param>
    /// <param name="feet">Where everybody stands whom it hits.</param>
    public void ComeDown(ElementDef? element, Vector2 at, float radius, Vector2[] feet)
    {
        if (element is null)
        {
            Throw(at);
            return;
        }

        // With nobody there it strikes the ground.
        Add(new SpellPainter.Miracle(element, Hurts: true, Heals: false, Weakens: false, radius / SpellPainter.UsualRadius, [at], feet.Length > 0 ? feet : [at], _seed++, 0));
    }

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
                if (shot.Victim is null && shot.Stays)
                {
                    _inTheGround.Add((shot.To, (shot.To - shot.From).Normalized(), shot.Weapon));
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

        _spells.RemoveAll(spell => spell.Age >= SpellPainter.Seconds);
        for (int index = 0; index < _tellings.Count; index++)
        {
            _tellings[index] = _tellings[index] with { Age = _tellings[index].Age + (float)player };
        }

        _tellings.RemoveAll(telling => telling.Age >= TellingSeconds);
        for (int index = 0; index < _spikes.Count; index++)
        {
            _spikes[index] = _spikes[index] with { Age = _spikes[index].Age + (float)player };
        }

        _spikes.RemoveAll(spike => spike.Age >= SpikeSeconds);
    }

    /// <summary>From 0 to 1. A text rises a little and fades at its end.</summary>
    public static (float Rise, float Strength) ShapeOf(Telling telling) => (telling.Age / TellingSeconds, Math.Clamp((TellingSeconds - telling.Age) / 0.4f, 0, 1));

    /// <summary>Where the damage of a critical hit stands, in tiles.</summary>
    public static Vector3 HeadOf(BattleActor victim) => new(victim.At.X, victim.At.Y, FigureModel.HeightOf(victim.Look));

    /// <summary>From 0 to 1. A number leaps up, stays, and fades at its end.</summary>
    public static (float Rise, float Strength) ShapeOf(Spike spike)
    {
        float left = 1 - (spike.Age / SpikeSeconds);
        return (1 - (left * left * left), Math.Clamp(left / 0.3f, 0, 1));
    }

    /// <summary>What lies on the ground, below everybody.</summary>
    public void DrawBelow()
    {
        foreach ((Vector2 tip, Vector2 way, WeaponShape weapon) in _inTheGround)
        {
            bool isJavelin = weapon == WeaponShape.Javelin;
            Vector2 back = tip - (way * (isJavelin ? 0.45f : 0.26f));
            brush.Quad(View(tip, 0), View(tip + new Vector2(0.03f, -0.03f), 0), View(back + new Vector2(0.3f, -0.05f), 0), View(back + new Vector2(0.25f, 0), 0), new Color(0, 0, 0, 0.3f), new Color(0, 0, 0, 0));
            if (weapon == WeaponShape.ThrowingAxe)
            {
                Vector2 haft = (View(back, 0.4f) - View(tip, 0)).Normalized();
                Axe(View(tip, 0.06f) + (haft * 9), -haft, way.X - way.Y < 0 ? 1 : -1, Shaft);
                continue;
            }

            Arrow(View(back, isJavelin ? 0.62f : 0.42f), View(tip, 0), isJavelin, isInTheGround: true, Shaft);
        }

        foreach (Burst burst in _bursts.Where(burst => burst.Kind is BurstKind.Throw or BurstKind.Fall))
        {
            Cloud(burst, burst.Age / LifeOf(burst.Kind));
        }

        foreach (SpellPainter.Miracle spell in _spells)
        {
            _painter.DrawBelow(spell);
        }

        foreach (SpellPainter.Breathing breath in Breaths)
        {
            _painter.DrawBelow(breath);
        }
    }

    /// <summary>What is in the air, on top of everybody.</summary>
    public void DrawAbove(MissilePainter paint)
    {
        foreach (Shot shot in _shots)
        {
            // It shows the way that it flies over the ground, and has whatever else belongs to it in its picture.
            if (shot.Thrower is not { Missile: { } missile } thrower
                || !paint(thrower, missile, SpritePlayer.ViewOf((shot.To - shot.From).Angle()), shot.Age, shot.At((float)(shot.Age / shot.Life))))
            {
                Draw(shot);
            }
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
                    brush.Puff(at, 15, new Color(1, 0.95f, 0.75f, 0.5f * (1 - done)));
                    brush.Star(at, 17 * (0.6f + (0.4f * done)), Mathf.Pi / 4, new Color(1, 1, 1, 1 - (done * done)));
                    break;
            }
        }

        foreach (SpellPainter.Miracle spell in _spells)
        {
            _painter.DrawAbove(spell);
        }

        foreach (SpellPainter.Breathing breath in Breaths)
        {
            _painter.DrawAbove(breath);
        }
    }

    private static float LifeOf(BurstKind kind) => kind switch
    {
        BurstKind.Throw => 0.4f,
        BurstKind.Fall => 0.5f,
        _ => 0.24f,
    };

    private void Add(SpellPainter.Miracle spell)
    {
        if (_spells.Count >= MostSpells)
        {
            _spells.RemoveAt(0);
        }

        _spells.Add(spell);
    }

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
            brush.Star(at, 12 * (1 - (done / 0.6f)) + 3, 0.4f + Part(burst.Seed, 0), new Color(light, 0.95f));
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
            brush.Puff(View(at, 0.08f + (0.18f * done)), 9 + (11 * done) + (5 * Part(burst.Seed, puff + 9)), new Color(Dust, 0.6f * (1 - done)));
        }
    }

    /// <summary>Whatever is shot or thrown flies in an arc, with its shadow below it and a trail behind it.</summary>
    private void Draw(Shot shot)
    {
        float distance = shot.Distance;
        float part = (float)(shot.Age / shot.Life);
        float length = shot.Weapon switch
        {
            WeaponShape.Javelin => JavelinLength,
            WeaponShape.Crossbow or WeaponShape.ThrowingAxe => BoltLength,
            _ => ArrowLength,
        } / distance;
        float half = Math.Max(1, 0.8f * Pixel);
        Vector2 aside = OnTheGround(part) - OnTheGround(part - length);
        aside = aside.Normalized().Orthogonal() * half * 1.3f;
        brush.Quad(OnTheGround(part - length) - aside, OnTheGround(part - length) + aside, OnTheGround(part) + aside, OnTheGround(part) - aside, new Color(0, 0, 0, 0.12f), new Color(0, 0, 0, 0.32f));

        const int Steps = 4;
        float trail = TrailLength / distance / Steps;
        for (int step = 0; step < Steps; step++)
        {
            (Vector2 near, Vector2 far) = (shot.At(part - (length * 0.8f) - (step * trail)), shot.At(part - (length * 0.8f) - ((step + 1) * trail)));
            Vector2 wide = (near - far).Normalized().Orthogonal() * half * 1.2f;
            brush.Quad(near - wide, near + wide, far + wide, far - wide, Pale(step), Pale(step + 1));
        }

        if (shot.Weapon == WeaponShape.ThrowingAxe)
        {
            int side = shot.At(1).X < shot.At(0).X ? -1 : 1;
            Axe(shot.At(part - (length / 2)), Vector2.Up.Rotated((float)shot.Age * TurnsOfAnAxe * Mathf.Tau * side), side, shot.Glow ?? Shaft);
            return;
        }

        Arrow(shot.At(part - length), shot.At(part), shot.Weapon == WeaponShape.Javelin, isInTheGround: false, shot.Glow ?? Shaft);

        Vector2 OnTheGround(float along) => View(shot.From.Lerp(shot.To, Math.Clamp(along, 0, 1)), 0);

        Color Pale(int step) => new(shot.Glow ?? Trail, 0.5f * (1 - ((float)step / Steps)));
    }

    /// <summary>A light shaft with a dark edge, so that it can be seen on any ground.</summary>
    private void Arrow(Vector2 tail, Vector2 head, bool isJavelin, bool isInTheGround, Color shaft)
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
        Stripe(tail, head, half, shaft);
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

    /// <summary>A small axe for throwing.</summary>
    /// <param name="up">From the end of the haft to the head.</param>
    /// <param name="side">On which side of it the edge is: 1 or -1.</param>
    private void Axe(Vector2 middle, Vector2 up, int side, Color shaft)
    {
        Vector2 aside = up.Orthogonal() * -side;
        float dark = Math.Max(0.9f, 0.8f * Pixel);
        Vector2 head = middle + (up * 9);
        brush.Ray(middle - (up * (13 + dark)), middle + (up * (13 + dark)), 1.6f + dark, 1.6f + dark, Edge, Edge);
        Head(dark, Edge);
        brush.Ray(middle - (up * 13), middle + (up * 13), 1.6f, 1.6f, shaft, shaft);
        Head(0, Steel);

        void Head(float wider, Color paint) => brush.Quad(
            head - (up * (2.5f + wider)) - (aside * (2 + wider)), head + (up * (2.5f + wider)) - (aside * (2 + wider)),
            head + (up * (8 + wider)) + (aside * (10 + wider)), head - (up * (8 + wider)) + (aside * (10 + wider)), paint, paint);
    }

    private static Vector2 View(Vector2 tile, float above) => Ground.ToView(tile.X, tile.Y, above);

    /// <summary>From 0 to almost 1, and always the same for the same numbers.</summary>
    private static float Part(int seed, int number) => LandPainter.HashOf(seed, number) % 997 / 997f;

    /// <param name="Age">Seconds since it was said.</param>
    internal readonly record struct Telling(BattleSquad Squad, Vector2 At, string Text, Color Color, float Age);

    /// <param name="At">Above the head of the victim when it was hit, in tiles.</param>
    /// <param name="Aside">How far from there it stands on the screen.</param>
    /// <param name="Age">Seconds since then.</param>
    internal readonly record struct Spike(Vector3 At, int Damage, Vector2 Aside, float Age);

    /// <param name="At">In tiles, from the feet of the victim if there is one.</param>
    private readonly record struct Burst(BurstKind Kind, Vector3 At, Vector2 Way, BattleActor? Victim, int Seed, float Age);

    /// <param name="Start">Where it leaves the hand, in points of the view. Null if nobody says it.</param>
    /// <param name="Glow">Colour of its element, or null if it has none.</param>
    /// <param name="Thrower">Who has pictures of it, or null if nobody has.</param>
    /// <param name="Stays">Whether it sticks in the ground if it hits nobody.</param>
    internal readonly record struct Shot(
        Vector2 From, Vector2 To, BattleActor? Victim, double Age, double Life, WeaponShape Weapon, Vector2? Start = null, Color? Glow = null, SpritePlayer? Thrower = null, bool Stays = true)
    {
        /// <summary>Over the ground, in tiles.</summary>
        public float Distance => Math.Max(0.1f, From.DistanceTo(To));

        /// <summary>Where it is after a part of its way, from 0 to 1, in points of the view.</summary>
        public Vector2 At(float along)
        {
            // Nothing of it is seen behind the shooter.
            along = Math.Max(along, 0);
            Vector2 usual = View(From.Lerp(To, along), Mathf.Lerp(ShotFrom, Victim is null ? 0 : ShotTo, along) + (Distance * 0.5f * along * (1 - along)));

            // Wherever the hand is, it comes down at the same place.
            return Start is { } start ? usual + ((start - View(From, ShotFrom)) * (1 - along)) : usual;
        }
    }
}
