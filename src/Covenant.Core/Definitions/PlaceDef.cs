namespace Covenant.Core.Definitions;

/// <summary>A squad as written in content and map files.</summary>
public sealed record SquadSpec(string Unit, int Level = 1);

public enum PlaceKind
{
    Lair,
    Village,
    Temple,
    Town,
}

/// <summary>What a settlement becomes when enough followers live there.</summary>
/// <param name="Into">Id of the <see cref="PlaceDef"/>.</param>
/// <param name="Followers">How many have to live there. They stay, so this only counts them.</param>
/// <param name="Price">Gold that the step costs.</param>
public sealed record GrowthDef(string Into, int Followers, int Price);

/// <summary>A kind of place on the world map: what it gives to its owner, and who holds it at first.</summary>
/// <param name="Tier">Danger, from 1 near a start to 4 far away. In random worlds everyone starts in a town of tier 1.</param>
/// <param name="Guards">Who holds it in a random world until a player takes it. In a lair they gain levels by how far out it is, see <see cref="WildRules.Levels"/>.</param>
/// <param name="Ceiling">The highest tier of buildings that it has room for. Nothing can be built where it is 0.</param>
/// <param name="Income">Gold for its owner every turn.</param>
/// <param name="Recruits">Squads that its owner can recruit here every turn.</param>
/// <param name="Healing">Health that squads of its owner regain here every turn, on top of the usual, in basis points.</param>
/// <param name="Garrison">Guards who stand here from the beginning for whoever starts here. They count as followers on guard.</param>
/// <param name="Yields">Goods for its owner every turn.</param>
/// <param name="Sight">How far its owner sees from here, in movement points over open ground. Nothing if nobody stays here to look.</param>
/// <param name="Terrains">Where random worlds put it if they can. Anywhere if there are none.</param>
/// <param name="Buildings">What stands here from the beginning.</param>
/// <param name="Followers">Followers who live here when the game begins. Whoever owns the place can count on them.</param>
/// <param name="Fame">What it adds to the fame of its owner, which brings new followers.</param>
/// <param name="Room">Squads of guards that it has room for. Each of them is a follower, and room alone brings nobody.</param>
/// <param name="Workplaces">Followers who find work in each of its industries, see <see cref="BuildingDef.Pays"/>.</param>
/// <param name="Grows">What it can become. Null when it stays what it is.</param>
/// <param name="Shape">What it looks like. Without it, something that fits its kind.</param>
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
    IReadOnlyList<string>? Buildings = null,
    int Followers = 0,
    int Fame = 0,
    int Room = 0,
    int Workplaces = 0,
    GrowthDef? Grows = null,
    PlaceShape? Shape = null)
{
    public const int HighestTier = 4;

    /// <summary>Its shape, or what its kind usually looks like.</summary>
    public PlaceShape Appearance => Shape ?? Kind switch
    {
        PlaceKind.Town => PlaceShape.Town,
        PlaceKind.Village => PlaceShape.Village,
        PlaceKind.Temple => PlaceShape.Temple,
        _ => PlaceShape.Cave,
    };

    /// <summary>Whether it has guilds of its own, which train its troops and its guards. A village has industries at most.</summary>
    public bool HasGuilds => Ceiling > 0 && Kind != PlaceKind.Village;

    /// <summary>Whether a building could ever stand here. Villages only have those that give work.</summary>
    public bool HasRoomFor(BuildingDef building) => building.Tier <= Ceiling && (HasGuilds || building.Pays);

    public int UsualLoot => (LootMinimum + LootMaximum) / 2;
}
