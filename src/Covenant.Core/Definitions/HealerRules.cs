namespace Covenant.Core.Definitions;

/// <summary>
/// What healers and temples ask for their work. How much healers heal says <see cref="BuildingDef.Healing"/>, and who brings the fallen
/// back <see cref="BuildingDef.BringsBack"/>.
/// </summary>
/// <param name="Price">What it costs to heal wounds, as a share of what whoever has them is worth, in basis points.</param>
/// <param name="PerLevel">Gold that it costs for every level above the first to bring back a champion, on top of what a new one costs.</param>
public sealed record HealerRules(int Price = 1000, int PerLevel = 100);
