namespace Covenant.Core.Definitions;

/// <summary>Something that can be built at a temple, level by level.</summary>
public sealed record BuildingDef(string Id, string Name, IReadOnlyList<BuildingLevel> Levels);

/// <summary>What one more level of a building costs, and what it adds to the levels before it.</summary>
/// <param name="Price">Gold, paid once.</param>
/// <param name="Income">Gold for the owner of the temple every turn.</param>
/// <param name="Yields">Goods for the owner of the temple every turn.</param>
/// <param name="Needs">Goods that it uses up every turn.</param>
/// <param name="Recruits">Squads that can be recruited at the temple every turn.</param>
/// <param name="Relief">Part of the goods that the squads of the owner no longer need, in basis points.</param>
/// <param name="Training">Levels that all new squads of the owner have more.</param>
/// <param name="Garrison">Squads that join the garrison of the temple.</param>
/// <param name="Magic">Magic that the owner commands. See <see cref="AllegianceDef"/>.</param>
public sealed record BuildingLevel(
    int Price,
    int Income = 0,
    Goods Yields = default,
    Goods Needs = default,
    int Recruits = 0,
    int Relief = 0,
    int Training = 0,
    IReadOnlyList<SquadSpec>? Garrison = null,
    int Magic = 0)
{
    /// <summary>Whether it is good for nothing but gold and goods.</summary>
    public bool OnlyPays => this == new BuildingLevel(Price, Income, Yields, Needs);
}
