namespace Covenant.Core.Definitions;

/// <summary>Who can be held captive in the lairs of one tier of danger, and joins whoever beats the creatures there.</summary>
/// <param name="Tier">See <see cref="PlaceDef.Tier"/>.</param>
/// <param name="Odds">Chance that somebody is there, in basis points. Nobody is where an artifact lies.</param>
/// <param name="Units">Ids of those of whom chance picks one. A conventional type comes from any of the races.</param>
public sealed record CaptiveDef(int Tier, int Odds, IReadOnlyList<string> Units);
