using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>
/// The open set, with what the rules about buildings know and it does not use yet, and without the main buildings of its guilds,
/// because a pack need not have any. All ids that only these tests have begin with "test:".
/// </summary>
internal static class GuildContent
{
    public const string Warriors = "base:warriors-guild";
    public const string Mages = "base:mages-guild";
    public const string Hall = "base:warriors-hall";
    public const string Lodge = "base:thieves-hall";
    public const string Tower = "base:mages-tower";

    public static GameContent OpenSet { get; } = ContentLoader.Load(Folders.BaseContent);

    /// <summary>With buildings that ask for more: ranks of a guild and workshops, or one of several.</summary>
    public static GameContent WithAcademy { get; } = OpenSet.And(
        new BuildingDef("test:academy", "Academy", Warriors, 3, 200, 6, Training: 1, Asks: [new AskDef(["base:barracks", "base:stables"], Steps: 2), new AskDef(["base:smithy"])],
            Paths: [new PathLesson("base:warrior-and-mage", 1), new PathLesson("base:mage-and-warrior", 1)]),
        new BuildingDef("test:workshop", "Workshop", Warriors, 1, 60, 2, Training: 1, Asks: [new AskDef(["base:smithy", "base:guardhouse"])]),
        new BuildingDef("test:shed", "Shed", Warriors, 1, 40, 2, Training: 1));

    /// <summary>
    /// As the open set was until December 2026: guilds begin with any of their buildings, and what needs the tower extends it. Without
    /// halls there are no workshops either, because every one of them needs a larger hall, and so no Enchanter and no larger towers for it.
    /// Nor are there taverns, spies and schools, whose steps ask for the halls.
    /// </summary>
    public static GameContent WithoutHalls { get; } = RemoveHalls(RemoveShared(OpenSet));

    /// <summary>The open set without the districts that two guilds have together, and without the squads from there.</summary>
    public static GameContent WithoutShared { get; } = RemoveShared(OpenSet);

    /// <summary>Whether a district begins with something for which other guilds have to be there as well.</summary>
    public static bool IsShared(this GameContent content, string district) => content.Districts[district].Main is { } main
        && content.NeededFor(content.Buildings[main], []).Any(step => step.District != district);

    /// <summary>Adds buildings, or puts them in the place of those with the same ids.</summary>
    public static GameContent And(this GameContent content, params BuildingDef[] buildings) => content with
    {
        Buildings = content.Buildings.Values.ExceptBy(buildings.Select(building => building.Id), building => building.Id).Concat(buildings).ToFrozenDictionary(building => building.Id),
    };

    private static GameContent RemoveShared(GameContent content) => content with
    {
        Districts = content.Districts.Values.Where(district => !content.IsShared(district.Id)).ToFrozenDictionary(district => district.Id),
        Buildings = content.Buildings.Values.Where(building => !content.IsShared(building.District)).ToFrozenDictionary(building => building.Id),
        Units = content.Units.Values.Where(unit => unit.Building is not { } building || !content.IsShared(content.Buildings[building].District)).ToFrozenDictionary(unit => unit.Id),
    };

    private static GameContent RemoveHalls(GameContent content)
    {
        GameContent before = content.And(
            content.Buildings["base:library"] with { After = Tower },
            content.Buildings["base:summoning-circle"] with { After = Tower },
            content.Buildings["base:healers"] with { After = Tower },
            content.Buildings["base:tamers"] with { After = "base:summoning-circle", Asks = null });
        return before with
        {
            Buildings = before.Buildings.Values.Where(building => !building.WorksForSquads && building is { Hosts: null, Spies: null, IsSchool: false } && building.Id is not ($"{Tower}-2" or $"{Tower}-3") && content.WayTo(building)[0].Id is not (Hall or Lodge)).ToFrozenDictionary(building => building.Id),
            Districts = content.Districts.Values.Select(district => district with { Main = null }).ToFrozenDictionary(district => district.Id),
            Places = content.Places.Values.Select(place => place with { Buildings = place.Buildings?.Except([Hall, Lodge]).ToArray() }).ToFrozenDictionary(place => place.Id),
        };
    }
}
