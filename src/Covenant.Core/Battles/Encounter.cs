using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>
/// Both sides of a battle before it begins. It never changes and knows nothing of the world around it, so it can be played as
/// often as anybody likes, on any thread.
/// </summary>
/// <param name="attackers">In the order of their army, which is the order in which they fight where there are <paramref name="slots"/>.</param>
/// <param name="defenders">The same for the other side.</param>
/// <param name="layout">See <see cref="Layout"/>.</param>
/// <param name="slots">See <see cref="Slots"/>.</param>
public sealed class Encounter(
    GameRules rules, IReadOnlyList<SquadSetup> attackers, IReadOnlyList<SquadSetup> defenders, FieldLayout layout = FieldLayout.Sides, int? slots = null)
{
    /// <summary>How many battles captains play ahead before they say what they expect.</summary>
    public const int UsualForecast = 9;

    public IReadOnlyList<SquadSetup> Attackers { get; } = attackers;

    public IReadOnlyList<SquadSetup> Defenders { get; } = defenders;

    /// <summary>How the two armies stand. It depends on where they are in the world, and is no question of dice.</summary>
    public FieldLayout Layout { get; } = layout;

    /// <summary>How many squads of each side fight at once. Null in the open, where everybody does.</summary>
    public int? Slots { get; } = slots;

    /// <summary>
    /// The same seed and number always give the same battlefield and dice. Where there are slots, they decide how much room there is, and
    /// elsewhere the larger army.
    /// </summary>
    public Battle Begin(ulong seed, int number) => new(
        rules,
        ArenaFactory.Create(Rng.ForPurpose(seed, "arena", number), Slots ?? Math.Max(Attackers.Count, Defenders.Count), Layout),
        Attackers, Defenders, Rng.ForPurpose(seed, "battle", number), Slots);

    /// <summary>Plays the battle ahead a few times, with captains on both sides, and sums up what that means for one of them.</summary>
    /// <param name="lord">Id of the squad that is the lord of that side. Null if none of them is.</param>
    /// <param name="seed">Not that of the real battle, or everybody would know its field and its dice.</param>
    public Forecast Foresee(int side, int? lord, ulong seed, int battles)
    {
        List<Ending> endings = [];
        for (int number = 0; number < battles; number++)
        {
            Battle battle = Begin(seed, number);
            BattleAi.PlayOut(battle);
            endings.Add(EndingOf(battle, side, lord));
        }

        return Forecast.Of(endings);
    }

    /// <summary>The same for two encounters that always go the same way, for whoever wants to remember what came of them.</summary>
    public ulong Hash()
    {
        StateHash hash = new();
        hash.Add((long)Layout);
        hash.Add(Slots ?? 0);
        foreach (IReadOnlyList<SquadSetup> side in (IReadOnlyList<SquadSetup>[])[Attackers, Defenders])
        {
            hash.Add(side.Count);
            foreach (SquadSetup squad in side)
            {
                hash.Add(squad.SquadId);
                hash.Add(squad.Unit.Id);
                hash.Add(squad.Level);
                hash.Add(squad.Mana);
                hash.Add(squad.CanFlee ? 1 : 0);
                AddAll(squad.FigureHealth, health => hash.Add(health));
                AddAll(squad.Spells ?? [], spell => hash.Add(spell.Id));
                AddAll(squad.Abilities ?? [], ability =>
                {
                    hash.Add(ability.Id);

                    // Only for those who do more with it, so that all others count as they did before there were any.
                    if (ability.Better != 0)
                    {
                        hash.Add(ability.Better);
                    }
                });
                AddAll(squad.Changes ?? [], change => AddAll(PartsOf(change), number => hash.Add(number)));
                AddElements(squad.Resistance);
                AddElements(squad.Magic?.Blows);
                AddElements(squad.Magic?.Shots);
            }
        }

        return hash.Value;

        // Whatever has nothing to do with shots alone counts as it did before there was anything about them.
        static int[] PartsOf(SquadChange change) =>
        [
            change.Speed, change.Attack, change.Armour, change.Interval, change.Range, change.Blows,
            .. change is { Shots: 0, Aim: 0, Supply: 0 } ? (int[])[] : [change.Shots, change.Aim, change.Supply],
        ];

        void AddElements(IReadOnlyDictionary<string, int>? elements) =>
            AddAll([.. (elements ?? new Dictionary<string, int>()).OrderBy(element => element.Key, StringComparer.Ordinal)], element =>
            {
                hash.Add(element.Key);
                hash.Add(element.Value);
            });

        void AddAll<T>(IReadOnlyCollection<T> parts, Action<T> add)
        {
            hash.Add(parts.Count);
            foreach (T part in parts)
            {
                add(part);
            }
        }
    }

    /// <summary>What a battle that is over has left of one side, by the rules of the world.</summary>
    /// <param name="lord">See <see cref="Foresee"/>.</param>
    public Ending EndingOf(Battle battle, int side, int? lord)
    {
        bool hasLost = battle.HasLost(side);
        BattleSquad[] squads = [.. battle.Squads.Where(squad => squad.Side == side)];
        BattleSquad[] left = [.. squads.Where(IsLeft)];

        // Whoever never came in is as they were, unless there is no way out for them.
        IReadOnlyList<SquadSetup> waiting = battle.Waiting(side);
        SquadSetup[] spared = [.. waiting.Where(squad => !hasLost || squad.CanFlee)];
        int before = squads.Sum(squad => squad.StrengthAtStart) + waiting.Sum(StrengthOf);
        return new Ending(
            hasLost ? -1 : battle.HasLost(1 - side) ? 1 : 0,
            squads.Length + waiting.Count,
            left.Length + spared.Length,
            before == 0 ? 0 : FixedMath.MulDiv(left.Sum(squad => squad.Strength) + spared.Sum(StrengthOf), FixedMath.Whole, before),
            (Array.Exists(squads, squad => squad.SquadId == lord) && !Array.Exists(left, squad => squad.SquadId == lord))
                || (waiting.Any(squad => squad.SquadId == lord) && !Array.Exists(spared, squad => squad.SquadId == lord)));

        int StrengthOf(SquadSetup squad) => Combat.StrengthOf(rules, squad.Unit, squad.Level, squad.FigureHealth.Sum());

        // Whoever has left the field and has nowhere to go is lost together with the battle.
        bool IsLeft(BattleSquad squad) => squad.Figures.Any(figure => figure.IsAlive) ? !hasLost || squad.CanFlee : battle.Recovers(squad);
    }
}
