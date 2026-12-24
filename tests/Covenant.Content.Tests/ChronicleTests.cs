using System.Collections.Frozen;
using System.Text.Json.Nodes;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>The story that a game leaves. The rules are in docs/design/world.md, "What is left of a game".</summary>
public sealed class ChronicleTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Goblin = "base:goblin";
    private const string Infantry = "base:heavy-infantry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>Whoever finds weapons and armour in a lair reads of that, too, see <see cref="SetTests"/>. Here it is about the battles there.</summary>
    private static readonly GameContent WithoutSets = Content with { Rules = Content.Rules with { Equipment = Content.Rules.Equipment with { Sets = [] } } };
    private static readonly GridPoint East = new(10, 4);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-chronicle-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The battle comes first, then what it won, and then who fell. What a fallen rival leaves behind is nobody's loss.</summary>
    [Fact]
    public void The_end_of_a_rival_is_told_in_the_order_in_which_it_happened()
    {
        Campaign campaign = AgainstTheCapital(Enumerable.Repeat(new SquadSpec(Infantry, 5), 8));
        campaign.State.Sites[1].Owner = 1;
        campaign.State.Armies[1].HasFled = true;
        Attack(campaign, East);
        Assert.Equal(0, campaign.State.Winner);

        Chronicle chronicle = Of(campaign);
        Assert.Equal([ChronicleKind.Battle, ChronicleKind.TownTaken, ChronicleKind.RivalLordFell, ChronicleKind.RivalOut], KindsIn(chronicle));
        Assert.All(chronicle.Entries, entry => Assert.Equal((1, 1), (entry.Turn, entry.Who)));
        Assert.All(chronicle.Entries.SkipLast(1), entry => Assert.Equal(new ChroniclePlace(East, "Capital", IsPlain: true), Assert.Single(entry.Places!)));
        Assert.Equal((true, false), (chronicle.Entries[1].IsFirstTown, chronicle.Entries[1].IsAgain));
        Assert.Equal((true, true), (chronicle.Entries[2].IsOurDeed, chronicle.Entries[3].IsOurDeed));

        ChronicleBattle battle = chronicle.Entries[0].Battle!;
        Assert.Equal((true, true), (battle.IsAttack, battle.IsWon));
        Assert.Equal((8, 8 * Content.Units[Infantry].Figures), (battle.Ours.Squads, battle.Ours.Figures));
        Assert.Equal(battle.Theirs.Figures, battle.Theirs.Lost);
        Assert.True(battle.Theirs.Strength < battle.Ours.Strength);
        Assert.InRange(battle.Ours.Lost, 0, battle.Ours.Figures - 1);
        Assert.Equal((1, 0, 1), (chronicle.BattlesWon, chronicle.BattlesLost, chronicle.MostPlaces));
        Assert.True(chronicle.StrongestArmy!.Strength >= battle.Ours.Strength);
    }

    /// <summary>What decided a lost game is the loss of the capital, not that of the last army or of the lord.</summary>
    [Fact]
    public void A_lost_game_knows_what_decided_it()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec(Captain)], [.. Enumerable.Repeat(new SquadSpec("base:ogre", 5), 8)], distance: 6) with
        {
            Sites = [new MapSite("home", "base:capital", "Capital", 4, 4, 0, [])],
        };
        Campaign campaign = CampaignTests.Start(map);
        campaign.Execute(new EndTurn());
        campaign.State.Armies[0].HasFled = true;
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[1].Id, new GridPoint(4, 4))).IsDone);
        campaign.Execute(new FightAutomatically());
        Assert.Equal(1, campaign.State.Winner);

        Chronicle chronicle = Of(campaign);
        Assert.Equal([ChronicleKind.Battle, ChronicleKind.TownLost, ChronicleKind.LordFell], KindsIn(chronicle));
        Assert.Equal((false, false), (chronicle.Entries[0].Battle!.IsAttack, chronicle.Entries[0].Battle!.IsWon));
        Assert.Equal((0, 1), (chronicle.BattlesWon, chronicle.BattlesLost));
        Assert.Same(chronicle.Entries[1], chronicle.WhatDecidedTheLoss());
        Assert.Equal([ChronicleKind.Battle, ChronicleKind.LordFell], chronicle.Highlights(chronicle.Entries[1]).Select(entry => entry.Kind));

        // Every other player began in a capital, too.
        Assert.All(chronicle.Entries, entry => Assert.Equal(new ChroniclePlace(new GridPoint(4, 4), "Capital", IsPlain: true, IsHome: true), Assert.Single(entry.Places!)));
    }

    [Fact]
    public void Small_places_of_one_turn_are_one_line_and_are_told_only_once()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(
            new MapSite("village", "base:village", "Brewing village", 6, 4, 0, []),
            new MapSite("mine", "base:mine", "Old Mine", 7, 4, 0, []),
            new MapSite("camp", "base:bandit-camp", "Camp", 8, 4, 0, [])));
        Army army = campaign.State.Armies[0];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(8, 4))).IsDone);
        Assert.Equal(3, campaign.State.Sites.Count(site => site.Owner == 0));

        // Nobody holds a lair for long, so it is not worth a word.
        ChronicleEntry taken = Assert.Single(Of(campaign).Entries);
        Assert.Equal((ChronicleKind.PlacesTaken, Player.Nobody), (taken.Kind, taken.Who));
        Assert.Equal([new ChroniclePlace(new GridPoint(6, 4), "Brewing village", IsPlain: true), new ChroniclePlace(new GridPoint(7, 4), "Old Mine")], taken.Places);

        Army raiders = campaign.State.Armies[1];
        for (int raid = 0; raid < 3; raid++)
        {
            // They come while the army is away, and it takes the mine back every time.
            campaign.Execute(new EndTurn());
            raiders.Position = new GridPoint(7, 6);
            Assert.True(campaign.Execute(new MoveArmy(raiders.Id, new GridPoint(7, 4))).IsDone);
            Assert.Equal(1, campaign.State.Sites[1].Owner);
            raiders.Position = new GridPoint(28, 28);
            CampaignTests.PlayRound(campaign);
            Assert.True(campaign.Execute(new MoveArmy(army.Id, raid % 2 == 0 ? new GridPoint(6, 4) : new GridPoint(8, 4))).IsDone);
            Assert.Equal(0, campaign.State.Sites[1].Owner);
        }

        Assert.Equal([ChronicleKind.PlacesTaken, ChronicleKind.PlacesLost], KindsIn(Of(campaign)));
        Assert.Equal((1, "Old Mine"), (Of(campaign).Entries[1].Who, Assert.Single(Of(campaign).Entries[1].Places!).Name));
    }

    /// <summary>Two armies take a temple from each other in every turn. That is one story with a beginning and an end, not one line per turn.</summary>
    [Fact]
    public void A_town_that_is_fought_for_again_and_again_is_told_from_its_first_loss_to_its_last_change()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(new MapSite("temple", "base:temple", "Great Temple", 7, 4, 0, [])));
        Site temple = campaign.State.Sites[0];
        Army army = campaign.State.Armies[0];
        Army raiders = campaign.State.Armies[1];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(7, 4))).IsDone);
        for (int raid = 0; raid < 5; raid++)
        {
            campaign.Execute(new EndTurn());
            (army.Position, raiders.Position) = (new GridPoint(5, 4), new GridPoint(7, 6));
            Assert.True(campaign.Execute(new MoveArmy(raiders.Id, new GridPoint(7, 4))).IsDone);
            Assert.Equal(1, temple.Owner);
            raiders.Position = new GridPoint(28, 28);
            CampaignTests.PlayRound(campaign);
            Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(7, 4))).IsDone);
            Assert.Equal(0, temple.Owner);
        }

        Chronicle chronicle = Of(campaign);
        Assert.Equal([ChronicleKind.TownTaken, ChronicleKind.TownLost, ChronicleKind.TownTaken], KindsIn(chronicle));
        Assert.Equal([1, 1, campaign.State.Turn], chronicle.Entries.Select(entry => entry.Turn));
        Assert.Equal([false, false, true], chronicle.Entries.Select(entry => entry.IsAgain));

        // Of the same town, the last word is enough.
        Assert.Equal(chronicle.Entries.Skip(1), chronicle.Highlights());
    }

    /// <summary>A rival takes a temple. Whoever has an army nearby sees it, and nobody else ever hears of it.</summary>
    [Theory]
    [InlineData(10, true)]
    [InlineData(24, false)]
    public void What_others_take_is_only_told_if_the_player_saw_it(int x, bool isSeen)
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Duel([new SquadSpec(Captain)], [new SquadSpec(Goblin)], distance: x - 2) with
        {
            Sites = [new MapSite("temple", "base:temple", "Great Temple", x, 4, 0, [])],
        });
        campaign.Execute(new EndTurn());
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[1].Id, new GridPoint(x, 4))).IsDone);
        Assert.Equal(1, campaign.State.Sites[0].Owner);
        Assert.Equal(isSeen ? [ChronicleKind.TownSeenTaken] : [], KindsIn(Of(campaign)));
        Assert.Equal(isSeen ? 1 : 0, Of(campaign).Entries.Count(entry => entry.Who == 1));
    }

    /// <summary>Two rivals take a temple from each other in every turn, and the player watches. That is not one line per turn either.</summary>
    [Fact]
    public void A_town_that_others_fight_for_again_and_again_does_not_fill_the_story()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec(Captain)], [new SquadSpec(Goblin)], distance: 20) with
        {
            Sites = [new MapSite("temple", "base:temple", "Great Temple", 7, 4, 0, [])],
        };
        FactionDef third = map.Starts[0].Faction with { Id = "test:third", Name = "Third", Culture = "base:celtic" };
        Campaign campaign = CampaignTests.Start(map with { Starts = [.. map.Starts, new MapStart(third, 24, 8, [new SquadSpec(Goblin)])] });
        Site temple = campaign.State.Sites[0];
        Army[] rivals = [campaign.State.Armies[1], campaign.State.Armies[2]];
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(7, 4))).IsDone);
        campaign.State.Armies[0].Position = new GridPoint(5, 4);
        for (int turn = 0; turn < 6; turn++)
        {
            foreach (Army army in rivals)
            {
                campaign.Execute(new EndTurn());
                army.Position = new GridPoint(7, 6);
                Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(7, 4))).IsDone);
                Assert.Equal(army.Owner, temple.Owner);
                army.Position = new GridPoint(28, 20 + army.Owner);
            }

            CampaignTests.PlayRound(campaign);
        }

        // What the player lived through stays: they took it, and lost it. Then the others fight on.
        Chronicle chronicle = Of(campaign);
        Assert.Equal([ChronicleKind.TownTaken, ChronicleKind.TownLost, ChronicleKind.TownSeenTaken, ChronicleKind.TownSeenTaken], KindsIn(chronicle));
        Assert.Equal([1, 1, 1, 6], chronicle.Entries.Select(entry => entry.Turn));
        Assert.Equal([1, 2, 2], chronicle.Entries.Skip(1).Select(entry => entry.Who));
        Assert.Equal([ChronicleKind.TownTaken, ChronicleKind.TownLost, ChronicleKind.TownSeenTaken], chronicle.Highlights().Select(entry => entry.Kind));
    }

    /// <summary>Everybody hears that a lord has fallen and that somebody is out of the game, but not where, nor by whom.</summary>
    [Fact]
    public void The_fall_of_a_rival_far_away_is_told_without_its_place()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec(Captain)], [new SquadSpec("base:warlord")], distance: 20);
        FactionDef third = map.Starts[0].Faction with { Id = "test:third", Name = "Third", Culture = "base:celtic" };
        Campaign campaign = CampaignTests.Start(map with { Starts = [.. map.Starts, new MapStart(third, 24, 8, [.. Enumerable.Repeat(new SquadSpec("base:ogre", 5), 6)])] });
        campaign.Execute(new EndTurn());
        campaign.Execute(new EndTurn());
        campaign.State.Armies[1].HasFled = true;

        // Somebody follows, and falls in the same turn: that sounds like the same news.
        Of(campaign).Entries.Add(new ChronicleEntry(1, ChronicleKind.RivalLordFell, Who: 1));
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[2].Id, new GridPoint(24, 4))).IsDone);
        Assert.True(campaign.Execute(new FightAutomatically()).Events.OfType<PlayerDefeated>().Any());
        Assert.Equal(
            [new ChronicleEntry(1, ChronicleKind.RivalLordFell, Who: 1), new ChronicleEntry(1, ChronicleKind.RivalOut, Who: 1)],
            Of(campaign).Entries);
        Assert.Equal(0, Of(campaign).BattlesWon + Of(campaign).BattlesLost);
    }

    [Fact]
    public void The_first_hero_and_the_first_creatures_of_every_kind_are_told()
    {
        (Campaign campaign, Site capital) = WithCapital();
        capital.Buildings.AddRange(Content.Buildings.Keys.Except(capital.Buildings).Order(StringComparer.Ordinal));
        UnitDef creature = campaign.RecruitableTroops(capital).First(unit => !unit.TakesFollower);
        UnitDef hero = campaign.RecruitableTroops(capital).First(unit => unit.Role == UnitRole.Champion);
        foreach (UnitDef unit in (UnitDef[])[creature, hero, creature, hero])
        {
            capital.Recruited = 0;
            capital.Followers = 50;
            Assert.True(campaign.Execute(new RecruitSquad(capital.Id, unit.Id)).IsDone);
        }

        Assert.Equal([ChronicleKind.CreaturesCalled, ChronicleKind.FirstHero], KindsIn(Of(campaign)));
        Assert.Equal([creature.Name, hero.Name], Of(campaign).Entries.Select(entry => Assert.Single(entry.Units!)));
    }

    /// <summary>A pack can have several creatures of one name. The story only shows the name, so it would tell twice of a first time.</summary>
    [Fact]
    public void Creatures_who_share_a_name_are_told_of_once()
    {
        (Campaign campaign, Site capital) = WithCapital();
        capital.Buildings.AddRange(Content.Buildings.Keys.Except(capital.Buildings).Order(StringComparer.Ordinal));
        UnitDef creature = campaign.RecruitableTroops(capital).First(unit => !unit.TakesFollower);
        GameContent content = Content with { Units = Content.Units.Values.Append(creature with { Id = "marsh:twin" }).Append(creature with { Id = "marsh:other", Name = "Reed Beast" }).ToFrozenDictionary(unit => unit.Id) };
        Campaign game = new(content, campaign.Map, campaign.State);
        foreach (string unit in (string[])[creature.Id, "marsh:twin", "marsh:other"])
        {
            (capital.Recruited, capital.Followers) = (0, 50);
            Assert.True(game.Execute(new RecruitSquad(capital.Id, unit)).IsDone);
        }

        Assert.Equal([creature.Name, "Reed Beast"], Of(game).Entries.Select(entry => Assert.Single(entry.Units!)));
    }

    /// <summary>A pack can call creatures by another name while a game runs. That does not make them others. Saves from before only have the name.</summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Creatures_with_a_new_name_are_not_told_of_as_the_first_again(bool hasIds, int expected)
    {
        (Campaign campaign, Site capital) = WithCapital();
        capital.Buildings.AddRange(Content.Buildings.Keys.Except(capital.Buildings).Order(StringComparer.Ordinal));
        UnitDef creature = campaign.RecruitableTroops(capital).First(unit => !unit.TakesFollower);
        Recruit(campaign);
        ChronicleEntry told = Assert.Single(Of(campaign).Entries);
        Assert.Equal((creature.Name, creature.Id), (Assert.Single(told.Units!), Assert.Single(told.Ids!)));
        Of(campaign).Entries[0] = hasIds ? told : told with { Ids = null };
        Recruit(campaign);
        Assert.Single(Of(campaign).Entries);

        GameContent renamed = Content with { Units = Content.Units.Values.Select(unit => unit.Id == creature.Id ? unit with { Name = "Reed Beast" } : unit).ToFrozenDictionary(unit => unit.Id) };
        Campaign later = new(renamed, campaign.Map, campaign.State);
        Recruit(later);
        Assert.Equal(expected, Of(later).Entries.Count);
        Assert.Equal(creature.Name, Assert.Single(Of(later).Entries[0].Units!));

        void Recruit(Campaign game)
        {
            (capital.Recruited, capital.Followers) = (0, 50);
            Assert.True(game.Execute(new RecruitSquad(capital.Id, creature.Id)).IsDone);
        }
    }

    /// <summary>It is a town by then, but the story is about the village.</summary>
    [Fact]
    public void A_village_that_becomes_a_town_is_told_by_its_old_name()
    {
        (Campaign campaign, _) = WithCapital(new MapSite("village", "base:village", Content.Places["base:village"].Name, 20, 20, 0, []));
        Site village = campaign.State.Sites[1];
        (village.Owner, village.Followers) = (0, 100);
        Assert.True(campaign.Execute(new GrowSettlement(village.Id)).IsDone);
        Assert.Empty(Of(campaign).Entries);
        village.UnderWay[0] = village.UnderWay[0] with { Stands = 2 };
        CampaignTests.PlayRound(campaign);
        ChronicleEntry grown = Assert.Single(Of(campaign).Entries);
        Assert.Equal(ChronicleKind.VillageGrew, grown.Kind);
        Assert.Equal(new ChroniclePlace(village.Position, "Brewing village", IsPlain: true), Assert.Single(grown.Places!));
        Assert.NotEqual("Brewing village", village.Name);
    }

    [Fact]
    public void Only_the_largest_battles_are_remembered_but_all_of_them_count()
    {
        // One camp after the other, each with more goblins than the last one.
        MapSite[] camps = [.. Enumerable.Range(0, 7).Select(camp => new MapSite($"camp{camp}", "base:goblin-camp", "Camp", 6 + (2 * camp), 4, 0, [.. Enumerable.Repeat(new SquadSpec(Goblin), camp + 1)]))];
        MapFile map = CampaignTests.Map(camps);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [.. Enumerable.Repeat(new SquadSpec(Infantry, 8), 8)] }, map.Starts[1]] })
            .StartCampaign(WithoutSets, seed: 1, humanStart: 0);
        foreach (MapSite camp in camps)
        {
            campaign.State.Armies[0].Squads.ForEach(squad => squad.Movement = 100_000);
            Attack(campaign, new GridPoint(camp.X, camp.Y));
        }

        Chronicle chronicle = Of(campaign);
        Assert.Equal((7, 0), (chronicle.BattlesWon, chronicle.BattlesLost));
        Assert.Equal([3, 4, 5, 6, 7], chronicle.Entries.Select(entry => entry.Battle!.Theirs.Squads));
        Assert.Equal(Chronicle.MostBattles, chronicle.Entries.Count);

        // Two of a turn are enough to sum it up, and the largest is among them.
        Assert.Contains(chronicle.Entries[^1], chronicle.Highlights());
        Assert.Equal(2, chronicle.Highlights().Count);
    }

    [Fact]
    public void A_battle_in_the_open_is_told_by_the_closest_place_that_the_player_knows()
    {
        MapFile map = CampaignTests.Duel([.. Enumerable.Repeat(new SquadSpec(Infantry, 5), 4)], [new SquadSpec(Goblin)], distance: 6) with
        {
            Sites = [new MapSite("near", "base:vineyard", "Vineyard", 12, 5, 0, []), new MapSite("far", "base:mine", "Mine", 30, 30, 0, [])],
        };
        Campaign campaign = CampaignTests.Start(map);
        Attack(campaign, East);
        ChronicleEntry battle = Of(campaign).Entries[0];
        Assert.Equal(new ChroniclePlace(East, "Vineyard", IsPlain: true, IsNear: true), Assert.Single(battle.Places!));

        Campaign empty = CampaignTests.Start(map with { Sites = [] });
        Attack(empty, East);
        Assert.Equal(new ChroniclePlace(East, string.Empty), Assert.Single(Of(empty).Entries[0].Places!));
    }

    /// <summary>The end of a rival weighs more than a town, a town more than a village, and no kind and no turn fills it alone.</summary>
    [Fact]
    public void Highlights_are_few_and_of_many_kinds()
    {
        ChroniclePlace[] here = [new(new GridPoint(1, 1), "Here")];
        static ArmyForce Force(int strength) => new(strength, 1, 1);
        ChronicleEntry[] all =
        [
            new(2, ChronicleKind.PlacesTaken, here),
            new(3, ChronicleKind.FirstHero, Units: ["Mage"]),
            new(8, ChronicleKind.Battle, here, Battle: new ChronicleBattle(true, true, Force(900), Force(800))),
            new(9, ChronicleKind.Battle, here, Battle: new ChronicleBattle(true, false, Force(5000), Force(100))),
            new(12, ChronicleKind.TownTaken, here),
            new(20, ChronicleKind.TownTaken, [new(new GridPoint(9, 9), "There")]),
            new(21, ChronicleKind.TownTaken, here, Who: 1, IsFirstTown: true),
            new(21, ChronicleKind.RivalLordFell, here, Who: 1),
            new(21, ChronicleKind.RivalOut, Who: 1),
            new(30, ChronicleKind.LordFell, here),
        ];
        Chronicle chronicle = new() { Since = 1, Entries = [.. all] };
        Assert.Equal([all[2], all[5], all[6], all[8], all[9]], chronicle.Highlights());
        Assert.Equal(all[0], Assert.Single(new Chronicle { Entries = [all[0]] }.Highlights()));
        Assert.Empty(new Chronicle().Highlights());

        // Whoever wins on the first turn has nothing else to tell, so three lines may be of one turn.
        ChronicleEntry[] atOnce = [all[2] with { Turn = 1 }, all[6] with { Turn = 1 }, all[7] with { Turn = 1 }, all[8] with { Turn = 1 }];
        Assert.Equal([atOnce[0], atOnce[1], atOnce[3]], new Chronicle { Entries = [.. atOnce] }.Highlights());
        Assert.Equal([all[2], atOnce[1], atOnce[3]], new Chronicle { Entries = [atOnce[1], atOnce[2], atOnce[3], all[2]] }.Highlights().OrderByDescending(entry => entry.Turn));

        // Small things only fill up what would be shorter than three lines.
        ChronicleEntry[] small = [.. Enumerable.Range(1, 6).Select(turn => new ChronicleEntry(turn, turn % 2 == 0 ? ChronicleKind.PlacesTaken : ChronicleKind.PlacesLost, here))];
        Assert.Equal(3, new Chronicle { Entries = [.. small] }.Highlights().Count);
        Assert.Equal([small[4], small[5], all[4], all[5], all[8]], new Chronicle { Entries = [.. small, all[4], all[5], all[8]] }.Highlights().Prepend(small[5]).Prepend(small[4]));
    }

    [Fact]
    public void What_decided_a_loss_is_a_town_that_never_came_back()
    {
        ChronicleEntry Town(int turn, ChronicleKind kind, int x, bool isFirst = false) => new(turn, kind, [new ChroniclePlace(new GridPoint(x, 1), "Town")], 1, IsFirstTown: isFirst);
        ChronicleEntry capital = Town(5, ChronicleKind.TownLost, 1, isFirst: true);
        ChronicleEntry other = Town(9, ChronicleKind.TownLost, 2);
        ChronicleEntry back = Town(7, ChronicleKind.TownTaken, 1);
        ChronicleEntry lord = new(11, ChronicleKind.LordFell);
        Assert.Same(capital, new Chronicle { Entries = [capital, other, lord] }.WhatDecidedTheLoss());
        Assert.Same(other, new Chronicle { Entries = [capital, back, other, lord] }.WhatDecidedTheLoss());
        Assert.Same(lord, new Chronicle { Entries = [capital, back, lord] }.WhatDecidedTheLoss());
        Assert.Null(new Chronicle { Entries = [back] }.WhatDecidedTheLoss());
    }

    [Fact]
    public void A_saved_game_keeps_its_story_and_one_from_before_begins_a_new_one()
    {
        MapFile map = CampaignTests.Map(new MapSite("camp", "base:goblin-camp", "Camp", 8, 4, 0, [new SquadSpec(Goblin)]));
        Campaign campaign = map.StartCampaign(WithoutSets, seed: 1, humanStart: 0);
        Attack(campaign, new GridPoint(8, 4));
        CampaignTests.PlayRound(campaign);
        string file = Path.Combine(_folder, "game.save.json");
        SaveFile.Write(file, map, campaign.State);

        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        ChronicleEntry battle = Assert.Single(Of(loaded).Entries);
        Assert.Equal((Of(campaign).Entries[0].Battle, 1), (battle.Battle, Of(loaded).Since));

        // The same file as an earlier version of the game would have written it.
        JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
        Assert.True(save["state"]!["players"]![0]!.AsObject().Remove("chronicle"));
        File.WriteAllText(file, save.ToJsonString());
        Campaign older = SaveFile.Load(file, Content).Campaign;
        Assert.Equal((0, 0), (Of(older).Since, Of(older).Entries.Count));
        Assert.True(older.Execute(new EndTurn()).IsDone);
        Assert.Equal(2, Of(older).Since);
    }

    /// <summary>Saves can come from strangers. The journal and the last window would break off with these.</summary>
    [Theory]
    [InlineData("places", "[]")]
    [InlineData("places", """[{ "position": { "x": 900, "y": 4 }, "name": "Nowhere" }]""")]
    [InlineData("battle", null)]
    [InlineData("who", "7")]
    public void A_story_that_lacks_something_is_refused(string part, string? value)
    {
        MapFile map = CampaignTests.Map(new MapSite("camp", "base:goblin-camp", "Camp", 8, 4, 0, [new SquadSpec(Goblin)]));
        Campaign campaign = CampaignTests.Start(map);
        Attack(campaign, new GridPoint(8, 4));
        string file = Path.Combine(_folder, "game.save.json");
        SaveFile.Write(file, map, campaign.State);
        JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
        save["state"]!["players"]![0]!["chronicle"]!["entries"]![0]![part] = value is null ? null : JsonNode.Parse(value);
        File.WriteAllText(file, save.ToJsonString());
        Assert.Contains("the story of the game tells of somebody", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
    }

    /// <summary>Nobody reads the story of the computer, so it costs nothing, and nobody else ever sees that of a human.</summary>
    [Fact]
    public void Only_humans_have_a_story_and_only_they_can_read_it()
    {
        MapFile map = CampaignTests.Map(new MapSite("camp", "base:goblin-camp", "Camp", 8, 4, 0, [new SquadSpec(Goblin)]));
        Campaign campaign = CampaignTests.Start(map);
        Attack(campaign, new GridPoint(8, 4));
        Assert.Same(Of(campaign), campaign.ViewOf(0).State.Players[0].Chronicle);
        Assert.Equal((0, 0), (campaign.ViewOf(1).State.Players[0].Chronicle.Since, campaign.ViewOf(1).State.Players[0].Chronicle.Entries.Count));
        Assert.Equal(0, campaign.State.Players[1].Chronicle.Since);

        Campaign watched = map.StartCampaign(Content, seed: 1, humanStart: null);
        Attack(watched, new GridPoint(8, 4));
        Assert.All(watched.State.Players, player => Assert.Equal((0, 0, 0), (player.Chronicle.Since, player.Chronicle.Entries.Count, player.Chronicle.BattlesWon)));
    }

    /// <summary>While anything can still be decided, nobody sees more than they should, not even by asking for it.</summary>
    [Fact]
    public void The_whole_world_shows_only_after_the_end()
    {
        Campaign campaign = AgainstTheCapital(Enumerable.Repeat(new SquadSpec(Infantry, 5), 8));
        campaign.State.Armies[1].HasFled = true;
        GridPoint far = new(30, 30);
        Assert.Throws<InvalidOperationException>(() => campaign.RevealTo(0));
        Attack(campaign, East);
        Assert.False(campaign.ViewOf(0).IsExplored(far));

        PlayerView all = campaign.RevealTo(0);
        Assert.True(all.IsExplored(far) && all.IsInSight(far));
        Assert.Equal(campaign.Map.TerrainAt(far), all.Map.TerrainAt(far));
        Assert.Equal(campaign.State.Sites, all.State.Sites);
        Assert.Empty(all.OutOfSight);
    }

    private static Chronicle Of(Campaign campaign) => campaign.State.Players[0].Chronicle;

    private static IEnumerable<ChronicleKind> KindsIn(Chronicle chronicle) => chronicle.Entries.Select(entry => entry.Kind);

    private static void Attack(Campaign campaign, GridPoint target)
    {
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, target)).IsDone);
        Assert.True(campaign.Execute(new FightAutomatically()).IsDone);
    }

    /// <summary>The second player has one lord in a capital, and a village further away.</summary>
    private static Campaign AgainstTheCapital(IEnumerable<SquadSpec> ours) => CampaignTests.Start(CampaignTests.Duel([.. ours], [new SquadSpec("base:warlord")], distance: 6) with
    {
        Sites = [new MapSite("theirs", "base:capital", "Capital", East.X, East.Y, 0, []), new MapSite("village", "base:village", "Village", 9, 9, 0, [])],
    });

    private static (Campaign Campaign, Site Capital) WithCapital(params MapSite[] others)
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map([new MapSite("capital", "base:capital", "Capital", 4, 4, 0, []), .. others]));
        campaign.State.Players[0].Gold = 100_000;
        return (campaign, campaign.State.Sites[0]);
    }
}
