using Covenant.Core.Definitions;

namespace Covenant.Core.Battles;

public enum OrderKind
{
    /// <summary>Stand, and fight enemies that come close.</summary>
    Guard,

    /// <summary>Walk to a point without stopping to fight.</summary>
    Move,

    /// <summary>Chase one enemy squad.</summary>
    Attack,

    /// <summary>Leave the battlefield on the own side.</summary>
    Retreat,
}

public readonly record struct SquadOrder(OrderKind Kind, int TargetSquad = -1, BattlePoint Destination = default)
{
    public static SquadOrder Guard => new(OrderKind.Guard);

    public static SquadOrder Retreat => new(OrderKind.Retreat);

    public static SquadOrder MoveTo(BattlePoint point) => new(OrderKind.Move, Destination: point);

    public static SquadOrder AttackSquad(int squad) => new(OrderKind.Attack, TargetSquad: squad);
}

/// <summary>An instruction from a player or an AI. Both go through the same door.</summary>
public readonly record struct BattleCommand(int Side, int Squad, SquadOrder Order);

/// <param name="SquadId">Id in the campaign, so that the result can be written back.</param>
/// <param name="FigureHealth">Current health of each living figure.</param>
public sealed record SquadSetup(int SquadId, UnitDef Unit, int Level, IReadOnlyList<int> FigureHealth);

public sealed class BattleSquad
{
    internal BattleSquad(int index, int side, SquadSetup setup)
    {
        Index = index;
        Side = side;
        SquadId = setup.SquadId;
        Unit = setup.Unit;
        Level = setup.Level;
    }

    public int Index { get; }

    public int Side { get; }

    public int SquadId { get; }

    public UnitDef Unit { get; }

    public int Level { get; }

    public required int MaximumHealth { get; init; }

    public required int MeleeAttack { get; init; }

    public required int RangedAttack { get; init; }

    public IReadOnlyList<BattleFigure> Figures => FigureList;

    public SquadOrder Order { get; internal set; } = SquadOrder.Guard;

    public bool HasEscaped { get; internal set; }

    public bool IsActive => !HasEscaped && FigureList.Exists(figure => figure.IsAlive);

    internal List<BattleFigure> FigureList { get; } = [];

    /// <summary>Middle of the living figures.</summary>
    public BattlePoint Centre
    {
        get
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

    /// <summary>Figure being fought, or -1.</summary>
    public int Victim { get; internal set; } = -1;

    public bool IsAlive => Health > 0;
}
