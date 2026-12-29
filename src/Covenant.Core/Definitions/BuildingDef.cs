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

    /// <summary>Healers work there.</summary>
    Healing,

    /// <summary>It makes better things for squads.</summary>
    Making,
}

/// <summary>A part of a town. What stands in it belongs together, and trains the same troops.</summary>
/// <param name="Shape">What it looks like.</param>
/// <param name="Main">
/// Id of the building for which all others there wait. Each of them needs it by itself, or through those that it extends. Null if
/// a district can begin with any building that extends no other one.
/// </param>
public sealed record DistrictDef(string Id, string Name, DistrictShape Shape = DistrictShape.Houses, string? Main = null);

/// <summary>
/// Something that has to stand before a building can begin, in any district of the same town. One of these branches has to have
/// as many steps. See <see cref="GameContent.WayTo"/> for what a branch is.
/// </summary>
/// <param name="Of">Ids of the buildings with which the branches begin.</param>
/// <param name="Steps">How many buildings of the branch have to stand.</param>
public sealed record AskDef(IReadOnlyList<string> Of, int Steps = 1);

/// <summary>A champion of one guild can learn from another one at a building.</summary>
/// <param name="From">Id of the <see cref="DistrictDef"/> that brings the champion.</param>
/// <param name="To">Id of the one from which they can learn.</param>
public sealed record PathDef(string From, string To);

/// <summary>
/// What a tavern offers to mercenaries and merchants. Even with nothing in it they go there when they visit the owner of the place,
/// and tell what they have seen on the way. What several buildings of a place offer adds up.
/// </summary>
/// <param name="Turns">So many turns longer they stay.</param>
/// <param name="Squads">So many squads more a band of mercenaries has to hire when it arrives.</param>
public sealed record HostDef(int Turns = 0, int Squads = 0);

/// <summary>What the spies of a town find out about the land around it, as far as <see cref="SpyRules.Reach"/> goes.</summary>
/// <param name="Armies">They warn of armies of rivals who could reach the town soon.</param>
/// <param name="Strength">They also guess how strong those are.</param>
/// <param name="Places">They know what stands in all places there, and who holds them.</param>
public sealed record SpyDef(bool Armies = false, bool Strength = false, bool Places = false);

/// <summary>
/// Something that can stand in a town, once and for good. The troops and spells that come with it say so themselves, see
/// <see cref="UnitDef.Building"/> and <see cref="SpellDef.Building"/>.
/// </summary>
/// <param name="District">Id of the <see cref="DistrictDef"/> that it belongs to.</param>
/// <param name="Tier">The higher it is, the larger a town has to be. See <see cref="PlaceDef.Ceiling"/>.</param>
/// <param name="Price">Gold, paid once, when it begins.</param>
/// <param name="Turns">How many turns it takes until it stands. The more it is worth, the longer.</param>
/// <param name="After">The building of a lower tier in the same district that it extends. Null if it begins a branch.</param>
/// <param name="IncomePerWorker">Gold that every follower who works in its district makes each turn.</param>
/// <param name="YieldsPerWorker">Goods that every follower who works in its district makes each turn.</param>
/// <param name="Needs">Goods that it uses up every turn.</param>
/// <param name="Training">Levels that recruits have more if their own building is in the same district.</param>
/// <param name="Room">Squads of guards that the town has room for on top of its own, see <see cref="PlaceDef.Room"/>.</param>
/// <param name="Mana">Mana for everyone in the realm who has any.</param>
/// <param name="Enchants">
/// How many steps more things can be enchanted for squads that stand at this very place, on top of what the other buildings there
/// add. How many it really are, the workshops there decide as well, see <see cref="Campaigns.CampaignView.EnchantmentAt"/>. An older
/// pack says "blessing" for what its temples do, and gets an error, because no temple does it any more.
/// </param>
/// <param name="Asks">What has to stand before it begins, besides what it extends and the main building of its district. All of it. Null if there is nothing.</param>
/// <param name="Paths">What champions can learn there from other guilds. Null if they cannot. No rule asks for it yet.</param>
/// <param name="Healing">
/// The share of their full health that its healers give back once in a turn to those who stand at this very place, in basis points.
/// They bring nobody back who is dead. See <see cref="HealerRules"/> for what they ask for.
/// </param>
/// <param name="BringsBack">
/// Whether champions who have fallen come back here, as in a temple. The faith of the place decides who does, see
/// <see cref="Campaigns.CampaignView.BringsBack(Campaigns.Site, Campaigns.Squad)"/>.
/// </param>
/// <param name="Crafts">What it makes better for squads that stand there, see <see cref="EquipmentRules.Steps"/>. Null if it makes nothing for them.</param>
/// <param name="Fame">What it adds to the fame of its owner, once however many towns have one. See <see cref="PlaceDef.Fame"/>.</param>
/// <param name="Becomes">
/// Ids of buildings that take over what this one could do in older games. A running game gets them, see
/// <see cref="Campaigns.Campaign.CatchUp"/>. Null if there are none.
/// </param>
/// <param name="Rebuilds">Whether it is the building that it extends, made larger, and not another one beside it.</param>
/// <param name="Hosts">What it offers to mercenaries and merchants. Null if it is no tavern. See <see cref="Campaigns.CampaignView.HostsAt"/>.</param>
/// <param name="Spies">What its spies find out. Null if it has none. See <see cref="Campaigns.CampaignView.SpiesAt"/>.</param>
/// <param name="Scries">
/// Once in so many turns its owner can look at a spot in the land around it through magic, see <see cref="ScryRules"/>. 0 if they cannot.
/// Of several buildings of a place the quickest one counts. See <see cref="Campaigns.CampaignView.ScryingAt"/>.
/// </param>
/// <param name="Studies">
/// Ids of the skills that a champion of its guild can study there, on top of those that the building teaches which it extends. Null if it
/// teaches none. See <see cref="Campaigns.CampaignView.StudyAt"/> for who can, and for how much.
/// </param>
/// <param name="Masters">
/// Whether a champion can study all skills of this school up to the rank that otherwise only their own skill has, see
/// <see cref="SkillRules.OwnRanks"/>.
/// </param>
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
    int Enchants = 0,
    IReadOnlyList<AskDef>? Asks = null,
    IReadOnlyList<PathDef>? Paths = null,
    int Healing = 0,
    bool BringsBack = false,
    CraftDef? Crafts = null,
    int Fame = 0,
    IReadOnlyList<string>? Becomes = null,
    bool Rebuilds = false,
    HostDef? Hosts = null,
    SpyDef? Spies = null,
    int Scries = 0,
    IReadOnlyList<string>? Studies = null,
    bool Masters = false)
{
    public const int HighestTier = 5;

    /// <summary>Nobody waits longer than this for anything. Few games last much more turns than twice as many.</summary>
    public const int MostTurns = 20;

    /// <summary>Whether followers can work in it. Then it earns back its price some day.</summary>
    public bool Pays => IncomePerWorker > 0 || YieldsPerWorker != default;

    /// <summary>Whether it works for squads that stand there and pay for it: a workshop, or the Enchanter.</summary>
    public bool WorksForSquads => Crafts is not null || Enchants > 0;

    /// <summary>
    /// Whether it is there for something that the computer has to want for a reason: healers, a tavern, spies, a place to scry or a school.
    /// It brings neither troops nor gold, so nobody ever draws lots for it.
    /// </summary>
    public bool IsService => Healing > 0 || Hosts is not null || Spies is not null || Scries > 0 || IsSchool;

    /// <summary>Whether champions study there. What libraries teach those who cast is something else.</summary>
    public bool IsSchool => Studies is { Count: > 0 } || Masters;
}
