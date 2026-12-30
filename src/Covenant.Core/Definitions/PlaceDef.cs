using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Definitions;

/// <summary>A squad as written in content and map files.</summary>
public sealed record SquadSpec(string Unit, int Level = 1);

public enum PlaceKind
{
    Lair,

    /// <summary>A few people who live from the land. Nobody settles, builds or recruits there.</summary>
    Hamlet,
    Village,
    Temple,
    Town,

    /// <summary>
    /// The seat of a lord out in the country, who looks after the land around it. Nobody farms, trades or settles there. See <see cref="PlaceDef.Land"/>.
    /// </summary>
    Castle,
}

/// <summary>
/// What a hamlet gets out of the land. The player never deals with it: it goes to a settlement of the same side, which makes
/// gold and goods out of it, each of them as soon as a building stands there that lets followers make the same. Until then it is
/// sold cheaply, see <see cref="TradeRules.RawPrice"/>.
/// </summary>
/// <param name="Name">What it is called in the middle of a sentence.</param>
/// <param name="Income">Gold that can be made out of it every turn.</param>
/// <param name="Yields">Goods that can be made out of it every turn.</param>
public sealed record RawDef(string Name, int Income = 0, Goods Yields = default);

/// <summary>What a settlement becomes when enough followers live there.</summary>
/// <param name="Into">Id of the <see cref="PlaceDef"/>.</param>
/// <param name="Followers">How many have to live there. They stay, so this only counts them. Zero for castles, where nobody settles.</param>
/// <param name="Price">Gold that the step costs, paid when it begins.</param>
/// <param name="Turns">How many turns it takes. Until then the place stays what it is.</param>
public sealed record GrowthDef(string Into, int Followers, int Price, int Turns);

/// <summary>A kind of place on the world map: what it gives to its owner, and who holds it at first.</summary>
/// <param name="Tier">Danger, from 1 near a start to 4 far away. In random worlds everyone starts in a town of tier 1.</param>
/// <param name="Guards">Who holds it in a random world until a player takes it. Nobody where its home defence does. In a lair they gain levels by how far out it is, see <see cref="WildRules.Levels"/>. Later they grow stronger, see <see cref="WildRules.TurnsPerLevel"/>.</param>
/// <param name="Ceiling">The highest tier of buildings that it has room for. Nothing can be built where it is 0.</param>
/// <param name="Income">Gold for its owner every turn.</param>
/// <param name="Recruits">Squads that its owner can recruit here every turn.</param>
/// <param name="Healing">Health that squads of its owner regain here every turn, on top of the usual, in basis points.</param>
/// <param name="Garrison">Guards who stand here from the beginning for whoever starts here. They count as followers on guard.</param>
/// <param name="Yields">Goods for its owner every turn.</param>
/// <param name="Sight">How far its owner sees from here, in movement points over open ground. Nothing if nobody stays here to look.</param>
/// <param name="Terrains">Where random worlds put it if they can. Anywhere on land if there are none. A hamlet never lies anywhere else.</param>
/// <param name="Beside">Land or water of which there has to be some right next to it in random worlds. It does not matter if there is none.</param>
/// <param name="Buildings">What stands here from the beginning.</param>
/// <param name="Followers">Followers who live here when the game begins. Whoever owns the place can count on them.</param>
/// <param name="Fame">What it adds to the fame of its owner, which brings new followers.</param>
/// <param name="Room">Squads of guards that it has room for. Each of them is a follower, and room alone brings nobody.</param>
/// <param name="Workplaces">Followers who find work in each of its industries, see <see cref="BuildingDef.Pays"/>.</param>
/// <param name="Grows">What it can become. Null when it stays what it is.</param>
/// <param name="Raw">What a hamlet gets out of the land. Null for one whose goods need no work, and for all other places.</param>
/// <param name="Pull">How strongly a settlement draws the raw goods of hamlets. Twice as much reaches twice as far.</param>
/// <param name="Shape">What it looks like. Without it, something that fits its kind.</param>
/// <param name="Slots">How many squads of each side fight here at once. The others wait, and come in when somebody has fallen or left.</param>
/// <param name="Home">
/// Units of those who live here and defend the place by themselves, from the first turn on and for whoever holds it: its home
/// defence. This is also the order in which they come back when some have fallen, and where only a share of them stands up, those are
/// the first ones. Null where nobody does.
/// </param>
/// <param name="OtherGuards">Who can hold it instead of <paramref name="Guards"/>. Chance picks one of them for a random world, and whenever creatures move into a lair again.</param>
/// <param name="Most">
/// Squads of creatures that a lair has room for at most, so nobody joins them beyond that. Null leaves it to <see cref="WildRules.SquadsPerTier"/>,
/// and it never makes more room than those give.
/// </param>
/// <param name="Ground">
/// Tiles around it that belong to it in random worlds, in rows of three numbers: how far down the row lies, and its first and its last tile across, all
/// seen from the place. No other place, no water, no mountain and no road lies there, and everything else on it becomes land that the place likes. Armies
/// cross it like any other land. Null for no more than its own tile.
/// </param>
/// <param name="Gate">
/// How far across and down from here lies the tile at which roads reach the place in random worlds. They go on straight from there, and keep off all
/// other tiles that are as close. Only for the places where players start, because no other is joined by road. Null lets them come from anywhere.
/// </param>
/// <param name="Land">How far the land of a castle reaches, in movement points as the crow flies. It ends halfway to the next castle. 0 for all other places.</param>
/// <param name="Riders">
/// Units of those who ride out of a castle by themselves to protect its land, one squad each, on top of its home defence. Everybody has their own version of
/// them, and those who have fallen come back in this order. Null for all other places.
/// </param>
/// <param name="Plunder">Gold that pillaging or razing it brings, on top of what it makes. See <see cref="RaidRules"/>.</param>
/// <param name="BringsBack">The same as <see cref="BuildingDef.BringsBack"/> for the place itself, without any building.</param>
public sealed record PlaceDef(
    string Id,
    string Name,
    PlaceKind Kind,
    int Tier,
    int LootMinimum,
    int LootMaximum,
    IReadOnlyList<SquadSpec> Guards,
    IReadOnlyList<SquadSpec> Garrison,
    int Ceiling = 0,
    int Income = 0,
    Goods Yields = default,
    int Recruits = 0,
    int Healing = 0,
    int Sight = 0,
    IReadOnlyList<string>? Terrains = null,
    IReadOnlyList<string>? Beside = null,
    IReadOnlyList<string>? Buildings = null,
    int Followers = 0,
    int Fame = 0,
    int Room = 0,
    int Workplaces = 0,
    GrowthDef? Grows = null,
    RawDef? Raw = null,
    int Pull = 1,
    PlaceShape? Shape = null,
    IReadOnlyList<IReadOnlyList<SquadSpec>>? OtherGuards = null,
    int Slots = 0,
    int? Most = null,
    IReadOnlyList<string>? Home = null,
    bool BringsBack = false,
    IReadOnlyList<IReadOnlyList<int>>? Ground = null,
    IReadOnlyList<int>? Gate = null,
    int Land = 0,
    IReadOnlyList<string>? Riders = null,
    int Plunder = 0)
{
    public const int HighestTier = 4;

    /// <summary>However small a place is, so many can fight there at once, and however large it is, no more than these.</summary>
    public const int FewestSlots = 4;
    public const int MostSlots = 40;

    /// <summary>How far its ground can reach.</summary>
    public const int FarthestGround = 6;

    /// <summary>How far its gate can be from it. So far there is open ground around every start.</summary>
    public const int FarthestGate = 4;

    /// <summary>The tiles of its ground, seen from its own.</summary>
    public IEnumerable<GridPoint> GroundAround => (Ground ?? []).SelectMany(row => Enumerable.Range(row[1], row[2] - row[1] + 1).Select(across => new GridPoint(across, row[0])));

    /// <summary>Its shape, or what its kind usually looks like.</summary>
    public PlaceShape Appearance => Shape ?? Kind switch
    {
        PlaceKind.Town => PlaceShape.Town,
        PlaceKind.Village => PlaceShape.Village,
        PlaceKind.Temple => PlaceShape.Temple,
        PlaceKind.Hamlet => PlaceShape.Fields,
        PlaceKind.Castle => PlaceShape.Castle,
        _ => PlaceShape.Cave,
    };

    /// <summary>Whether it has guilds of its own, which train its troops and its guards. A village has industries at most.</summary>
    public bool HasGuilds => Ceiling > 0 && Kind != PlaceKind.Village;

    /// <summary>Whether a building could ever stand here. Villages only have those that give work.</summary>
    public bool HasRoomFor(BuildingDef building) => building.Tier <= Ceiling && (HasGuilds || building.Pays);

    /// <summary>Whether people live here who belong to somebody: a town, a village or a temple, but neither a lair, a hamlet nor a castle.</summary>
    public bool IsSettled => Kind is PlaceKind.Village or PlaceKind.Temple or PlaceKind.Town;

    /// <summary>Whether an army of its owner can fall back on it, and rivals come with enough to take it: a place where people live, or a castle.</summary>
    public bool IsStronghold => IsSettled || Kind == PlaceKind.Castle;

    /// <summary>Whether bands can set out from a lair. Where there is only room for one squad, that one stays at home.</summary>
    public bool SendsBands => Most is not 1;

    /// <summary>All groups who can hold it, the usual one first.</summary>
    public IReadOnlyList<IReadOnlyList<SquadSpec>> Groups => [Guards, .. OtherGuards ?? []];

    /// <summary>Those who hold it this time. Without a choice nobody throws a dice.</summary>
    /// <param name="among">Some of its <see cref="Groups"/>, if nobody else can come. The dice are thrown for them all the same.</param>
    public IReadOnlyList<SquadSpec> DrawGuards(Rng dice, IReadOnlyList<IReadOnlyList<SquadSpec>>? among = null)
    {
        among ??= Groups;
        return OtherGuards is { Count: > 0 } ? among[dice.Next(among.Count)] : Guards;
    }

    public int UsualLoot => (LootMinimum + LootMaximum) / 2;
}
