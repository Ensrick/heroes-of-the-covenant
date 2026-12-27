using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using static Covenant.Content.Tests.GuildContent;

namespace Covenant.Content.Tests;

/// <summary>The guilds of the open set, their halls, and what they have to do with the rest of a town. The rules are in docs/design/settlements.md.</summary>
public sealed class GuildTests
{
    private static readonly GameContent Content = OpenSet;

    /// <summary>Everybody begins with two guilds, and builds the third one. In all of them everything waits for one building.</summary>
    [Fact]
    public void Each_guild_begins_with_its_main_building()
    {
        Dictionary<string, string> mains = Content.Districts.Values.Where(district => district.Main is not null && !Content.IsShared(district.Id)).ToDictionary(district => district.Id, district => district.Main!);
        Assert.Equal(
            [("base:mages-guild", Tower), ("base:thieves-guild", Lodge), (Warriors, Hall)],
            mains.OrderBy(main => main.Key, StringComparer.Ordinal).Select(main => (main.Key, main.Value)));
        Assert.Equal(Content.Units.Values.Select(unit => unit.District).OfType<string>().Order(StringComparer.Ordinal), mains.Keys.Order(StringComparer.Ordinal));
        foreach (BuildingDef building in Content.Buildings.Values.Where(building => mains.ContainsKey(building.District)))
        {
            Assert.Equal(mains[building.District], Content.NeededFor(building, [])[0].Id);
        }

        // What two of them have together begins with one as well, but brings no hero.
        Assert.Equal(
            [("base:thieves-and-mages", "base:shared-hall"), ("base:warriors-and-mages", "base:monument")],
            Content.Districts.Values.Where(district => Content.IsShared(district.Id)).OrderBy(district => district.Id, StringComparer.Ordinal).Select(district => (district.Id, district.Main!)));
        Assert.All(Content.Buildings.Values.Where(building => Content.IsShared(building.District)), building =>
            Assert.Equal(Content.FirstOf(building.District), Content.NeededFor(building, []).First(step => step.District == building.District)));

        foreach (PlaceDef place in Content.Places.Values.Where(place => place.Buildings is { Count: > 0 }))
        {
            Assert.Equal([Hall, Lodge, "base:barracks", "base:range"], place.Buildings!);
        }
    }

    /// <summary>
    /// Industries are never needed for a guild. Without any the town makes none of the crystal that towers and circles use, and pays
    /// with gold for it, as for everything that is missing.
    /// </summary>
    [Fact]
    public void Whole_guilds_can_be_built_without_any_industry()
    {
        (Campaign campaign, Site town) = InAnEmptyTown("base:capital");
        town.Followers = 0;
        campaign.GiveGold(0, 10_000);
        int before = campaign.NetIncomeOf(0);
        BuildingDef[] guilds = [.. Content.Buildings.Values.Where(building => Content.Districts[building.District].Main is not null).OrderByDescending(building => building.Tier).ThenBy(building => building.Id, StringComparer.Ordinal)];
        foreach (BuildingDef step in guilds.SelectMany(building => Content.NeededFor(building, town.Buildings)))
        {
            Assert.False(step.Pays, step.Id);
            CampaignTests.Raise(campaign, town, step.Id);
        }

        Assert.Equal(guilds.Select(building => building.Id).Order(StringComparer.Ordinal), town.Buildings.Order(StringComparer.Ordinal));
        (int gold, int income) = (campaign.State.Players[0].Gold, campaign.NetIncomeOf(0));
        Assert.True(income < before && Goods.Sum(guilds.Select(building => building.Needs)).Crystal > 0, $"{before} before, {income} with all guilds");
        CampaignTests.PlayRound(campaign);
        Assert.Equal((gold + income, guilds.Length), (campaign.State.Players[0].Gold, town.Buildings.Count));
    }

    /// <summary>
    /// Whoever trains at a building for which two guilds have to come together joins because it stands. Nobody has to lead them
    /// there, so its owner needs neither the hero of the one guild nor of the other.
    /// </summary>
    [Fact]
    public void Troops_of_two_guilds_need_no_hero()
    {
        UnitDef elite = Content.Units["base:light-infantry"] with { Building = "test:academy" };
        GameContent content = WithAcademy with { Units = WithAcademy.Units.Values.Select(unit => unit.Id == elite.Id ? elite : unit).ToFrozenDictionary(unit => unit.Id) };
        (Campaign campaign, Site town) = InAnEmptyTown("base:capital", content: content);
        town.Followers = 5;
        campaign.GiveGold(0, 1000);
        BuildingDef academy = content.Buildings["test:academy"];
        IReadOnlyList<BuildingDef> way = content.NeededFor(academy, []);
        foreach (BuildingDef step in way)
        {
            Assert.DoesNotContain(elite.Id, campaign.RecruitableTroops(town).Select(unit => unit.Id));
            CampaignTests.Raise(campaign, town, step.Id);
        }

        Assert.Equal(academy, way[^1]);
        campaign.State.Armies.RemoveAll(army => army.Owner == 0);
        campaign.State.Players[0].Lord = null;
        Assert.True(campaign.Execute(new RecruitSquad(town.Id, elite.Id)).IsDone);
        Squad squad = Assert.Single(campaign.State.Armies.Where(army => army.Owner == 0).SelectMany(army => army.Squads));
        Assert.Equal(elite.Id, squad.Unit);
    }

    /// <summary>
    /// Nothing stands in a town that has grown out of a village, and nobody joins there. The computer begins with the guild of its own
    /// branch, and never pays for a hall that this one does not need, unless its army needs workshops.
    /// </summary>
    [Fact]
    public void The_computer_builds_a_guild_in_a_town_that_was_a_village()
    {
        GameContent content = Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { WorkshopsAfter = int.MaxValue } } };
        int halls = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            (Campaign campaign, Site town) = InAnEmptyTown("base:village", seed, content);
            (town.Followers, town.KeepsEveryone) = (100, true);
            campaign.GiveGold(0, 1000);
            Assert.True(campaign.Execute(new GrowSettlement(town.Id)).IsDone);
            while (campaign.PlaceOf(town).Kind != PlaceKind.Town)
            {
                CampaignTests.PlayRound(campaign);
            }

            Assert.Empty(campaign.RecruitableTroops(town));
            while (campaign.State.Turn < 45 && campaign.RecruitableTroops(town).All(unit => unit.District is not null))
            {
                // A hundred followers without work cost gold every turn, and the computer only buys what it can also pay for later.
                campaign.GiveGold(0, 1000);
                if (campaign.State.ActivePlayer == 0)
                {
                    CampaignAi.PlayTurn(campaign);
                }
                else
                {
                    campaign.Execute(new EndTurn());
                }
            }

            Assert.True(campaign.RecruitableTroops(town).Any(unit => unit.District is null), $"seed {seed}: nobody but heroes can join, with {string.Join(", ", town.Buildings)}");
            int paid = town.Buildings.Count(building => building is Hall or Lodge);
            Assert.InRange(paid, 0, 1);
            halls += paid;
        }

        Assert.True(halls > 0, "it never built a hall");
    }

    /// <summary>The first player has one place where nothing stands, and the rival has only an army that is too strong to attack.</summary>
    private static (Campaign Campaign, Site Town) InAnEmptyTown(string place, ulong seed = 1, GameContent? content = null)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28) with { Sites = [new MapSite("home", place, "Home", 8, 16, 0, [])] };
        Campaign campaign = map.StartCampaign(content ?? Content, seed, humanStart: 0);
        Site town = campaign.State.Sites[0];
        town.Owner = 0;
        town.Buildings.Clear();
        campaign.State.Armies.Where(army => army.Owner == 1).SelectMany(army => army.Squads).ToList().ForEach(squad => squad.Level = 60);
        return (campaign, town);
    }
}
