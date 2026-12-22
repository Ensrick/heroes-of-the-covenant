using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Finds the picture that shows somebody in a battle: what they do, how far they are with it, and from where they are seen. The
/// battle decides when a blow strikes and how long somebody lies on the ground, and the pictures keep to that.
/// </summary>
internal sealed class SpritePlayer
{
    private const int Views = 8;
    private const float EighthOfATurn = Mathf.Tau / Views;

    /// <summary>A light push is over soon, so that it hides no blow.</summary>
    private const float LongestFlinch = 0.35f;

    /// <summary>How much of the time on the ground falling may take, and getting up too.</summary>
    private const float MostOfAFall = 0.4f;

    private readonly SpriteDef _sprites;
    private readonly BattleFigure _figure;
    private readonly BattleSquad _squad;

    /// <summary>The first motion for every action.</summary>
    private readonly SpriteMotion?[] _motions = new SpriteMotion?[Enum.GetValues<SpriteAction>().Length];
    private readonly SpriteMotion[] _blows;
    private readonly SpriteMotion[] _fall;

    /// <summary>Whoever is faster than this, in tiles per second, runs: in the middle between how fast the two motions are.</summary>
    private readonly float _runningSpeed;
    private float _speed;
    private float _rounds;
    private float _idle;
    private float _dead;
    private float _sinceBlow = float.MaxValue;
    private float _sinceShot = float.MaxValue;
    private float _sincePush = float.MaxValue;
    private int _blowsStruck;
    private int _longestDown;
    private int _longestReeling;
    private bool _wardsOff;

    /// <param name="facing">Where it looks in the beginning, as an angle on the ground.</param>
    public SpritePlayer(SpriteDef sprites, BattleFigure figure, BattleSquad squad, float facing)
    {
        (_sprites, _figure, _squad) = (sprites, figure, squad);
        foreach (SpriteMotion motion in sprites.Motions.Reverse())
        {
            _motions[(int)motion.Action] = motion;
        }

        _blows = [.. sprites.Motions.Where(motion => motion.Action == SpriteAction.Attack)];
        _fall = [.. new[] { Find(SpriteAction.Thrown), Find(SpriteAction.Land) }.OfType<SpriteMotion>()];
        _fall = _fall.Length > 0 ? _fall : [Always(SpriteAction.Die)];
        _runningSpeed = Find(SpriteAction.Run) is { } run ? MathF.Sqrt(SpeedOf(run) * SpeedOf(Always(SpriteAction.Walk))) : float.MaxValue;

        // Those who stand side by side are not all at the same frame.
        (_idle, _rounds) = (figure.Id * 0.77f, figure.Id * 0.31f);
        Motion = Always(SpriteAction.Idle);
        View = ViewOf(facing);
        Stand();
    }

    public SpriteDef Sprites => _sprites;

    public SpriteMotion Motion { get; private set; }

    public int Frame { get; private set; }

    /// <summary>Number of the direction from which it is seen.</summary>
    public int View { get; private set; }

    /// <summary>The last frame whose sheet was there. It shows until the next one has been loaded.</summary>
    public (SpriteSheet Sheet, int Frame)? Shown { get; set; }

    /// <summary>Whether a dead body has reached the ground.</summary>
    public bool HasFallen => Motion.Action == SpriteAction.Die && Frame >= Motion.Contact;

    /// <summary>Which view shows somebody who looks there.</summary>
    /// <param name="facing">An angle on the ground.</param>
    public static int ViewOf(float facing) => Mathf.PosMod(Mathf.RoundToInt(facing / EighthOfATurn), Views);

    public void Strike()
    {
        _sinceBlow = 0;
        _blowsStruck++;
    }

    public void Shoot() => _sinceShot = 0;

    /// <summary>Somebody warded off a blow where it can be seen, which takes as long as to reel from it.</summary>
    public void WardOff() => _wardsOff = true;

    public void Push(Stagger stagger)
    {
        _wardsOff = false;
        _sincePush = stagger < Stagger.Heavy ? 0 : float.MaxValue;
    }

    /// <param name="facing">Where it looks, as an angle on the ground.</param>
    /// <param name="distance">How far it has gone, in tiles.</param>
    /// <param name="seconds">Time that has passed in the battle.</param>
    /// <param name="isInReach">Whether it can strike the enemy it fights.</param>
    /// <param name="isShooting">Whether it has an enemy to shoot at, and does.</param>
    public void Move(float facing, float distance, float seconds, bool isInReach, bool isShooting)
    {
        // Whoever looks between two views does not flicker.
        if (Math.Abs(Mathf.AngleDifference(View * EighthOfATurn, facing)) > EighthOfATurn * 0.6f)
        {
            View = ViewOf(facing);
        }

        if (seconds <= 0)
        {
            return;
        }

        _speed = Mathf.Lerp(_speed, distance / seconds, 1 - Mathf.Exp(-8 * seconds));
        _idle += seconds;
        _sinceBlow += seconds;
        _sinceShot += seconds;
        _sincePush += seconds;
        if (!_figure.IsAlive)
        {
            Die(seconds);
            return;
        }

        if (_figure.DownMs > 0)
        {
            LieOnTheGround();
            return;
        }

        _longestDown = 0;
        if (_figure.ReelingMs > 0)
        {
            Reel();
            return;
        }

        (_longestReeling, _wardsOff) = (0, false);
        float cooldown = Math.Max(0, _figure.Cooldown) / 1000f;
        float halfABlow = _squad.Unit.Melee.IntervalMs / 2000f;
        float halfAShot = (_squad.Unit.Ranged?.IntervalMs ?? 0) / 2000f;
        SpriteMotion shot = Find(SpriteAction.Shoot) ?? _blows[0];
        bool isBusy = Blow(_blows[(_figure.Id + _blowsStruck) % _blows.Length], _sinceBlow, halfABlow)
            || Blow(shot, _sinceShot, halfAShot)
            || Flinch()
            || (isInReach && Blow(_blows[(_figure.Id + _blowsStruck + 1) % _blows.Length], -cooldown, halfABlow))
            || (isShooting && Blow(shot, -cooldown, halfAShot))
            || Cast();
        if (!isBusy && !Go(distance))
        {
            Stand();
        }
    }

    /// <summary>A blow that strikes at time zero, as long as it is on its way.</summary>
    /// <param name="time">In seconds, and below zero before it strikes.</param>
    /// <param name="most">How long each half of it may take, so that it fits between two of them.</param>
    private bool Blow(SpriteMotion motion, float time, float most)
    {
        int frames = time < 0 ? motion.Contact : motion.Frames - 1 - motion.Contact;
        float length = Math.Min(frames / (float)_sprites.FramesPerSecond, most);
        if (length <= 0 || Math.Abs(time) >= length)
        {
            return false;
        }

        Show(motion, motion.Contact + (frames * time / length));
        return true;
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

    /// <returns>Whether it goes anywhere. If others only push it around, it does not.</returns>
    private bool Go(float distance)
    {
        bool isRunning = Motion.Action == SpriteAction.Run;
        bool isGoing = isRunning || Motion.Action == SpriteAction.Walk;
        if (_speed < BattleActor.SlowestWalk * (isGoing ? 0.7f : 1))
        {
            return false;
        }

        // It takes a little more to change than to go on, or somebody in the middle would change all the time.
        SpriteMotion motion = Always(_speed > _runningSpeed * (isRunning ? 0.9f : 1.1f) ? SpriteAction.Run : SpriteAction.Walk);
        _rounds = Mathf.PosMod(_rounds + (distance * 1000 / motion.Stride), 1);
        Show(motion, _rounds * motion.Frames);
        return true;
    }

    private void Stand()
    {
        SpriteMotion motion = Always(SpriteAction.Idle);
        Show(motion, _idle * _sprites.FramesPerSecond % motion.Frames);
    }

    private void Reel()
    {
        _longestReeling = Math.Max(_longestReeling, _figure.ReelingMs);
        SpriteMotion? motion = (_wardsOff ? Find(SpriteAction.Block) : null) ?? Find(SpriteAction.Stagger) ?? Find(SpriteAction.Flinch);
        if (motion is null)
        {
            Stand();
            return;
        }

        Show(motion, motion.Frames * (1 - ((float)_figure.ReelingMs / _longestReeling)));
    }

    /// <summary>Falls, lies there and gets up again. Without pictures for that, a death shows how somebody falls, and backwards how they rise.</summary>
    private void LieOnTheGround()
    {
        _longestDown = Math.Max(_longestDown, _figure.DownMs);
        SpriteMotion die = Always(SpriteAction.Die);
        SpriteMotion rise = Find(SpriteAction.Rise) ?? die;
        float most = MostOfAFall * _longestDown / 1000;
        float falling = Math.Min(_fall.Sum(LengthOf), most);
        float rising = Math.Min(LengthOf(rise), most);
        float left = _figure.DownMs / 1000f;
        float passed = (_longestDown / 1000f) - left;
        if (passed < falling)
        {
            float frame = _fall.Sum(motion => motion.Frames) * passed / falling;
            bool isFirst = frame < _fall[0].Frames;
            Show(isFirst ? _fall[0] : _fall[^1], isFirst ? frame : frame - _fall[0].Frames);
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
            Show(_fall[^1], _fall[^1].Frames);
        }
    }

    private void Die(float seconds)
    {
        SpriteMotion motion = Always(SpriteAction.Die);
        if (_longestDown > 0)
        {
            // Whoever dies on the ground does not get up to fall again.
            (_dead, _longestDown) = ((float)motion.Contact / _sprites.FramesPerSecond, 0);
        }

        _dead += seconds;
        Show(motion, _dead * _sprites.FramesPerSecond);
    }

    private void Show(SpriteMotion motion, float frame) => (Motion, Frame) = (motion, Math.Clamp((int)frame, 0, motion.Frames - 1));

    private SpriteMotion? Find(SpriteAction action) => _motions[(int)action];

    /// <summary>For those that no pictures go without. Whoever cannot run walks faster.</summary>
    private SpriteMotion Always(SpriteAction action) => Find(action) ?? Find(SpriteAction.Walk)!;

    private float LengthOf(SpriteMotion motion) => (float)motion.Frames / _sprites.FramesPerSecond;

    /// <summary>In tiles per second, when nobody plays it slower or faster.</summary>
    private float SpeedOf(SpriteMotion motion) => motion.Stride / 1000f / LengthOf(motion);
}
