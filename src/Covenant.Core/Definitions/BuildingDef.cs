namespace Covenant.Core.Definitions;

/// <summary>What stands in a district, for its picture. No rule asks for it.</summary>
public enum DistrictShape
{
    Houses,
    Barracks,

    /// <summary>For archers.</summary>
    Range,

    /// <summary>For magic.</summary>
    Tower,
    Vault,
    Brewery,
    Smithy,
    Temple,
    Guardhouse,

    /// <summary>For food.</summary>
    Market,
}

/// <summary>What a building is for, as far as its picture shows it. No rule asks for it. See <see cref="GameContent.UseOf"/>.</summary>
public enum BuildingUse
{
    Other,

    /// <summary>It trains recruits, or extends a building that does.</summary>
    Practice,

    /// <summary>Riders come from there.</summary>
    Horses,

    /// <summary>It teaches spells.</summary>
    Spells,
}

/// <summary>A part of a town. What stands in it belongs together, and trains the same troops.</summary>
/// <param name="Shape">What it looks like.</param>
public sealed record DistrictDef(string Id, string Name, DistrictShape Shape = DistrictShape.Houses);

/// <summary>
/// Something that can stand in a town, once and for good. The troops and spells that come with it say so themselves, see
/// <see cref="UnitDef.Building"/> and <see cref="SpellDef.Building"/>.
/// </summary>
/// <param name="District">Id of the <see cref="DistrictDef"/> that it belongs to.</param>
/// <param name="Tier">The higher it is, the larger a town has to be. See <see cref="PlaceDef.Ceiling"/>.</param>
/// <param name="Price">Gold, paid once, when it begins.</param>
/// <param name="Turns">How many turns it takes until it stands. The more it is worth, the longer.</param>
/// <param name="After">The building of a lower tier in the same district that it extends. Null if it stands on its own.</param>
/// <param name="IncomePerWorker">Gold that every follower who works in its district makes each turn.</param>
/// <param name="YieldsPerWorker">Goods that every follower who works in its district makes each turn.</param>
/// <param name="Needs">Goods that it uses up every turn.</param>
/// <param name="Training">Levels that recruits have more if their own building is in the same district.</param>
/// <param name="Room">Squads of guards that the town has room for on top of its own, see <see cref="PlaceDef.Room"/>.</param>
/// <param name="Mana">Mana for everyone in the realm who has any.</param>
/// <param name="Craft">
/// How many steps better its smiths make weapons and armour for squads that stand at this very place, on top of what the other
/// buildings there add. See <see cref="EquipmentRules.Step"/>.
/// </param>
/// <param name="Blessing">How many steps more it consecrates weapons and armour, in the same way. See <see cref="EquipmentRules.Blessing"/>.</param>
public sealed record BuildingDef(
    string Id,
    string Name,
    string District,
    int Tier,
    int Price,
    int Turns,
    string? After = null,
    int IncomePerWorker = 0,
    Goods YieldsPerWorker = default,
    Goods Needs = default,
    int Training = 0,
    int Room = 0,
    int Mana = 0,
    int Craft = 0,
    int Blessing = 0)
{
    public const int HighestTier = 5;

    /// <summary>Nobody waits longer than this for anything. Few games last much more turns than twice as many.</summary>
    public const int MostTurns = 20;

    /// <summary>Whether followers can work in it. Then it earns back its price some day.</summary>
    public bool Pays => IncomePerWorker > 0 || YieldsPerWorker != default;
}
