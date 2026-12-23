using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Who joins whoever beats the creatures of a dangerous lair.</summary>
public class CaptiveTests
{
    private const string Cave = "base:troll-cave";
    private const string Keep = "base:cursed-keep";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly GameContent Always = With([.. Content.Rules.Captives.Select(captives => captives with { Odds = FixedMath.Whole })]);
    private static readonly GridPoint Lair = new(8, 4);

    [Fact]
    public void Somebody_is_there_as_often_as_the_rules_say()
    {
        const int games = 120;
        foreach (PlaceDef place in (PlaceDef[])[Content.Places["base:old-barrow"], Content.Places[Cave], Content.Places[Keep]])
        {
            int expected = games * (Content.Rules.Captives.SingleOrDefault(captives => captives.Tier == place.Tier)?.Odds ?? 0) / FixedMath.Whole;
            CaptiveFreed[] freed = [.. Enumerable.Range(1, games).SelectMany(seed => FreedIn(Attack(Start(place.Id, seed: (ulong)seed))))];
            Assert.InRange(freed.Length, expected * 2 / 3, expected * 4 / 3);
            Assert.True(expected == 0 || freed.Select(captive => captive.Unit).Distinct().Count() > 2, "It is always the same one.");
        }
    }

    /// <summary>A squad from the third tier of danger on, and a champion from the last one.</summary>
    [Theory]
    [InlineData(Cave, false)]
    [InlineData(Keep, true)]
    public void They_join_the_army_that_has_freed_them_and_cost_what_anybody_else_does(string place, bool isChampion)
    {
        Campaign campaign = Start(place, Always);
        Army army = campaign.State.Armies[0];
        Player player = campaign.State.Players[0];
        (int squads, int gold, int loot, int? lord) = (army.Squads.Count, player.Gold, campaign.State.Sites[0].Loot, player.Lord);

        CaptiveFreed freed = Assert.Single(FreedIn(Attack(campaign)));
        Squad captive = army.Squads.Single(squad => squad.Id == freed.Squad);
        UnitDef unit = Content.Units[captive.Unit];
        Assert.Equal(new CaptiveFreed(0, "lair", army.Id, Lair, captive.Id, unit.Id, 3), freed);
        Assert.Equal((squads + 1, gold + loot, lord), (army.Squads.Count, player.Gold, player.Lord));
        Assert.Equal((3, isChampion, !isChampion), (captive.Level, unit.Role == UnitRole.Champion, unit.Conventional));
        Assert.Equal(Squad.Fresh(Content, captive.Id, unit.Id, 3).FigureHealth, captive.FigureHealth);

        int with = campaign.NetIncomeOf(0);
        army.Squads.Remove(captive);
        Assert.True(with < campaign.NetIncomeOf(0), "They should need goods like everybody else.");
    }

    /// <summary>The captains, the player and the computer lead other battles, but whoever is in the lair stays the same.</summary>
    [Fact]
    public void Neither_who_fights_nor_when_changes_who_is_there()
    {
        CaptiveFreed expected = Assert.Single(FreedIn(Attack(Start(Cave, Always))));

        Campaign byHand = Start(Cave, Always);
        Assert.True(byHand.Execute(new MoveArmy(byHand.State.Armies[0].Id, Lair)).IsDone);
        Battle battle = byHand.CreatePendingBattle();
        GroupOrder.Advance(battle, [.. battle.Squads.Where(squad => squad.Side == Battle.Attacker)], battle.Squads.First(squad => squad.Side == Battle.Defender).Centre);
        BattleAi others = new(Battle.Defender);
        while (!battle.IsOver)
        {
            others.Act(battle);
            battle.Step();
        }

        Assert.Equal(expected, Assert.Single(FreedIn(byHand.FinishPendingBattle(battle))));

        Campaign later = Start(Cave, Always);
        CampaignTests.PlayRound(later);
        CampaignTests.PlayRound(later);
        Assert.Equal(expected.Unit, Assert.Single(FreedIn(Attack(later))).Unit);

        Campaign computer = Start(Cave, Always);
        (Army ours, Army theirs) = (computer.State.Armies[0], computer.State.Armies[1]);
        theirs.Position = new GridPoint(8, 7);
        theirs.Squads.AddRange(ours.Squads.Skip(1).Select(squad => Squad.Fresh(Content, computer.State.TakeId(), squad.Unit, squad.Level)));
        computer.Execute(new EndTurn());
        CaptiveFreed freed = Assert.Single(FreedIn(Attack(computer, theirs)));
        Assert.Equal((1, theirs.Id, expected.Unit), (freed.Player, freed.Army, freed.Unit));
    }

    /// <summary>A lair becomes more dangerous with time, and more creatures join those who caught somebody.</summary>
    [Fact]
    public void While_the_creatures_grow_stronger_the_same_captive_gains_levels()
    {
        Campaign campaign = Start(Cave, Always);
        Site lair = campaign.State.Sites[0];
        SquadSpec captive = campaign.CaptiveOf(lair)!;
        int squads = lair.Guards.Count;
        while (campaign.State.Turn <= Content.Rules.Wild.TurnsPerLevel)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.True(lair.Guards.Count > squads, "Nobody has joined the creatures.");
        Assert.Equal(captive with { Level = captive.Level + 1 }, campaign.CaptiveOf(lair));
    }

    /// <summary>A save does not name them. So whoever loads one before the battle has to meet the same ones.</summary>
    [Fact]
    public void A_save_before_the_battle_changes_nothing()
    {
        Campaign campaign = Start(Cave, Always);
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, Lair)).IsDone);
        string file = Path.Combine(Path.GetTempPath(), $"covenant-{Guid.NewGuid():N}.json");
        try
        {
            SaveFile.Write(file, CampaignTests.Map(), campaign.State);
            Campaign loaded = SaveFile.Load(file, Always).Campaign;
            CaptiveFreed expected = Assert.Single(FreedIn(campaign.Execute(new FightAutomatically())));
            Assert.Equal(expected, Assert.Single(FreedIn(loaded.Execute(new FightAutomatically()))));
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>They lead nobody by themselves, not even a faction without a lord. But they can be chosen.</summary>
    [Fact]
    public void A_player_without_a_lord_can_choose_a_freed_champion()
    {
        Campaign campaign = Start(Keep, Always);
        Player player = campaign.State.Players[0];
        campaign.State.Armies[0].Squads.RemoveAt(0);
        player.Lord = null;
        CaptiveFreed freed = Assert.Single(FreedIn(Attack(campaign)));
        Assert.Null(player.Lord);
        Assert.Equal([new LordPromoted(0, freed.Squad)], campaign.Execute(new PromoteLord(freed.Squad)).Events);

        // They have a specialization like everybody else, and all choices of their levels are still open.
        Squad lord = campaign.ChampionsOf(0).Single(squad => squad.Id == freed.Squad);
        Assert.NotNull(lord.Specialization);
        Assert.Equal((freed.Level - 1, 0), (campaign.ChoicesLeft(lord), lord.Skills.Count));
    }

    /// <summary>If the place said anything, or the player could see it, the battle would be no surprise.</summary>
    [Fact]
    public void Nothing_tells_that_somebody_is_there()
    {
        (Campaign with, Campaign without) = (Start(Keep, Always), Start(Keep, With([])));
        Assert.Equal(without.State.Hash(), with.State.Hash());
        Assert.Single(FreedIn(Attack(with)));
        Assert.Empty(FreedIn(Attack(without)));
    }

    [Fact]
    public void Nobody_is_there_where_an_artifact_lies_or_where_no_creatures_are()
    {
        Campaign campaign = Start(Keep, Always);
        campaign.State.Artifacts.Add(new Artifact { Id = "base:war-banner", Site = "lair" });
        CommandResult result = Attack(campaign);
        Assert.Single(result.Events.OfType<ArtifactTaken>());
        Assert.Empty(FreedIn(result));

        campaign = Start(Keep, Always);
        campaign.State.Sites[0].Guards.Clear();
        result = campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, Lair));
        Assert.Contains(result.Events, happened => happened is SiteTaken);
        Assert.Empty(FreedIn(result));
    }

    [Fact]
    public void Whoever_finds_no_room_forms_an_army_beside_the_lair_or_goes_their_own_way()
    {
        Campaign campaign = Start(Cave, Always);
        Fill(campaign);
        Army army = campaign.State.Armies[0];
        CaptiveFreed freed = Assert.Single(FreedIn(Attack(campaign)));
        Army another = campaign.FindArmy(freed.Army)!;
        Assert.NotEqual(army, another);
        Assert.Equal((0, freed.Position, freed.Squad), (another.Owner, another.Position, Assert.Single(another.Squads).Id));
        Assert.Contains(another.Position, Torus.Directions.Select(direction => campaign.Map.Grid.Offset(Lair, direction)));

        // The army attacks out of a village, so not even the tile where it stood is free.
        campaign = Start(Cave, Always, new MapSite("village", "base:village", "Village", Lair.X - 1, Lair.Y, 0, []));
        Fill(campaign);
        army = campaign.State.Armies[0];
        army.Position = new GridPoint(Lair.X - 1, Lair.Y);
        foreach (GridPoint tile in Torus.Directions.Select(direction => campaign.Map.Grid.Offset(Lair, direction)).Where(tile => tile != army.Position))
        {
            CampaignTests.Reinforcement(campaign, tile, squads: 1);
        }

        int armies = campaign.State.Armies.Count;
        CommandResult result = Attack(campaign);
        Assert.Equal((Lair, armies), (army.Position, campaign.State.Armies.Count));
        Assert.Empty(FreedIn(result));

        static void Fill(Campaign campaign)
        {
            List<Squad> squads = campaign.State.Armies[0].Squads;
            while (squads.Count < Content.Rules.ArmyMaximumSquads)
            {
                squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:light-infantry", 5));
            }
        }
    }

    /// <summary>Each time the creatures have to be beaten again, and it takes them a while to come back.</summary>
    [Fact]
    public void A_lair_that_fills_again_can_hold_somebody_again()
    {
        Campaign campaign = Start(Cave, Always);
        Army army = campaign.State.Armies[0];
        Site lair = campaign.State.Sites[0];
        CaptiveFreed first = Assert.Single(FreedIn(Attack(campaign)));
        CampaignTests.PlayRound(campaign);
        army.Position = new GridPoint(4, 4);
        Assert.Empty(FreedIn(campaign.Execute(new MoveArmy(army.Id, Lair))));

        army.Position = new GridPoint(4, 4);
        lair.EmptyUntil = campaign.State.Turn;
        Assert.Single(CampaignTests.PlayRound(campaign).OfType<LairFilled>());
        lair.Guards.RemoveRange(1, lair.Guards.Count - 1);
        campaign.State.Artifacts.Clear();
        int squads = army.Squads.Count;
        CaptiveFreed second = Assert.Single(FreedIn(Attack(campaign)));
        Assert.NotEqual(first.Squad, second.Squad);
        Assert.Equal(squads + 1, army.Squads.Count);
    }

    /// <summary>A champion among them is freed, not recruited, so the first one who is recruited gets a line all the same.</summary>
    [Theory]
    [InlineData(Cave)]
    [InlineData(Keep)]
    public void A_chronicle_tells_who_has_been_freed(string place)
    {
        Campaign campaign = Start(place, Always);
        CaptiveFreed freed = Assert.Single(FreedIn(Attack(campaign)));
        Chronicle chronicle = campaign.State.Players[0].Chronicle;
        ChronicleEntry told = Assert.Single(chronicle.Entries, entry => entry.Kind != ChronicleKind.Battle);
        Assert.Equal((ChronicleKind.CaptiveFreed, Lair), (told.Kind, Assert.Single(told.Places!).Position));
        Assert.Equal(Content.Units[freed.Unit].Name, Assert.Single(told.Units!));
        Assert.True(told.IsWhole);
    }

    [Fact]
    public void A_pack_says_who_it_can_be()
    {
        GameContent wolves = With([new CaptiveDef(Tier: 3, Odds: FixedMath.Whole, ["base:goblin"])]);
        Assert.Equal("base:goblin", Assert.Single(FreedIn(Attack(Start(Cave, wolves)))).Unit);
        Assert.Empty(FreedIn(Attack(Start(Keep, wolves))));
    }

    private static GameContent With(IReadOnlyList<CaptiveDef> captives) => Content with { Rules = Content.Rules with { Captives = captives } };

    /// <summary>A strong army stands a few steps away from a lair with two wolves in it, who guard no artifact.</summary>
    private static Campaign Start(string lair, GameContent? content = null, MapSite? another = null, ulong seed = 1)
    {
        MapFile map = CampaignTests.Map(
            [new MapSite("lair", lair, "Lair", Lair.X, Lair.Y, 100, [new SquadSpec("base:wolf", 1), new SquadSpec("base:wolf", 3)]), .. another is null ? (MapSite[])[] : [another]]);
        SquadSpec[] squads = [new("base:captain", 5), new("base:heavy-cavalry", 5), new("base:heavy-cavalry", 5), new("base:heavy-infantry", 5)];
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = squads }, map.Starts[1]] }).StartCampaign(content ?? Content, seed, humanStart: 0);
        campaign.State.Artifacts.Clear();
        return campaign;
    }

    private static CommandResult Attack(Campaign campaign, Army? army = null)
    {
        army ??= campaign.State.Armies[0];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, Lair)).IsDone);
        Assert.NotNull(campaign.State.Pending);
        CommandResult result = campaign.Execute(new FightAutomatically());
        Assert.Equal(army.Owner, campaign.State.Sites[0].Owner);
        return result;
    }

    private static IEnumerable<CaptiveFreed> FreedIn(CommandResult result) => result.Events.OfType<CaptiveFreed>();
}
