using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Followers who guard the places of their side. The rules are in docs/design/settlements.md, "Garrisons".</summary>
public class GarrisonTests
{
    private const string Infantry = "base:light-infantry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>At the start of the first player, with the guards that it begins with.</summary>
    private static readonly MapSite Capital = new("capital", "base:capital", "Capital", 4, 4, 0, []);

    [Fact]
    public void The_guards_of_the_beginning_count_as_followers_on_guard()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        PlaceDef place = Content.Places[capital.Place];
        Assert.Equal((place.Garrison.Count, place.Room, place.Followers), (capital.Guards.Count, campaign.RoomAt(capital), capital.Followers));
        CampaignTests.PlayRound(campaign);
        Assert.Equal((place.Garrison.Count, place.Followers), (capital.Guards.Count, capital.Followers));
    }

    /// <summary>Room alone brings nobody, and nobody pays for those who come. They need a turn to stand guard.</summary>
    [Fact]
    public void Idle_followers_of_a_town_fill_its_room_one_squad_each_a_turn_later()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 24)));
        Site town = campaign.State.Sites[0];
        (town.Owner, town.Followers) = (0, 0);
        CampaignTests.PlayRound(campaign);
        Assert.Empty(town.Guards);
        Assert.Empty(campaign.State.Journeys);

        int room = campaign.RoomAt(town);
        town.Followers = room + 2;
        int gold = campaign.State.Players[0].Gold;
        campaign.Execute(new EndTurn());
        Assert.Empty(town.Guards);
        Assert.Equal((room, 2, gold), (campaign.GuardsComingTo(town).Count, town.Followers, campaign.State.Players[0].Gold));

        CampaignTests.PlayRound(campaign);
        Assert.Equal((room, 0, 2), (town.Guards.Count, campaign.GuardsComingTo(town).Count, town.Followers));
        CampaignTests.PlayRound(campaign);
        Assert.Equal((room, 2), (town.Guards.Count, town.Followers));
    }

    /// <summary>A fallen squad takes its follower along. Another one takes its place, if there is one with nothing to do.</summary>
    [Fact]
    public void Another_follower_replaces_a_squad_of_guards_that_has_fallen()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        capital.Followers = 1;
        capital.Guards.RemoveRange(0, 2);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((3, 0, Infantry), (capital.Guards.Count, capital.Followers, capital.Guards[^1].Unit));
        CampaignTests.PlayRound(campaign);
        Assert.Equal((3, 0), (capital.Guards.Count, capital.Followers));
    }

    /// <summary>The town falls with its guards. Those who stay and those who flee are all who were left, because fallen guards never come back.</summary>
    [Fact]
    public void Guards_who_fall_are_lost_for_good()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 16, 4), Village("village", 4, 16)));
        (Site town, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (town.Owner, village.Owner, town.Followers) = (0, 0, 20);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(campaign.RoomAt(town), town.Guards.Count);

        campaign.Execute(new EndTurn());
        int followers = town.Followers;
        Army conqueror = campaign.State.Armies[1];
        conqueror.Squads.AddRange(Enumerable.Range(0, 8).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:cave-troll", level: 5)));
        conqueror.Position = new GridPoint(17, 4);
        Assert.True(campaign.Execute(new MoveArmy(conqueror.Id, town.Position)).IsDone);
        Assert.Contains(new SiteTaken(town.Id, 0, 1), campaign.Execute(new FightAutomatically()).Events);
        Assert.Empty(town.Guards);
        int fled = campaign.State.Journeys.Where(journey => journey.From == town.Id && journey.Guard is null).Sum(journey => journey.Followers);
        Assert.Equal(followers, town.Followers + fled);
    }

    /// <summary>The village lies twelve tiles of open ground from the town. Without a town it gets no guards at all.</summary>
    [Fact]
    public void A_place_without_a_guild_gets_its_guards_from_a_town_with_followers_to_spare()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Village("village", 4, 16), Town("town", 4, 28)));
        (Site village, Site town) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        village.Owner = 0;
        for (int round = 0; round < 3; round++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Empty(village.Guards);
        Assert.Empty(campaign.GuardsFrom(village));
        Assert.DoesNotContain(campaign.State.Journeys, journey => journey.Guard is not null);

        // The town fills its own room first, and has one follower left.
        (town.Owner, town.Followers) = (0, campaign.RoomAt(town) + 1);
        campaign.Execute(new EndTurn());
        Journey guard = Assert.Single(campaign.State.Journeys, journey => journey.To == village.Id);
        Assert.Equal((town.Id, 1, campaign.State.Turn + TurnsFor(12), 0), (guard.From, guard.Followers, guard.Arrives, town.Followers));
        Assert.Equal(Infantry, guard.Guard);
        CampaignTests.PlayRound(campaign);
        Assert.Equal([Infantry], village.Guards.Select(squad => squad.Unit));
    }

    /// <summary>The bare town has no guild, and the village lies closer. The town comes first.</summary>
    [Fact]
    public void The_defence_of_towns_comes_before_that_of_other_places()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 16), Village("village", 4, 20), Town("bare", 4, 36)));
        (Site town, Site village, Site bare) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        campaign.State.Sites.ForEach(site => site.Owner = 0);
        bare.Buildings.Clear();
        (town.Followers, bare.Followers) = (campaign.RoomAt(town) + 1, 5);
        Assert.Empty(campaign.GuardsFrom(bare));
        campaign.Execute(new EndTurn());
        Journey sent = Assert.Single(campaign.State.Journeys, journey => journey.To != town.Id);
        Assert.Equal((town.Id, bare.Id, 5), (sent.From, sent.To, bare.Followers));
        Assert.Empty(campaign.GuardsComingTo(village));
    }

    /// <summary>Whoever fights hand to hand and whoever shoots take turns, the best of each that the guilds of the town train.</summary>
    [Fact]
    public void Guards_take_turns_to_fight_hand_to_hand_and_to_shoot()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 24)));
        Site town = campaign.State.Sites[0];
        town.Owner = 0;
        town.Buildings.AddRange(["base:stables", "base:destriers", "base:archers-armoury", "base:summoning-circle"]);
        Assert.DoesNotContain(campaign.GuardsFrom(town), unit => unit.Race is null);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(["base:heavy-cavalry", "base:armoured-archer", "base:heavy-cavalry"], town.Guards.Select(squad => squad.Unit));
    }

    /// <summary>Recruits of the district of light infantry start higher with a drill ground, and archers do not. Guards are no different.</summary>
    [Fact]
    public void Guards_have_the_level_that_their_guilds_give_to_recruits_and_rise_with_it()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 24), Village("village", 4, 32)));
        (Site town, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (town.Owner, village.Owner, town.Followers) = (0, 0, 10);
        town.Buildings.Add("base:drill-ground");
        UnitDef infantry = Content.Units[Infantry];
        int level = campaign.LevelOfRecruits(town, infantry);
        Assert.True(level > 1);
        CampaignTests.PlayRound(campaign);
        Assert.Equal([level, 1, level], town.Guards.Select(squad => squad.Level));
        Assert.Equal([level, 1], village.Guards.Select(squad => squad.Level));

        town.Buildings.Add("base:weapon-masters");
        int higher = campaign.LevelOfRecruits(town, infantry);
        Assert.True(higher > level);
        CampaignTests.PlayRound(campaign);
        Assert.Equal([higher, 1, higher], town.Guards.Select(squad => squad.Level));
        Assert.Equal([higher, 1], village.Guards.Select(squad => squad.Level));
    }

    [Fact]
    public void Guards_need_less_than_they_would_in_an_army()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        Goods full = Goods.Sum(capital.Guards.Select(squad => Content.Units[squad.Unit].Needs));
        Goods needs = campaign.NeedsOf(0);
        capital.Guards.Clear();
        Assert.Equal(full.Each(amount => FixedMath.ApplyBasisPoints(amount, Content.Rules.Garrisons.Needs)), needs - campaign.NeedsOf(0));
        Assert.NotEqual(default(Goods), full);
        Assert.InRange(Content.Rules.Garrisons.Needs, 1, FixedMath.Whole - 1);
    }

    /// <summary>Armies can defend a place as well. They are recruited as always, and need less while they stay at a place of their own.</summary>
    [Fact]
    public void Armies_need_less_while_they_stay_at_a_place_of_their_own()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 24)));
        Site town = campaign.State.Sites[0];
        town.Owner = 0;
        Army army = campaign.State.Armies[0];
        army.Squads.AddRange(Enumerable.Range(0, 3).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        Goods full = Goods.Sum(army.Squads.Select(squad => Content.Units[squad.Unit].Needs));
        Goods away = campaign.NeedsOf(0);
        Assert.Equal(Supply.InLands, campaign.SupplyOf(army));

        // What they save is rounded down, against the player.
        army.Position = town.Position;
        Goods saved = full.Each(amount => amount * (FixedMath.Whole - Content.Rules.Garrisons.ArmyNeeds) / FixedMath.Whole);
        Assert.Equal(Supply.AtPlace, campaign.SupplyOf(army));
        Assert.Equal(away - saved, campaign.NeedsOf(0));
        Assert.NotEqual(default(Goods), saved);
        Assert.InRange(Content.Rules.Garrisons.ArmyNeeds, 1, FixedMath.Whole - 1);
    }

    /// <summary>Whoever plans a march wants to know before it what it costs.</summary>
    [Fact]
    public void Everyone_can_ask_what_their_armies_need_at_home_and_away()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 24)));
        Site town = campaign.State.Sites[0];
        town.Owner = 0;
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 3).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        foreach (bool areAway in (bool[])[false, true])
        {
            (Goods needs, int net) = (campaign.NeedsWithArmies(0, areAway), campaign.NetIncomeWithArmies(0, areAway));
            GridPoint before = campaign.State.Armies[0].Position;
            campaign.State.Armies[0].Position = areAway ? new GridPoint(4, 4) : town.Position;
            Assert.Equal((needs, net), (campaign.NeedsOf(0), campaign.NetIncomeOf(0)));
            Assert.Equal(needs, campaign.NeedsWithArmies(0, areAway));
            campaign.State.Armies[0].Position = before;
        }

        Assert.True(campaign.NetIncomeWithArmies(0, areAway: true) < campaign.NetIncomeWithArmies(0, areAway: false));
    }

    /// <summary>Only where an army stands counts: the tile beside a place, a lair or a place of others are not places of its own.</summary>
    [Fact]
    public void Armies_need_the_full_amount_anywhere_else()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 24), new MapSite("lair", "base:bandit-camp", "Lair", 16, 24, 0, [])));
        (Site town, Site lair) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (town.Owner, lair.Owner) = (0, 0);
        Army army = campaign.State.Armies[0];
        Goods away = campaign.NeedsOf(0);
        foreach (GridPoint tile in (GridPoint[])[new(4, 23), lair.Position])
        {
            army.Position = tile;
            Assert.Equal(Supply.InLands, campaign.SupplyOf(army));
            Assert.Equal(away, campaign.NeedsOf(0));
        }

        town.Owner = 1;
        away = campaign.NeedsOf(0);
        army.Position = town.Position;
        Assert.Equal(Supply.InLands, campaign.SupplyOf(army));
        Assert.Equal(away, campaign.NeedsOf(0));
    }

    /// <summary>The lord saves first, and a place of their own saves its share of the rest.</summary>
    [Fact]
    public void A_lord_and_a_place_of_their_own_both_save()
    {
        string[] troops = ["base:heavy-cavalry", "base:heavy-infantry", "base:archer"];
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain"), .. troops.Select(unit => new SquadSpec(unit))], [new SquadSpec("base:warlord")], distance: 28);
        Campaign campaign = CampaignTests.Start(map with { Sites = [Town("town", 4, 16)] });
        campaign.State.Sites[0].Owner = 0;
        Army army = campaign.State.Armies[0];
        Assert.Same(army, campaign.ArmyOfLord(0));
        Goods relieved = Goods.Sum(troops.Select(unit => Content.Units[unit].Needs)).Each(amount => amount - FixedMath.ApplyBasisPoints(amount, Content.Rules.Lord.Relief));
        Goods away = campaign.NeedsOf(0);

        army.Position = campaign.State.Sites[0].Position;
        Goods saved = relieved.Each(amount => amount * (FixedMath.Whole - Content.Rules.Garrisons.ArmyNeeds) / FixedMath.Whole);
        Assert.Equal(away - saved, campaign.NeedsOf(0));
        Assert.NotEqual(default(Goods), saved);
    }

    [Fact]
    public void Guards_on_their_way_are_saved()
    {
        MapFile map = CampaignTests.Map(Town("town", 4, 24), Village("village", 4, 40));
        Campaign campaign = CampaignTests.Start(map);
        campaign.State.Sites.ForEach(site => site.Owner = 0);
        campaign.State.Sites[0].Followers = 10;
        campaign.Execute(new EndTurn());
        Assert.Contains(campaign.State.Journeys, journey => journey.Guard is not null && journey.To == "village");

        string file = Path.Combine(Path.GetTempPath(), $"covenant-{Guid.NewGuid():N}.json");
        try
        {
            SaveFile.Write(file, map, campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.Equal(campaign.State.Journeys.Select(journey => journey.Guard), loaded.State.Journeys.Select(journey => journey.Guard));
            for (int round = 0; round < 3; round++)
            {
                Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
                CampaignTests.PlayRound(campaign);
                CampaignTests.PlayRound(loaded);
            }

            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            Assert.NotEmpty(loaded.State.Sites[1].Guards);

            campaign.State.Journeys.Add(new Journey { Owner = 0, Followers = 2, From = "town", To = "village", Arrives = 9, Guard = Infantry });
            SaveFile.Write(file, map, campaign.State);
            Assert.Contains("more or fewer followers than one", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>How long followers take for so many tiles of open ground.</summary>
    private static int TurnsFor(int tiles) => Math.Max(1, ((tiles * Torus.StraightStep) + Content.Rules.Followers.March - 1) / Content.Rules.Followers.March);

    private static MapSite Village(string id, int x, int y) => new(id, "base:village", id, x, y, 0, []);

    private static MapSite Town(string id, int x, int y) => new(id, "base:town", id, x, y, 0, []);
}
