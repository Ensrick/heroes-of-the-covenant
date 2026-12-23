namespace Covenant.Core.Definitions;

/// <summary>Something precious that every world has once, and that a champion can carry. Its numbers say all that it does.</summary>
/// <param name="Army">What is different in battle about every squad in the army of the bearer.</param>
/// <param name="Bearer">What is different in battle about the bearer alone.</param>
/// <param name="March">Movement that the squads of the army have in addition every turn.</param>
/// <param name="Sight">How much farther the army sees.</param>
/// <param name="Healing">Share of full health that the squads of the army regain in addition every turn.</param>
/// <param name="Mana">What the bearer has in addition every turn.</param>
/// <param name="Price">Gold that a merchant asks for it. No merchant carries one that has no price.</param>
/// <param name="Shoots">See <see cref="IBenefit.Shoots"/>.</param>
/// <param name="Loot">See <see cref="IBenefit.Loot"/>.</param>
public sealed record ArtifactDef(
    string Id, string Name, SquadChange? Army = null, SquadChange? Bearer = null, int March = 0, int Sight = 0, int Healing = 0, int Mana = 0, int Price = 0,
    bool? Shoots = null, int Loot = 0) : IBenefit;
