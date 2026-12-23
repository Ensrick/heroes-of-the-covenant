namespace Covenant.Core.Definitions;

/// <summary>
/// A swing that hits everybody of the enemy in front of a large creature. The one that it aims at gets the whole blow. Each of them
/// can be missed, parry or withstand it on their own, and nothing of it carries over to anybody whom it did not touch.
/// </summary>
/// <param name="Arc">How wide the swing is, in degrees. The one that it aims at is in the middle.</param>
/// <param name="Targets">How many it hits at most, with that one.</param>
/// <param name="Share">What the others get of its damage and its force, in basis points.</param>
public sealed record SweepDef(int Arc, int Targets, int Share);

/// <summary>
/// How a large creature gets out of a crowd: it leans into it for a moment, and then runs through everybody who is much lighter.
/// Riders do that with their momentum, see <see cref="ChargeDef"/>. This needs none.
/// </summary>
/// <param name="Impact">Damage to everybody in the way, before armour.</param>
/// <param name="Run">How far it runs, in milli-tiles. Whoever is in the way takes some of that.</param>
/// <param name="Speed">How fast it runs, in milli-tiles per second.</param>
/// <param name="LeanMs">How long it can be seen to gather itself before that. It does not strike meanwhile.</param>
/// <param name="PauseMs">Time until it can do that again.</param>
/// <param name="Enemies">So many much lighter enemies have to be able to strike at it before it does.</param>
public sealed record CrashDef(int Impact, int Run, int Speed, int LeanMs, int PauseMs, int Enemies);
