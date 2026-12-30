using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>How long buildings take, and what happens to them meanwhile. The rules are in docs/design/settlements.md, "Building takes time".</summary>
public sealed class ConstructionTests : IDisposable
{
    private const string House = "base:counting-house";
    private const string Brewery = "base:brewery";
    private const string Tower = "base:mages-tower";
    private const string Library = "base:library";
    private const string Quarters = "base:guardhouse";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-construction-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The owner of the game has decided this: 1 or 2 turns for small things, 3 to 5 for the first of a district, longer for large steps, and longest for the last. A guild whose hall is made larger twice ends with its third rank.</summary>
    [Fact]
    public void The_more_important_a_building_is_the_longer_it_takes()
    {
        BuildingDef[] buildings = [.. Content.Buildings.Values];
        BuildingDef[] first = [.. buildings.Where(building => building.After is null && building.Training == 0)];
        Assert.All(first, building => Assert.InRange(building.Turns, 3, 5));
        Assert.Equal(5, Content.Buildings["base:town-temple"].Turns);
        Assert.Equal(Content.Districts.Keys.Order(), first.Select(building => building.District).Distinct().Order());

        // Whatever extends one of them and costs twice as much takes longer than any of them, and the last tiers longer still.
        BuildingDef[] large = [.. buildings.Where(building => building.After is { } before && Content.Buildings[before].Price * 2 <= building.Price)];
        BuildingDef[] last = [.. buildings.Where(building => building.Tier >= 4 || (building.Tier == 3 && building.Rebuilds))];
        Assert.All(large, building => Assert.True(building.Turns > first.Max(other => other.Turns), building.Id));
        Assert.All(last, building => Assert.True(building.Turns > buildings.Except(last).Max(other => other.Turns), building.Id));
        Assert.All(buildings.Where(building => building.Tier == BuildingDef.HighestTier), building => Assert.Equal(buildings.Max(other => other.Turns), building.Turns));

        // The step to a town is the largest thing of all. Something small is there for whoever does not want to wait.
        Assert.All(Content.Places.Values.Where(place => place.IsSettled).Select(place => place.Grows).OfType<GrowthDef>(), growth => Assert.True(growth.Turns > buildings.Max(building => building.Turns)));
        Assert.Contains(buildings, building => building.Turns == 1);
        Assert.All(buildings.Where(building => building.Turns < 3), building => Assert.NotNull(building.After ?? (building.Training > 0 ? building.Id : null)));
    }

    [Fact]
    public void Any_number_of_buildings_can_be_under_way_at_once()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        Player player = campaign.State.Players[0];
        BuildingDef[] offers = [.. campaign.OffersAt(capital)];
        Assert.True(offers.Length > 5);
        foreach (BuildingDef building in offers)
        {
            CommandResult result = campaign.Execute(new ConstructBuilding(capital.Id, building.Id));
            Assert.Equal([new BuildingBegan(0, capital.Id, building.Id, 1 + building.Turns)], result.Events);
        }

        Assert.Equal(10_000 - offers.Sum(building => building.Price), player.Gold);
        Assert.Equal(offers, campaign.UnderWayAt(capital));
        Assert.Equal(offers.Select(building => building.Turns), capital.UnderWay.Select(campaign.TurnsLeft));

        // Nothing is begun twice, and what extends something else waits until that stands.
        Assert.Empty(campaign.OffersAt(capital));
        Assert.Equal("refusal.stands-already", campaign.Execute(new ConstructBuilding(capital.Id, House)).Refusal);
        Assert.Equal("refusal.needs-building", campaign.Execute(new ConstructBuilding(capital.Id, Library)).Refusal);

        // Each of them stands after its own number of turns, the first of a turn first.
        List<(int Turn, string Building)> finished = [];
        while (capital.UnderWay.Count > 0)
        {
            finished.AddRange(CampaignTests.PlayRound(campaign).OfType<BuildingFinished>().Select(built => (campaign.State.Turn, built.Building)));
        }

        Assert.Equal(offers.OrderBy(building => building.Turns).Select(building => (1 + building.Turns, building.Id)), finished);
        Assert.Contains(Content.Buildings[Library], campaign.OffersAt(capital));
    }

    /// <summary>Until it stands it brings nothing: no gold, no work, no troops, no room, no mana and no spells. The turn in which it stands pays as the last one said.</summary>
    [Fact]
    public void What_a_building_does_begins_when_it_stands()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        Squad mage = Squad.Fresh(Content, campaign.State.TakeId(), "base:mage", level: 1);
        mage.HomeTown = capital.Id;
        Army army = campaign.State.Armies[0];
        army.Squads.Add(mage);
        capital.Guards.Clear();
        (int room, int mana, int spells) = (campaign.RoomAt(capital), campaign.FullMana(0, mage), campaign.SpellsOf(0, mage).Count);
        int perTurn = campaign.NetIncomeOf(0);
        foreach (string building in (string[])[House, Tower, Quarters])
        {
            Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, building)).IsDone);
        }

        Assert.Equal((room, mana, spells, perTurn), (campaign.RoomAt(capital), campaign.FullMana(0, mage), campaign.SpellsOf(0, mage).Count, campaign.NetIncomeOf(0)));
        Assert.DoesNotContain(campaign.RecruitableTroops(capital), unit => unit.Id == "base:mage");
        Assert.Empty(campaign.WorkAt(capital));

        // The counting house and the guardhouse take as long as each other, and the tower a turn more.
        int turns = Content.Buildings[House].Turns;
        Assert.Equal((turns, turns + 1), (Content.Buildings[Quarters].Turns, Content.Buildings[Tower].Turns));
        for (int turn = 1; turn <= turns; turn++)
        {
            Assert.Empty(campaign.WorkAt(capital));
            Assert.Equal(room, campaign.RoomAt(capital));
            Pay();
        }

        Assert.Equal(room + Content.Buildings[Quarters].Room, campaign.RoomAt(capital));
        Assert.Equal(Content.Buildings[House].District, Assert.Single(campaign.WorkAt(capital)).District);
        Assert.Equal((mana, false), (mage.Mana, capital.Buildings.Contains(Tower)));
        Pay();

        // Whoever comes from the town has the mana of the tower as soon as it stands.
        Assert.Equal(mana + Content.Buildings[Tower].Mana, mage.Mana);
        Assert.Contains(campaign.RecruitableTroops(capital), unit => unit.Id == "base:mage");

        void Pay()
        {
            int gold = campaign.State.Players[0].Gold + campaign.NetIncomeOf(0);
            CampaignTests.PlayRound(campaign);
            Assert.Equal(gold, campaign.State.Players[0].Gold);
        }
    }

    /// <summary>Nobody walks to a village where there is no work yet, only because there will be some.</summary>
    [Fact]
    public void Followers_go_to_work_only_where_the_building_stands()
    {
        // Nobody new comes, because it would take a very famous player.
        (Campaign campaign, Site capital, Site village) = WithVillage(Content with { Rules = Content.Rules with { Followers = Content.Rules.Followers with { Fame = 1_000_000 } } });
        (capital.Followers, village.Followers, village.KeepsEveryone) = (10, 0, true);
        capital.Guards.AddRange(Enumerable.Range(0, campaign.FreeRoomAt(capital)).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:archer", level: 1)));
        Assert.True(campaign.Execute(new ConstructBuilding(village.Id, House)).IsDone);
        for (int turn = 1; turn < Content.Buildings[House].Turns; turn++)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Equal(0, village.Followers + campaign.ArrivingAt(village));
        }

        CampaignTests.PlayRound(campaign);
        Assert.Equal((0, House), (campaign.ArrivingAt(village), Assert.Single(village.Buildings)));
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Assert.True(campaign.ArrivingAt(village) > 0);
    }

    [Fact]
    public void Whoever_calls_a_building_off_gets_all_of_the_gold_back_only_in_the_same_turn()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        Player player = campaign.State.Players[0];
        int price = Content.Buildings[House].Price;
        Assert.True(campaign.Execute(new KeepFollowers("village", false)).IsDone);
        ulong before = campaign.State.Hash();
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, House)).IsDone);
        Assert.Equal([new BuildingCalledOff(0, capital.Id, House, price)], campaign.Execute(new CallOffBuilding(capital.Id, House)).Events);
        Assert.Equal(before, campaign.State.Hash());

        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, House)).IsDone);
        CampaignTests.PlayRound(campaign);
        int gold = player.Gold;
        int part = FixedMath.ApplyBasisPoints(price, Content.Rules.Refund);
        Assert.InRange(part, 1, price - 1);
        Assert.Equal(part, campaign.RefundFor(capital.UnderWay[0]));
        Assert.True(campaign.Execute(new CallOffBuilding(capital.Id, House)).IsDone);
        Assert.Equal((gold + part, 0), (player.Gold, capital.UnderWay.Count));

        // It begins from the beginning again, and only its owner decides anything about it.
        Assert.Equal("refusal.not-under-way", campaign.Execute(new CallOffBuilding(capital.Id, House)).Refusal);
        Assert.Equal("refusal.not-under-way", campaign.Execute(new CallOffBuilding(capital.Id, "base:barracks")).Refusal);
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, House)).IsDone);
        Assert.Equal(Content.Buildings[House].Turns, campaign.TurnsLeft(capital.UnderWay[0]));
        capital.Owner = 1;
        Assert.Equal("refusal.not-your-place", campaign.Execute(new CallOffBuilding(capital.Id, House)).Refusal);
    }

    /// <summary>It goes on as if nothing had happened. But whoever did not pay for it gets nothing back.</summary>
    [Fact]
    public void Whoever_takes_a_town_gets_what_is_being_built_there()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        capital.Guards.Clear();
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, House)).IsDone);
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, Tower)).IsDone);
        campaign.State.Armies[0].Position = new GridPoint(30, 30);
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Army rivals = campaign.State.Armies[1];
        rivals.Position = campaign.Map.Grid.Offset(capital.Position, new GridPoint(1, 0));
        capital.Guards.Clear();
        capital.Home.Clear();
        Assert.Contains(new SiteTaken(capital.Id, 0, 1), campaign.Execute(new MoveArmy(rivals.Id, capital.Position)).Events);
        Assert.Equal([House, Tower], capital.UnderWay.Select(work => work.Building));
        Assert.All(capital.UnderWay, work => Assert.Equal(0, campaign.RefundFor(work)));

        for (int turn = 1; turn < Content.Buildings[House].Turns; turn++)
        {
            Assert.DoesNotContain(CampaignTests.PlayRound(campaign), happened => happened is BuildingFinished);
        }

        // The round of the third turn begins with the first player, who has nothing there any more.
        CampaignTests.PlayRound(campaign);
        Assert.Equal((0, 2), (campaign.State.ActivePlayer, capital.UnderWay.Count));
        Assert.Contains(new BuildingFinished(1, capital.Id, House), campaign.Execute(new EndTurn()).Events);
        Assert.Contains(House, capital.Buildings);
    }

    /// <summary>It stands on the turn on which it would have stood anyway. But whoever lost the town in between gets no gold back any more.</summary>
    [Fact]
    public void Whoever_takes_their_town_back_goes_on_building_there()
    {
        (Campaign campaign, Site capital, Site village) = WithVillage();
        (village.Followers, village.KeepsEveryone) = (100, true);
        campaign.State.Armies[0].Position = new GridPoint(30, 30);
        Assert.True(campaign.Execute(new ConstructBuilding(village.Id, House)).IsDone);
        Assert.True(campaign.Execute(new GrowSettlement(village.Id)).IsDone);
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Take(campaign.State.Armies[1]);
        Assert.Equal(1, village.Owner);
        while (campaign.State.ActivePlayer != 0)
        {
            Assert.True(campaign.Execute(new EndTurn()).IsDone);
        }

        campaign.State.Armies[1].Position = new GridPoint(24, 24);
        Take(campaign.State.Armies[0]);
        Assert.Equal((0, 2, 2), (village.Owner, campaign.State.Turn, village.UnderWay.Count));
        Assert.All(village.UnderWay, work => Assert.Equal(0, campaign.RefundFor(work)));
        int left = campaign.TurnsLeft(village.UnderWay[0]);
        Assert.Equal(Content.Buildings[House].Turns - 1, left);
        for (int turn = 1; turn < left; turn++)
        {
            Assert.DoesNotContain(CampaignTests.PlayRound(campaign), happened => happened is BuildingFinished);
        }

        Assert.Contains(new BuildingFinished(0, village.Id, House), CampaignTests.PlayRound(campaign));

        // Calling the rest off brings nothing, and beginning it again costs all of the gold and all of the turns.
        int gold = campaign.State.Players[0].Gold;
        Assert.True(campaign.Execute(new CallOffBuilding(village.Id, null)).IsDone);
        Assert.Equal(gold, campaign.State.Players[0].Gold);
        (village.Followers, GrowthDef growth) = (100, campaign.GrowthOf(village)!);
        Assert.Equal([new BuildingBegan(0, village.Id, null, campaign.State.Turn + growth.Turns)], campaign.Execute(new GrowSettlement(village.Id)).Events);
        Assert.Equal(gold - growth.Price, campaign.State.Players[0].Gold);
        Assert.NotNull(capital);

        void Take(Army army)
        {
            army.Position = campaign.Map.Grid.Offset(village.Position, new GridPoint(1, 0));
            village.Guards.Clear();
            Assert.True(campaign.Execute(new MoveArmy(army.Id, village.Position)).IsDone);
        }
    }

    /// <summary>What is there for the whole realm counts once, so whoever builds it in one town hears of it in the others.</summary>
    [Fact]
    public void Every_town_knows_what_is_under_way_in_another()
    {
        (Campaign campaign, Site capital, Site other) = WithVillage();
        other.Place = "base:town";
        (BuildingDef tower, BuildingDef library) = (Content.Buildings[Tower], Content.Buildings[Library]);
        Assert.Empty(campaign.WhyNot(other, tower));
        Assert.Equal([tower], Assert.Single(campaign.WhyNot(other, library)).AnyOf);
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, Tower)).IsDone);
        Assert.Equal((true, false), (campaign.IsUnderWayElsewhere(other, tower), campaign.IsUnderWayElsewhere(capital, tower)));

        // The upgrade waits until it stands, not only until it has begun.
        Assert.Equal([tower], Assert.Single(campaign.WhyNot(capital, library)).AnyOf);
        while (!capital.Buildings.Contains(Tower))
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal((false, true), (campaign.IsUnderWayElsewhere(other, tower), campaign.StandsElsewhere(other, tower)));
        Assert.Empty(campaign.WhyNot(capital, library));
    }

    /// <summary>Whoever takes a town back later in the very turn in which something would have stood waits one more turn for it.</summary>
    [Fact]
    public void Nothing_stands_before_a_turn_of_its_owner_begins()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        capital.UnderWay.Add(new Construction(House, 0, 1, 0));
        Assert.Equal(1, campaign.TurnsLeft(capital.UnderWay[0]));
        Assert.Contains(new BuildingFinished(0, capital.Id, House), CampaignTests.PlayRound(campaign));
    }

    [Fact]
    public void A_village_stays_what_it_is_until_the_town_stands()
    {
        (Campaign campaign, Site capital, Site village) = WithVillage();
        (village.Followers, village.KeepsEveryone) = (100, true);
        village.Buildings.Add(House);
        GrowthDef growth = campaign.GrowthOf(village)!;
        Assert.Equal([new BuildingBegan(0, village.Id, null, 1 + growth.Turns)], campaign.Execute(new GrowSettlement(village.Id)).Events);
        Assert.Equal(10_000 - growth.Price, campaign.State.Players[0].Gold);
        Assert.Equal("refusal.cannot-grow", campaign.Execute(new GrowSettlement(village.Id)).Refusal);

        // Meanwhile it goes on as a village, and can also build what a village can.
        Assert.True(campaign.Execute(new ConstructBuilding(village.Id, Brewery)).IsDone);
        Assert.Equal("refusal.no-room-to-build", campaign.Execute(new ConstructBuilding(village.Id, "base:barracks")).Refusal);
        for (int turn = 1; turn < growth.Turns; turn++)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Equal((PlaceKind.Village, true), (campaign.PlaceOf(village).Kind, village.KeepsEveryone));
            Assert.Equal(10, campaign.WorkAt(village)[0].Workers);
        }

        Assert.Equal([House, Brewery], village.Buildings);
        Assert.Equal(1, campaign.TurnsLeft(CampaignView.GrowingAt(village)!));
        Assert.Contains(new SettlementGrew(0, village.Id, "base:village", growth.Into), CampaignTests.PlayRound(campaign));
        Assert.Equal((PlaceKind.Town, false, null), (campaign.PlaceOf(village).Kind, village.KeepsEveryone, CampaignView.GrowingAt(village)));

        // Its guilds are still to be built, and they begin with their halls.
        Assert.Empty(campaign.RecruitableTroops(village));
        Assert.Equal("refusal.needs-building", campaign.Execute(new ConstructBuilding(village.Id, "base:barracks")).Refusal);
        Assert.True(campaign.Execute(new ConstructBuilding(village.Id, GuildContent.Hall)).IsDone);
        Assert.NotNull(capital);
    }

    [Fact]
    public void Nobody_sees_what_others_are_building()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        campaign.State.Armies[1].Position = campaign.Map.Grid.Offset(capital.Position, new GridPoint(3, 0));
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, House)).IsDone);
        Assert.Single(campaign.ViewOf(0).State.Sites.Single(site => site.Id == capital.Id).UnderWay);
        PlayerView rival = campaign.ViewOf(1);
        Assert.True(rival.IsInSight(capital.Position));
        Assert.Empty(rival.State.Sites.Single(site => site.Id == capital.Id).UnderWay);
    }

    [Fact]
    public void A_save_keeps_what_is_under_way()
    {
        (Campaign campaign, Site capital, Site village) = WithVillage();
        village.Followers = 100;
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, House)).IsDone);
        Assert.True(campaign.Execute(new GrowSettlement(village.Id)).IsDone);
        string file = Save(campaign);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        for (int turn = 0; turn < 12; turn++)
        {
            CampaignTests.PlayRound(campaign);
            CampaignTests.PlayRound(loaded);
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        }

        Assert.Contains(House, loaded.State.Sites[0].Buildings);
        Assert.Equal(PlaceKind.Town, loaded.PlaceOf(loaded.State.Sites[1]).Kind);

        // Nothing can be built twice, take for ever, or stand before it has begun.
        foreach (Construction broken in (Construction[])[new(House, 1, 14, 0), new("test:nothing", 13, 14, 0), new(Brewery, 14, 15, 0), new(Brewery, 13, 99, 0), new(Brewery, 13, 13, 0), new(Brewery, 13, 14, -1), new(null, 13, 14, 0)])
        {
            Site site = loaded.State.Sites[0];
            site.UnderWay.Add(broken);
            file = Save(loaded);
            Assert.Contains("a town builds something", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
            site.UnderWay.Clear();
        }
    }

    /// <summary>In a save from before buildings took turns, everything stands that stood, and the place says if it had built in that turn.</summary>
    [Fact]
    public void A_save_from_before_buildings_took_turns_can_still_be_played()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        capital.Buildings.AddRange([House, Tower]);
        string file = Save(campaign);
        JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
        foreach (JsonNode? site in save["state"]!["sites"]!.AsArray())
        {
            Assert.True(site!.AsObject().Remove("underWay"));
            site["hasBuilt"] = true;
        }

        File.WriteAllText(file, save.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.True(loaded.Execute(new ConstructBuilding(capital.Id, Library)).IsDone);
        Assert.DoesNotContain("hasBuilt", File.ReadAllText(Save(loaded)), StringComparison.Ordinal);
    }

    /// <summary>It pays for several at once, but keeps enough gold for the food of everybody until they stand.</summary>
    [Fact]
    public void The_computer_has_several_buildings_under_way_and_stays_fed()
    {
        (Campaign campaign, Site capital, _) = WithVillage(WithOpponent(rules => rules with { Payback = 15 }));
        capital.Followers = 60;
        campaign.GiveGold(0, 400);
        CampaignAi.PlayTurn(campaign, building => building.Pays);
        Assert.InRange(capital.UnderWay.Count, 2, 4);
        Assert.Equal(capital.UnderWay.Count, capital.UnderWay.Select(work => Content.Buildings[work.Building!].District).Distinct().Count());
        Assert.Equal(0, campaign.HungerOf(0).Missing);
    }

    /// <summary>All four industries would each pay for ten workers, but ten can work only once.</summary>
    [Fact]
    public void The_computer_does_not_begin_what_nobody_will_work_in()
    {
        (Campaign campaign, Site capital, Site village) = WithVillage();
        (capital.Followers, village.Owner) = (10, Player.Nobody);
        campaign.GiveGold(0, 10_000);
        CampaignAi.PlayTurn(campaign, building => building is { Pays: true, Tier: 1 });
        Assert.InRange(capital.UnderWay.Count, 1, 2);
    }

    /// <summary>Those who would come from a village to work in the capital can also do so only once, however much is under way there already.</summary>
    [Fact]
    public void The_computer_counts_followers_from_elsewhere_only_once()
    {
        (Campaign campaign, Site capital, Site village) = WithVillage();
        (capital.Followers, village.Followers) = (0, 10 + Content.Rules.Followers.VillageKeeps);
        campaign.GiveGold(0, 10_000);
        capital.Guards.AddRange(Enumerable.Range(0, campaign.FreeRoomAt(capital)).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:archer", level: 1)));
        BuildingDef house = Content.Buildings[House];
        int before = campaign.NetIncomeOnceBuilt(0);
        Assert.Equal(before + (10 * house.IncomePerWorker), campaign.NetIncomeOnceBuilt(capital, house));
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, House)).IsDone);
        Assert.Equal(before + (10 * house.IncomePerWorker), campaign.NetIncomeOnceBuilt(0));
        CampaignAi.PlayTurn(campaign, building => building is { Pays: true, Tier: 1 });
        Assert.InRange(capital.UnderWay.Count + village.UnderWay.Count, 1, 2);
    }

    /// <summary>The largest buildings pay late. While its army is small, squads are the better use of the gold.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_computer_builds_what_pays_late_only_once_its_army_is_large(bool isLarge)
    {
        int squads = Content.Rules.Opponent.SquadsFirst - (isLarge ? 0 : 1);
        (Campaign campaign, Site capital, _) = WithVillage();
        capital.Followers = 60;
        campaign.GiveGold(0, 250);
        capital.Buildings.AddRange(["base:counting-house", "base:vaults"]);
        Army army = campaign.State.Armies.Single(army => army.Owner == 0);
        army.Squads.AddRange(Enumerable.Range(army.Squads.Count, squads - army.Squads.Count).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:archer", level: 1)));
        CampaignAi.PlayTurn(campaign, building => building.Id == "base:mint");
        Assert.Equal(isLarge, capital.UnderWay.Exists(work => work.Building == "base:mint"));
    }

    /// <summary>One squad can join in every turn. A small army needs the next one more than anything that brings no gold.</summary>
    [Theory]
    [InlineData(80, false)]
    [InlineData(1000, true)]
    public void The_computer_with_a_small_army_keeps_the_gold_for_its_next_squad(int gold, bool isBuilt)
    {
        (Campaign campaign, Site capital, _) = WithVillage(WithOpponent(rules => rules with { CreatureOdds = 0, BuildingOdds = FixedMath.Whole }));
        (capital.Followers, capital.Recruited) = (10, campaign.PlaceOf(capital).Recruits);
        campaign.GiveGold(0, gold);
        campaign.State.Sites[1].Owner = Player.Nobody;
        CampaignAi.PlayTurn(campaign, building => building.Id == "base:practice-yard");
        Assert.Equal(isBuilt, capital.UnderWay.Count > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_computer_makes_more_room_for_guards_only_where_all_of_it_is_taken(bool isFull)
    {
        (Campaign campaign, Site capital, _) = WithVillage(WithOpponent(rules => rules with { SquadsFirst = 0, BuildingOdds = FixedMath.Whole }));
        if (isFull)
        {
            capital.Guards.AddRange(Enumerable.Range(0, campaign.FreeRoomAt(capital)).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:archer", level: 1)));
        }

        CampaignAi.PlayTurn(campaign, building => building.Room > 0);
        Assert.Equal(isFull, capital.UnderWay.Exists(work => work.Building == Quarters));
    }

    /// <summary>A campaign remembers what buildings would earn. Whatever happens in it, that has to be what the same campaign says when it has just been loaded.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void What_buildings_would_earn_never_comes_from_the_past(int seed)
    {
        IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, [FactionWish.Any, FactionWish.Any], [], (ulong)seed);
        MapFile map = MapGenerator.Generate(Content, new MapSettings(MapSettings.SizeFor(2), factions), (ulong)seed);
        Campaign campaign = map.StartCampaign(Content, (ulong)seed, humanStart: 0);
        BuildingDef[] buildings = [.. Content.Buildings.Values.Where(building => building.Pays || building.Needs != default)];
        for (int order = 0; campaign.State.Turn <= 16; order++)
        {
            CampaignAi.Step(campaign);
            if (order % 25 > 0)
            {
                continue;
            }

            string file = Path.Combine(_folder, $"{order}.json");
            SaveFile.Write(file, map, campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.Equal(EarnedIn(loaded), EarnedIn(campaign));
        }

        int[] EarnedIn(Campaign campaign) =>
        [
            campaign.NetIncomeOnceBuilt(0),
            campaign.NetIncomeOnceBuilt(1),
            .. campaign.State.Sites.Where(site => site.Owner != Player.Nobody).SelectMany(site => buildings.Select(building => campaign.NetIncomeOnceBuilt(site, building))),
        ];
    }

    private static GameContent WithOpponent(Func<OpponentRules, OpponentRules> change) =>
        Content with { Rules = Content.Rules with { Opponent = change(Content.Rules.Opponent) } };

    private string Save(Campaign campaign)
    {
        string file = Path.Combine(_folder, $"{Guid.NewGuid():N}.json");
        SaveFile.Write(file, Map(), campaign.State);
        return file;
    }

    private static MapFile Map() => CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28) with
    {
        Sites = [new MapSite("capital", "base:capital", "Capital", 8, 16, 0, []), new MapSite("village", "base:village", "Village", 14, 16, 0, [])],
    };

    /// <summary>The first player has a capital and a village, and gold for everything.</summary>
    private static (Campaign Campaign, Site Capital, Site Village) WithVillage(GameContent? content = null)
    {
        Campaign campaign = Map().StartCampaign(content ?? Content, seed: 1, humanStart: 0);
        (Site capital, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (capital.Owner, village.Owner) = (0, 0);
        campaign.GiveGold(0, 10_000);
        return (campaign, capital, village);
    }
}
