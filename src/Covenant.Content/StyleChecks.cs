using System.Text.Json;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>Finds mistakes in what a pack says about how cultures build and dress, about their land, and about the bodies of races and units.</summary>
internal static class StyleChecks
{
    public static IEnumerable<string> Run(GameContent content) =>
    [
        .. content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal).SelectMany(culture => CheckCulture(culture, content)),
        .. content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal).SelectMany(race => CheckRace(race, content)),
    ];

    /// <summary>What the look of a unit says about its body.</summary>
    public static IEnumerable<string> CheckBody(UnitDef unit, LookDef look)
    {
        bool isBeast = look.Body is BodyShape.Bird or BodyShape.Dragon or BodyShape.Serpent;
        return
        [
            .. look.Joined && look.Mount != BodyShape.Horse ? (string[])[$"{unit.Id}: look.joined needs a look.mount that is a horse."] : [],
            .. look.Legs != LegShape.None && (look.Body != BodyShape.Person || look.Mount is not null) ? (string[])[$"{unit.Id}: look.legs are those of a person on foot."] : [],
            .. look.Tail && (look.Body != BodyShape.Person || look.Mount is not null) ? (string[])[$"{unit.Id}: look.tail is that of a person on foot. Animals have one already."] : [],
            .. look is { Body: BodyShape.Serpent, Wings: not WingShape.None } ? (string[])[$"{unit.Id}: look.wings do not belong to a serpent, which flies without any."] : [],
            .. isBeast && (look.Weapon != WeaponShape.None || look.Shot != WeaponShape.None || look.Shield != ShieldShape.None || look.Mount is not null)
                ? (string[])[$"{unit.Id}: look.body is a {NameOf(look.Body)}, which carries no weapon and no shield and rides on nobody."] : [],
            .. look.Mount is BodyShape.Bird or BodyShape.Dragon or BodyShape.Serpent ? (string[])[$"{unit.Id}: look.mount must be a horse, a hound or a cat."] : [],
        ];
    }

    private static IEnumerable<string> CheckCulture(CultureDef culture, GameContent content)
    {
        IReadOnlyList<SideDef> sides = culture.Sides ?? [];
        return
        [
            .. CheckStyle(culture.Id, culture.Houses, culture.Build, culture.Dress, culture.Land, content),
            .. culture.Land is { Count: 0 } ? (string[])[$"{culture.Id}: 'land' needs an entry, or can be left out."] : [],
            .. culture.Sides is { Count: 0 } ? (string[])[$"{culture.Id}: 'sides' needs an entry, or can be left out."] : [],

            // A side has whatever is wrong with its culture as well, and once is enough.
            .. sides.Index().SelectMany(side => CheckStyle(NameOf(side.Index), side.Item.Houses, side.Item.Build, side.Item.Dress, side.Item.Land, content)
                .Where(problem => !CheckStyle(NameOf(side.Index), culture.Houses, culture.Build, culture.Dress, culture.Land, content).Contains(problem))),
            .. sides.Index().SelectMany(side => CheckSide(NameOf(side.Index), culture, side.Index, content)),
        ];

        string NameOf(int number) => $"{culture.Id}: sides, entry {number + 1}";
    }

    private static IEnumerable<string> CheckSide(string id, CultureDef culture, int number, GameContent content)
    {
        SideDef side = culture.Sides![number];
        IReadOnlyList<string> elements = side.Elements ?? [];
        IReadOnlyList<string> faiths = side.Faiths ?? [];
        string[] unknown =
        [
            .. elements.Where(element => !content.Elements.ContainsKey(element)).Select(element => $"{id}: unknown element '{element}'."),
            .. faiths.Where(faith => !content.Faiths.ContainsKey(faith)).Select(faith => $"{id}: unknown faith '{faith}'."),
        ];
        FaithDef[] fitting = [.. content.Faiths.Values.Where(side.Fits)];
        return
        [
            .. unknown,
            .. elements.Count + faiths.Count == 0 ? (string[])[$"{id}: needs 'elements' or 'faiths', or nobody knows whom it is for."] : [],
            .. elements.Concat(faiths).GroupBy(name => name).Where(same => same.Count() > 1).Select(same => $"{id}: names '{same.Key}' twice."),
            .. IsSame(culture, side) ? (string[])[$"{id}: changes nothing. A side needs other 'houses', another 'build', 'dress', 'shield' or 'land' than its culture."] : [],
            .. unknown.Length == 0 && elements.Count + faiths.Count > 0 && fitting.All(faith => culture.Sides.Take(number).Any(before => before.Fits(faith)))
                ? (string[])[$"{id}: no faith ever comes to it, because {(fitting.Length == 0 ? "none has its elements" : "the first side that fits counts and those before it take all of its faiths")}."] : [],
        ];
    }

    /// <summary>Lists in records are only equal to themselves, so what they would look like in a file is compared. A land without any entry is as usual.</summary>
    private static bool IsSame(CultureDef culture, SideDef side) =>
        TextOf(side with { Elements = null, Faiths = null, Land = side.Land is { Count: 0 } ? null : side.Land }) == TextOf(new SideDef(Houses: culture.Houses, Build: culture.Build, Dress: culture.Dress, Shield: culture.Shield, Land: culture.Land));

    private static string TextOf(SideDef side) => JsonSerializer.Serialize(side, ContentJson.Options);

    private static IEnumerable<string> CheckStyle(string id, HouseShape houses, BuildDef? build, DressDef? dress, IReadOnlyDictionary<string, string>? land, GameContent content) =>
        [.. build is null ? [] : CheckBuild(id, houses, build), .. dress is null ? [] : CheckDress(id, dress), .. LandChecks.Run(id, land, content)];

    private static IEnumerable<string> CheckBuild(string id, HouseShape houses, BuildDef build)
    {
        BuildDef usual = new();
        string[] parts = houses == HouseShape.Gabled ? [] :
        [
            .. build.Roof != usual.Roof ? (string[])["roof"] : [],
            .. build.Slope != usual.Slope ? (string[])["slope"] : [],
            .. build.Finish != usual.Finish ? (string[])["finish"] : [],
            .. build.Stands != usual.Stands ? (string[])["stands"] : [],
        ];
        return
        [
            .. parts.Select(part => $"{id}: build.{part} only fits houses that are 'gabled', not a {NameOf(houses)}. Null takes back what a side has from its culture."),
            .. ContentChecks.InRange(id, "build.slope", build.Slope, BuildDef.LeastSlope, BuildDef.MostSlope),
            .. CheckColors($"{id}: build.roofs", build.Roofs),
            .. CheckColors($"{id}: build.walls", build.Walls),
            .. CheckColor($"{id}: build.fenceColor", build.FenceColor),
            .. CheckLandmark(id, "keep", build.Keep),
            .. CheckLandmark(id, "temple", build.Temple),
        ];
    }

    private static IEnumerable<string> CheckLandmark(string id, string part, LandmarkDef? landmark) => landmark is null ? [] :
    [
        .. landmark == new LandmarkDef() ? (string[])[$"{id}: build.{part} says nothing. It needs a 'top', 'walls' or a 'roof', or can be left out."] : [],
        .. landmark.Top is null && (landmark.Steps != 0 || landmark.Slope is not null)
            ? (string[])[$"{id}: build.{part} has 'steps' or a 'slope' without a 'top'. The usual building only takes colours."] : [],
        .. ContentChecks.InRange(id, $"build.{part}.steps", landmark.Steps, 0, LandmarkDef.MostSteps),
        .. ContentChecks.InRange(id, $"build.{part}.slope", landmark.Slope ?? BuildDef.LeastSlope, BuildDef.LeastSlope, BuildDef.MostSlope),
        .. CheckColor($"{id}: build.{part}.walls", landmark.Walls),
        .. CheckColor($"{id}: build.{part}.roof", landmark.Roof),
    ];

    private static IEnumerable<string> CheckDress(string id, DressDef dress) =>
    [
        .. CheckHead(id, "cap", dress.Cap),
        .. CheckHead(id, "helmet", dress.Helmet),
        .. dress.Cap is { Rim: HeadRim.Face } ? (string[])[$"{id}: dress.cap cannot have the rim 'face'. Only a helmet covers it."] : [],
        .. CheckColor($"{id}: dress.second", dress.Second),
        .. CheckColor($"{id}: dress.metal", dress.Metal),
    ];

    private static IEnumerable<string> CheckHead(string id, string part, HeadDef? head) => head is null ? [] :
    [
        .. head is { Top: HeadTop.None, Rim: HeadRim.None } ? (string[])[$"{id}: dress.{part} needs a 'top' or a 'rim', or can be left out."] : [],
        .. ContentChecks.InRange(id, $"dress.{part}.height", head.Height, 0, HeadDef.MostHeight),
        .. CheckColor($"{id}: dress.{part}.color", head.Color),
        .. CheckColor($"{id}: dress.{part}.rimColor", head.RimColor),
    ];

    private static IEnumerable<string> CheckRace(RaceDef race, GameContent content)
    {
        IEnumerable<(string Name, FeaturesDef? Features)> all = (race.Types ?? []).Select(own => ($"{race.Id}: types, {string.Join(" and ", own.AllTypes())}{(own.Form is null ? string.Empty : $" as '{own.Form}'")}", own.Features))
            .Prepend(($"{race.Id}: traits", race.Traits?.Features));
        return all.SelectMany(own => CheckFeatures(own.Name, own.Features))
            .Concat(race.Pictures == PictureUse.Own && !content.Units.Values.Any(unit => unit.Race == race.Id && unit.Type is { } type && type != unit.Id)
                ? [$"{race.Id}: 'pictures' says whether its versions of a type borrow any, and it has none. Its troops are those in the unit files."] : []);
    }

    private static IEnumerable<string> CheckFeatures(string id, FeaturesDef? features) => features is null ? [] :
    [
        .. features == new FeaturesDef() ? (string[])[$"{id}: 'features' says nothing, and can be left out."] : [],
        .. CheckColor($"{id}: features.skin", features.Skin),
        .. CheckColor($"{id}: features.hair", features.Hair),
    ];

    private static IEnumerable<string> CheckColors(string id, IReadOnlyList<string>? colors) => colors is null ? [] :
    [
        .. colors.Count is 0 or > BuildDef.MostColors ? (string[])[$"{id} needs from 1 to {BuildDef.MostColors} colors, not {colors.Count}."] : [],
        .. colors.SelectMany(color => CheckColor(id, color)),
    ];

    private static IEnumerable<string> CheckColor(string id, string? color) => color is null ? [] : ContentChecks.IsColor(id, color);

    private static string NameOf<T>(T value)
        where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
