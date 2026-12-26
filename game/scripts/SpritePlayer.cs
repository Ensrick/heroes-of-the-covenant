using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

/// <summary>Which picture shows somebody at the moment.</summary>
internal interface ISpriteState
{
    public SpriteDef Sprites { get; }

    /// <summary>How much wider and higher somebody is than in the pictures.</summary>
    public Vector2 Size { get; }

    public SpriteMotion Motion { get; }

    public int Frame { get; }

    /// <summary>Number of the direction from which it is seen.</summary>
    public int View { get; }

    /// <summary>The last frame whose sheet was there. It shows until the next one has been loaded.</summary>
    public (SpriteSheet Sheet, int Frame)? Shown { get; set; }
}

/// <summary>A motion, and the pictures to which it belongs. They say how large and how fast it is.</summary>
internal readonly record struct Pictured(SpriteDef Sprites, SpriteMotion Motion)
{
    /// <summary>Null if there are no such pictures.</summary>
    public static Pictured? Of(SpriteDef? sprites, SpriteAction action) => sprites is null ? null : new Pictured(sprites, sprites.Motions.First(motion => motion.Action == action));
}

/// <summary>
/// Finds the picture that shows somebody in a battle: what they do, how far they are with it, and from where they are seen. The
/// battle decides when a blow strikes and how long somebody lies on the ground, and the pictures keep to that.
/// </summary>
internal sealed class SpritePlayer : ISpriteState
{
    private const int Views = 8;
    private const float EighthOfATurn = Mathf.Tau / Views;

    /// <summary>A light push is over soon, so that it hides no blow.</summary>
    private const float LongestFlinch = 0.35f;

    /// <summary>For so long somebody keeps the end of a blow, so that they do not relax for a moment between two of them.</summary>
    private const float LongestPause = 0.2f;

    /// <summary>Slower than this, in tiles per second, nobody moves at all.</summary>
    private const float StandingStill = 0.05f;

    /// <summary>A blow with only a few pictures still shows for this long, before it strikes and after it.</summary>
    private const float ShortestBlow = 0.2f;

    /// <summary>How long somebody lowers their arms after a spell, at the most.</summary>
    private const float LongestAfterASpell = 1;

    /// <summary>How much of the time on the ground falling may take, and getting up too.</summary>
    private const float MostOfAFall = 0.4f;

    private readonly SpriteDef _sprites;
    private readonly BattleFigure _figure;
    private readonly BattleSquad _squad;

    /// <summary>The throw whose pictures say where the hand is. It may belong to another record than the one that shows the thrower.</summary>
    private readonly Pictured? _throw;

    /// <summary>The first motion for every action.</summary>
    private readonly SpriteMotion?[] _motions = new SpriteMotion?[Enum.GetValues<SpriteAction>().Length];

    /// <summary>For each of the blows that somebody strikes in turn, what can show it. Whoever has only one blow has one entry.</summary>
    private readonly SpriteMotion[][] _blows;

    /// <summary>How somebody is thrown down: first through the air, then on the ground.</summary>
    private readonly Part[] _fall;

    /// <summary>Whoever is faster than this, in tiles per second, runs: in the middle between how fast the two motions are.</summary>
    private readonly float _runningSpeed;
    private float _speed;
    private float _rounds;
    private float _idle;
    private float _dead;
    private float _sinceBlow = float.MaxValue;
    private float _sinceShot = float.MaxValue;
    private float _sinceSpell = float.MaxValue;
    private float _sinceBreath = float.MaxValue;
    private float _sincePush = float.MaxValue;
    private float _sinceBusy = float.MaxValue;
    private int _blowsStruck;

    /// <summary>As long as the battle says, and once it is over, until the time has passed.</summary>
    private int _downMs;
    private int _reelingMs;
    private int _longestDown;
    private int _longestReeling;
    private bool _wardsOff;

    /// <param name="facing">Where it looks in the beginning, as an angle on the ground.</param>
    public SpritePlayer(UnitPictures pictures, BattleFigure figure, BattleSquad squad, float facing)
    {
        SpriteDef sprites = pictures.Sprites;
        (_sprites, _figure, _squad) = (sprites, figure, squad);
        Size = SizeOf(pictures);
        (Missile, _throw) = (Pictured.Of(pictures.Shot, SpriteAction.Shot), Pictured.Of(pictures.Hand, SpriteAction.Shoot));
        foreach (SpriteMotion motion in sprites.Motions.Reverse())
        {
            _motions[(int)motion.Action] = motion;
        }

        SpriteMotion[] blows = [.. sprites.Motions.Where(motion => motion.Action == SpriteAction.Attack)];
        _blows = squad.Unit.Melee.Blows is { Count: > 0 } named && Array.Exists(blows, motion => motion.Blow is not null) ? [.. named.Select(blow => MotionsOf(blow.Name))] : [blows];
        SpriteMotion die = Always(SpriteAction.Die);
        _fall =
        [
            Find(SpriteAction.Thrown) is { } thrown ? new Part(thrown, 0, thrown.Frames) : new Part(die, 0, die.Contact),
            Find(SpriteAction.Land) is { } land ? new Part(land, 0, land.Frames) : new Part(die, die.Contact, die.Frames),
        ];
        _runningSpeed = Find(SpriteAction.Run) is { } run ? MathF.Sqrt(SpeedOf(run) * SpeedOf(Always(SpriteAction.Walk))) : float.MaxValue;

        // Those who stand side by side are not all at the same frame.
        (_idle, _rounds) = (figure.Id * 0.77f, figure.Id * 0.31f);
        Motion = Always(SpriteAction.Idle);
        View = ViewOf(facing);
        Stand();

        // The motions for just this blow, or else those for every blow that has none of its own. What a pack has is checked, and that
        // there is a picture at all matters more than that it is the right one.
        SpriteMotion[] MotionsOf(string name) =>
            Array.FindAll(blows, motion => motion.Blow == name) is { Length: > 0 } own ? own : Array.FindAll(blows, motion => motion.Blow is null) is { Length: > 0 } usual ? usual : blows;
    }

    public SpriteDef Sprites => _sprites;

    public Vector2 Size { get; }

    public static Vector2 SizeOf(UnitPictures pictures) => new Vector2(pictures.Width, pictures.Height) / FixedMath.Whole;

    public SpriteMotion Motion { get; private set; }

    public int Frame { get; private set; }

    public int View { get; private set; }

    public (SpriteSheet Sheet, int Frame)? Shown { get; set; }

    /// <summary>The pictures of what it throws, or null if the game draws that.</summary>
    public Pictured? Missile { get; }

    /// <summary>From where its shots leave, from its feet and in points of the view. Null if no pictures say it.</summary>
    public Vector2? Hand => _throw is { } made && made.Motion.Views[View].From is [[int x, int y]] ? new Vector2(x, y) * Size / made.Sprites.Scale : null;

    /// <summary>
    /// Where the mouth is in this frame, from its feet and in points of the view. Null if it does not breathe at others, or if no
    /// pictures say it.
    /// </summary>
    public Vector2? Mouth => Motion is { Action: SpriteAction.Breathe } motion && motion.Views[View].From is { } from
        && from[Math.Clamp(Frame - motion.Contact, 0, from.Count - 1)] is [int x, int y] ? new Vector2(x, y) * Size / _sprites.Scale : null;

    /// <summary>Whether it is alive and has been thrown down.</summary>
    public bool IsDown => _downMs > 0;

    /// <summary>Whether a dead body has reached the ground.</summary>
    public bool HasFallen => Motion.Action == SpriteAction.Die && Frame >= LandingOf(Motion);

    /// <summary>Which view shows somebody who looks there.</summary>
    /// <param name="facing">An angle on the ground.</param>
    public static int ViewOf(float facing) => Mathf.PosMod(Mathf.RoundToInt(facing / EighthOfATurn), Views);

    /// <summary>The same for somebody who turns. Whoever looks between two views does not flicker.</summary>
    /// <param name="before">The view that has shown them until now.</param>
    public static int ViewOf(float facing, int before) => Math.Abs(Mathf.AngleDifference(before * EighthOfATurn, facing)) > EighthOfATurn * 0.6f ? ViewOf(facing) : before;

    /// <summary>It strikes. One blow can hit several at the same moment, and still is one.</summary>
    public void Strike()
    {
        _blowsStruck += _sinceBlow > 0 ? 1 : 0;
        _sinceBlow = 0;
    }

    public void Shoot() => _sinceShot = 0;

    /// <summary>The spell on which it has worked goes off.</summary>
    public void Release() => _sinceSpell = 0;

    /// <summary>Somebody warded off a blow where it can be seen, which takes as long as to reel from it.</summary>
    public void WardOff() => _wardsOff = true;

    /// <summary>Somebody pushed it. A light push does not keep it from warding off a blow.</summary>
    public void Push(Stagger stagger)
    {
        if (stagger < Stagger.Heavy)
        {
            _sincePush = 0;
        }
        else
        {
            _wardsOff = false;
        }
    }

    /// <param name="facing">Where it looks, as an angle on the ground.</param>
    /// <param name="distance">How far it has gone, in tiles.</param>
    /// <param name="seconds">Time that has passed in the battle.</param>
    /// <param name="isInReach">Whether it can strike the enemy it fights.</param>
    /// <param name="isShooting">Whether it has an enemy to shoot at, and does.</param>
    /// <param name="isOver">Whether the last blow has fallen. No time passes in the battle then, but nobody stays on the ground.</param>
    public void Move(float facing, float distance, float seconds, bool isInReach, bool isShooting, bool isOver)
    {
        View = ViewOf(facing, View);
        if (seconds <= 0)
        {
            return;
        }

        // Whoever stands still stops soon, or they would walk on the spot.
        float speed = distance / seconds;
        _speed = Mathf.Lerp(_speed, speed, 1 - Mathf.Exp((speed < StandingStill ? -20 : -8) * seconds));
        _idle += seconds;
        _sinceBlow += seconds;
        _sinceShot += seconds;
        _sinceSpell += seconds;
        _sinceBreath += seconds;
        _sincePush += seconds;
        _sinceBusy += seconds;
        if (speed < BattleActor.SlowestWalk && Math.Min(_sinceBlow, _sinceShot) <= seconds)
        {
            // Some strike at the very moment in which they arrive.
            _speed = speed;
        }

        if (!_figure.IsAlive)
        {
            (_downMs, _reelingMs) = (0, 0);
            Die(seconds);
            return;
        }

        int passed = Mathf.CeilToInt(seconds * 1000);
        (_downMs, _reelingMs) = isOver ? (Math.Max(0, _downMs - passed), Math.Max(0, _reelingMs - passed)) : (_figure.DownMs, _figure.ReelingMs);
        if (_downMs > 0)
        {
            LieOnTheGround();
            Forget();
            return;
        }

        _longestDown = 0;
        if (_reelingMs > 0)
        {
            Reel();
            Forget();
            return;
        }

        (_longestReeling, _wardsOff) = (0, false);
        float cooldown = Math.Max(0, _figure.Cooldown) / 1000f;
        float halfABlow = _squad.MeleeInterval / 2000f;
        float halfAShot = _squad.RangedInterval / 2000f;
        SpriteMotion shot = Find(SpriteAction.Shoot) ?? _blows[0][0];
        if (!isOver && DrawBreath())
        {
            // Whoever breathes stands still and strikes nobody, and a light push does not stop it.
            (_sinceBusy, _sincePush, _sinceBlow) = (0, float.MaxValue, float.MaxValue);
        }
        else if (IsOnTheWay(isInReach))
        {
            // Whoever walks on does not finish a blow, or the feet would slide over the ground.
            Go(isStopping: speed < StandingStill, seconds);
            Forget();
        }
        else if (Blow(BlowOf(isNext: false), _sinceBlow, halfABlow)
            || Blow(shot, _sinceShot, halfAShot)
            || (Find(SpriteAction.Cast) is { Contact: > 0 } spell && Blow(spell, _sinceSpell, LongestAfterASpell))
            || CloseMouth())
        {
            (_sinceBusy, _sincePush) = (0, float.MaxValue);
        }
        else if (Flinch()
            || (isInReach && Blow(BlowOf(isNext: true), -cooldown, halfABlow))
            || (isShooting && Blow(shot, -cooldown, halfAShot))
            || (!isOver && Cast()))
        {
            _sinceBusy = 0;
        }
        else if (_sinceBusy > LongestPause)
        {
            Stand();
        }
    }

    /// <summary>Whatever it was in the middle of does not go on later.</summary>
    private void Forget() => _sinceBlow = _sinceShot = _sinceSpell = _sinceBreath = _sincePush = float.MaxValue;

    /// <summary>What shows the blow that it has struck last, or the next one. The battle counts those that come in turn.</summary>
    private SpriteMotion BlowOf(bool isNext)
    {
        int ahead = isNext ? 1 : 0;
        SpriteMotion[] those = _blows[Math.Max(0, _figure.BlowsStruck - 1 + ahead) % _blows.Length];
        return those[(_figure.Id + _blowsStruck + ahead) % those.Length];
    }

    /// <summary>Whether it goes somewhere. In a fight others push it around, so only faster steps count there.</summary>
    private bool IsOnTheWay(bool isInReach)
    {
        bool isGoing = Motion.Action is SpriteAction.Walk or SpriteAction.Run;
        return _speed > BattleActor.SlowestWalk * (isInReach ? 2 : 1) * (isGoing ? 0.7f : 1);
    }

    /// <summary>A blow that strikes at time zero, as long as it is on its way.</summary>
    /// <param name="time">In seconds, and below zero before it strikes.</param>
    /// <param name="most">How long each half of it may take, so that it fits between two of them.</param>
    private bool Blow(SpriteMotion motion, float time, float most)
    {
        int frames = time < 0 ? motion.Contact : motion.Frames - motion.Contact;
        float length = Math.Min(Math.Max(frames / (float)_sprites.FramesPerSecond, ShortestBlow), most);
        if (frames == 0 || Math.Abs(time) >= length)
        {
            return false;
        }

        Show(motion, motion.Contact + (frames * time / length));
        return true;
    }

    /// <summary>
    /// Draws breath and breathes for exactly as long as the battle does, however many frames there are. Without a motion for that, a
    /// spell shows it. Without either it draws back as for a blow.
    /// </summary>
    private bool DrawBreath()
    {
        if (!Battle.IsBreathing(_figure) || _squad.Unit.Breath is not { } def || MotionOfBreath() is not var (motion, begins, ends))
        {
            return false;
        }

        _sinceBreath = 0;
        BattleBreath breath = _figure.Breath!;
        float frame = breath.IsDrawing ? begins * (1 - ((float)breath.WindUpMs / def.WindUpMs)) : begins + ((ends + 1 - begins) * (1 - ((float)breath.LastsMs / def.LastsMs)));
        Show(motion, Math.Min(frame, ends));
        return true;
    }

    /// <summary>What the motion still shows after a breath.</summary>
    private bool CloseMouth()
    {
        if (MotionOfBreath() is not var (motion, _, ends) || ends + 1 + (_sinceBreath * _sprites.FramesPerSecond) is var frame && frame >= motion.Frames)
        {
            return false;
        }

        Show(motion, frame);
        return true;
    }

    /// <summary>What shows a breath, and the first and the last frame in which it hurts.</summary>
    private (SpriteMotion Motion, int Begins, int Ends)? MotionOfBreath()
    {
        if (Find(SpriteAction.Breathe) is { } breathe)
        {
            return (breathe, breathe.Contact, breathe.LastOfBreath());
        }

        // The arms stay where they are when a spell goes off.
        return Find(SpriteAction.Cast) is not { } cast ? null : cast.Contact > 0 ? (cast, cast.Contact, cast.Contact) : (cast, cast.Frames - 1, cast.Frames - 1);
    }

    private bool Flinch()
    {
        if (Find(SpriteAction.Flinch) is not { } motion)
        {
            return false;
        }

        float length = Math.Min(LengthOf(motion), LongestFlinch);
        if (_sincePush >= length)
        {
            return false;
        }

        Show(motion, motion.Frames * _sincePush / length);
        return true;
    }

    private bool Cast()
    {
        if (_squad.Order.Kind != OrderKind.Cast || _squad.CastingMs <= 0 || Find(SpriteAction.Cast) is not { } motion)
        {
            return false;
        }

        int frames = motion.Contact > 0 ? motion.Contact : motion.Frames - 1;
        Show(motion, frames * Math.Min(1f, (float)_squad.CastingMs / Math.Max(1, _squad.Spells[_squad.Order.Spell].CastMs)));
        return true;
    }

    /// <param name="isStopping">Whether it has come to a halt and only finishes its step.</param>
    private void Go(bool isStopping, float seconds)
    {
        // It takes a little more to change than to go on, or somebody in the middle would change all the time.
        bool isRunning = Motion.Action == SpriteAction.Run;
        SpriteMotion motion = isStopping && Motion.Stride > 0 ? Motion : Always(_speed > _runningSpeed * (isRunning ? 0.9f : 1.1f) ? SpriteAction.Run : SpriteAction.Walk);
        _rounds = Mathf.PosMod(_rounds + (_speed * seconds * 1000 / motion.Stride / Size.Y), 1);
        Show(motion, _rounds * motion.Frames);
        _sinceBusy = float.MaxValue;
    }

    private void Stand()
    {
        SpriteMotion motion = Always(SpriteAction.Idle);
        Show(motion, _idle * _sprites.FramesPerSecond % motion.Frames);
    }

    private void Reel()
    {
        _longestReeling = Math.Max(_longestReeling, _reelingMs);
        SpriteMotion? motion = (_wardsOff ? Find(SpriteAction.Block) : null) ?? Find(SpriteAction.Stagger) ?? Find(SpriteAction.Flinch);
        if (motion is null)
        {
            Stand();
            return;
        }

        Show(motion, motion.Frames * (1 - ((float)_reelingMs / _longestReeling)));
    }

    /// <summary>Falls, lies there and gets up again. Without pictures for that, a death shows how somebody falls, and backwards how they rise.</summary>
    private void LieOnTheGround()
    {
        _longestDown = Math.Max(_longestDown, _downMs);
        SpriteMotion die = Always(SpriteAction.Die);
        SpriteMotion rise = Find(SpriteAction.Rise) ?? die;
        float most = MostOfAFall * _longestDown / 1000;
        int frames = _fall.Sum(part => part.Frames);
        float falling = Math.Min((float)frames / _sprites.FramesPerSecond, most);
        float rising = Math.Min(LengthOf(rise), most);
        float left = _downMs / 1000f;
        float passed = (_longestDown / 1000f) - left;
        if (passed < falling)
        {
            float frame = frames * passed / falling;
            bool isInTheAir = frame < _fall[0].Frames;
            Show(_fall[isInTheAir ? 0 : 1].Motion, isInTheAir ? _fall[0].From + frame : _fall[1].From + frame - _fall[0].Frames);
        }
        else if (left < rising)
        {
            float part = left / rising;
            Show(rise, rise.Frames * (rise == die ? part : 1 - part));
        }
        else if (Find(SpriteAction.Lie) is { } lie)
        {
            Show(lie, _idle * _sprites.FramesPerSecond % lie.Frames);
        }
        else
        {
            Show(_fall[1].Motion, _fall[1].To);
        }
    }

    private void Die(float seconds)
    {
        SpriteMotion motion = Always(SpriteAction.Die);
        if (_longestDown > 0)
        {
            // Whoever dies on the ground does not get up to fall again, and whoever is halfway up or down falls from there.
            float done = (float)Frame / Motion.Frames;
            float fallen = Motion.Action switch { SpriteAction.Thrown => done, SpriteAction.Rise => 1 - done, _ => 1 };
            _dead = (Motion == motion ? Frame : LandingOf(motion) * fallen) / _sprites.FramesPerSecond;
            _longestDown = 0;
        }

        _dead += seconds;
        Show(motion, _dead * _sprites.FramesPerSecond);
    }

    /// <summary>The frame in which a body hits the ground. Where a pack does not say it, that is the last one, or somebody who still stands would count as lying.</summary>
    public static int LandingOf(SpriteMotion die) => die.Contact > 0 ? die.Contact : die.Frames - 1;

    private void Show(SpriteMotion motion, float frame) => (Motion, Frame) = (motion, Math.Clamp((int)frame, 0, motion.Frames - 1));

    private SpriteMotion? Find(SpriteAction action) => _motions[(int)action];

    /// <summary>For those that no pictures go without. Whoever cannot run walks faster.</summary>
    private SpriteMotion Always(SpriteAction action) => Find(action) ?? Find(SpriteAction.Walk)!;

    private float LengthOf(SpriteMotion motion) => (float)motion.Frames / _sprites.FramesPerSecond;

    /// <summary>In tiles per second, when nobody plays it slower or faster.</summary>
    private float SpeedOf(SpriteMotion motion) => motion.Stride * Size.Y / 1000f / LengthOf(motion);

    /// <summary>Some frames of a motion, up to but without the last one.</summary>
    private readonly record struct Part(SpriteMotion Motion, int From, int To)
    {
        public int Frames => To - From;
    }
}
