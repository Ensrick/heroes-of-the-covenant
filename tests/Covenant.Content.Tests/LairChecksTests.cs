using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>
/// The checks of <c>covenant lairs</c> find what is wrong with the lairs of a pack. That nothing is wrong with those of the open set is
/// tested where the rules are: <see cref="WildTests"/>, <see cref="WildGrowthTests"/>, <see cref="MapGeneratorTests"/> and <see cref="FirstFightTests"/>.
/// </summary>
public class LairChecksTests
{
    private const string Den = "base:wolf-den";
    private const string Wood = "base:boar-wood";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly IReadOnlyList<MapFile> Worlds = LairChecks.Worlds(Content, 6);

    /// <summary>One wolf fewer than usual and two boars instead of one, and neither names a place that is all right.</summary>
    [Fact]
    public void A_group_that_is_too_strong_or_too_weak_is_named()
    {
        GameContent content = With(
            Content.Places[Den] with { OtherGuards = [[new SquadSpec("base:wolf")]] },
            Content.Places[Wood] with { Guards = [new SquadSpec("base:boar")], OtherGuards = [[new SquadSpec("base:boar"), new SquadSpec("base:boar", 2)], [new SquadSpec("base:boar", 2)]] });
        Assert.Collection(
            LairChecks.OfGroups(content),
            strong => Assert.Matches("^base:boar-wood: base:boar, base:boar of level 2 are worth 2[0-9]{2}% of the usual guards, outside of 70 to 130%[.]$", strong),
            weak => Assert.Matches("^base:wolf-den: base:wolf are worth [1-6][0-9]% of the usual guards", weak));
    }

    /// <summary>They are easy on the first turn, but nobody could catch up with them.</summary>
    [Fact]
    public void Weak_places_that_grow_too_strong_are_named()
    {
        SquadSpec[] pack = [.. Enumerable.Repeat(new SquadSpec("base:wolf"), 6)];
        string problem = Assert.Single(LairChecks.OfGrowth(With(Content.Places[Wood] with { OtherGuards = [pack] })));
        Assert.StartsWith("base:boar-wood: base:wolf, base:wolf, base:wolf, base:wolf, base:wolf, base:wolf are worth ", problem, StringComparison.Ordinal);
        Assert.EndsWith("% of the first army after turn 40, more than 66%.", problem, StringComparison.Ordinal);

        // Whoever is only just too strong reads a number that says so.
        GameContent close = Content with
        {
            Rules = Content.Rules with { StartingArmy = [new SquadSpec("mod:army")], Wild = Content.Rules.Wild with { TurnsPerLevel = 1000 } },
            Units = new[] { Content.Units["base:wolf"] with { Id = "mod:army", Price = 1000 }, Content.Units["base:wolf"] with { Id = "mod:guard", Price = 667 } }.ToFrozenDictionary(unit => unit.Id),
            Places = new[] { Content.Places[Wood] with { Guards = [new SquadSpec("mod:guard")], OtherGuards = null } }.ToFrozenDictionary(place => place.Id),
        };
        Assert.Equal(["base:boar-wood: mod:guard are worth 67% of the first army after turn 40, more than 66%."], LairChecks.OfGrowth(close));

        // In a lair of the second tier they may.
        PlaceDef camp = Content.Places["base:rider-camp"];
        Assert.Equal(2, camp.Tier);
        Assert.Empty(LairChecks.OfGrowth(With(camp with { OtherGuards = [pack] })));
    }

    /// <summary>The worlds are those of the open set, so nobody has seen what a pack adds.</summary>
    [Fact]
    public void Lairs_and_groups_that_never_turn_up_are_named()
    {
        Assert.Contains(Worlds.SelectMany(world => world.Sites), site => site.Place == Den && site.Guards.Count > 0);
        IReadOnlyList<string> before = LairChecks.OfWorlds(Content, Worlds);
        PlaceDef den = Content.Places[Den];
        GameContent content = With(
            den with { OtherGuards = [.. den.OtherGuards ?? [], [new SquadSpec("base:boar"), new SquadSpec("base:wolf")]] },
            Content.Places[Wood] with { Id = "marsh:reed-wood" });
        IReadOnlyList<string> after = LairChecks.OfWorlds(content, Worlds);
        Assert.Equal(["base:wolf-den: base:boar, base:wolf never hold it in 6 worlds.", "marsh:reed-wood: chosen 0 times in 6 worlds, fewer than 1."], after.Except(before).Order(StringComparer.Ordinal));
        Assert.Empty(before.Except(after));
    }

    /// <summary>Random worlds have villages of the first tier only, so whoever holds another one stands there for nobody.</summary>
    [Fact]
    public void Other_places_whose_guards_nobody_meets_are_named()
    {
        PlaceDef village = Content.Places["base:village"];
        Assert.NotNull(village.OtherGuards);
        GameContent content = With(village with { Id = "marsh:far-village", Tier = 2 }, village with { Id = "marsh:quiet-village", Tier = 2, OtherGuards = null });
        Assert.Equal(["marsh:far-village: never there with guards in 6 worlds."], LairChecks.OfWorlds(content, Worlds).Except(LairChecks.OfWorlds(Content, Worlds)));
    }

    /// <summary>All starts of a world get the same, so a lair that was drawn once does not count several times.</summary>
    [Fact]
    public void What_every_start_of_a_world_has_was_chosen_once()
    {
        MapFile world = Worlds[0];
        string lair = world.Sites.First(site => Content.Places[site.Place].Kind == PlaceKind.Lair && site.Guards.Count > 0).Place;
        IReadOnlyList<MapSite> once = [.. world.Sites.Where(site => site.Place == lair && site.Guards.Count > 0).Take(world.Starts.Count)];
        MapFile[] worlds = [world with { Sites = once }, .. Enumerable.Repeat(world with { Sites = [] }, 29)];
        Assert.Contains($"{lair}: chosen once in 30 worlds, fewer than 2.", LairChecks.OfWorlds(Content, worlds));
        Assert.DoesNotContain(LairChecks.OfWorlds(Content, [worlds[0], worlds[0], .. worlds[2..]]), problem => problem.StartsWith($"{lair}: chosen", StringComparison.Ordinal));
    }

    [Fact]
    public void A_start_without_weak_places_or_without_a_dangerous_one_is_named()
    {
        MapFile world = Worlds[0];
        Assert.Empty(LairChecks.OfStarts(LairChecks.StartsOf(Content, [world])));

        // Everywhere one group that is worth more than the whole army.
        SquadSpec[] giants = [.. Enumerable.Repeat(new SquadSpec("base:giant"), 4)];
        IReadOnlyList<string> hard = LairChecks.OfStarts(LairChecks.StartsOf(Content, [Guarded(giants)]));
        Assert.Equal(3 * world.Starts.Count, hard.Count);
        Assert.StartsWith($"{world.Name}, player 1: 0 weak places close by, fewer than 4.", hard[0], StringComparison.Ordinal);

        // And one that is no danger to anybody.
        IReadOnlyList<string> easy = LairChecks.OfStarts(LairChecks.StartsOf(Content, [Guarded([new SquadSpec("base:wolf")])]));
        Assert.Equal(2 * world.Starts.Count, easy.Count);
        Assert.Equal([$"{world.Name}, player 1: no place close by is worth about half of the army.", $"{world.Name}, player 1: no dangerous place close by is worth it."], easy.Take(2));

        MapFile Guarded(IReadOnlyList<SquadSpec> guards) => world with { Sites = [.. world.Sites.Select(site => site.Guards.Count > 0 ? site with { Guards = guards } : site)] };
    }

    /// <summary>The examples of docs/procedures/make-a-pack.md, from its files to the random worlds in which somebody meets the new boars.</summary>
    [Fact]
    public void The_pack_that_the_page_explains_has_nothing_wrong()
    {
        string pack = Directory.CreateTempSubdirectory("covenant-lairs-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(pack, "units"));
            File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "id": "marsh", "name": "Folk of the Marsh", "version": "1.0.0" }""");
            File.WriteAllText(Path.Combine(pack, "units", "creatures.json"), """
                [{
                  "id": "marsh:reed-boar", "like": "base:boar", "name": "Reed Boar", "glyph": "Rb", "price": 230, "health": 3500,
                  "melee": { "attack": 210 }, "look": { "skin": "4a5a3c" }
                }]
                """);
            File.WriteAllText(Path.Combine(pack, "places.json"), """
                [
                  { "id": "base:boar-wood", "like": "base:boar-wood", "otherGuards": ["...", [{ "unit": "marsh:reed-boar" }]] },
                  {
                    "id": "marsh:wallow", "name": "Wallow", "kind": "lair", "shape": "thicket", "tier": 2, "slots": 4,
                    "terrains": ["base:marsh"], "most": 1, "lootMinimum": 200, "lootMaximum": 280,
                    "guards": [{ "unit": "marsh:reed-boar", "level": 8 }], "garrison": []
                  }
                ]
                """);
            GameContent content = ContentLoader.Load(Folders.BaseContent, pack);
            IReadOnlyList<MapFile> worlds = LairChecks.Worlds(content, 30);
            Assert.Contains(worlds.SelectMany(world => world.Sites), site => site.Place == Wood && site.Guards is [{ Unit: "marsh:reed-boar" }]);
            string[] problems = [.. LairChecks.OfGroups(content), .. LairChecks.OfGrowth(content), .. LairChecks.OfWorlds(content, worlds), .. LairChecks.OfStarts(LairChecks.StartsOf(content, worlds))];
            Assert.Empty(problems);
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
    }

    /// <summary>Whoever compares two packs looks at the same worlds.</summary>
    [Fact]
    public void The_worlds_are_always_the_same()
    {
        Assert.Equal([2, 4, 2, 4, 2, 4], Worlds.Select(world => world.Starts.Count));
        Assert.Equal(Worlds.Take(2).Select(world => string.Join('\n', world.Rows)), LairChecks.Worlds(Content, 2).Select(world => string.Join('\n', world.Rows)));
    }

    private static GameContent With(params PlaceDef[] places) => Content with { Places = Content.Places.Values.Where(old => places.All(place => place.Id != old.Id)).Concat(places).ToFrozenDictionary(place => place.Id) };
}
