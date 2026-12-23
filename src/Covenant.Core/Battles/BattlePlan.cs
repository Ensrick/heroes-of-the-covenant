using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>What one captain likes better than another when several things are about as good. Shares are in basis points.</summary>
/// <param name="Soft">How much more it counts to go for shooters and casters.</param>
/// <param name="Together">How much more it counts to go for somebody whom others of the side go for already.</param>
/// <param name="Risk">How much it counts what the enemy does to a squad meanwhile, against what the squad does to the enemy.</param>
/// <param name="Patience">Whoever takes this long to reach counts half, in milliseconds.</param>
/// <param name="Whim">By how much a captain likes or dislikes any single enemy squad at most, for no reason at all.</param>
/// <param name="Stay">How much more it counts to go on with somebody than to begin with somebody else.</param>
/// <param name="Busy">The same for whoever fights hand to hand already.</param>
/// <param name="Aside">How far to one side of the enemy the line goes. Dice decide to which one, or whether it goes straight at them.</param>
/// <param name="GoesToMeet">Whether a defender goes to meet the enemy at once, and does not wait for them.</param>
public sealed record BattlePlan(
    string Name, int Soft = FixedMath.Whole, int Together = 11_000, int Risk = 0, int Patience = 2_500, int Whim = 1_000, int Stay = 15_000, int Busy = 20_000,
    int Aside = 5 * BattlePoint.Tile, bool GoesToMeet = false, int Guards = 1, int Detours = 1, int Blocked = 3, int Magic = 1, int Brace = 2, int Harm = 1, int Room = 0, int Cover = 7_000, int Threat = 12_000)
{
    /// <summary>The seed of a battle gives each side one of them. They are about equally good, so that nobody has luck with their captain.</summary>
    public static IReadOnlyList<BattlePlan> All { get; } =
    [
        new("Shooters and casters first", Soft: 15_000),
        new("One after the other", Together: 14_000),
        new("The closest first", Patience: 2_000, GoesToMeet: true),
    ];
}
