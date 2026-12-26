using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>How one figure of a battle moves on the screen: it turns, walks, draws back its weapon, strikes, reels and falls.</summary>
/// <param name="look">What the game draws for it.</param>
/// <param name="pictures">Its pictures, or null if the game draws it.</param>
internal sealed class BattleActor(BattleFigure figure, BattleSquad squad, Vector2 at, float facing, LookDef look, UnitPictures? pictures)
{
    private const float StrikeSeconds = 0.08f;
    private const float RecoverSeconds = 0.4f;

    /// <summary>How long the way of a weapon can be seen after a blow.</summary>
    private const float SwingSeconds = 0.15f;
    private const float WindUpMs = 350;
    private const float AimMs = 900;

    /// <summary>Whoever gets up begins this long before being on its feet again.</summary>
    private const int RiseMs = 350;

    /// <summary>The dead are this much darker than the living, so that one can tell them apart, and still see who they were on any ground.</summary>
    public const float Darkness = 0.2f;

    /// <summary>Slower than this, in tiles per second, somebody is only pushed around and does not walk.</summary>
    public const float SlowestWalk = 0.35f;

    /// <summary>How far an animal gets with one round of its legs, in tiles, and how fast it is when they reach out as far as they can.</summary>
    public const float StrideOfAnimals = 1.9f;
    public const float PaceOfAnimals = 2.6f;

    private FigurePose _pose = new() { Facing = facing, Breath = figure.Id * 1.7f, Stride = figure.Id * 2.1f, Shoots = true };
    private float _sinceStrike = float.MaxValue;
    private float _sinceShot = float.MaxValue;
    private float _staggered;
    private bool _isStruck;

    /// <summary>How far it is with falling, evenly from 0 to 1. It is seen to fall faster and faster.</summary>
    private float _fall;
    private bool _wasLying;

    /// <summary>How far somebody has raised their arms after a victory. They do not all do it at the same moment.</summary>
    private float _cheer = -0.13f * (figure.Id % 7);

    public BattleFigure Figure => figure;

    public BattleSquad Squad => squad;

    public LookDef Look { get; private set; } = look;

    /// <summary>Where it is drawn, in tiles. That is not always exactly where it stands: see <see cref="Crowd"/>.</summary>
    public Vector2 At { get; private set; } = at;

    public FigurePose Pose => _pose;

    public SpritePlayer? Sprite { get; private set; } = pictures is { } shown ? new SpritePlayer(shown, figure, squad, facing) : null;

    /// <summary>What a pack shows once the mount goes on without its rider. Null if it has nothing for that, or shows neither.</summary>
    public (UnitPictures Mount, UnitPictures Body)? Parted { get; init; }

    public bool IsDead => !figure.IsAlive;

    /// <summary>Whether it has hit the ground in the last moment.</summary>
    public bool HasJustLanded { get; private set; }

    /// <summary>Has fallen to the ground for good. Until then the dead are still seen among those who stand.</summary>
    public bool LiesDead => IsDead && (Sprite?.HasFallen ?? _pose.Fall >= 1);

    public bool IsShown => IsDead || !squad.HasEscaped;

    private bool IsFourLegged => Look is { Mount: not null } or { Body: not BodyShape.Person };

    /// <summary>The mount goes on alone from now on, and the rider falls out of the saddle like somebody on foot.</summary>
    public void Dismount()
    {
        _pose.Saddle = FigureModel.SaddleOf(Look);
        Look = Look with { Mount = null };
        Sprite = Parted is { } parted ? new SpritePlayer(parted.Body, figure, squad, _pose.Facing) : null;
    }

    public void Strike()
    {
        _sinceStrike = 0;
        _pose.Swing = 1;
        Sprite?.Strike();
    }

    public void Shoot()
    {
        _sinceShot = 0;
        Sprite?.Shoot();
    }

    public void Release() => Sprite?.Release();

    public void Suffer() => _isStruck = true;

    /// <summary>Somebody pushed it, or it only just warded that off.</summary>
    /// <param name="stagger">How hard, or null if it warded the blow off.</param>
    public void Shake(Stagger? stagger)
    {
        _staggered = 1;
        if (stagger is { } push)
        {
            Sprite?.Push(push);
        }
        else
        {
            Sprite?.WardOff();
        }
    }

    /// <param name="crowd">Where everybody is now.</param>
    /// <param name="turn">How the field lies on the screen.</param>
    /// <param name="seconds">Time that has passed in the battle.</param>
    public void Move(Battle battle, Crowd crowd, FieldTurn turn, float seconds)
    {
        Vector2 step = crowd.StepOf(figure.Id);
        At = crowd.PlaceOf(figure.Id);
        BattleFigure? victim = figure.IsAlive && figure.Victim >= 0 && !battle.IsOver ? battle.Figures[figure.Victim] : null;
        bool breathes = Battle.IsBreathing(figure) && !figure.IsInterrupted && !battle.IsOver;
        bool hurtsWithBreath = breathes && figure.Breath!.IsBurning;
        bool gathersItself = breathes || (figure is { IsAlive: true, Crash.IsLeaning: true } && !battle.IsOver);

        // Shooters fight hand to hand with whoever has come close. Whoever falls keeps in hand what was there. A large creature draws
        // back for a crash through a crowd or for its breath as for a blow, and leans forward for as long as either of them hurts. So it
        // needs no movement of its own for that.
        bool isClose = gathersItself || (victim is not null && IsInReach(victim, battle.SquadOf(victim.Id)));
        if (figure.IsAlive && !figure.IsInterrupted)
        {
            _pose.Shoots = figure.ShotsLeft > 0 && !squad.FightsHandToHand && !isClose;
        }

        HasJustLanded = false;
        if (seconds <= 0)
        {
            // Nobody stays pale for as long as the battle is paused.
            (_pose.Flash, _isStruck) = (0, false);
            Sprite?.Move(_pose.Facing, 0, 0, isClose, isShooting: false, battle.IsOver);
            return;
        }

        // Whoever fights does not walk. If they move, others push them.
        float speed = step.Length() / seconds;
        Vector2 ahead = gathersItself ? turn.WayOf(figure.Heading) : victim is not null ? crowd.PlaceOf(victim.Id) - At : speed > SlowestWalk ? step : Vector2.Zero;
        if (figure.IsAlive && !figure.IsInterrupted && ahead != Vector2.Zero)
        {
            _pose.Facing = Mathf.RotateToward(_pose.Facing, ahead.Angle(), seconds * 9);
        }

        _pose.Stride = Mathf.PosMod(_pose.Stride + (step.Length() * Mathf.Tau / (IsFourLegged ? StrideOfAnimals : 1.15f)), Mathf.Tau);
        _pose.Breath += seconds * 2.2f;
        Approach(ref _pose.Pace, figure.IsInterrupted || speed < SlowestWalk ? 0 : Math.Min(1, speed / (IsFourLegged ? PaceOfAnimals : 1.8f)), 7);

        _sinceStrike += seconds;
        _sinceShot += seconds;
        _pose.Strike = !figure.IsAlive ? 0
            : _sinceStrike < StrikeSeconds ? Mathf.Lerp(-1, 1, _sinceStrike / StrikeSeconds)
            : _sinceStrike < RecoverSeconds ? 1 - ((_sinceStrike - StrikeSeconds) / (RecoverSeconds - StrikeSeconds))
            : hurtsWithBreath ? Mathf.MoveToward(_pose.Strike, 0, seconds / StrikeSeconds)
            : isClose && !figure.IsInterrupted ? -Math.Clamp(1 - ((breathes ? figure.Breath!.WindUpMs : figure.Cooldown) / WindUpMs), 0, 1)
            : 0;
        bool isAiming = _pose.Shoots && victim is not null && _sinceShot > 0.25f && !figure.IsInterrupted;
        Approach(ref _pose.Aim, isAiming ? Math.Clamp(1 - (figure.Cooldown / AimMs), 0, 1) : 0, 6);
        Approach(ref _pose.Lowered, figure.IsAlive && (figure.IsBraced || battle.IsCharging(figure)) ? 1 : 0, 6);
        Approach(ref _pose.Lean, hurtsWithBreath || (figure is { IsAlive: true, Crash.Left: > 0 } && !battle.IsOver) ? 1 : 0, 4);
        Approach(ref _pose.Cast, figure.IsAlive && squad.Order.Kind == OrderKind.Cast && squad.CastingMs > 0 && !battle.IsOver ? 1 : 0, 5);
        if (figure.IsAlive && battle.Outcome == (squad.Side == Battle.Attacker ? BattleOutcome.AttackerWins : BattleOutcome.DefenderWins))
        {
            Approach(ref _cheer, 1, 2);
            _pose.Cast = Math.Max(0, _cheer) * (0.7f + (0.3f * MathF.Sin((_pose.Breath * 4) + figure.Id)));
        }

        Approach(ref _staggered, 0, 4);

        // After the last blow no time passes in the battle, so whoever is still down then gets up at once.
        Approach(ref _pose.Reel, figure.IsAlive && figure.ReelingMs > 0 && !battle.IsOver ? 1 : 0.5f * _staggered, 9);
        bool isFalling = !figure.IsAlive || (figure.DownMs > RiseMs && !battle.IsOver);
        Approach(ref _fall, isFalling ? 1 : 0, isFalling ? 2 : 3.5f);
        _pose.Fall = _fall * _fall;

        // In a fast battle too, a few pictures show it.
        _pose.Swing = Mathf.MoveToward(_pose.Swing, 0, Math.Min(seconds, 0.05f) / SwingSeconds);
        if (_isStruck)
        {
            // It is seen for at least one picture, however fast the battle runs.
            (_pose.Flash, _isStruck) = (1, false);
        }
        else
        {
            Approach(ref _pose.Flash, 0, 6);
        }

        Approach(ref _pose.Shade, figure.IsAlive ? 0 : 1, 1);

        Sprite?.Move(_pose.Facing, step.Length(), seconds, isClose, _pose.Shoots && victim is not null, battle.IsOver);
        bool isLying = IsDead ? LiesDead : _fall >= 1;
        (HasJustLanded, _wasLying) = (isLying && !_wasLying, isLying);

        void Approach(ref float value, float goal, float perSecond) => value = Mathf.MoveToward(value, goal, perSecond * seconds);
    }

    private bool IsInReach(BattleFigure victim, BattleSquad others)
    {
        long reach = squad.Unit.Melee.Reach + squad.Unit.Radius + others.Unit.Radius;
        return figure.Position.SquaredDistanceTo(victim.Position) <= reach * reach;
    }
}
