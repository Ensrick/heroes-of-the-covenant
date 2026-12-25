using System.Collections.Frozen;
using System.Text.Json.Nodes;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>How cultures build, and which of their sides somebody sees. The rules are in docs/procedures/make-a-pack.md.</summary>
public sealed class StyleTests : IDisposable
{
    private const string Delta = "mod:delta";

    /// <summary>Under Fire they live elsewhere, and under one faith of Air they build long houses.</summary>
    private const string Own = """
        {
          "id": "mod:delta", "name": "Delta", "races": ["base:human"], "shield": "kite",
          "build": { "roof": "hipped", "slope": 9000, "roofs": ["8f9a55", "7d8748"], "stands": "posts", "keep": { "steps": 1, "top": "dome", "roof": "5f8a6a" }, "temple": { "top": "tiers" } },
          "dress": { "cap": { "top": "knot", "rim": "wide", "color": "8f9a55" }, "helmet": { "top": "comb" }, "cut": "skirt", "second": "8f9a55" },
          "sides": [
            { "elements": ["base:fire"], "build": { "roof": "flat", "roofs": ["6b5a4a"], "keep": { "steps": 3 }, "temple": null }, "dress": { "cut": "wrap", "helmet": null }, "shield": null },
            { "faiths": ["base:life-air"], "houses": "longhouse", "build": { "roof": null, "slope": null, "stands": null } }
          ]
        }
        """;

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-style-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A side writes what is different, and null takes back what it would have from its culture.</summary>
    [Fact]
    public void A_side_is_completed_from_its_culture()
    {
        GameContent content = Load(Own);
        CultureStyle usual = content.StyleOf(Delta, null);
        CultureStyle fire = content.StyleOf(Delta, "base:life-fire");
        Assert.Equal((RoofShape.Flat, 9000, Footing.Posts), (fire.Building.Build!.Roof, fire.Building.Build.Slope, fire.Building.Build.Stands));
        Assert.Equal(["6b5a4a"], fire.Building.Build.Roofs!);
        Assert.Equal(new LandmarkDef(LandmarkTop.Dome, 3, Roof: "5f8a6a"), fire.Building.Build.Keep);
        Assert.Equal((usual.Dress! with { Cut = CutShape.Wrap, Helmet = null }, null, null), (fire.Dress!, fire.Building.Build.Temple, fire.Shield));

        CultureStyle air = content.StyleOf(Delta, "base:life-air");
        Assert.Equal((HouseShape.Longhouse, RoofShape.Gabled, 10000, Footing.Ground), (air.Building.Houses, air.Building.Build!.Roof, air.Building.Build.Slope, air.Building.Build.Stands));
        Assert.Equal((usual.Building.Build!.Keep, usual.Dress, ShieldShape.Kite), (air.Building.Build.Keep, air.Dress, air.Shield));
    }

    /// <summary>By an element, by a faith or by both, and the first one that fits counts.</summary>
    [Fact]
    public void The_first_side_that_fits_counts()
    {
        GameContent content = Load(Culture("""
            "sides": [
              { "faiths": ["base:fire"], "shield": "small" },
              { "elements": ["base:fire"], "shield": "square" },
              { "elements": ["base:earth"], "faiths": ["base:life"], "shield": "fringed" }
            ]
            """));
        Assert.Equal(ShieldShape.Small, content.StyleOf(Delta, "base:fire").Shield);
        Assert.Equal([ShieldShape.Square, ShieldShape.Square, ShieldShape.Fringed, ShieldShape.Fringed], Shields("base:life-fire", "base:earth-fire", "base:life", "base:life-earth"));
        Assert.Equal([null, null, null], Shields("base:water", null, "mod:of-another-pack"));
        Assert.Equal(default, content.StyleOf("mod:of-another-pack", "base:fire"));

        ShieldShape?[] Shields(params string?[] faiths) => [.. faiths.Select(faith => content.StyleOf(Delta, faith).Shield)];
    }

    /// <summary>Whoever is like another culture has its sides, too, and can add to them or go without.</summary>
    [Fact]
    public void Sides_go_with_whoever_is_like_another_culture()
    {
        GameContent content = Load(
            Own,
            """{ "id": "mod:lagoon", "like": "mod:delta", "name": "Lagoon", "build": { "slope": 12000 } }""",
            """{ "id": "mod:marsh", "like": "mod:delta", "name": "Marsh", "sides": ["...", { "elements": ["base:water"], "dress": { "cut": "coat" } }] }""",
            """{ "id": "mod:heath", "like": "mod:delta", "name": "Heath", "sides": null }""");
        BuildDef fire = content.StyleOf("mod:lagoon", "base:life-fire").Building.Build!;
        Assert.Equal((RoofShape.Flat, 12000), (fire.Roof, fire.Slope));
        Assert.Equal([CutShape.Wrap, CutShape.Coat, CutShape.Skirt], ((string[])["base:life-fire", "base:water", "base:life"]).Select(faith => content.StyleOf("mod:marsh", faith).Dress!.Cut));
        Assert.Equal(CutShape.Skirt, content.StyleOf("mod:heath", "base:life-fire").Dress!.Cut);
    }

    /// <summary>A file with a culture that has sides is read record by record, and all others have to come out the same.</summary>
    [Fact]
    public void Those_beside_it_are_read_as_ever()
    {
        GameContent content = Load([Own, .. JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "cultures.json")))!.AsArray().Select(culture => culture!.ToJsonString())]);
        Assert.All(Base.Cultures.Values, culture => Assert.Equivalent(culture, content.Cultures[culture.Id], strict: true));
    }

    [Fact]
    public void Everybody_builds_as_before_who_says_nothing()
    {
        CultureStyle style = Load(Culture()).StyleOf(Delta, "base:fire");
        Assert.Equal(new CultureStyle(new BuildStyle(HouseShape.Gabled)), style);
        Assert.Equal(new BuildStyle(HouseShape.Longhouse), HouseShape.Longhouse);
        Assert.Equal((RoofShape.Gabled, 10000, WallFinish.Plain, Footing.Ground), (new BuildDef().Roof, new BuildDef().Slope, new BuildDef().Finish, new BuildDef().Stands));
        Assert.Equal((HeadTop.None, HeadRim.None, CutShape.Tunic), (new HeadDef().Top, new HeadDef().Rim, new DressDef().Cut));
    }

    /// <summary>
    /// A village has the houses of whoever began the closest, a town those of its people, and both keep them when somebody else
    /// comes to rule there. No rule reads it, so it is no part of what players compare.
    /// </summary>
    [Fact]
    public void Places_know_who_has_built_them()
    {
        GameContent content = Load(Own);
        (MapFile map, Campaign campaign) = Begin(content);
        Site[] built = [.. campaign.State.Sites.Where(site => site.People is not null)];
        Assert.NotEmpty(built);
        Assert.All(built, site => Assert.Equal(Builders.Of(site.People!), site.BuiltBy));
        Assert.All(campaign.State.Sites, site =>
        {
            FactionDef closest = map.Starts[campaign.Map.Grid.ClosestTo(site.Position, map.Starts.Select(start => new GridPoint(start.X, start.Y)))].Faction;
            Assert.Equal((Builders.Of(closest), content.StyleOf(closest)), (site.BuiltBy, content.StyleOf(site)));
            Assert.Equal(site.Houses, content.StyleOf(site).Building.Houses);
        });
        Assert.All(campaign.State.Players.SelectMany(player => player.Knowledge.Sites), seen =>
            Assert.Equal(campaign.State.Sites.Single(site => site.Id == seen.Site.Id).BuiltBy, seen.Site.BuiltBy));

        Site village = campaign.State.Sites.First(site => content.Places[site.Place].Kind == PlaceKind.Village);
        ulong hash = campaign.State.Hash();
        CultureStyle before = content.StyleOf(village);
        village.BuiltBy = null;
        Assert.Equal(hash, campaign.State.Hash());
        Assert.Equal(new CultureStyle(village.Houses), content.StyleOf(village));
        village.BuiltBy = new Builders("mod:of-another-pack", "base:life");
        Assert.Equal(new CultureStyle(village.Houses), content.StyleOf(village));
        village.BuiltBy = Builders.Of(map.Starts[1].Faction);
        village.Owner = 0;
        Assert.Equal(content.StyleOf(map.Starts[1].Faction), content.StyleOf(village));
        Assert.NotEqual(default, before);
    }

    /// <summary>A save of an older version does not say it. What is found out for it is what a new game says.</summary>
    [Fact]
    public void An_old_save_finds_out_who_has_built_its_places()
    {
        GameContent content = Load(Own);
        (MapFile map, Campaign campaign) = Begin(content);
        string file = Path.Combine(_folder, "old.save");
        Dictionary<string, Builders?> expected = campaign.State.Sites.ToDictionary(site => site.Id, site => site.BuiltBy);
        foreach (Site site in campaign.State.Sites.Concat(campaign.State.Players.SelectMany(player => player.Knowledge.Sites).Select(seen => seen.Site)))
        {
            site.BuiltBy = null;
        }

        SaveFile.Write(file, map, campaign.State);
        CampaignState loaded = SaveFile.Load(file, content).Campaign.State;
        Assert.Equal(campaign.State.Hash(), loaded.Hash());
        Assert.All(loaded.Sites, site => Assert.Equal(expected[site.Id], site.BuiltBy));
        Assert.All(loaded.Players.SelectMany(player => player.Knowledge.Sites), seen => Assert.Equal(expected[seen.Site.Id], seen.Site.BuiltBy));

        // One that says something keeps it, also when the pack of those people is not there any more.
        loaded.Sites[0].BuiltBy = new Builders("mod:of-another-pack", "mod:and-its-faith");
        SaveFile.Write(file, map, loaded);
        Assert.Equal("mod:of-another-pack", SaveFile.Load(file, content).Campaign.State.Sites[0].BuiltBy!.Culture);
    }

    [Theory]
    [InlineData("""{ "slope": 2999 }""", "build.slope")]
    [InlineData("""{ "slope": 20001 }""", "build.slope")]
    [InlineData("""{ "roofs": [] }""", "build.roofs needs from 1 to 4 colors, not 0")]
    [InlineData("""{ "walls": ["000000", "111111", "222222", "333333", "444444"] }""", "build.walls needs from 1 to 4 colors, not 5")]
    [InlineData("""{ "roofs": ["8f9a55", "green"] }""", "build.roofs")]
    [InlineData("""{ "fenceColor": "#8f9a55" }""", "build.fenceColor")]
    [InlineData("""{ "keep": {} }""", "build.keep says nothing")]
    [InlineData("""{ "keep": { "steps": 2, "walls": "8f9a55" } }""", "build.keep has 'steps' or a 'slope' without a 'top'")]
    [InlineData("""{ "temple": { "slope": 8000, "walls": "8f9a55" } }""", "build.temple has 'steps' or a 'slope' without a 'top'")]
    [InlineData("""{ "temple": { "top": "dome", "steps": 6 } }""", "build.temple.steps")]
    [InlineData("""{ "temple": { "top": "dome", "slope": 100 } }""", "build.temple.slope")]
    [InlineData("""{ "temple": { "top": "dome", "roof": "blue" } }""", "build.temple.roof")]
    [InlineData("""{ "roof": "onion" }""", "build.roof")]
    [InlineData("""{ "rooof": "flat" }""", "rooof")]
    public void A_build_that_makes_no_sense_says_why(string build, string expected) => Refuse(Culture($"\"build\": {build}"), expected);

    [Theory]
    [InlineData("roof", "\"flat\"", "longhouse")]
    [InlineData("slope", "12000", "roundhouse")]
    [InlineData("finish", "\"logs\"", "roundhouse")]
    [InlineData("stands", "\"posts\"", "longhouse")]
    public void Other_houses_have_a_roof_and_walls_of_their_own(string field, string value, string houses) =>
        Refuse(Culture($$"""
            "houses": "{{houses}}", "build": { "{{field}}": {{value}} }
            """), $"build.{field} only fits houses that are 'gabled', not a {houses}");

    [Theory]
    [InlineData("""[]""", "'sides' needs an entry")]
    [InlineData("""[null]""", "must not be null")]
    [InlineData("""[{ "shield": "small" }]""", "sides, entry 1: needs 'elements' or 'faiths'")]
    [InlineData("""[{ "elements": ["base:sand"], "shield": "small" }]""", "unknown element 'base:sand'")]
    [InlineData("""[{ "faiths": ["base:fire", "base:sand"], "shield": "small" }]""", "unknown faith 'base:sand'")]
    [InlineData("""[{ "elements": ["base:fire", "base:fire"], "shield": "small" }]""", "names 'base:fire' twice")]
    [InlineData("""[{ "elements": ["base:fire"] }]""", "sides, entry 1: changes nothing")]
    [InlineData("""[{ "elements": ["base:fire"], "shield": "tall", "dress": { "cut": "skirt" } }]""", "sides, entry 1: changes nothing")]
    [InlineData("""[{ "elements": ["base:fire"], "shield": "small" }, { "faiths": ["base:fire"], "shield": "square" }]""", "sides, entry 2: no faith ever comes to it")]
    [InlineData("""[{ "elements": ["base:fire"], "build": { "slope": 1 } }]""", "sides, entry 1: build.slope")]
    [InlineData("""[{ "elements": ["base:fire"], "houses": "longhouse" }]""", "sides, entry 1: build.roof only fits houses")]
    [InlineData("""[{ "elements": ["base:fire"], "name": "Fire" }]""", "name")]
    public void A_side_that_makes_no_sense_says_why(string sides, string expected) =>
        Refuse(Culture($$"""
            "shield": "tall", "build": { "roof": "hipped" }, "dress": { "cut": "skirt" }, "sides": {{sides}}
            """), expected);

    /// <summary>A pack can have an element that no faith has. That is no reason to say that another side took its faiths.</summary>
    [Fact]
    public void A_side_for_an_element_of_no_faith_says_so()
    {
        File.WriteAllText(Path.Combine(_folder, "elements.json"), """
            [{ "id": "mod:sun", "name": "Sun", "opposes": "mod:moon", "color": "ffffff" }, { "id": "mod:moon", "name": "Moon", "opposes": "mod:sun", "color": "333333" }]
            """);
        Refuse(Culture("""
            "sides": [{ "elements": ["mod:sun"], "shield": "small" }]
            """), "sides, entry 1: no faith ever comes to it, because none has its elements");
    }

    /// <summary>What is wrong with a culture is not said again for each of its sides.</summary>
    [Fact]
    public void A_mistake_is_said_once()
    {
        ContentException error = Assert.Throws<ContentException>(() => Load(Culture("""
            "build": { "slope": 1 }, "sides": [{ "elements": ["base:fire"], "shield": "small" }]
            """)));
        Assert.Contains("build.slope", Assert.Single(error.Problems), StringComparison.Ordinal);
    }

    /// <summary>The self-test makes a picture of each part, and it can only do so with parts that somebody uses.</summary>
    [Fact]
    public void The_pack_of_the_self_test_uses_every_part()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent, Folders.PackForTheSelfTest);
        CultureStyle[] styles =
        [
            .. content.Cultures.Values.SelectMany(culture => content.Faiths.Keys.Select(faith => content.StyleOf(culture.Id, faith)).Prepend(content.StyleOf(culture.Id, null))),
        ];
        BuildDef[] builds = [.. styles.Select(style => style.Building.Build).OfType<BuildDef>()];
        DressDef[] dresses = [.. styles.Select(style => style.Dress).OfType<DressDef>()];
        HeadDef[] heads = [.. dresses.SelectMany(dress => (HeadDef?[])[dress.Cap, dress.Helmet]).OfType<HeadDef>()];
        LandmarkDef[] landmarks = [.. builds.SelectMany(build => (LandmarkDef?[])[build.Keep, build.Temple]).OfType<LandmarkDef>()];
        AssertAll(builds.Select(build => build.Roof));
        AssertAll(builds.Select(build => build.Finish));
        AssertAll(builds.Select(build => build.Stands));
        AssertAll(builds.Select(build => build.Fence ?? (FenceShape.Stone)));
        AssertAll(landmarks.Select(landmark => landmark.Top).OfType<LandmarkTop>());
        AssertAll(heads.Select(head => head.Top));
        AssertAll(heads.Select(head => head.Rim));
        AssertAll(dresses.Select(dress => dress.Cut));
        AssertAll(styles.Select(style => style.Shield).OfType<ShieldShape>().Append(ShieldShape.None));

        static void AssertAll<T>(IEnumerable<T> used)
            where T : struct, Enum => Assert.Equal(Enum.GetValues<T>().Order(), used.Distinct().Order());
    }

    /// <param name="fields">What the culture says beside its name, or nothing.</param>
    private static string Culture(string? fields = null) => $$"""{ "id": "mod:delta", "name": "Delta", "races": ["base:human"]{{(fields is null ? string.Empty : $", {fields}")}} }""";

    private static (MapFile Map, Campaign Campaign) Begin(GameContent content)
    {
        FactionDef[] factions =
        [
            .. content.ReadyMadeFactions().Zip([Delta, "base:celtic"], (faction, culture) => faction with { Culture = culture, Faith = culture == Delta ? "base:life-fire" : faction.Faith, Races = ["base:human", "base:human", "base:human"] }),
        ];
        MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(factions.Length), factions), seed: 5);
        return (map, map.StartCampaign(content, seed: 5, humanStart: 0));
    }

    private void Refuse(string culture, string expected)
    {
        ContentException error = Assert.Throws<ContentException>(() => Load(culture));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    private GameContent Load(params string[] cultures)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(_folder, "cultures.json"), $"[{string.Join(",\n", cultures)}]");
        return ContentLoader.Load(Folders.BaseContent, _folder);
    }
}
