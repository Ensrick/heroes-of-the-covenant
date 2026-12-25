using System.Collections.Frozen;
using System.Text.Json.Nodes;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// People who defend the place where they live. The rules are in docs/design/settlements.md, "Home defence". Most of it is tested with
/// numbers of its own, so that nobody has to look here who changes how many there are.
/// </summary>
public class HomeDefenceTests
{
    private const string Infantry = "base:light-infantry";
    private const string Archer = "base:archer";
    private const string Heavy = "base:heavy-infantry";
    private const int Turns = 2;
    private const int NewOwner = 5;
    private const int LevelTurns = 4;

    private static readonly string[] VillageHome = [Infantry, Archer, Infantry];
    private static readonly string[] TownHome = [Infantry, Archer, Infantry, Heavy, Archer];

    private static readonly GameContent Base = TestContent.WithoutSkills;

    private static readonly GameContent Content = Base with
    {
        Places = Base.Places.Values.Select(place => place.Kind switch
        {
            PlaceKind.Village => place with { Home = VillageHome },
            PlaceKind.Town => place with { Home = TownHome },
            _ => place,
        }).ToFrozenDictionary(place => place.Id),
        Rules = Base.Rules with
        {
            // Here somebody counts who is missing, so nobody is only injured.
            Injuries = new InjuryRules { Champions = new(0, 0, 0), Squads = new(0, 0, 0) },
            Garrisons = Base.Rules.Garrisons with { HomeTurns = Turns, HomeNewOwner = NewOwner, HomeLevelTurns = LevelTurns },
        },
    };

    /// <summary>At the start of the first player, who owns it from the beginning.</summary>
    private static readonly MapSite Capital = new("capital", "base:capital", "Capital", 4, 4, 0, []);

    [Fact]
    public void People_of_villages_and_towns_defend_their_homes_from_the_first_turn_on()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Town("town", 4, 24), Village("village", 16, 4), Site("hamlet", "base:fields", 24, 4), Site("lair", "base:bandit-camp", 32, 4, "base:bandit")));
        Assert.Equal(TownHome, UnitsOf(campaign, "capital"));
        Assert.Equal(TownHome, UnitsOf(campaign, "town").Select(TypeOf));
        Assert.All(campaign.State.Sites.Skip(2), site => Assert.Empty(site.Home));

        // In a village of nobody live no people who would follow only themselves. For an owner they stand up.
        Assert.Empty(campaign.HomeOf(Find(campaign, "village")));
        Assert.Equal(VillageHome, campaign.HomeOf(Find(campaign, "village"), 0).Select(TypeOf));
    }

    /// <summary>Whoever defends their home is nobody's follower. Nothing that belongs to followers may know of them.</summary>
    [Fact]
    public void Home_defence_takes_no_follower_no_room_and_no_goods()
    {
        MapFile map = CampaignTests.Map(Capital);
        Campaign campaign = Start(map);
        Campaign without = map.StartCampaign(TestContent.WithoutHomes with { Skills = Base.Skills }, 1, humanStart: 0);
        for (int turn = 0; turn < 4; turn++)
        {
            (Site defended, Site bare) = (campaign.State.Sites[0], without.State.Sites[0]);
            Assert.Equal(TownHome.Length, defended.Home.Count);
            Assert.Empty(bare.Home);
            Assert.Equal((bare.Followers, bare.Guards.Count), (defended.Followers, defended.Guards.Count));
            Assert.Equal(without.FreeRoomAt(bare), campaign.FreeRoomAt(defended));
            Assert.Equal((without.NeedsOf(0), without.NetIncomeOf(0)), (campaign.NeedsOf(0), campaign.NetIncomeOf(0)));
            Assert.Equal(without.State.Players[0].Gold, campaign.State.Players[0].Gold);
            CampaignTests.PlayRound(campaign);
            CampaignTests.PlayRound(without);
        }
    }

    [Fact]
    public void Nobody_can_take_home_defence_into_an_army()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        CommandResult result = campaign.Execute(new EnlistGuard(capital.Id, capital.Home[0].Id));
        Assert.Equal("refusal.not-a-guard", result.Refusal);
        Assert.Equal(TownHome.Length, capital.Home.Count);
    }

    /// <summary>Everybody who asks how strong a place is gets the same answer, or somebody would run into a battle that they cannot win.</summary>
    [Fact]
    public void A_place_with_home_defence_alone_has_to_be_fought_for()
    {
        Campaign campaign = Start(CampaignTests.Map(Town("town", 4, 12)));
        Site town = Find(campaign, "town");
        Army army = campaign.State.Armies[0];
        Assert.Empty(town.Guards);
        Assert.Equal(town.Home, campaign.DefendersAt(town.Position));
        Assert.True(campaign.IsHostile(0, town.Position));
        Assert.Equal(campaign.StrengthOf(town.Home), campaign.StrengthOf(town.Defenders()));
        Assert.Equal(town.Home.Select(squad => squad.Id), campaign.ViewOf(0).EncounterAt(town.Position, army.Squads, 0).Defenders.Select(squad => squad.SquadId));

        // The way leads around it for everybody who wants to go somewhere else.
        TravelPlan? around = campaign.PlanTravel(army, new GridPoint(4, 20));
        Assert.DoesNotContain(around!.Path.Steps, step => step.Point == town.Position);

        Assert.True(campaign.Execute(new MoveArmy(army.Id, town.Position)).IsDone);
        Assert.Equal(town.Position, campaign.State.Pending?.Target);
        Assert.Equal(Player.Nobody, town.Owner);
    }

    /// <summary>The order is that of the content, so whoever defends a place first is also there again first.</summary>
    [Fact]
    public void The_fallen_come_back_one_by_one()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        int[] left = FallAt(campaign, capital, standing: 2);
        int turn = campaign.State.Turn;
        List<(int Turn, int Count)> back = [];
        for (int round = 0; round < 8; round++)
        {
            int before = capital.Home.Count;
            Assert.Equal(before < TownHome.Length, campaign.HomeIsBackOn(capital) is not null);
            if (campaign.HomeIsBackOn(capital) is { } next)
            {
                Assert.InRange(next, campaign.State.Turn + 1, campaign.State.Turn + Turns);
            }

            CampaignTests.PlayRound(campaign);
            if (capital.Home.Count > before)
            {
                back.Add((campaign.State.Turn - turn, capital.Home.Count));
            }
        }

        Assert.Equal([(Turns, 3), (Turns * 2, 4), (Turns * 3, 5)], back);
        Assert.Equal(left, capital.Home.Take(2).Select(squad => squad.Id));
        Assert.Equal(TownHome.Order(StringComparer.Ordinal), capital.Home.Select(squad => TypeOf(squad.Unit)).Order(StringComparer.Ordinal));

        // Whoever falls much later has to wait as long as the first.
        turn = campaign.State.Turn;
        FallAt(campaign, capital, standing: 4);
        Assert.Equal(turn + Turns, campaign.HomeIsBackOn(capital));
    }

    /// <summary>One more loss does not bring those who are on their way any sooner or later.</summary>
    [Fact]
    public void Whoever_is_on_their_way_already_still_comes_first()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        FallAt(campaign, capital, standing: 4);
        int next = campaign.HomeIsBackOn(capital)!.Value;
        CampaignTests.PlayRound(campaign);
        FallAt(campaign, capital, standing: 1);
        Assert.Equal(next, campaign.HomeIsBackOn(capital));
    }

    /// <summary>On the same day everywhere, whoever holds the place and whenever somebody came back.</summary>
    [Fact]
    public void Home_defence_gains_a_level_every_now_and_then()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Town("town", 4, 24)));
        (Site capital, Site town) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        FallAt(campaign, capital, standing: 3);
        for (int round = 0; round < LevelTurns * 2; round++)
        {
            int level = 1 + ((campaign.State.Turn - 1) / LevelTurns);
            Assert.All(town.Home, squad => Assert.Equal(level, squad.Level));
            Assert.All(capital.Home, squad => Assert.Equal(level, squad.Level));
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal(3, capital.Home[0].Level);
    }

    /// <summary>The guilds of a town make its home defence better, as they do with its guards.</summary>
    [Fact]
    public void Home_defence_has_the_level_that_the_guilds_give()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        capital.Buildings.Add("base:drill-ground");
        Assert.True(campaign.LevelOfRecruits(capital, Content.Units[Infantry]) > 1);
        CampaignTests.PlayRound(campaign);
        Assert.All(capital.Home, squad => Assert.Equal(campaign.LevelOfRecruits(capital, Content.Units[squad.Unit]), squad.Level));
    }

    /// <summary>Whoever takes a place has to hold it alone for a while, and those who want it back have to come soon.</summary>
    [Fact]
    public void After_a_conquest_nobody_defends_the_new_owner_for_some_turns()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Town("town", 16, 4)));
        Site town = campaign.State.Sites[1];
        Take(campaign, town, 0);
        Assert.Empty(town.Home);
        Assert.Equal(campaign.State.Turn + NewOwner, campaign.HomeIsBackOn(town));
        for (int round = 1; round < NewOwner; round++)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Empty(town.Home);
        }

        CampaignTests.PlayRound(campaign);
        Squad first = Assert.Single(town.Home);
        Assert.Equal((0, TownHome[0]), (town.HomeFor, TypeOf(first.Unit)));

        // They have defended this player before, so they are back sooner when somebody else held the place in between.
        Take(campaign, town, 1);
        Assert.Equal(campaign.State.Turn + NewOwner, campaign.HomeIsBackOn(town));
        Take(campaign, town, 0);
        Assert.Equal(campaign.State.Turn + Turns, campaign.HomeIsBackOn(town));
    }

    [Fact]
    public void A_town_of_nobody_replaces_its_fallen_and_creatures_do_not()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Town("town", 4, 24), Site("village", "base:village", 16, 4, "base:goblin", "base:goblin", "base:outlaw-archer")));
        (Site town, Site village) = (campaign.State.Sites[1], campaign.State.Sites[2]);
        FallAt(campaign, town, standing: 1);
        village.Guards.RemoveAt(2);
        for (int round = 0; round < 12; round++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal(TownHome.Length, town.Home.Count);
        Assert.Empty(village.Home);
        Assert.Equal(["base:goblin", "base:goblin"], village.Guards.Select(squad => squad.Unit));
    }

    /// <summary>Creatures who hold a town keep its people down.</summary>
    [Fact]
    public void Nobody_defends_a_town_that_creatures_hold()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Site("town", "base:town", 4, 24, "base:goblin")));
        Site town = campaign.State.Sites[1];
        for (int round = 0; round < 4; round++)
        {
            Assert.Empty(town.Home);
            CampaignTests.PlayRound(campaign);
        }
    }

    /// <summary>Maps from before there was any home defence name guards for a town. They are its people as well, so they do not come on top.</summary>
    [Fact]
    public void Guards_that_a_map_names_count_as_home_defence_of_a_town_of_nobody()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Site("town", "base:town", 4, 24, Infantry, Archer)));
        Site town = campaign.State.Sites[1];
        Assert.Equal(TownHome.Length, town.Defenders().Count);
        Assert.Equal(TownHome.Order(StringComparer.Ordinal), town.Defenders().Select(squad => TypeOf(squad.Unit)).Order(StringComparer.Ordinal));
        CampaignTests.PlayRound(campaign);
        Assert.Equal(TownHome.Length, town.Defenders().Count);
    }

    [Fact]
    public void A_village_that_becomes_a_town_has_more_defenders_one_by_one()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Village("village", 4, 24)));
        Site village = campaign.State.Sites[1];
        Take(campaign, village, 0);
        for (int round = 0; round < NewOwner + (Turns * VillageHome.Length); round++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal(VillageHome.Length, village.Home.Count);
        GrowthDef grows = Content.Places[village.Place].Grows!;
        (village.Followers, campaign.State.Players[0].Gold) = (grows.Followers, grows.Price);
        Assert.Null(campaign.Execute(new GrowSettlement(village.Id)).Refusal);
        List<int> counts = [];
        for (int round = 0; round < grows.Turns + (Turns * TownHome.Length) + Turns; round++)
        {
            CampaignTests.PlayRound(campaign);
            counts.Add(village.Home.Count);
            Assert.True(campaign.PlaceOf(village).Kind == PlaceKind.Town || village.Home.Count == VillageHome.Length, "as long as it is a village, it has as many as one");
        }

        Assert.Equal(TownHome.Length, counts[^1]);
        Assert.All(counts.Zip(counts.Skip(1)), next => Assert.InRange(next.Second - next.First, 0, 1));
    }

    /// <summary>Guards eat what their ruler has. Whoever lives in a place has something to eat there.</summary>
    [Fact]
    public void Home_defence_heals_when_its_ruler_goes_hungry()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        campaign.State.Players[0].Gold = 0;
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 40).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        Assert.True(campaign.HungerOf(0).Missing > 0);
        Squad[] wounded = [capital.Guards[0], capital.Home[0]];
        Assert.All(wounded, squad => squad.FigureHealth.RemoveRange(1, squad.FigureHealth.Count - 1));
        campaign.Execute(new EndTurn());
        CampaignTests.PlayOthers(campaign);
        Assert.Single(capital.Guards[0].FigureHealth);
        Assert.True(capital.Home[0].FigureHealth.Count > 1);
    }

    /// <summary>A rival sees who stands there, and not how many are missing or when they come.</summary>
    [Fact]
    public void Others_see_who_defends_a_place_and_not_who_is_missing()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Town("town", 8, 4)));
        Site town = campaign.State.Sites[1];
        FallAt(campaign, town, standing: 3);
        campaign.State.Armies[0].Position = new GridPoint(7, 4);
        CampaignTests.PlayRound(campaign);
        Site seen = campaign.ViewOf(0).State.Sites.Single(site => site.Id == town.Id);
        Assert.Equal(town.Home.Select(squad => squad.Id), seen.Home.Select(squad => squad.Id));
        Assert.Equal((null, null), (seen.HomeBack, seen.HomeFor));
        Assert.NotNull(town.HomeBack);
    }

    /// <summary>
    /// What somebody saw long ago stays on their map as it was. Whoever knows the rules can tell when more of those who defend it stand
    /// there again, and when all of them have gained a level.
    /// </summary>
    [Fact]
    public void Whoever_has_not_looked_for_a_while_can_tell_that_a_place_is_stronger_by_now()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Town("town", 4, 24)));
        Site town = campaign.State.Sites[1];
        Army army = campaign.State.Armies[0];
        GridPoint start = army.Position;
        FallAt(campaign, town, standing: 3);
        LookAndLeave();
        Assert.Equal(3, Known().Home.Count);
        Assert.Equal([false, true], DoubtsIn(Turns));

        // Everybody is there, so nothing happens until all of them gain a level.
        PlayUntil((LevelTurns * 4) + 1);
        LookAndLeave();
        Assert.Equal(TownHome.Length, Known().Home.Count);
        Assert.Equal([false, false, true], DoubtsIn(LevelTurns - 1));

        // Nobody is there after a conquest, and that lasts longer.
        Take(campaign, town, 1);
        LookAndLeave();
        Assert.Empty(Known().Home);
        Assert.Equal([false, false, false, false, true], DoubtsIn(NewOwner));

        Site Known() => campaign.ViewOf(0).State.Sites.Single(site => site.Id == town.Id);

        void LookAndLeave()
        {
            army.Position = campaign.Map.Grid.Offset(town.Position, new GridPoint(-1, 0));
            CampaignTests.PlayRound(campaign);
            Assert.True(campaign.ViewOf(0).IsInSight(town.Position));
            Assert.False(campaign.ViewOf(0).HaveGrownSince(Known(), campaign.ViewOf(0).SeenOn(Known())));
            army.Position = start;
        }

        // For every one of the next turns whether the player has to expect more than they saw.
        List<bool> DoubtsIn(int turns)
        {
            List<bool> doubts = [];
            for (int turn = 0; turn < turns; turn++)
            {
                CampaignTests.PlayRound(campaign);
                PlayerView view = campaign.ViewOf(0);
                Assert.False(view.IsInSight(town.Position));
                doubts.Add(view.HaveGrownSince(Known(), view.SeenOn(Known())));
            }

            return doubts;
        }

        void PlayUntil(int turn)
        {
            while (campaign.State.Turn < turn)
            {
                CampaignTests.PlayRound(campaign);
            }
        }
    }

    /// <summary>The first of the list stay, and only computers have fewer. Whoever takes a place from one gets all of it.</summary>
    [Fact]
    public void An_easy_level_leaves_the_places_of_computers_fewer_defenders()
    {
        DifficultyDef easy = new("test:easy", "Easy", Income: 8000, RivalOdds: 12_000, Home: 4000);
        MapSite rival = new("rival", "base:capital", "Rival", 28, 28, 0, []);
        Campaign campaign = CampaignTests.Map(Capital, rival).StartCampaign(Content, 1, humanStart: 0, easy);
        (Site ours, Site theirs) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        Assert.Equal((0, 1), (ours.Owner, theirs.Owner));
        Assert.Equal(TownHome, ours.Home.Select(squad => TypeOf(squad.Unit)));
        Assert.Equal(TownHome.Take(2), theirs.Home.Select(squad => TypeOf(squad.Unit)));
        CampaignTests.PlayRound(campaign);
        Assert.Equal(2, theirs.Home.Count);

        // Whoever chose the level knows that, so nobody expects more of them later.
        Assert.Empty(campaign.ViewOf(0).MissingAt(theirs));
        Assert.Equal(TownHome, campaign.HomeOf(theirs, 0).Select(TypeOf));
    }

    /// <summary>Followers have better things to do than to stand beside people who defend the place anyway.</summary>
    [Fact]
    public void Computers_send_no_guards_to_places_that_defend_themselves()
    {
        Campaign campaign = Start(CampaignTests.Map(new MapSite("rival", "base:capital", "Rival", 28, 28, 0, []), Village("defended", 36, 28), Village("bare", 28, 36)));
        campaign.State.Sites.ForEach(site => site.Owner = 1);
        Site[] places = [Find(campaign, "defended"), Find(campaign, "bare")];
        places[0].Home.Add(Squad.Fresh(Content, campaign.State.TakeId(), Infantry, level: 1));
        places[1].HomeBack = 10;
        campaign.State.Sites[0].Followers = 12;
        campaign.Execute(new EndTurn());
        List<SendFollowers> sent = [];
        while (campaign.State.ActivePlayer == 1 && campaign.State.Pending is null)
        {
            CampaignCommand command = CampaignAi.Decide(campaign.ViewOf(1));
            sent.AddRange(command is SendFollowers guard ? [guard] : []);
            campaign.Execute(command);
        }

        Assert.DoesNotContain(sent, guard => guard.To == "defended" && guard.Guard is not null);
        Assert.Contains(sent, guard => guard.To == "bare" && guard.Guard is not null);
    }

    /// <summary>Saving is no way to fill a place again, and nothing of it is lost.</summary>
    [Fact]
    public void Saving_keeps_who_is_there_and_who_is_missing()
    {
        MapFile map = CampaignTests.Map(Capital, Town("town", 4, 24));
        Campaign campaign = Start(map);
        FallAt(campaign, campaign.State.Sites[0], standing: 1);
        FallAt(campaign, campaign.State.Sites[1], standing: 2);
        Campaign loaded = Reload(map, campaign);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal([1, 2], loaded.State.Sites.Select(site => site.Home.Count));
        for (int round = 0; round < 8; round++)
        {
            CampaignTests.PlayRound(campaign);
            CampaignTests.PlayRound(loaded);
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        }
    }

    /// <summary>Nobody has to begin again: in an older game everybody stands up when it is loaded, and nobody loses what they had.</summary>
    [Fact]
    public void An_older_save_gets_its_home_defence_when_it_is_loaded()
    {
        DifficultyDef easy = Content.Rules.Difficulties.First(level => !level.IsFair) with { Home = 4000 };
        GameContent content = Content with { Rules = Content.Rules with { Difficulties = [.. Content.Rules.Difficulties.Select(level => level.Id == easy.Id ? easy : level)] } };
        MapFile map = CampaignTests.Map(Capital, new MapSite("rival", "base:capital", "Rival", 28, 28, 0, []), Site("town", "base:town", 4, 24, Infantry, Infantry, Archer, Archer, Heavy, "base:armoured-archer"));
        Campaign campaign = map.StartCampaign(content, 1, humanStart: 0, easy);
        int[] guards = [.. campaign.State.Sites.Select(site => site.Guards.Count)];
        int[] followers = [.. campaign.State.Sites.Select(site => site.Followers)];
        Campaign loaded = Reload(map, campaign, ForgetHome, content);

        Assert.Equal(guards, loaded.State.Sites.Select(site => site.Guards.Count));
        Assert.Equal(followers, loaded.State.Sites.Select(site => site.Followers));
        Assert.Equal([TownHome.Length, 2], loaded.State.Sites.Take(2).Select(site => site.Home.Count));

        // There are more guards in the town than its home defence has, so nobody has to come.
        Assert.Empty(loaded.State.Sites[2].Home);
        Assert.Equal(0, loaded.State.Players[1].Home is null ? 1 : 0);
        for (int round = 0; round < 10; round++)
        {
            CampaignTests.PlayRound(loaded);
        }

        Assert.Equal([TownHome.Length, 2, 0], loaded.State.Sites.Select(site => site.Home.Count));
    }

    /// <summary>Whoever attacked a place before the game was saved fights those whom they saw there.</summary>
    [Fact]
    public void Nobody_joins_a_battle_that_waits_in_an_older_save()
    {
        MapFile map = CampaignTests.Map(Capital, Site("town", "base:town", 4, 12, Infantry));
        Campaign campaign = Start(map);
        Army army = campaign.State.Armies[0];
        campaign.State.Sites[1].Home.Clear();
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 12))).IsDone);
        Assert.NotNull(campaign.State.Pending);
        Campaign loaded = Reload(map, campaign, ForgetHome);
        Assert.Single(loaded.CreatePendingBattle().Squads, squad => squad.Side == Battle.Defender);
        Assert.Empty(loaded.State.Sites[1].Home);
        Assert.Equal(TownHome.Length, loaded.State.Sites[0].Home.Count);
    }

    /// <summary>Everybody who fell stays on the list of the battle, and whoever defends their home learns like all others.</summary>
    [Fact]
    public void A_battle_takes_from_the_home_defence_who_falls_in_it()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital, Town("town", 4, 12)));
        Site town = campaign.State.Sites[1];
        int before = town.Home.Count;
        Army army = campaign.State.Armies[0];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, town.Position)).IsDone);
        BattleResolved result = Assert.Single(campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>());
        Assert.Equal(before, result.Left.Count - result.Attacking.Squads);
        if (result.Outcome == BattleOutcome.AttackerWins)
        {
            Assert.Empty(town.Home);
        }
        else
        {
            Assert.Equal(result.Left.TakeLast(before).Count(squad => squad.Figures > 0), town.Home.Count);
            Assert.All(town.Home, squad => Assert.True(squad.Experience > 0 || squad.Level > 1));
        }
    }

    /// <summary>A computer and its captains expect the same defenders as those who come to the battle.</summary>
    [Fact]
    public void Everybody_counts_guards_home_defence_and_army_together()
    {
        Campaign campaign = Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        Army army = campaign.State.Armies[0];
        army.Position = capital.Position;
        List<Squad> all = campaign.DefendersAt(capital.Position);
        Assert.Equal([.. army.Squads, .. capital.Guards, .. capital.Home], all);
        Assert.Equal(army.Squads.Count + capital.Guards.Count + TownHome.Length, all.Count);
    }

    /// <summary>The type of a unit whose people have a version of their own.</summary>
    private static string TypeOf(string unit) =>
        Content.Races.Values.SelectMany(race => TownHome.Where(type => race.VersionOf(type) == unit)).FirstOrDefault(unit);

    private static IEnumerable<string> UnitsOf(Campaign campaign, string id) => Find(campaign, id).Home.Select(squad => TypeOf(squad.Unit));

    private static Site Find(Campaign campaign, string id) => campaign.State.Sites.Single(site => site.Id == id);

    private static Campaign Start(MapFile map) => map.StartCampaign(Content, 1, humanStart: 0);

    private static MapSite Site(string id, string place, int x, int y, params string[] guards) => new(id, place, id, x, y, 0, [.. guards.Select(unit => new SquadSpec(unit))]);

    private static MapSite Village(string id, int x, int y) => Site(id, "base:village", x, y);

    private static MapSite Town(string id, int x, int y) => Site(id, "base:town", x, y);

    /// <summary>
    /// A battle that only the first so many squads of the home defence survive. Archers who hardly miss shoot at all others, who are nearly
    /// dead, and go away then.
    /// </summary>
    /// <returns>The ids of those who are left.</returns>
    private static int[] FallAt(Campaign campaign, Site site, int standing)
    {
        Army raiders = Attack(campaign, site, site.Owner == Player.Nobody ? 0 : Player.Nobody, "base:armoured-archer");
        foreach (Squad squad in site.Home.Skip(standing))
        {
            squad.FigureHealth.RemoveRange(1, squad.FigureHealth.Count - 1);
            squad.FigureHealth[0] = 1;
        }

        int[] left = [.. site.Home.Take(standing).Select(squad => squad.Id)];
        HashSet<int> falling = [.. site.Home.Skip(standing).Select(squad => squad.Id)];
        Battle battle = campaign.CreatePendingBattle();
        while (!battle.IsOver)
        {
            BattleSquad? next = battle.Squads.FirstOrDefault(squad => falling.Contains(squad.SquadId) && squad.IsActive);
            foreach (BattleSquad archers in battle.Squads.Where(squad => squad.Side == Battle.Attacker && squad.IsActive))
            {
                battle.Give(new BattleCommand(Battle.Attacker, archers.Index, next is null ? SquadOrder.Retreat : SquadOrder.AttackSquad(next.Index)));
            }

            battle.Step();
        }

        campaign.FinishPendingBattle(battle);
        campaign.State.Armies.Remove(raiders);
        Assert.Equal(left, site.Home.Select(squad => squad.Id));
        return left;
    }

    /// <summary>An army that nobody can stop takes a place and is gone.</summary>
    private static void Take(Campaign campaign, Site site, int player)
    {
        if (site.Defenders().Count == 0)
        {
            site.Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), Infantry, level: 1));
        }

        Army conquerors = Attack(campaign, site, player, "base:cave-troll");
        Battle battle = campaign.CreatePendingBattle();
        BattleAi.PlayOut(battle);
        Assert.Contains(campaign.FinishPendingBattle(battle).Events, happened => happened is SiteTaken taken && taken.To == player);
        campaign.State.Armies.Remove(conquerors);
        Assert.Equal((player, 0), (site.Owner, site.Defenders().Count));
    }

    private static Army Attack(Campaign campaign, Site site, int player, string unit)
    {
        Army army = new()
        {
            Id = campaign.State.TakeId(),
            Owner = player,
            Position = new GridPoint(site.Position.X + 1, site.Position.Y),
            Squads = [.. Enumerable.Range(0, 8).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 20))],
        };
        campaign.State.Armies.Add(army);
        campaign.State.Pending = new PendingBattle(army.Id, site.Position);
        return army;
    }

    /// <summary>What a save looks like that was written before anybody defended their home.</summary>
    private static void ForgetHome(JsonNode save)
    {
        foreach (JsonObject record in save["state"]!["sites"]!.AsArray().Concat(save["state"]!["players"]!.AsArray()).OfType<JsonObject>())
        {
            Array.ForEach(["home", "homeBack", "homeFor"], name => record.Remove(name));
        }
    }

    private static Campaign Reload(MapFile map, Campaign campaign, Action<JsonNode>? change = null, GameContent? content = null)
    {
        string file = Path.Combine(Path.GetTempPath(), $"covenant-{Guid.NewGuid():N}.json");
        try
        {
            SaveFile.Write(file, map, campaign.State);
            JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
            change?.Invoke(save);
            File.WriteAllText(file, save.ToJsonString());
            return SaveFile.Load(file, content ?? Content).Campaign;
        }
        finally
        {
            File.Delete(file);
        }
    }
}
