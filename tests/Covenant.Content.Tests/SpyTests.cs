using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Of whom the spies of a town warn, and what they know of the places around it. The rules are in docs/design/settlements.md, "Intelligence".</summary>
public sealed class SpyTests : IDisposable
{
    private const string First = "base:intelligence";
    private const string Second = "base:intelligence-2";
    private const string Third = "base:intelligence-3";
    private const string Goblin = "base:goblin";
    private const string Ranger = "base:ranger";
    private const string Rogue = "base:rogue";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly SpyRules Rules = Content.Rules.Spies;
    private static readonly MapSite West = new("west", "base:capital", "West", 4, 4, 0, []);
    private static readonly MapSite East = new("east", "base:capital", "East", 28, 28, 0, []);

    /// <summary>Out of sight of the capital, but not of its spies.</summary>
    private static readonly MapSite Den = new("den", "base:wolf-den", "Den", 4 + 21, 4, 100, [new SquadSpec("base:wolf")]);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-spies-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A march of goblins costs what their slowest squad can walk. The turn in which they could arrive counts, and nobody warns of those who need more.</summary>
    [Fact]
    public void Spies_warn_of_armies_that_could_reach_their_town_in_time()
    {
        const int Tiles = 20;
        Campaign near = Start(Content with { Rules = Content.Rules with { Spies = Rules with { Reach = Tiles * Torus.StraightStep } } }, [], First);
        Campaign soon = Start(Content with { Rules = Content.Rules with { Spies = Rules with { Turns = 1 } } }, [], First);
        int march = near.FullMovement(Rivals(near, 3, Goblin, Goblin, Goblin).Squads) / Torus.StraightStep;
        Rivals(soon, 3, Goblin, Goblin, Goblin);
        Assert.InRange(march, 2, Tiles - 1);
        foreach ((Campaign campaign, int tiles, int? turns) in ((Campaign, int, int?)[])[(near, 1, 1), (near, march, 1), (near, march + 1, 2), (near, Tiles, 2), (near, Tiles + 1, null), (soon, march, 1), (soon, march + 1, null)])
        {
            Army rivals = campaign.State.Armies[1];
            rivals.Position = new GridPoint(West.X + tiles, West.Y);
            SpyWarning? warning = campaign.WarningsFor(0).SingleOrDefault();
            Assert.Equal(turns is { } needed ? new SpyWarning(West.Id, 1, rivals.Position, needed, null) : null, warning);
        }

        // Nobody else hears of it.
        near.State.Armies[1].Position = new GridPoint(West.X + march, West.Y);
        Assert.Equal((1, 0), (near.WarningsFor(0).Count, near.WarningsFor(1).Count));
    }

    /// <summary>Who has to walk around a lake is not as close as they look, and whoever cannot come at all is no danger.</summary>
    [Fact]
    public void It_is_the_way_that_counts_and_not_only_how_far_away_somebody_is()
    {
        MapFile map = Map([]);
        MapFile Flooded(Func<int, int, bool> isWater) => map with
        {
            Legend = new Dictionary<string, string>(map.Legend) { ["~"] = "base:sea" },
            Rows = [.. map.Rows.Select((row, y) => new string([.. row.Select((tile, x) => isWater(x, y) ? '~' : tile)]))],
        };
        foreach ((MapFile world, int? turns) in ((MapFile, int?)[])[(map, 1), (Flooded((x, y) => x == 7 && y != 14), 2), (Flooded((x, y) => Math.Max(Math.Abs(x - West.X), Math.Abs(y - West.Y)) == 2), null)])
        {
            Campaign campaign = world.StartCampaign(Content, 1, humanStart: 0);
            campaign.State.Sites[0].Buildings.Add(First);
            Rivals(campaign, 6, Goblin, Goblin, Goblin);
            Assert.Equal(turns, campaign.WarningsFor(0).SingleOrDefault()?.Turns);
        }
    }

    [Fact]
    public void The_second_step_guesses_how_strong_they_are()
    {
        Campaign campaign = Start(First, Second);
        foreach (string[] units in (string[][])[[Goblin], [Goblin, Goblin, Goblin], ["base:ogre", "base:ogre", "base:ogre", "base:ogre", Goblin]])
        {
            Army rivals = Rivals(campaign, 6, units);
            int strength = campaign.StrengthWhenRested(rivals);
            int guess = Assert.Single(campaign.WarningsFor(0)).Strength!.Value;
            Assert.Equal(0, guess % Rules.Guess);
            Assert.True(guess == Rules.Guess || Math.Abs(guess - strength) <= Rules.Guess / 2, $"They guess {guess} for {strength}.");
        }
    }

    /// <summary>Somebody who sees them from close by does so with spies or without them.</summary>
    [Theory]
    [InlineData(Ranger, Ranger, Ranger)]
    [InlineData(Rogue)]
    [InlineData(Goblin, Goblin, Goblin, Goblin, Rogue)]
    public void Whoever_hides_stays_hidden(params string[] units)
    {
        Campaign campaign = Start(First, Second, Third);
        Army hiding = Rivals(campaign, 7, units);
        Assert.Empty(campaign.WarningsFor(0));
        Assert.DoesNotContain(hiding, campaign.ViewOf(0).State.Armies);
        hiding.Position = new GridPoint(West.X + 1, West.Y);
        Assert.Contains(hiding, campaign.ViewOf(0).State.Armies);
        Assert.Equal(1, Assert.Single(campaign.WarningsFor(0)).Turns);

        // Neither do they tell of them at a place that they know.
        Site den = campaign.State.Sites.Single(site => site.Id == Den.Id);
        (den.Owner, hiding.Position) = (1, den.Position);
        campaign.Execute(new EndTurn());
        PlayerView view = campaign.ViewOf(0);
        Assert.Equal((1, campaign.State.Turn), (view.SiteAt(den.Position)!.Owner, view.SeenOn(view.SiteAt(den.Position)!)));
        Assert.Null(view.LastSeenAt(den.Position));
    }

    [Fact]
    public void The_third_step_shows_what_stands_in_places_near_by()
    {
        MapSite far = Den with { Id = "far", Name = "Far", X = 28, Y = 22 };
        Campaign campaign = Start([Den, far], First, Second);
        (Site near, Site away) = (campaign.State.Sites.Single(site => site.Id == Den.Id), campaign.State.Sites.Single(site => site.Id == far.Id));
        campaign.Execute(new EndTurn());
        Assert.Null(campaign.ViewOf(0).SiteAt(near.Position));
        campaign.State.Sites[0].Buildings.Add(Third);
        campaign.Execute(new EndTurn());
        PlayerView view = campaign.ViewOf(0);
        Assert.Equal(near.Guards.Select(guard => guard.Unit), view.SiteAt(near.Position)!.Guards.Select(guard => guard.Unit));
        Assert.Equal(campaign.State.Turn, view.SeenOn(view.SiteAt(near.Position)!));
        Assert.False(view.IsInSight(near.Position));
        Assert.Null(view.SiteAt(away.Position));

        // It is as they last heard of it, so somebody new there shows up after the next order at the latest, with the army that holds it.
        near.Owner = 1;
        near.Guards.Clear();
        Rivals(campaign, Den.X - West.X, Goblin, Goblin);
        campaign.Execute(new EndTurn());
        view = campaign.ViewOf(0);
        Assert.Equal((1, 0, 2), (view.SiteAt(near.Position)!.Owner, view.SiteAt(near.Position)!.Guards.Count, view.LastSeenAt(near.Position)!.Squads.Count));

        // An army that has gone from there is gone from the map as well.
        campaign.State.Armies[1].Position = new GridPoint(30, 30);
        campaign.Execute(new EndTurn());
        Assert.Null(campaign.ViewOf(0).LastSeenAt(near.Position));
    }

    [Fact]
    public void Everything_ends_when_the_town_is_lost_or_damaged()
    {
        Campaign campaign = Start(First, Second, Third);
        Site west = campaign.State.Sites[0];
        Rivals(campaign, 6, Goblin, Goblin);
        Assert.Equal((1, 1), (campaign.WarningsFor(0).Count, campaign.SpiedPlaces(0).Count));
        west.Rests = 1;
        Assert.Equal((null, 0, 0), (campaign.SpiesAt(west), campaign.WarningsFor(0).Count, campaign.SpiedPlaces(0).Count));
        west.Rests = 0;
        west.Owner = 1;
        Assert.Equal((0, 0), (campaign.WarningsFor(0).Count, campaign.SpiedPlaces(0).Count));

        // Now they work for the other player, and warn of the first one.
        Assert.Equal(new SpyWarning(West.Id, 0, campaign.State.Armies[0].Position, 1, 100), Assert.Single(campaign.WarningsFor(1)) with { Strength = 100 });
    }

    /// <summary>They work around their own town, so another one of the same player hears nothing.</summary>
    [Fact]
    public void Spies_only_know_the_land_around_their_own_town()
    {
        Campaign campaign = Start([Den with { Place = "base:town", Guards = [], Id = "town", Name = "Town" }], First);
        Site town = campaign.State.Sites.Single(site => site.Id == "town");
        town.Owner = 0;
        Rivals(campaign, 6, Goblin, Goblin).Position = new GridPoint(28, 20);
        Assert.Empty(campaign.WarningsFor(0));
        town.Buildings.Add(First);
        Assert.Equal(town.Id, Assert.Single(campaign.WarningsFor(0)).Town);

        // Whoever could be at two of them comes up for each, the closest one first.
        Rivals(campaign, 16, Goblin, Goblin);
        Assert.Equal([town.Id, West.Id], campaign.WarningsFor(0).Select(warning => warning.Town));
    }

    /// <summary>The view of a player has their own warnings and nothing about others. A computer has no other view than a person.</summary>
    [Fact]
    public void A_player_knows_only_what_their_own_spies_say()
    {
        Campaign campaign = Start(First, Second);
        Rivals(campaign, 16, Goblin, Goblin);
        PlayerView view = campaign.ViewOf(0);
        Assert.Equal(campaign.WarningsFor(0), view.WarningsFor(0));
        Assert.Single(view.WarningsFor(0));
        Assert.Empty(campaign.ViewOf(1).WarningsFor(0));

        // The warning is all that they have. Nobody shows them the army itself.
        Assert.DoesNotContain(view.State.Armies, army => army.Owner == 1);
    }

    [Fact]
    public void Spies_belong_to_the_guild_of_the_thieves_and_need_no_industry()
    {
        Assert.All(new[] { First, Second, Third }.SelectMany(id => Content.NeededFor(Content.Buildings[id], [])), building => Assert.Equal("base:thieves-guild", building.District));
        Assert.Contains("base:thieves-hall-2", Needed(First));
        Assert.DoesNotContain("base:thieves-hall-3", Needed(Second));
        Assert.Contains("base:thieves-hall-3", Needed(Third));
        Assert.All((string[])[First, Second, Third], id => Assert.True(Content.Buildings[id] is { IsService: true, WorksForSquads: false } && Content.DoesSomething(Content.Buildings[id], [], [])));

        static string[] Needed(string id) => [.. Content.NeededFor(Content.Buildings[id], []).Select(building => building.Id)];
    }

    /// <summary>They have no use for warnings yet, because they look at what could reach their places by themselves. So they do not pay for them.</summary>
    [Fact]
    public void Computers_do_not_build_what_they_have_no_use_for()
    {
        Campaign campaign = Start();
        campaign.State.Sites.Single(site => site.Id == East.Id).Buildings.Add("base:thieves-hall-2");
        campaign.Execute(new EndTurn());
        campaign.GiveGold(1, 5000);
        Assert.Empty(CampaignAi.PlayTurn(campaign, building => building.Spies is not null).OfType<BuildingBegan>());
    }

    [Fact]
    public void Spies_that_make_no_sense_say_what_is_wrong()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        foreach ((string file, string before, string after, string problem) in ((string, string, string, string)[])
        [
            ("rules.json", "\"reach\": 1400", "\"reach\": -1", "rules: spies.reach is -1, outside 0 to 3000"),
            ("rules.json", "\"turns\": 2, \"guess\": 100", "\"turns\": 0, \"guess\": 100", "rules: spies.turns is 0, outside 1 to 10"),
            ("rules.json", "\"turns\": 2, \"guess\": 100", "\"turns\": 2, \"guess\": 0", "rules: spies.guess is 0, outside 1 to 10000"),
            ("buildings.json", "\"spies\": { \"places\": true }", "\"spies\": {}", "base:intelligence-3: 'spies' says what they find out, and it is empty."),
            ("buildings.json", "\"spies\": { \"armies\": true }", "\"spies\": { \"places\": true }", "base:intelligence-2: spies who tell the 'strength' of armies have to know of 'armies', here or in what it extends."),
        ])
        {
            string own = File.ReadAllText(Path.Combine(Folders.BaseContent, file));
            Assert.Contains(before, own, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own);
        }
    }

    /// <summary>The first player has a capital in the west with these buildings. The den is out of its sight.</summary>
    private static Campaign Start(params string[] buildings) => Start([Den], buildings);

    private static Campaign Start(MapSite[] others, params string[] buildings) => Start(Content, others, buildings);

    private static Campaign Start(GameContent content, MapSite[] others, params string[] buildings)
    {
        Campaign campaign = Map(others).StartCampaign(content, 1, humanStart: 0);
        campaign.State.Travellers.Clear();
        campaign.State.Sites[0].Buildings.AddRange(buildings);
        return campaign;
    }

    private static MapFile Map(MapSite[] others) => CampaignTests.Map([West, .. others, East]);

    /// <summary>The army of the other player, with these squads, as many tiles east of the capital.</summary>
    private static Army Rivals(Campaign campaign, int tiles, params string[] units)
    {
        Army army = campaign.State.Armies[1];
        army.Position = new GridPoint(West.X + tiles, West.Y);
        army.Squads.Clear();
        army.Squads.AddRange(units.Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 1)));
        return army;
    }
}
