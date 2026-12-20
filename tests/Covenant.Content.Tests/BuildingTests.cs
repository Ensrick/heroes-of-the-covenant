using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What can be built in a town, and what it is good for. The numbers here belong to the test.</summary>
public class BuildingTests
{
    private const string Market = "test:market";
    private const string Barracks = "test:barracks";
    private const string School = "test:school";
    private const string Walls = "test:walls";
    private const string Tower = "test:tower";
    private const string Beast = "test:beast";

    private static readonly GameContent Content = WithBuildings(
        new BuildingDef(Market, "Market", [new BuildingLevel(100, Income: 10), new BuildingLevel(200, Income: 20)]),
        new BuildingDef(Barracks, "Barracks", [new BuildingLevel(100, Recruits: 1, Relief: 2000), new BuildingLevel(200, Recruits: 1, Relief: 3000)]),
        new BuildingDef(School, "School", [new BuildingLevel(100, Training: 2), new BuildingLevel(200, Training: 10)]),
        new BuildingDef(Walls, "Walls", [new BuildingLevel(100, Garrison: [new SquadSpec("base:ogre")]), new BuildingLevel(200, Garrison: [new SquadSpec("base:ogre")])]),
        new BuildingDef(Tower, "Tower", [new BuildingLevel(100, Magic: 1), new BuildingLevel(200, Magic: 1)]));

    [Fact]
    public void A_town_builds_one_level_per_turn_and_it_stands_at_once()
    {
        Campaign campaign = WithTowns();
        (Site site, Player player) = (campaign.State.Sites[0], campaign.State.Players[0]);
        int income = campaign.IncomeOf(site);
        Assert.Equal([new BuildingFinished(0, site.Id, Market, 1)], campaign.Execute(new ConstructBuilding(site.Id, Market)).Events);
        Assert.Equal((1000 - 100, income + 10), (player.Gold, campaign.IncomeOf(site)));
        Refuse(campaign, "refusal.has-built", Market);
        Refuse(campaign, "refusal.has-built", Walls);

        CampaignTests.PlayRound(campaign);
        Assert.Equal([new BuildingFinished(0, site.Id, Market, 2)], campaign.Execute(new ConstructBuilding(site.Id, Market)).Events);
        Assert.Equal(income + 10 + 20, campaign.IncomeOf(site));

        CampaignTests.PlayRound(campaign);
        Refuse(campaign, "refusal.nothing-to-build", Market);
    }

    [Fact]
    public void A_smaller_town_cannot_grow_as_far_as_a_capital()
    {
        MapFile map = Map();
        Campaign campaign = (map with { Sites = [map.Sites[0] with { Place = "base:town" }, .. map.Sites.Skip(1)] }).StartCampaign(Content, seed: 1, humanStart: 0);
        (Site town, Site capital) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        BuildingDef tall = new("test:tall", "Tall", [.. Enumerable.Repeat(new BuildingLevel(1), 10)]);
        Assert.True(LevelsOf(town) > 0 && LevelsOf(town) < LevelsOf(capital));
        Assert.Equal(0, LevelsOf(campaign.State.Sites[2]));

        int LevelsOf(Site site)
        {
            while (campaign.NextLevelOf(site, tall) is not null)
            {
                site.Buildings[tall.Id] = site.Buildings.GetValueOrDefault(tall.Id) + 1;
            }

            return site.Buildings.GetValueOrDefault(tall.Id);
        }
    }

    [Fact]
    public void Building_is_refused_with_a_reason()
    {
        Campaign campaign = WithTowns();
        Refuse(campaign, "refusal.nothing-to-build", "test:nothing");
        Refuse(campaign, "refusal.nothing-to-build", Market, site: "village");
        Refuse(campaign, "refusal.not-your-place", Market, site: "nowhere");
        campaign.State.Players[0].Gold = 99;
        Refuse(campaign, "refusal.no-gold", Market);
        campaign.State.Players[0].Gold = 100;
        campaign.State.Sites[0].Owner = 1;
        Refuse(campaign, "refusal.not-your-place", Market);
    }

    [Fact]
    public void Whoever_takes_a_town_gets_its_buildings()
    {
        Campaign campaign = WithTowns();
        Site site = campaign.State.Sites[0];
        campaign.Execute(new ConstructBuilding(site.Id, Market));
        (int ours, int theirs) = (campaign.IncomeOf(0), campaign.IncomeOf(1));
        campaign.Execute(new EndTurn());
        (campaign.State.Players[1].Gold, campaign.State.Armies[1].Position) = (1000, new GridPoint(2, 7));
        Assert.Contains(new SiteTaken(site.Id, 0, 1), campaign.Execute(new MoveArmy(campaign.State.Armies[1].Id, site.Position)).Events);
        Assert.Equal((ours - campaign.IncomeOf(site), theirs + campaign.IncomeOf(site)), (campaign.IncomeOf(0), campaign.IncomeOf(1)));

        // It can build there at once, even if the old owner already has this turn.
        Assert.True(campaign.Execute(new ConstructBuilding(site.Id, Market)).IsDone);
    }

    /// <summary>Otherwise whoever has two towns could keep twice the army of the others for nothing.</summary>
    [Fact]
    public void The_best_town_decides_what_the_squads_of_the_whole_realm_need()
    {
        Campaign campaign = WithTowns();
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 10).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        Goods theirs = campaign.NeedsOf(1);
        Goods full = campaign.NeedsOf(0);
        Assert.True(full.Armaments >= 100);
        campaign.State.Sites[0].Buildings[Barracks] = 1;
        Assert.Equal(full.Armaments * 8 / 10, campaign.NeedsOf(0).Armaments);
        campaign.State.Sites[1].Buildings[Barracks] = 1;
        Assert.Equal(full.Armaments * 8 / 10, campaign.NeedsOf(0).Armaments);
        campaign.State.Sites[1].Buildings[Barracks] = 2;
        Assert.Equal(full.Armaments / 2, campaign.NeedsOf(0).Armaments);
        Assert.Equal(theirs, campaign.NeedsOf(1));
    }

    [Fact]
    public void Each_barracks_raises_more_squads_in_its_own_town()
    {
        Campaign campaign = WithTowns();
        int recruits = campaign.RecruitsLeftAt(campaign.State.Sites[0]);
        campaign.State.Sites[0].Buildings[Barracks] = 2;
        Assert.Equal(recruits + 2, campaign.RecruitsLeftAt(campaign.State.Sites[0]));
        Assert.Equal(recruits, campaign.RecruitsLeftAt(campaign.State.Sites[1]));
    }

    [Fact]
    public void Trained_recruits_start_at_a_higher_level_everywhere()
    {
        Campaign campaign = WithTowns();
        Assert.Equal(1, LevelOfRecruitAt("village"));
        campaign.State.Sites[0].Buildings[School] = 1;
        Assert.Equal(3, LevelOfRecruitAt("second"));
        campaign.State.Sites[0].Buildings[School] = 2;
        Assert.Equal(13, LevelOfRecruitAt("first"));

        int LevelOfRecruitAt(string site)
        {
            SquadRecruited recruited = Assert.Single(campaign.Execute(new RecruitSquad(site, "base:archer")).Events.OfType<SquadRecruited>());
            return campaign.FindArmy(recruited.Army)!.Squads.Single(squad => squad.Id == recruited.Squad).Level;
        }
    }

    [Fact]
    public void Walls_make_room_for_a_larger_garrison()
    {
        Campaign campaign = WithTowns();
        Site site = campaign.State.Sites[0];
        site.Buildings[Walls] = 2;
        int wanted = campaign.PlaceOf(site).Garrison.Count + 2;
        for (int turn = 0; turn <= wanted; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal((wanted, 2), (site.Guards.Count, site.Guards.Count(squad => squad.Unit == "base:ogre")));
        Assert.Equal(wanted - 2, campaign.State.Sites[1].Guards.Count);
    }

    [Fact]
    public void Magic_calls_creatures_to_every_place_of_the_realm()
    {
        Campaign campaign = WithTowns();
        Site village = campaign.State.Sites[2];
        for (int level = 0; level < 2; level++)
        {
            campaign.State.Sites[0].Buildings[Tower] = level;
            Assert.DoesNotContain(campaign.RecruitableTroops(village), unit => unit.Id == Beast);
            Assert.Equal("refusal.no-magic", campaign.Execute(new RecruitSquad(village.Id, Beast)).Refusal);
        }

        campaign.State.Sites[0].Buildings[Tower] = 2;
        Assert.Contains(campaign.RecruitableTroops(village), unit => unit.Id == Beast);
        Assert.True(campaign.Execute(new RecruitSquad(village.Id, Beast)).IsDone);
    }

    [Fact]
    public void A_save_keeps_the_buildings()
    {
        MapFile map = Map();
        Campaign campaign = WithTowns();
        campaign.Execute(new ConstructBuilding("first", Market));
        string file = Path.Combine(Path.GetTempPath(), $"covenant-{Guid.NewGuid():N}.json");
        try
        {
            SaveFile.Write(file, map, campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            Assert.Equal("refusal.has-built", loaded.Execute(new ConstructBuilding("first", Market)).Refusal);

            campaign.State.Sites[0].Buildings[Market] = 3;
            SaveFile.Write(file, map, campaign.State);
            Assert.Contains("a building has a level", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static void Refuse(Campaign campaign, string reason, string building, string site = "first")
    {
        ulong before = campaign.State.Hash();
        Assert.Equal(reason, campaign.Execute(new ConstructBuilding(site, building)).Refusal);
        Assert.Equal(before, campaign.State.Hash());
    }

    /// <summary>The first player has 1000 gold, two capitals and a village.</summary>
    private static Campaign WithTowns()
    {
        Campaign campaign = Map().StartCampaign(Content, seed: 1, humanStart: 0);
        campaign.State.Sites.ForEach(site => site.Owner = 0);
        campaign.State.Players[0].Gold = 1000;
        return campaign;
    }

    private static MapFile Map() =>
        CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 12) with
        {
            Sites =
            [
                new MapSite("first", "base:capital", "First town", 2, 6, 0, []),
                new MapSite("second", "base:capital", "Second town", 8, 6, 0, []),
                new MapSite("village", "base:village", "Village", 12, 6, 0, []),
            ],
        };

    /// <summary>The base content with other buildings, and with a beast that follows everyone who has enough magic.</summary>
    private static GameContent WithBuildings(params BuildingDef[] buildings)
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        UnitDef beast = content.Units["base:ogre"] with { Id = Beast, Follows = [new AllegianceDef(Magic: 2)] };
        return content with
        {
            Buildings = buildings.ToFrozenDictionary(building => building.Id),
            Units = content.Units.Values.Append(beast).ToFrozenDictionary(unit => unit.Id),
        };
    }
}
