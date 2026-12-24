using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>
/// The open set with everything that the rules about buildings know and it does not use yet: guilds that begin with a main building,
/// and buildings that need others from anywhere in the town. All of its own ids begin with "test:".
/// </summary>
internal static class GuildContent
{
    public const string Warriors = "base:warriors-guild";
    public const string Mages = "base:mages-guild";
    public const string Hall = "test:warriors-hall";
    public const string Lodge = "test:thieves-hall";
    public const string Tower = "base:mages-tower";

    /// <summary>
    /// Two guilds have a hall that stands in every town from the beginning, and the tower is the main building of the mages. So the
    /// library and the circle no longer say that they extend it. The tamers ask for the circle instead of extending it.
    /// </summary>
    public static GameContent WithHalls { get; } = AddHalls(ContentLoader.Load(Folders.BaseContent));

    /// <summary>The same with buildings that ask for more: ranks of a guild and workshops, or one of several.</summary>
    public static GameContent WithAcademy { get; } = WithHalls.And(
        new BuildingDef("test:academy", "Academy", Warriors, 3, 200, 6, Training: 1, Asks: [new AskDef(["base:barracks", "base:stables"], Steps: 2), new AskDef(["base:smithy"])],
            Paths: [new PathDef(Warriors, Mages), new PathDef(Mages, Warriors)]),
        new BuildingDef("test:workshop", "Workshop", Warriors, 1, 60, 2, Training: 1, Asks: [new AskDef(["base:smithy", "base:guardhouse"])]),
        new BuildingDef("test:shed", "Shed", Warriors, 1, 40, 2, Training: 1));

    /// <summary>Adds buildings, or puts them in the place of those with the same ids.</summary>
    public static GameContent And(this GameContent content, params BuildingDef[] buildings) => content with
    {
        Buildings = content.Buildings.Values.ExceptBy(buildings.Select(building => building.Id), building => building.Id).Concat(buildings).ToFrozenDictionary(building => building.Id),
    };

    private static GameContent AddHalls(GameContent content)
    {
        Dictionary<string, string> mains = new() { [Warriors] = Hall, ["base:thieves-guild"] = Lodge, [Mages] = Tower };
        return content.And(
            new BuildingDef(Hall, "Hall of the warriors", Warriors, 1, 50, 3),
            new BuildingDef(Lodge, "Hall of the thieves", "base:thieves-guild", 1, 50, 3),
            content.Buildings["base:library"] with { After = null },
            content.Buildings["base:summoning-circle"] with { After = null },
            content.Buildings["base:tamers"] with { After = null, Asks = [new AskDef(["base:summoning-circle"])] }) with
        {
            Districts = content.Districts.Values.Select(district => district with { Main = mains.GetValueOrDefault(district.Id) }).ToFrozenDictionary(district => district.Id),
            Places = content.Places.Values.Select(place => place.Buildings is { Count: > 0 } standing ? place with { Buildings = [Hall, Lodge, .. standing] } : place)
                .ToFrozenDictionary(place => place.Id),
        };
    }
}
