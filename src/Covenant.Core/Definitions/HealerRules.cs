namespace Covenant.Core.Definitions;

/// <summary>What healers ask for their work. How much they heal says <see cref="BuildingDef.Healing"/>.</summary>
/// <param name="Price">What it costs to heal wounds, as a share of what whoever has them is worth, in basis points.</param>
/// <param name="PerLevel">Gold that it costs for every level above the first to bring back a champion, on top of what a new one costs.</param>
public sealed record HealerRules(int Price = 1000, int PerLevel = 100);
