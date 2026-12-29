using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What champions steal and damage at places of others. The rules are in docs/design/world.md.</summary>
public sealed class DeedTests : IDisposable
{
    private const string Thief = "base:rogue";
    private const string Steal = "base:steal";
    private const string Sabotage = "base:sabotage";
    private const string Village = "village";
    private const string Town = "town";
    private const string Lair = "lair";

    private static readonly GameContent Content = TestContent.WithoutSkills;
    private static readonly DeedRules Rules = Content.Rules.Deeds!;

    /// <summary>It always works, or never.</summary>
    private static readonly GameContent Lucky = With(rules => rules with { Odds = [10_000] });
    private static readonly GameContent Unlucky = With(rules => rules with { Odds = [0] });

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Every step that makes it harder or easier, and both ends.</summary>
    [Theory]
    [InlineData("base:village", null, 1, null, 9000)]
    [InlineData("base:temple", null, 1, null, 9000)]
    [InlineData("base:capital", null, 1, null, 7500, DeedHurdle.Town)]
    [InlineData("base:town", null, 1, null, 7500, DeedHurdle.Town)]
    [InlineData("base:village", "base:ranger", 1, null, 7500, DeedHurdle.StealthyGuards)]
    [InlineData("base:village", "base:heavy-infantry", 1, null, 9000)]
    [InlineData("base:village", null, 1, "base:goblin", 7500, DeedHurdle.Company)]
    [InlineData("base:village", null, 1, "base:ranger", 9000)]
    [InlineData("base:town", "base:rogue", 1, "base:goblin", 2500, DeedHurdle.Town, DeedHurdle.StealthyGuards, DeedHurdle.Company)]
    [InlineData("base:town", "base:rogue", 2, "base:goblin", 2500, DeedHurdle.Town, DeedHurdle.StealthyGuards, DeedHurdle.Company)]
    [InlineData("base:town", "base:rogue", 3, "base:goblin", 5000, DeedHurdle.Town, DeedHurdle.StealthyGuards, DeedHurdle.Company)]
    [InlineData("base:town", "base:rogue", 5, "base:goblin", 7500, DeedHurdle.Town, DeedHurdle.StealthyGuards, DeedHurdle.Company)]
    [InlineData("base:town", null, 9, null, 9000, DeedHurdle.Town)]
    [InlineData("base:village", null, 9, null, 9000)]
    public void The_odds_fall_with_everything_that_stands_in_the_way(string place, string? guard, int level, string? company, int odds, params DeedHurdle[] hurdles)
    {
        Campaign campaign = Start(Content, new MapSite(Town, place, "Easton", 6, 4, 0, guard is null ? [] : [new SquadSpec(guard)]));
        Army army = campaign.State.Armies[0];
        army.Squads[0].Level = level;
        if (company is not null)
        {
            army.Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), company, 1));
        }

        Assert.All(campaign.ViewOf(0).DeedsAt(SiteOf(campaign, Town), 0), offer =>
        {
            Assert.Equal(odds, offer.Odds);
            Assert.Equal(hurdles, offer.Hurdles);
            Assert.Null(offer.Refusal);
        });
        Assert.Equal([Sabotage, Steal], campaign.DeedsAt(SiteOf(campaign, Town), 0).Select(offer => offer.Ability.Id).Order(StringComparer.Ordinal));
    }

    /// <summary>It counts how dangerous the lair is, and not how many live there.</summary>
    [Theory]
    [InlineData("base:bandit-camp", 9000)]
    [InlineData("base:old-barrow", 9000)]
    [InlineData("base:raider-fort", 7500, DeedHurdle.StrongLair)]
    [InlineData("base:sunken-crypt", 7500, DeedHurdle.StrongLair)]
    public void Dangerous_lairs_are_harder(string place, int odds, params DeedHurdle[] hurdles)
    {
        Campaign campaign = Start(Content, new MapSite(Lair, place, "Lair", 6, 4, 90, [new SquadSpec("base:bandit")]));
        DeedOffer offer = Assert.Single(campaign.ViewOf(0).DeedsAt(SiteOf(campaign, Lair), 0));
        Assert.Equal((Steal, odds, null, null), (offer.Ability.Id, offer.Odds, offer.Gold, offer.Refusal));
        Assert.Equal(hurdles, offer.Hurdles);

        // Nobody can tell from outside how much is there, not even from the numbers of a view.
        Assert.Equal((0, 30), (campaign.ViewOf(0).StealableAt(campaign.ViewOf(0).SiteAt(SiteOf(campaign, Lair).Position)!), campaign.StealableAt(SiteOf(campaign, Lair))));
    }

    [Fact]
    public void Nobody_does_a_deed_who_cannot()
    {
        Campaign campaign = Start(Lucky, [.. Realm, new MapSite(Lair, "base:bandit-camp", "Lair", 5, 5, 90, [new SquadSpec("base:bandit")]),
            new MapSite("hamlet", "base:fields", "Fields", 3, 3, 0, []), new MapSite("own", "base:village", "Home", 3, 5, 0, [])]);
        SiteOf(campaign, "hamlet").Owner = 1;
        SiteOf(campaign, "own").Owner = 0;
        Army army = campaign.State.Armies[0];
        Squad thief = army.Squads[0];
        Army rival = campaign.State.Armies[1];
        army.Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:goblin", 1));
        Refuses("refusal.not-your-army", new DoDeed(rival.Id, rival.Squads[0].Id, Steal, Village));
        Refuses("refusal.not-your-army", new DoDeed(999, thief.Id, Steal, Village));
        Refuses("refusal.no-deed", new DoDeed(army.Id, army.Squads[1].Id, Steal, Village));
        Refuses("refusal.no-deed", new DoDeed(army.Id, rival.Squads[0].Id, Steal, Village));
        Refuses("refusal.no-deed", new DoDeed(army.Id, thief.Id, "base:hide", Village));
        Refuses("refusal.no-deed", new DoDeed(army.Id, thief.Id, "base:unheard-of", Village));
        Refuses("refusal.unknown-place", new DoDeed(army.Id, thief.Id, Steal, "nowhere"));
        Refuses("refusal.unknown-place", new DoDeed(army.Id, thief.Id, Steal, "far"));
        Refuses("refusal.no-deed-here", new DoDeed(army.Id, thief.Id, Steal, "own"));
        Refuses("refusal.no-deed-here", new DoDeed(army.Id, thief.Id, Steal, "hamlet"));
        Refuses("refusal.no-deed-here", new DoDeed(army.Id, thief.Id, Sabotage, Lair));
        Refuses("refusal.too-far-for-deed", new DoDeed(army.Id, thief.Id, Steal, Town));

        campaign.State.Players[1].WatchUntil = 2;
        Refuses("refusal.on-watch", new DoDeed(army.Id, thief.Id, Steal, Village));
        campaign.State.Players[1].WatchUntil = 1;
        SiteOf(campaign, Lair).IsRobbed = true;
        Refuses("refusal.nothing-to-take", new DoDeed(army.Id, thief.Id, Steal, Lair));

        thief.Movement = Rules.Movement - 1;
        Refuses("refusal.too-tired", new DoDeed(army.Id, thief.Id, Steal, Village));
        thief.Movement = Rules.Movement;
        int full = thief.FigureHealth[0];
        thief.FigureHealth[0] = full / 2;
        Refuses("refusal.too-hurt", new DoDeed(army.Id, thief.Id, Steal, Village));
        thief.FigureHealth[0] = (full / 2) + 1;
        Assert.True(campaign.Execute(new DoDeed(army.Id, thief.Id, Steal, Village)).IsDone);

        void Refuses(string refusal, DoDeed order)
        {
            ulong before = campaign.State.Hash();
            CommandResult result = campaign.Execute(order);
            Assert.Equal((refusal, before), (result.Refusal, campaign.State.Hash()));
        }
    }

    /// <summary>The thief gets what the place makes in two turns, and the owner loses no more than they have.</summary>
    [Theory]
    [InlineData("base:village", 1000, 50, 950)]
    [InlineData("base:temple", 1000, 40, 960)]
    [InlineData("base:town", 1000, 60, 940)]
    [InlineData("base:capital", 1000, 130, 870)]
    [InlineData("base:capital", 100, 130, 0)]
    [InlineData("base:capital", 0, 130, 0)]
    public void Stealing_moves_gold_from_one_realm_to_the_other(string place, int theirs, int gold, int left)
    {
        Campaign campaign = Start(Lucky, new MapSite(Village, place, "Easton", 6, 5, 0, []));
        (Player us, Player them) = (campaign.State.Players[0], campaign.State.Players[1]);
        campaign.GiveGold(0, 10);
        campaign.GiveGold(1, theirs);
        Squad thief = campaign.State.Armies[0].Squads[0];
        int health = thief.FigureHealth[0];
        Assert.Equal(gold, Assert.Single(campaign.ViewOf(0).DeedsAt(SiteOf(campaign, Village), 0), offer => offer.Ability.Id == Steal).Gold);
        DeedDone done = Do(campaign, Steal, Village);
        Assert.Equal(new DeedDone(0, thief.Id, Thief, Steal, Village, 1, IsCaught: false, gold, theirs - left, Turns: 0), done);
        Assert.Equal((10 + gold, left), (us.Gold, them.Gold));

        // Nobody learns anything by it, and nobody walks on.
        Assert.Equal((0, health, 0), (thief.Movement, thief.FigureHealth[0], thief.Experience));
    }

    /// <summary>A rogue who has become a pure one takes half as much more, from rivals and out of a lair, and never more than is there.</summary>
    [Theory]
    [InlineData("base:village", 0, 75)]
    [InlineData("base:capital", 0, 195)]
    [InlineData("base:sunken-crypt", 91, 46)]
    [InlineData("base:sunken-crypt", 180, 90)]
    [InlineData("base:sunken-crypt", 2000, 90)]
    [InlineData("base:sunken-crypt", 1, 1)]
    public void A_pure_rogue_steals_more(string place, int loot, int gold)
    {
        Campaign campaign = Start(Lucky, new MapSite(Village, place, "Easton", 6, 5, loot, loot == 0 ? [] : [new SquadSpec("base:bandit")]));
        campaign.GiveGold(1, 1000);
        (campaign.State.Armies[0].Squads[0].Path, campaign.State.Armies[0].Squads[0].PathStep) = ("base:rogue", 1);
        int before = campaign.State.Players[0].Gold;
        DeedOffer offer = Assert.Single(campaign.DeedsAt(SiteOf(campaign, Village), 0), offer => offer.Ability.Id == Steal);
        Assert.Equal(loot == 0 ? gold : null, offer.Gold);
        Assert.Equal(gold, Do(campaign, Steal, Village).Gold);
        Assert.Equal(before + gold, campaign.State.Players[0].Gold);
    }

    /// <summary>What a pure rogue damages stays damaged for a turn longer. Somebody else who comes in the meantime does not make it shorter.</summary>
    [Fact]
    public void A_pure_rogue_damages_a_place_for_longer()
    {
        Campaign campaign = Start(Lucky, Realm);
        (Site village, Squad thief) = (SiteOf(campaign, Village), campaign.State.Armies[0].Squads[0]);
        village.UnderWay.Add(new Construction(campaign.OffersAt(village)[0].Id, 1, 6, 100));
        (thief.Path, thief.PathStep) = ("base:rogue", 1);
        Assert.Equal(Rules.SabotagedTurns + 1, Do(campaign, Sabotage, Village).Turns);
        Assert.Equal((Rules.SabotagedTurns + 1, 7 + Rules.SabotagedTurns), (village.Rests, village.UnderWay[0].Stands));
        (thief.Path, thief.PathStep, thief.Movement, campaign.State.Players[1].WatchUntil) = (null, 0, Content.Units[Thief].March, 0);
        Assert.Equal(Rules.SabotagedTurns + 1, Do(campaign, Sabotage, Village).Turns);
        Assert.Equal((Rules.SabotagedTurns + 1, 7 + Rules.SabotagedTurns), (village.Rests, village.UnderWay[0].Stands));
    }

    /// <summary>However rich a lair is, nobody can live from emptying one after the other.</summary>
    [Theory]
    [InlineData(91, 30)]
    [InlineData(180, 60)]
    [InlineData(190, 60)]
    [InlineData(2000, 60)]
    public void Nobody_carries_more_than_so_much_out_of_a_lair(int loot, int gold)
    {
        Campaign campaign = Start(Lucky, new MapSite(Lair, "base:sunken-crypt", "Lair", 6, 5, loot, [new SquadSpec("base:bandit")]));
        int before = campaign.State.Players[0].Gold;
        Assert.Equal((gold, gold), (campaign.StealableAt(SiteOf(campaign, Lair)), Do(campaign, Steal, Lair).Gold));
        Assert.Equal((loot - gold, before + gold), (SiteOf(campaign, Lair).Loot, campaign.State.Players[0].Gold));
    }

    [Fact]
    public void A_lair_can_be_robbed_once_until_others_live_there()
    {
        Campaign campaign = Start(Lucky, new MapSite(Lair, "base:bandit-camp", "Lair", 6, 5, 91, [new SquadSpec("base:bandit")]));
        Site lair = SiteOf(campaign, Lair);
        campaign.GiveGold(0, 0);
        DeedDone done = Do(campaign, Steal, Lair);
        Assert.Equal((30, 30, Player.Nobody), (done.Gold, done.Lost, done.Victim));
        Assert.Equal((61, 30, true), (lair.Loot, campaign.State.Players[0].Gold, lair.IsRobbed));
        Assert.True(campaign.ViewOf(0).SiteAt(lair.Position)!.IsRobbed);
        for (int turn = 0; turn < Rules.Watch + 1; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal("refusal.nothing-to-take", campaign.DeedsAt(lair, 0).Single().Refusal);

        // Somebody clears it, and others move in.
        lair.Guards.Clear();
        Army army = campaign.State.Armies[0];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, lair.Position, [.. army.Squads.Select(squad => squad.Id)])).IsDone);
        Assert.False(lair.IsRobbed);
        Assert.Empty(campaign.DeedsAt(lair, 0));
        lair.EmptyUntil = campaign.State.Turn;
        army.Position = campaign.Map.Grid.Offset(lair.Position, new GridPoint(-1, 0));
        CampaignTests.PlayRound(campaign);
        Assert.Equal(Player.Nobody, lair.Owner);
        Assert.Null(campaign.DeedsAt(lair, 0).Single().Refusal);
    }

    /// <summary>They lose half of their health, which leaves them a little even if they were just healthy enough to try, and nothing happens to the place.</summary>
    [Theory]
    [InlineData(Steal, false)]
    [InlineData(Sabotage, false)]
    [InlineData(Steal, true)]
    public void Whoever_is_caught_pays_with_their_health(string deed, bool isHurt)
    {
        Campaign campaign = Start(Unlucky, Realm);
        Squad thief = campaign.State.Armies[0].Squads[0];
        int full = thief.FigureHealth[0];
        thief.FigureHealth[0] = isHurt ? (full / 2) + 1 : full;
        (int ours, int theirs) = (campaign.State.Players[0].Gold, campaign.State.Players[1].Gold);
        Assert.Equal(new DeedDone(0, thief.Id, Thief, deed, Village, 1, IsCaught: true, 0, 0, 0), Do(campaign, deed, Village));
        Assert.Equal((isHurt ? 1 : full - (full / 2), 0), (thief.FigureHealth[0], thief.Movement));
        Assert.Empty(campaign.State.Players[0].Fallen);
        Assert.Equal((ours, theirs, 0), (campaign.State.Players[0].Gold, campaign.State.Players[1].Gold, SiteOf(campaign, Village).Rests));
        Assert.True(campaign.IsOnWatch(SiteOf(campaign, Town)));
    }

    /// <summary>After one deed nobody can do another one anywhere in that realm, for exactly so many turns, whether it worked or not.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_whole_realm_is_on_watch_after_a_deed(bool works)
    {
        Campaign campaign = Start(works ? Lucky : Unlucky, Realm);
        Do(campaign, Steal, Village);
        int since = campaign.State.Turn;
        while (campaign.State.Turn < since + Rules.Watch)
        {
            Assert.All(["Village", "Town"], place => Assert.True(campaign.ViewOf(0).IsOnWatch(campaign.ViewOf(0).State.Sites.Single(site => site.Name == place))));
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal(since + Rules.Watch, campaign.WatchedUntil(SiteOf(campaign, Town)));
        Assert.All([Village, Town], place => Assert.False(campaign.IsOnWatch(SiteOf(campaign, place))));
    }

    /// <summary>Two payments of everything but food, two turns without recruits and buildings, and what the player reads about the next turn is right all the time.</summary>
    [Fact]
    public void A_damaged_place_makes_nothing_but_food_for_two_turns()
    {
        Campaign campaign = Start(Lucky, Realm);
        Site village = SiteOf(campaign, Village);
        PlaceDef place = Content.Places[village.Place];
        Player owner = campaign.State.Players[1];
        campaign.GiveGold(1, 1000);
        Goods made = campaign.YieldsOf(village);
        Do(campaign, Sabotage, Village);
        Assert.Equal((0, new Goods(Food: made.Food), 2), (campaign.IncomeOf(village), campaign.YieldsOf(village), campaign.DamagedFor(village)));
        Assert.Equal((2, 0), (campaign.ViewOf(0).SiteAt(village.Position)!.Rests, owner.Gold - 1000));
        for (int turn = 0; turn < 4; turn++)
        {
            int before = owner.Gold;
            int promised = campaign.NetIncomeOf(1);
            Assert.True(campaign.Execute(new EndTurn()).IsDone);
            Assert.Equal(1, campaign.State.ActivePlayer);

            // The first turn of the game pays nobody, so the damage waits for the first payment.
            bool isDamaged = campaign.State.Turn is 2 or 3;
            Assert.Equal(before + (campaign.State.Turn == 1 ? 0 : promised), owner.Gold);
            Assert.Equal((isDamaged ? 0 : place.Recruits, isDamaged), (campaign.RecruitsLeftAt(village), village.IsResting));
            Assert.Equal(campaign.State.Turn switch { 1 or 2 => 2, 3 => 1, _ => 0 }, campaign.DamagedFor(village));
            Assert.Equal(campaign.State.Turn <= 2 ? 0 : place.Income, campaign.IncomeOf(village));
            if (isDamaged)
            {
                village.Followers = 500;
                Assert.Equal("refusal.damaged", campaign.Execute(new RecruitSquad(Village, "base:light-infantry")).Refusal);
                Assert.Equal("refusal.damaged", campaign.Execute(new ConstructBuilding(Village, "base:mages-tower")).Refusal);
                Assert.Equal("refusal.damaged", campaign.Execute(new GrowSettlement(Village)).Refusal);
                Assert.Equal(0, campaign.FreeToGoFrom(village) * village.Rests);
            }

            Assert.True(campaign.Execute(new EndTurn()).IsDone);
            Assert.Equal(Player.Nobody, campaign.State.ActivePlayer);
            Assert.True(campaign.Execute(new EndTurn()).IsDone);
        }
    }

    /// <summary>
    /// Whatever is under way stands as many turns later as nobody builds there, and everybody knows that at once. A goal can wait there,
    /// too, and what has begun can be called off.
    /// </summary>
    [Fact]
    public void Nothing_is_built_at_a_damaged_place_and_what_has_begun_stands_later()
    {
        Campaign campaign = Start(Lucky, Realm);
        Site village = SiteOf(campaign, Village);
        BuildingDef[] offers = [.. campaign.OffersAt(village).Take(2)];
        int turns = Rules.SabotagedTurns + 1;
        village.UnderWay.AddRange([new Construction(offers[0].Id, 1, 1 + turns, 100), new Construction(null, 1, 13, 200)]);
        SiteOf(campaign, Town).UnderWay.Add(new Construction("base:stables", 1, 1 + turns, 100));
        Do(campaign, Sabotage, Village);
        Assert.Equal([1 + turns + Rules.SabotagedTurns, 13 + Rules.SabotagedTurns], village.UnderWay.Select(work => work.Stands));
        Assert.Equal(1 + turns, SiteOf(campaign, Town).UnderWay[0].Stands);
        int damaged = 0;
        while (village.Buildings.Count == 0)
        {
            while (campaign.State.ActivePlayer != 1)
            {
                Assert.True(campaign.Execute(new EndTurn()).IsDone);
            }

            if (village.IsResting)
            {
                damaged++;
                Assert.Empty(campaign.OffersAt(village));
                Assert.Equal(LackKind.Damaged, Assert.Single(campaign.WhyNot(village, offers[1])).Kind);
                Assert.Equal("refusal.damaged", campaign.Execute(new ConstructBuilding(Village, offers[1].Id)).Refusal);
                Assert.True(campaign.Execute(new SetGoal(new BuildingGoal(Village, offers[1].Id))).IsDone);
            }

            Assert.Equal(campaign.State.Turn >= 1 + turns, SiteOf(campaign, Town).Buildings.Contains("base:stables"));
            Assert.Equal(campaign.State.Turn >= 1 + turns + Rules.SabotagedTurns, village.Buildings.Count > 0);
            Assert.True(campaign.Execute(new EndTurn()).IsDone);
        }

        Assert.Equal(Rules.SabotagedTurns, damaged);
    }

    /// <summary>They repair what is damaged, so nothing there has to wait any longer.</summary>
    [Fact]
    public void Whoever_takes_a_damaged_place_goes_on_building_at_once()
    {
        Campaign campaign = Start(Lucky, Realm);
        Site village = SiteOf(campaign, Village);
        village.Home.Clear();
        village.UnderWay.Add(new Construction(campaign.OffersAt(village)[0].Id, 1, 6, 100));
        Do(campaign, Sabotage, Village);
        Assert.Equal(6 + Rules.SabotagedTurns, village.UnderWay[0].Stands);
        campaign.State.Armies[0].Squads[0].Movement = 850;
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, village.Position, [campaign.State.Armies[0].Squads[0].Id])).IsDone);
        Assert.Equal((0, 6), (village.Owner, village.UnderWay[0].Stands));
    }

    /// <summary>A computer player asks what it can build, and an order that is refused would end its turn. So it goes on somewhere else.</summary>
    [Fact]
    public void The_computer_builds_where_nothing_is_damaged()
    {
        Campaign campaign = Start(Content, new MapSite(Village, "base:capital", "One", 6, 6, 0, []), new MapSite(Town, "base:capital", "Two", 12, 6, 0, []));
        campaign.GiveGold(1, 20_000);
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        (Site damaged, Site other) = (SiteOf(campaign, Village), SiteOf(campaign, Town));
        damaged.IsResting = true;
        while (campaign.State.ActivePlayer == 1)
        {
            CampaignCommand command = CampaignAi.Decide(campaign.ViewOf(1));
            Assert.Null(campaign.Execute(command).Refusal);
        }

        Assert.Empty(damaged.UnderWay);
        Assert.NotEmpty(other.UnderWay);
    }

    /// <summary>
    /// Whoever defends a home watches like a guard. It only matters whether one of them walks as quietly as the thief, and not how many
    /// there are. In the open set nobody does who defends a home, so a village is no harder than before there were any.
    /// </summary>
    [Fact]
    public void People_who_defend_their_home_watch_like_guards()
    {
        Campaign campaign = Start(Content, Realm);
        Site village = SiteOf(campaign, Village);
        village.HomeBack = null;
        campaign.CallUpHomes();
        Assert.True(village.Home.Count > 1);
        Assert.All(Content.Places.Values.SelectMany(place => place.Home ?? []), unit => Assert.False(Content.Units[unit].Stealthy));
        Assert.All(campaign.DeedsAt(village, 0), offer => Assert.Empty(offer.Hurdles));
        village.Home.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:ranger", 1));
        Assert.All(campaign.DeedsAt(village, 0), offer => Assert.Equal([DeedHurdle.StealthyGuards], offer.Hurdles));
    }

    [Fact]
    public void Whoever_takes_a_damaged_place_begins_anew()
    {
        Campaign campaign = Start(Lucky, Realm);
        Site village = SiteOf(campaign, Village);
        village.Home.Clear();
        Do(campaign, Sabotage, Village);
        campaign.State.Armies[0].Squads[0].Movement = 850;
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, village.Position, [campaign.State.Armies[0].Squads[0].Id])).IsDone);
        Assert.Equal((0, 0, 0), (village.Owner, village.Rests, campaign.DamagedFor(village)));
        Assert.Equal(Content.Places[village.Place].Income, campaign.IncomeOf(village));

        // Their realm is still on watch, and this place is no part of it any more.
        Assert.True(campaign.IsOnWatch(SiteOf(campaign, Town)) && !campaign.IsOnWatch(village));
    }

    /// <summary>The dice are those of the turn, the place and the champion, so a saved game changes nothing. In another turn they fall anew.</summary>
    [Fact]
    public void Loading_a_game_throws_no_other_dice()
    {
        GameContent content = With(rules => rules with { Odds = [5000], Watch = 0 });
        HashSet<bool> caught = [];
        for (int turn = 1; turn <= 12; turn++)
        {
            Campaign campaign = Start(content, Realm);
            campaign.State.Turn = turn;
            Campaign loaded = Load(campaign, content);
            bool isCaught = Do(campaign, Steal, Village).IsCaught;
            Assert.Equal(isCaught, Do(loaded, Steal, Village).IsCaught);
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            caught.Add(isCaught);
        }

        Assert.Equal(2, caught.Count);
    }

    [Fact]
    public void Deeds_are_in_a_saved_game_and_an_older_one_knows_none()
    {
        Campaign campaign = Start(Lucky, [.. Realm, new MapSite(Lair, "base:bandit-camp", "Lair", 5, 5, 90, [new SquadSpec("base:bandit")])]);
        ulong before = campaign.State.Hash();
        (Site village, Site lair) = (SiteOf(campaign, Village), SiteOf(campaign, Lair));
        campaign.State.Players[1].WatchUntil = 4;
        Assert.NotEqual(before, before = campaign.State.Hash());
        lair.WatchUntil = 3;
        Assert.NotEqual(before, before = campaign.State.Hash());
        lair.IsRobbed = true;
        Assert.NotEqual(before, before = campaign.State.Hash());
        village.Rests = 2;
        Assert.NotEqual(before, before = campaign.State.Hash());
        village.IsResting = true;
        Assert.NotEqual(before, campaign.State.Hash());
        Campaign loaded = Load(campaign, Content);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Site same = SiteOf(loaded, Village);
        Assert.Equal((4, 3, true, 2, true), (loaded.State.Players[1].WatchUntil, SiteOf(loaded, Lair).WatchUntil, SiteOf(loaded, Lair).IsRobbed, same.Rests, same.IsResting));

        // As if it had been saved before there were any.
        string file = Path.Combine(_folder, "game.save.json");
        string[] unknown = ["watchUntil", "isRobbed", "rests", "isResting"];
        File.WriteAllText(file, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), $"\"({string.Join('|', unknown)})\":\\s*[a-z0-9]+,\\s*", string.Empty));
        Assert.All(unknown, name => Assert.DoesNotContain($"\"{name}\"", File.ReadAllText(file), StringComparison.Ordinal));
        loaded = SaveFile.Load(file, Content).Campaign;
        Assert.All(loaded.State.Sites, site => Assert.Equal((0, false, 0, false), (site.WatchUntil, site.IsRobbed, site.Rests, site.IsResting)));

        // What is under way at a damaged place may take longer than anything else.
        village.Rests = 2;
        village.UnderWay.Add(new Construction(campaign.OffersAt(SiteOf(campaign, Town))[0].Id, 1, campaign.State.Turn + BuildingDef.MostTurns + 2, 100));
        Assert.Equal(campaign.State.Hash(), Load(campaign, Content).State.Hash());
        village.Rests = 1;
        Assert.Throws<ContentException>(() => Load(campaign, Content));
        village.UnderWay.Clear();

        village.Rests = 21;
        ContentException error = Assert.Throws<ContentException>(() => Load(campaign, Content));
        Assert.Contains("somebody is on watch, or a place is damaged, for an impossible time.", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A rival sees that a place is damaged and that everybody is on watch, but not what else goes on there.</summary>
    [Fact]
    public void Others_see_what_a_deed_has_left()
    {
        Campaign campaign = Start(Lucky, Realm);
        SiteOf(campaign, Village).IsResting = true;
        Do(campaign, Sabotage, Village);
        PlayerView view = campaign.ViewOf(0);
        Site seen = view.SiteAt(SiteOf(campaign, Village).Position)!;
        Assert.Equal((2, false, 2), (seen.Rests, seen.IsResting, view.DamagedFor(seen)));
        Assert.Equal(1 + Rules.Watch, view.State.Players[1].WatchUntil);
        Assert.NotEqual(campaign.State.Seed, view.State.Seed);
    }

    /// <summary>A whole realm is on watch, but nobody has to read that at a place where they could not do a deed anyway.</summary>
    [Theory]
    [InlineData("base:village", 1, true)]
    [InlineData("base:temple", 1, true)]
    [InlineData("base:capital", 1, true)]
    [InlineData("base:village", 0, false)]
    [InlineData("base:village", Player.Nobody, false)]
    [InlineData("base:fields", 1, false)]
    [InlineData("base:bandit-camp", Player.Nobody, true)]
    [InlineData("base:bandit-camp", 1, false)]
    public void There_are_deeds_only_where_somebody_else_has_something_to_lose(string place, int owner, bool isForDeeds)
    {
        Campaign campaign = Start(Content, new MapSite("place", place, "Place", 6, 4, 0, [new SquadSpec("base:bandit")]));
        Site site = SiteOf(campaign, "place");
        site.Owner = owner;
        bool isEmptyLair = owner != Player.Nobody && Content.Places[place].Kind == PlaceKind.Lair;
        site.EmptyUntil = isEmptyLair ? 9 : null;
        Assert.Equal(isForDeeds, campaign.IsForDeeds(site, 0));
        Assert.Equal(isForDeeds, campaign.DeedsAt(site, 0).Count > 0);
    }

    [Fact]
    public void Without_rules_nobody_does_any_deed()
    {
        GameContent content = Content with { Rules = Content.Rules with { Deeds = null } };
        Campaign campaign = Start(content, Realm);
        Assert.Empty(campaign.DeedsAt(SiteOf(campaign, Village), 0));
        Army army = campaign.State.Armies[0];
        Assert.Equal("refusal.no-deed", campaign.Execute(new DoDeed(army.Id, army.Squads[0].Id, Steal, Village)).Refusal);
    }

    /// <summary>A realm of the second player around the thief: a village in reach, a town that is not, and one that nobody knows.</summary>
    private static MapSite[] Realm =>
    [
        new MapSite(Village, "base:village", "Village", 6, 6, 0, []),
        new MapSite(Town, "base:capital", "Town", 7, 4, 0, []),
        new MapSite("far", "base:village", "Far", 26, 26, 0, []),
    ];

    private static GameContent With(Func<DeedRules, DeedRules> change) => Content with { Rules = Content.Rules with { Deeds = change(Rules) } };

    /// <summary>A lone thief of the first player. All places but the lairs belong to the second one.</summary>
    private static Campaign Start(GameContent content, params MapSite[] sites)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec(Thief)], [new SquadSpec("base:warlord")], distance: 24) with { Sites = sites };
        Campaign campaign = map.StartCampaign(content, seed: 1, humanStart: 0);
        foreach (Site site in campaign.State.Sites.Where(site => content.Places[site.Place].Kind != PlaceKind.Lair))
        {
            site.Owner = 1;
        }

        campaign.GiveGold(0, 1000);
        campaign.GiveGold(1, 1000);
        campaign.Begin();
        return campaign;
    }

    private static Site SiteOf(Campaign campaign, string id) => campaign.State.Sites.Single(site => site.Id == id);

    private static DeedDone Do(Campaign campaign, string ability, string site)
    {
        Army army = campaign.State.Armies[0];
        CommandResult result = campaign.Execute(new DoDeed(army.Id, army.Squads[0].Id, ability, site));
        Assert.Null(result.Refusal);
        return Assert.Single(result.Events.OfType<DeedDone>());
    }

    private Campaign Load(Campaign campaign, GameContent content)
    {
        string file = Path.Combine(_folder, "game.save.json");
        SaveFile.Write(file, CampaignTests.Map(), campaign.State);
        return SaveFile.Load(file, content).Campaign;
    }
}
