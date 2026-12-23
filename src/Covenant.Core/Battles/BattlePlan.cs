using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>What a captain likes better when several things are about as good. All numbers are shares in basis points.</summary>
/// <param name="Soft">How much more it counts to go for shooters and casters.</param>
/// <param name="Together">How much more it counts to go for somebody whom others of the side go for already.</param>
/// <param name="Risk">How much it counts what the enemy does to a squad meanwhile, against what the squad does to the enemy.</param>
/// <param name="Whim">By how much a captain likes or dislikes any single enemy squad at most, for no reason at all.</param>
/// <param name="Stay">How much more it counts to go on with somebody than to begin with somebody else.</param>
/// <param name="Patience">Whoever takes this long to reach counts half, in milliseconds.</param>
/// <param name="Guards">Whether somebody stays with their own shooters and casters while enemy riders are free to come for them.</param>
/// <param name="Detours">Whether fast squads ride around the line of the enemy.</param>
public sealed record BattlePlan(
    string Name = "", int Soft = FixedMath.Whole, int Together = 12_000, int Risk = 5_000, int Whim = 0, int Stay = 13_333, int Patience = 4_000, int Guards = 1, int Detours = 1, int Crowd = 20_000, int Uncovered = 5_000);
