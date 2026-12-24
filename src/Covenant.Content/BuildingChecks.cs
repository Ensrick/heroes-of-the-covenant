using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>Finds mistakes in what buildings need from each other, so that everything can be built, and nothing waits forever.</summary>
internal static class BuildingChecks
{
    public static IEnumerable<string> Run(GameContent content)
    {
        BuildingDef[] buildings = [.. content.Buildings.Values.OrderBy(building => building.Id, StringComparer.Ordinal)];

        // Whatever comes next goes from building to building, so all of them have to be there first.
        string[] unknown =
        [
            .. buildings.SelectMany(building => CheckBuilding(building, content)),
            .. content.Districts.Values.OrderBy(district => district.Id, StringComparer.Ordinal).SelectMany(district => CheckMain(district, content)),
        ];
        string[] strange = unknown.Length > 0 ? [] : [.. buildings.SelectMany(building => CheckAsks(building, content))];
        string[] endless = unknown.Length + strange.Length > 0 ? [] : [.. FindCircles(buildings, content)];
        return
        [
            .. unknown, .. strange, .. endless,
            .. unknown.Length + strange.Length + endless.Length > 0 ? []
                : content.Places.Values.OrderBy(place => place.Id, StringComparer.Ordinal).SelectMany(place => CheckPlace(place, buildings, content)),
        ];
    }

    /// <summary>A building can only extend one of a lower tier. So none of them can wait for itself, and every town has room for what it begins.</summary>
    private static IEnumerable<string> CheckBuilding(BuildingDef building, GameContent content) =>
    [
        .. content.Districts.ContainsKey(building.District) ? (string[])[] : [$"{building.Id}: unknown district '{building.District}'."],
        .. building.After is not { } before
            || (content.Buildings.TryGetValue(before, out BuildingDef? extended) && extended.District == building.District && extended.Tier < building.Tier)
            ? (string[])[] : [$"{building.Id}: can only extend a building of a lower tier in the same district, and '{before}' is none."],
        .. (building.Paths ?? []).SelectMany(path => new[] { path.From, path.To }).Where(district => !content.Districts.ContainsKey(district)).Distinct()
            .Select(district => $"{building.Id}: unknown district '{district}' in 'paths'."),
        .. (building.Paths ?? []).Any(path => path.From == path.To) || (building.Paths ?? []).Distinct().Count() < (building.Paths ?? []).Count
            ? (string[])[$"{building.Id}: each entry in 'paths' leads from one district to another, and no two are the same."] : [],
    ];

    private static IEnumerable<string> CheckMain(DistrictDef district, GameContent content) => district.Main is not { } main
        || (content.Buildings.TryGetValue(main, out BuildingDef? building) && building.District == district.Id && building.After is null)
            ? [] : [$"{district.Id}: 'main' has to be a building of the district that extends no other one, and '{main}' is none."];

    private static IEnumerable<string> CheckAsks(BuildingDef building, GameContent content)
    {
        foreach (AskDef ask in building.Asks ?? [])
        {
            if (ask.Steps < 1 || ask.Of.Count == 0 || ask.Of.Distinct().Count() < ask.Of.Count)
            {
                yield return $"{building.Id}: each entry in 'asks' needs different buildings in 'of', and at least 1 in 'steps'.";
            }

            foreach (string branch in ask.Of)
            {
                if (!content.Buildings.TryGetValue(branch, out BuildingDef? first) || first.After is not null)
                {
                    yield return $"{building.Id}: 'asks' names branches by their first building, and '{branch}' is none.";
                }
                else if (content.StepsOf(branch, content.Buildings.Keys) is var steps && steps < ask.Steps)
                {
                    yield return $"{building.Id}: asks for {ask.Steps} buildings of the branch '{branch}', which has {steps}.";
                }
            }
        }
    }

    /// <summary>Takes away whatever can always be built once those before it are gone. What is left over waits for itself, or for something that does.</summary>
    private static IEnumerable<string> FindCircles(IReadOnlyList<BuildingDef> buildings, GameContent content)
    {
        List<BuildingDef> left = [.. buildings];
        while (left.RemoveAll(building => !left.Intersect(NeedsOf(building, content)).Any()) > 0)
        {
        }

        return left.Select(building => $"{building.Id}: waits for itself, or for something that does.");
    }

    /// <summary>Every building that could have to stand before this one, whatever stands already. With all of those a branch offers, no choice can lead into a circle.</summary>
    private static IEnumerable<BuildingDef> NeedsOf(BuildingDef building, GameContent content) =>
    [
        .. content.LacksOf(building with { Asks = null }, []).SelectMany(options => options),
        .. (building.Asks ?? []).SelectMany(ask => content.Buildings.Values
            .Where(step => content.WayTo(step) is var way && ask.Of.Contains(way[0].Id) && way.Count <= ask.Steps)),
    ];

    private static IEnumerable<string> CheckPlace(PlaceDef place, IReadOnlyList<BuildingDef> buildings, GameContent content)
    {
        string[] known = [.. (place.Buildings ?? []).Where(content.Buildings.ContainsKey)];
        foreach (string id in place.Buildings ?? [])
        {
            if (!content.Buildings.TryGetValue(id, out BuildingDef? building) || !place.HasRoomFor(building) || known.Count(other => other == id) != 1
                || content.LacksOf(building, known).Count > 0)
            {
                yield return $"{place.Id}: '{id}' cannot stand there from the beginning.";
            }
        }

        foreach (BuildingDef building in buildings.Where(place.HasRoomFor))
        {
            if (NeedsOf(building, content).FirstOrDefault(needed => !place.HasRoomFor(needed)) is { } large)
            {
                yield return $"{place.Id}: has room for '{building.Id}' but not for '{large.Id}', which can have to stand first.";
            }
        }
    }
}
