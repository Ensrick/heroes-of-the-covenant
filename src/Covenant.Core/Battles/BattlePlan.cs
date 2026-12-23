namespace Covenant.Core.Battles;

/// <summary>What one captain likes better than another when several things are about as good. Shares are in basis points.</summary>
/// <param name="Shooters">
/// How much of their harm counts for shooters. It is less than all of it, because whoever goes for them often has to walk far, under
/// their arrows and past others.
/// </param>
/// <param name="Together">How much more it counts to go for somebody whom others of the side go for already.</param>
/// <param name="Patience">Whoever takes this long to reach counts half, in milliseconds.</param>
/// <param name="Whim">By how much a captain likes or dislikes any single enemy squad at most, for no reason at all.</param>
/// <param name="Stay">How much more it counts to go on with somebody than to begin with somebody else.</param>
/// <param name="Aside">How far to one side of the enemy the line goes. Dice decide to which one, or whether it goes straight at them.</param>
/// <param name="GoesToMeet">Whether a defender goes to meet the enemy at once, and does not wait for them.</param>
/// <param name="MindsSwings">Which rules for the wide swings of large creatures it follows, see <see cref="SwingSense"/>. None yet: they are being measured one by one.</param>
public sealed record BattlePlan(
    string Name, int Shooters = 8_000, int Together = 11_000, int Patience = 2_500, int Whim = 1_500, int Stay = 20_000, int Aside = 2 * BattlePoint.Tile, bool GoesToMeet = false, int MindsSwings = 0)
{
    /// <summary>The seed of a battle gives each side one of them. They are about equally good, so that nobody has luck with their captain.</summary>
    public static IReadOnlyList<BattlePlan> All { get; } =
    [
        new("Shooters first", Shooters: 9_500),
        new("One after the other", Together: 14_000),
        new("The closest first", Patience: 1_500, GoesToMeet: true),
    ];
}
