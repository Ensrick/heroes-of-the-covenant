namespace Covenant.Core.Battles;

/// <summary>What one captain likes better than another when several things are about as good. Shares are in basis points.</summary>
/// <param name="Shooters">
/// How much of their harm counts for shooters. It is less than all of it, because whoever goes for them often has to walk far, under
/// their arrows and past others.
/// </param>
/// <param name="Together">How much more it counts to go for somebody whom others of the side go for already.</param>
/// <param name="Patience">Whoever takes this long to reach counts half, in milliseconds.</param>
/// <param name="Shooting">
/// The same for archers. Whoever walks does not shoot, so they take somebody in range, and if nobody is, nearly always the closest.
/// </param>
/// <param name="Whim">By how much a captain likes or dislikes any single enemy squad at most, for no reason at all.</param>
/// <param name="Stay">How much more it counts to go on with somebody than to begin with somebody else.</param>
/// <param name="Open">
/// The squads stay in line until an enemy is this close to one of them. Whoever keeps it longer still marches while the enemy rides at
/// them and shoots, and whoever gives it up sooner arrives one by one.
/// </param>
/// <param name="Aside">How far to one side of the enemy the line goes. Dice decide to which one, or whether it goes straight at them.</param>
/// <param name="GoesToMeet">Whether a defender goes to meet the enemy at once, and does not wait for them.</param>
/// <param name="Care">
/// A champion with a smaller share of their health than this goes back behind the others of their side, when those can win without them.
/// </param>
/// <param name="Sure">What the others have to be worth for that, as a share of the enemy.</param>
/// <param name="Wall">
/// Riders go around the wings at the archers of the enemy only if at least this share of the enemies does not shoot, see
/// <see cref="BattleRide"/>. Otherwise there is nobody to go around.
/// </param>
/// <param name="Riders">
/// And only if riders who fight hand to hand are at most this share of the own side, so that others keep the enemy busy. 0 for a captain
/// whose riders always fight like everybody else.
/// </param>
/// <param name="Saddle">Then archers count so many times as much for those who shoot from a horse.</param>
/// <param name="Watch">Riders who are closer to archers than this threaten them, and somebody stays with those.</param>
/// <param name="Rescue">
/// From this far away somebody who fights hand to hand comes back when enemy riders strike at archers of the side, or are on the way
/// around it. 0 for never.
/// </param>
/// <param name="Guards">All who stay with archers or come back for them are worth at least this share of the riders. 0 for one squad in any case.</param>
/// <param name="Escort">Whether these stay with the archers as soon as enemy riders set out to go around everybody, see <see cref="BattleRide"/>.</param>
/// <param name="Ahead">Riders who are so far ahead of all the others of their side do not keep the line, but are on the way around.</param>
/// <param name="Stays">Whether those who can catch nobody stay with the archers of the side while enemy riders are about, and do not run after shooters.</param>
/// <param name="Comers">How much more riders count for all archers of the side when they come for one of these, or are on the way around.</param>
/// <param name="MindsSwings">Whether it knows what the wide swings of large creatures do, see <see cref="SwingSense"/>. Only the report asks what happens without.</param>
public sealed record BattlePlan(
    string Name, int Shooters = 8_000, int Together = 11_000, int Patience = 2_500, int Shooting = 500, int Whim = 1_500, int Stay = 20_000, int Open = 12 * BattlePoint.Tile, int Aside = 2 * BattlePoint.Tile, bool GoesToMeet = false, int Care = 3_333, int Sure = 11_000, int Wall = 2_500, int Riders = 6_000, int Saddle = 4, int Watch = 8 * BattlePoint.Tile, int Rescue = 12 * BattlePoint.Tile, int Guards = 10_000, bool Escort = true, int Ahead = 2 * BattlePoint.Tile, bool Stays = true, int Comers = 10_000, bool MindsSwings = true)
{
    /// <summary>The seed of a battle gives each side one of them. They are about equally good, so that nobody has luck with their captain.</summary>
    public static IReadOnlyList<BattlePlan> All { get; } =
    [
        new("Shooters first", Shooters: 9_500),
        new("One after the other", Together: 14_000),
        new("The closest first", Patience: 1_500, GoesToMeet: true),
    ];
}
