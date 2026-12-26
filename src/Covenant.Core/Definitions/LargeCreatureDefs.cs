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

/// <summary>
/// What a creature breathes at those in front of it, now and then and by itself: a strip of fire, steam or whatever its element is. It
/// hurts friends and enemies alike, each of them once, and only resistance to the element and wards help. It pushes nobody.
/// </summary>
/// <param name="Name">What players read, like "Hot steam".</param>
/// <param name="Element">Id of the <see cref="ElementDef"/> whose damage it does.</param>
/// <param name="Damage">What everybody in it takes at level 1.</param>
/// <param name="Range">How long the strip is from the edge of the body, in milli-tiles.</param>
/// <param name="Width">How wide the whole strip is, in milli-tiles.</param>
/// <param name="WindUpMs">How long it can be seen to draw breath before that. It stands still and does not strike meanwhile.</param>
/// <param name="LastsMs">How long it breathes. Whoever steps into the strip meanwhile is hurt as well.</param>
/// <param name="PauseMs">Time until it can do that again.</param>
/// <param name="Enemies">So many enemies have to be in the strip before it does, or all whom it sees on the field if they are fewer.</param>
public sealed record BreathDef(string Name, string Element, int Damage, int Range, int Width, int WindUpMs, int LastsMs, int PauseMs, int Enemies);

/// <summary>One of several blows that a creature strikes in turn, like a claw and a bite. A blow that misses counts as well.</summary>
/// <param name="Name">What it is called in one unit, in small letters.</param>
/// <param name="Attack">Share of the usual damage of its blows, in basis points. On average over all of them it is the whole.</param>
/// <param name="Force">Share of the mass of the figure that it carries, in basis points. Null for that of the other blows.</param>
/// <param name="Sweeps">Whether it hits those beside its victim, if the unit has a <see cref="SweepDef"/>.</param>
public sealed record BlowDef(string Name, int Attack = 10_000, int? Force = null, bool Sweeps = true);
