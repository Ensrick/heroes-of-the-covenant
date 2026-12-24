namespace Covenant.Core.Definitions;

public enum SpellTarget
{
    Foe,
    Friend,
}

/// <summary>What casters ask of their god in a battle. Its numbers say all that it does.</summary>
/// <param name="Faiths">Ids of every <see cref="FaithDef"/> whose casters know it. Nothing follows from an element alone, so each one is named.</param>
/// <param name="Element">Id of the <see cref="ElementDef"/> that it belongs to, one of those of each of its faiths. It decides who resists it.</param>
/// <param name="Building">Id of the <see cref="BuildingDef"/> that teaches it to the whole realm. Null if everyone of its faiths knows it.</param>
/// <param name="Mana">What it costs the caster, once it is done.</param>
/// <param name="CastMs">For this long the caster stands and does nothing else.</param>
/// <param name="Range">Gap to the target in milli-tiles.</param>
/// <param name="Radius">
/// Every squad of the target's side that has its middle this close to the middle of the target is affected too. 0 for a
/// single squad.
/// </param>
/// <param name="Damage">Damage to every affected squad before resistance. Like the prices, it is for a caster of level 1.</param>
/// <param name="Healing">Health that the living figures of every affected squad get back.</param>
/// <param name="Change">What is different about every affected squad afterwards, or null.</param>
/// <param name="DurationMs">For how long.</param>
public sealed record SpellDef(
    string Id,
    string Name,
    IReadOnlyList<string> Faiths,
    string Element,
    int Mana,
    int CastMs,
    int Range,
    SpellTarget Target,
    int Radius = 0,
    int Damage = 0,
    int Healing = 0,
    SquadChange? Change = null,
    int DurationMs = 0,
    string? Building = null);

/// <summary>What a spell, an artifact, a culture, a race or a shield makes different about a squad in battle.</summary>
/// <param name="Speed">Added to the speed, in basis points of it.</param>
/// <param name="Attack">Added to the damage of blows, shots and charges, in basis points of it.</param>
/// <param name="Armour">Added to the armour.</param>
/// <param name="Interval">Added to the time between two blows and between two shots, in basis points of it. Below 0 the squad strikes and shoots faster.</param>
/// <param name="Range">Added to how far the squad shoots, in basis points of it.</param>
/// <param name="Blows">Added to the damage of blows alone, in basis points of it, on top of <paramref name="Attack"/>.</param>
/// <param name="Shots">The same for shots and throws.</param>
/// <param name="Aim">Added to the chance of each shot to hit, in basis points of all shots: with 800 there are 8 more hits in 100 shots.</param>
/// <param name="Supply">Added to how many shots everybody has when a battle begins, in basis points of them. Later it changes nothing.</param>
public sealed record SquadChange(
    int Speed = 0, int Attack = 0, int Armour = 0, int Interval = 0, int Range = 0, int Blows = 0, int Shots = 0, int Aim = 0, int Supply = 0)
{
    /// <summary>What several changes do together: they add up.</summary>
    public static SquadChange Sum(IEnumerable<SquadChange> changes) => changes.Aggregate(new SquadChange(), (sum, change) => new SquadChange(
        sum.Speed + change.Speed, sum.Attack + change.Attack, sum.Armour + change.Armour, sum.Interval + change.Interval, sum.Range + change.Range, sum.Blows + change.Blows,
        Shots: sum.Shots + change.Shots, Aim: sum.Aim + change.Aim, Supply: sum.Supply + change.Supply));
}
