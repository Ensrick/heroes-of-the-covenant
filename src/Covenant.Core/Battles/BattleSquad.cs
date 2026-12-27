using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

public enum OrderKind
{
    /// <summary>Wait, and go for enemies that come close or that shoot at the squad.</summary>
    Guard,

    /// <summary>Stand, and fight only what is in reach.</summary>
    Hold,

    /// <summary>Walk to a point without stopping to fight.</summary>
    Move,

    /// <summary>Chase one enemy squad.</summary>
    Attack,

    /// <summary>Leave the battlefield on the own side.</summary>
    Retreat,

    /// <summary>Go close enough to a squad, stand, and cast a spell on it.</summary>
    Cast,

    /// <summary>Go to a point, but fight whoever is closest on the way, and choose again all the time.</summary>
    Advance,
}

/// <param name="TargetSquad">Whom an attack or a spell is for, or for whom captains send a squad around others. Otherwise -1.</param>
/// <param name="Spell">Place in <see cref="BattleSquad.Spells"/>, or -1.</param>
public readonly record struct SquadOrder(OrderKind Kind, int TargetSquad = -1, BattlePoint Destination = default, int Spell = -1)
{
    public static SquadOrder Guard => new(OrderKind.Guard);

    public static SquadOrder Hold => new(OrderKind.Hold);

    public static SquadOrder Retreat => new(OrderKind.Retreat);

    public static SquadOrder MoveTo(BattlePoint point) => new(OrderKind.Move, Destination: point);

    public static SquadOrder AdvanceTo(BattlePoint point) => new(OrderKind.Advance, Destination: point);

    public static SquadOrder AttackSquad(int squad) => new(OrderKind.Attack, TargetSquad: squad);

    public static SquadOrder Cast(int spell, int squad) => new(OrderKind.Cast, TargetSquad: squad, Spell: spell);
}

/// <summary>An instruction from a player or an AI. Both go through the same door.</summary>
/// <param name="Pace">At most so fast the squad walks until an enemy is near, in milli-tiles per second. 0 for as fast as it can.</param>
/// <param name="IsOwnChoice">
/// Whether a champion whose side is led by hand has chosen the spell. For that it leaves neither a place that it was told to hold
/// nor the way to somebody whom it was told to attack.
/// </param>
public readonly record struct BattleCommand(int Side, int Squad, SquadOrder Order, int Pace = 0, bool IsOwnChoice = false);

/// <summary>
/// Tells a squad that still has shots to fight hand to hand, or to shoot again. Unlike an order it stands: the squad keeps
/// its order, and every later one, until it is told otherwise.
/// </summary>
/// <param name="HandToHand">True to close in and fight with blows, keeping the shots. False to shoot again.</param>
public readonly record struct WeaponChoice(int Side, int Squad, bool HandToHand);

/// <summary>Tells a champion whether it may choose spells and abilities by itself. That stands as well, whoever leads its side.</summary>
public readonly record struct SpellChoice(int Side, int Squad, bool CastsAlone);

/// <param name="SquadId">Id in the campaign, so that the result can be written back.</param>
/// <param name="FigureHealth">Current health of each living figure.</param>
/// <param name="Mana">What the caster still has.</param>
/// <param name="Spells">What the caster knows, or null.</param>
/// <param name="Changes">What is different about the squad from the start to the end of the battle, or null.</param>
/// <param name="Resistance">Element by element, see <see cref="GameContent.ResistanceOf(FactionDef?, UnitDef, Kit?)"/>. Null for nobody who resists anything.</param>
/// <param name="CanFlee">Whether it gets away when it leaves the field and its side loses. Captains only order a retreat for those who do.</param>
/// <param name="Magic">What its blows, shots and throws do of each element on top, see <see cref="GameContent.MagicOf"/>. Null for nothing.</param>
/// <param name="Abilities">What the champion can do, or null for nothing.</param>
public sealed record SquadSetup(
    int SquadId, UnitDef Unit, int Level, IReadOnlyList<int> FigureHealth, int Mana = 0, IReadOnlyList<SpellDef>? Spells = null,
    IReadOnlyList<SquadChange>? Changes = null, IReadOnlyDictionary<string, int>? Resistance = null, bool CanFlee = false,
    StrikingMagic? Magic = null, IReadOnlyList<AbilityDef>? Abilities = null);

public sealed partial class BattleSquad
{
    /// <summary>However many changes work together, this much of every number is left.</summary>
    private const int LeastShare = 2000;
    private const int LeastArmour = -50;

    /// <summary>Of 100 shots at least one hits, however badly somebody aims.</summary>
    private const int LeastAccuracy = 100;

    private readonly int _meleeAttack;
    private readonly int _rangedAttack;
    private readonly int _impact;
    private readonly int _worth;
    private readonly SquadChange _lasting;
    private readonly IReadOnlyDictionary<string, int> _resistance;
    private readonly KeyValuePair<string, int>[] _magicOfBlows;
    private readonly KeyValuePair<string, int>[] _magicOfShots;
    private BattlePoint? _centre;
    private long? _spread;
    private bool? _isAlive;

    internal BattleSquad(int index, int side, SquadSetup setup, GameRules rules)
    {
        Index = index;
        Side = side;
        SquadId = setup.SquadId;
        Unit = setup.Unit;
        Level = setup.Level;
        Mana = setup.Mana;
        Spells = setup.Spells ?? [];
        Abilities = [.. (setup.Abilities ?? []).Where(ability => ability.Kind == AbilityKind.Order)];
        Standing = [.. (setup.Abilities ?? []).Where(ability => ability.Kind == AbilityKind.Battle)];
        _lasting = SquadChange.Sum(setup.Changes ?? []);
        _resistance = setup.Resistance ?? new Dictionary<string, int>();
        _magicOfBlows = [.. setup.Magic?.Blows ?? new Dictionary<string, int>()];
        _magicOfShots = [.. setup.Magic?.Shots ?? new Dictionary<string, int>()];
        _worth = Combat.WorthOf(rules, Unit, Level);
        CanFlee = setup.CanFlee;
        MaximumHealth = AtLevel(Unit.Health);
        StrengthAtStart = Combat.StrengthOf(rules, Unit, Level, setup.FigureHealth.Sum());
        Poise = Combat.Poise(rules, Unit, MaximumHealth);
        CriticalChance = Combat.CriticalChanceOf(rules, Unit);
        AverageRoll = Combat.AverageRoll(rules, CriticalChance);
        _hardRoll = Combat.AverageRoll(rules, FixedMath.Whole);
        _meleeAttack = AtLevel(Unit.Melee.Attack);
        _rangedAttack = AtLevel(Unit.Ranged?.Attack ?? 0);
        _impact = AtLevel(Unit.Charge?.Impact ?? Unit.Crash?.Impact ?? 0);

        int AtLevel(int value) => Combat.AtLevel(rules, Unit, value, Level);
    }

    public int Index { get; }

    public int Side { get; }

    public int SquadId { get; }

    public UnitDef Unit { get; }

    public int Level { get; }

    public int MaximumHealth { get; }

    /// <summary>What keeps each of its figures on its feet. See <see cref="Combat.Poise"/>.</summary>
    public long Poise { get; }

    /// <summary>Chance that one of its blows or shots that lands is a critical hit, in basis points.</summary>
    public int CriticalChance { get; }

    /// <summary>What its blows and shots do on average, see <see cref="Combat.AverageRoll"/>.</summary>
    internal int AverageRoll { get; }

    public int MeleeAttack => WithChanges(_meleeAttack, change => change.Attack + change.Blows);

    /// <summary>How much of what is harmful about a spell of this element the squad is spared, in basis points. Below 0 it suffers more.</summary>
    public int ResistanceTo(string element) => _resistance.GetValueOrDefault(element);

    /// <summary>
    /// What the elements in its weapons add to blows against somebody, or to shots and throws, as a share of the damage in basis points.
    /// Of each element they are spared as much as of its spells.
    /// </summary>
    /// <param name="shoots">Whether it is about what it shoots or throws, and not about its blows.</param>
    public int MagicAgainst(BattleSquad victims, bool shoots)
    {
        long sum = 0;
        foreach ((string element, int share) in shoots ? _magicOfShots : _magicOfBlows)
        {
            sum += (long)share * (FixedMath.Whole - victims.ResistanceTo(element));
        }

        return FixedMath.MulDiv(sum, 1, FixedMath.Whole);
    }

    public int RangedAttack => WithChanges(_rangedAttack, change => change.Attack + change.Shots);

    public int Impact => WithChanges(_impact, change => change.Attack);

    public int Speed => WithChanges(Unit.Speed, change => change.Speed);

    /// <summary>How fast it is without spells, which end sooner or later.</summary>
    public int UsualSpeed => FixedMath.ApplyBasisPoints(Unit.Speed, ShareLeft(_lasting.Speed));

    /// <summary>Time between two blows of one figure.</summary>
    public int MeleeInterval => WithChanges(Unit.Melee.IntervalMs, change => change.Interval);

    /// <summary>Time between two shots of one figure. 0 for whoever does not shoot.</summary>
    public int RangedInterval => WithChanges(Unit.Ranged?.IntervalMs ?? 0, change => change.Interval);

    /// <summary>How far it shoots. 0 for whoever does not.</summary>
    public int Range => WithChanges(Unit.Ranged?.Range ?? 0, change => change.Range);

    /// <summary>Chance of each shot to hit, in basis points. 0 for whoever does not shoot. Nobody hits more often than always.</summary>
    public int Accuracy
    {
        get
        {
            int usual = Unit.Ranged?.Accuracy ?? 0;
            return usual > 0 && SumOfChanges(change => change.Aim) is not 0 and int sum ? Math.Clamp(usual + sum, LeastAccuracy, FixedMath.Whole) : usual;
        }
    }

    /// <summary>How many shots each figure has when it comes into the battle. Shots are counted out only once, so no spell changes it.</summary>
    public int ShotsAtStart => FixedMath.ApplyBasisPoints(Unit.Ranged?.Shots ?? 0, ShareLeft(_lasting.Supply));

    public int Armour => Math.Clamp(Unit.Armour + SumOfChanges(change => change.Armour), LeastArmour, Combat.MostArmour);

    /// <summary>How much one unhurt figure withstands. It decides who rides down whom.</summary>
    public long Toughness => Combat.EffectiveHealth(MaximumHealth, Armour);

    /// <summary>What the squad can cast, weaker spells first.</summary>
    public IReadOnlyList<SpellDef> Spells { get; }

    public int Mana { get; internal set; }

    /// <summary>How long the caster has been at the present spell.</summary>
    public int CastingMs { get; internal set; }

    /// <summary>Spells that still change something about the squad, and the tick on which each of them ends.</summary>
    public IReadOnlyList<(SpellDef Spell, int EndsAt)> Changes => ChangeList;

    public IReadOnlyList<BattleFigure> Figures => FigureList;

    public SquadOrder Order { get; internal set; } = SquadOrder.Guard;

    /// <summary>What it goes on with after the spell that it has been told to cast. Without such a spell it means nothing.</summary>
    public SquadOrder Later { get; internal set; } = SquadOrder.Guard;

    /// <summary>What it has been told, apart from a spell that it has chosen itself.</summary>
    public SquadOrder Told => IsOwnChoice ? Later : Order;

    /// <summary>Whether it has chosen the present spell itself. See <see cref="BattleCommand"/>.</summary>
    public bool IsOwnChoice { get; internal set; }

    /// <summary>Whether it may choose spells and abilities by itself. See <see cref="SpellChoice"/>.</summary>
    public bool CastsAlone { get; internal set; } = true;

    /// <summary>See <see cref="BattleCommand"/>.</summary>
    public int Pace { get; internal set; }

    /// <summary>The enemy squad that it went for in the last tick, or -1.</summary>
    public int Quarry { get; internal set; } = -1;

    /// <summary>Whether it was told to fight hand to hand, and keeps its shots for later. See <see cref="WeaponChoice"/>.</summary>
    public bool ChoosesBlows { get; internal set; }

    /// <summary>Whether any of its living figures can still shoot. A squad without shots fights hand to hand anyway.</summary>
    public bool HasShotsLeft => FigureList.Exists(figure => figure.IsAlive && figure.ShotsLeft > 0);

    /// <summary>See <see cref="SquadSetup.CanFlee"/>.</summary>
    public bool CanFlee { get; }

    public bool HasEscaped { get; internal set; }

    /// <summary>Whether all of it lies on the field.</summary>
    public bool IsDown => !HasEscaped && !IsActive;

    /// <summary>Whether it is down but not dead: it lives if its side wins, see <see cref="Battle.Recovers"/>. Until then it is out of the fight like the dead.</summary>
    public bool IsInjured { get; internal set; }

    public bool IsActive => !HasEscaped && (_isAlive ??= FigureList.Exists(figure => figure.IsAlive));

    /// <summary>What it was worth when the battle began, with the wounds that it had already.</summary>
    public int StrengthAtStart { get; }

    /// <summary>What it is worth with the wounds that it has now, see <see cref="Combat.StrengthOf"/>.</summary>
    public int Strength => FixedMath.MulDiv(_worth, FigureList.Sum(figure => Math.Max(0, figure.Health)), (long)MaximumHealth * Unit.Figures);

    internal List<(SpellDef Spell, int EndsAt)> ChangeList { get; } = [];

    internal List<BattleFigure> FigureList { get; } = [];

    /// <summary>Whether it has just come in, and is on the way to its friends without having been told so.</summary>
    internal bool IsJoining { get; set; }

    /// <summary>Squad that last shot at this one, or -1.</summary>
    internal int LastShooter { get; set; } = -1;

    internal int LastShotTick { get; set; }

    /// <summary>Whether a move or retreat order has been carried out.</summary>
    internal bool HasArrived => FigureList.TrueForAll(figure => !figure.IsAlive || figure.HasArrived);

    /// <summary>Middle of the living figures.</summary>
    public BattlePoint Centre => _centre ??= FindCentre();

    /// <summary>No living figure is farther from the middle than this.</summary>
    internal long Spread => _spread ??= FigureList.Where(figure => figure.IsAlive).Select(figure => FixedMath.Sqrt(figure.Position.SquaredDistanceTo(Centre)) + 1).DefaultIfEmpty().Max();

    /// <summary>Has to be called whenever a figure has moved or fallen. Everybody asks for the middle of everybody all the time, and whether they are still there.</summary>
    internal void ForgetCentre() => (_centre, _spread, _isAlive) = (null, null, null);

    private BattlePoint FindCentre()
    {
        long x = 0;
        long y = 0;
        int count = 0;
        foreach (BattleFigure figure in FigureList)
        {
            if (figure.IsAlive)
            {
                x += figure.Position.X;
                y += figure.Position.Y;
                count++;
            }
        }

        return count == 0 ? default : new BattlePoint((int)(x / count), (int)(y / count));
    }

    /// <summary>
    /// What one more change would do to the squad as it is now, with all limits: armour and aim in points, and everything else in
    /// basis points of what it is at the moment. Blows and shots get what is said about them on top of the attack. Nobody gets more
    /// shots any more.
    /// </summary>
    public SquadChange EffectOf(SquadChange change)
    {
        int armour = Math.Clamp(Unit.Armour + SumOfChanges(other => other.Armour) + change.Armour, LeastArmour, Combat.MostArmour);
        return new SquadChange(
            Relative(other => other.Speed),
            Relative(other => other.Attack),
            armour - Armour,
            Relative(other => other.Interval),
            Relative(other => other.Range),
            Relative(other => other.Attack + other.Blows) - Relative(other => other.Attack),
            Shots: Relative(other => other.Attack + other.Shots) - Relative(other => other.Attack),
            Aim: Accuracy == 0 ? 0 : Math.Clamp(Unit.Ranged!.Accuracy + SumOfChanges(other => other.Aim) + change.Aim, LeastAccuracy, FixedMath.Whole) - Accuracy);

        int Relative(Func<SquadChange, int> part)
        {
            int sum = SumOfChanges(part);
            return ((ShareLeft(sum + part(change)) - ShareLeft(sum)) * FixedMath.Whole) / ShareLeft(sum);
        }
    }

    private static int ShareLeft(int sum) => Math.Max(LeastShare, FixedMath.Whole + sum);

    private int WithChanges(int value, Func<SquadChange, int> part) =>
        SumOfChanges(part) is not 0 and int sum ? FixedMath.ApplyBasisPoints(value, ShareLeft(sum)) : value;

    private int SumOfChanges(Func<SquadChange, int> part)
    {
        int sum = part(_lasting);
        foreach ((SpellDef spell, _) in ChangeList)
        {
            sum += part(spell.Change!);
        }

        return VoiceList.Count + AuraList.Count == 0 ? sum : sum + SumOfAbilities(part);
    }
}

public sealed class BattleFigure
{
    internal BattleFigure(int id, int slot, int health, int shots, BattlePoint position)
    {
        Id = id;
        Slot = slot;
        Health = health;
        ShotsLeft = shots;
        Position = position;
    }

    public int Id { get; }

    /// <summary>Place in the squad formation.</summary>
    public int Slot { get; }

    public int Health { get; internal set; }

    public int ShotsLeft { get; internal set; }

    public BattlePoint Position { get; internal set; }

    /// <summary>
    /// Milliseconds until the next attack. Slightly below zero when an attack became due between
    /// two ticks, so intervals that are not a multiple of the tick keep their exact average.
    /// </summary>
    public int Cooldown { get; internal set; }

    /// <summary>The straight run that a rider has behind it, up to the run-up of a full charge.</summary>
    public int Momentum { get; internal set; }

    /// <summary>Time until the figure is back on its feet. Until then it neither moves nor gets on with its attack.</summary>
    public int DownMs { get; internal set; }

    /// <summary>Time until it has got over a heavy stagger, a throw or a parry that could be seen. Until then it is as helpless as on the ground.</summary>
    public int ReelingMs { get; internal set; }

    /// <summary>Whether something has interrupted it, so that it neither moves nor gets on with its attack.</summary>
    public bool IsInterrupted => DownMs > 0 || ReelingMs > 0;

    /// <summary>Whether it stands with its spear ready for a charge.</summary>
    public bool IsBraced { get; internal set; }

    /// <summary>Figure being fought, or -1.</summary>
    public int Victim { get; internal set; } = -1;

    /// <summary>What <see cref="Victim"/> was in the tick before this one.</summary>
    internal int LastVictim { get; set; } = -1;

    public bool IsAlive => Health > 0;

    /// <summary>Set once a moving or retreating figure is where it was sent. It stays set when others push it away.</summary>
    internal bool HasArrived { get; set; }

    /// <summary>Where a move order ends for this figure. Null while it is still on the way there.</summary>
    internal BattlePoint? Place { get; set; }

    /// <summary>Set when a rock got between the figure and its place. From then on it goes to the destination itself.</summary>
    internal bool IsCutOff { get; set; }

    /// <summary>
    /// The last step of a rider, without pushes from others, or the direction in which a creature crashes through a crowd or breathes.
    /// </summary>
    public (int X, int Y) Heading { get; internal set; }

    /// <summary>Everyone whom a rider has hit in its present charge.</summary>
    internal List<int> Trampled { get; } = [];

    /// <summary>The rest of the way that a collision throws it. Half of it goes with every tick.</summary>
    internal (int X, int Y) Thrown { get; set; }

    /// <summary>Time until it can be knocked down again.</summary>
    internal int SteadyMs { get; set; }

    /// <summary>Time in which it resists ordinary interruptions, because it was interrupted a moment ago.</summary>
    internal int ComposedMs { get; set; }

    /// <summary>Ordinary interruptions since its last attack.</summary>
    internal int Interruptions { get; set; }

    /// <summary>How long it has kept its place.</summary>
    internal int StandingMs { get; set; }

    /// <summary>How far it is with breaking out of a crowd. Null for everybody who cannot do that.</summary>
    public BattleCrash? Crash { get; internal init; }

    /// <summary>How far it is with its breath. Null for everybody who has none.</summary>
    public BattleBreath? Breath { get; internal init; }

    /// <summary>How many blows it has struck of those that it strikes in turn, see <see cref="MeleeDef.Blows"/>. Nobody counts all others.</summary>
    public int BlowsStruck { get; internal set; }
}
