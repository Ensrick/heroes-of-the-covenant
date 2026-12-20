using System.Collections.Frozen;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Who a player is: a faith, a culture and three picks of a race.</summary>
public sealed class FactionTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly FactionDef Order = Content.Factions["base:order"];

    private readonly string _file = Path.GetTempFileName();

    public void Dispose() => File.Delete(_file);

    [Theory]
    [InlineData("elf dwarf dwarf", "elf dwarf dwarf", true)]
    [InlineData("elf dwarf human", "elf human dwarf", true)]
    [InlineData("elf dwarf dwarf", "dwarf elf dwarf", false)]
    [InlineData("elf dwarf dwarf", "elf elf dwarf", false)]
    [InlineData("elf elf elf", "elf elf dwarf", false)]
    public void The_first_race_leads_and_the_others_only_count(string one, string other, bool isSame)
    {
        FactionDef first = Order with { Races = Races(one) };
        FactionDef second = Order with { Name = "Others", Color = "123456", Races = Races(other) };
        Assert.Equal(isSame, first.IsSamePeopleAs(second));
        Assert.Equal(isSame, second.IsSamePeopleAs(first));
        Assert.Equal("base:" + one.Split(' ')[0], first.LeadingRace);
    }

    /// <summary>Opposites too, and it does not matter which element is named first.</summary>
    [Fact]
    public void Any_two_elements_are_a_faith_of_their_own()
    {
        FaithDef?[] faiths = [.. Content.Elements.Keys.SelectMany(one => Content.Elements.Keys.Select(other => Content.FaithOf(one, other)))];
        Assert.Equal(64, faiths.Length);
        Assert.All(faiths, Assert.NotNull);
        Assert.Equal(36, faiths.Distinct().Count());
        Assert.Equal(Content.Faiths.Count, faiths.Distinct().Count());
        Assert.Equal(Content.FaithOf("base:fire", "base:water"), Content.FaithOf("base:water", "base:fire"));
    }

    [Fact]
    public void One_faith_can_have_several_peoples_in_a_game_but_nobody_plays_twice()
    {
        MapFile map = CampaignTests.Map();
        Assert.Empty(WithRival(Order with { Culture = "base:celtic" }).Check(Content));
        Assert.Empty(WithRival(Order with { Races = Races("dwarf human human") }).Check(Content));
        Assert.Contains("same people", Assert.Single(WithRival(Order with { Name = "Twins" }).Check(Content)), StringComparison.Ordinal);
        Assert.Contains("unknown culture", Assert.Single(WithRival(Order with { Culture = "base:atlantis" }).Check(Content)), StringComparison.Ordinal);

        MapFile WithRival(FactionDef rival) => map with { Starts = [map.Starts[0], map.Starts[1] with { Faction = rival }] };
    }

    /// <summary>The same battle, led by peoples of one, two and three races, played and left to the computer.</summary>
    [Theory]
    [InlineData("human human human", 100)]
    [InlineData("human elf human", 90)]
    [InlineData("human elf dwarf", 80)]
    public void Squads_of_mixed_factions_learn_more_slowly_but_champions_do_not(string races, int percent)
    {
        MapFile map = CampaignTests.Duel(
            [new SquadSpec("base:captain"), new SquadSpec("base:captain"), new SquadSpec("base:light-cavalry"), new SquadSpec("base:light-cavalry")], [new SquadSpec("base:goblin")], distance: 3);
        map = map with { Starts = [map.Starts[0] with { Faction = Order with { Races = Races(races) } }, map.Starts[1]] };
        foreach (bool isPlayed in (bool[])[false, true])
        {
            Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
            campaign.State.Players[0].Lord = campaign.State.Armies[0].Squads[1].Id;
            campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
            int each = Finish(campaign, isPlayed).Events.OfType<BattleResolved>().Single().AttackerExperience;
            Assert.True(each > 0);
            List<Squad> squads = Assert.Single(campaign.State.Armies).Squads;
            Assert.Equal(squads[1].Id, campaign.State.Players[0].Lord);
            Assert.Equal(each, squads[0].Experience);
            Assert.All(squads.Skip(2), squad => Assert.Equal(FixedMath.MulDiv(each, percent, 100), squad.Experience));
        }
    }

    /// <summary>Elves are quick, light and far-sighted, dwarves are slow, hard and tough, and humans are in between.</summary>
    [Fact]
    public void Every_race_has_its_own_version_of_every_conventional_type()
    {
        UnitDef[] types = [.. Content.Units.Values.Where(unit => unit.Race == "base:human")];
        Assert.Equal(9, types.Length);
        Assert.All(types, human =>
        {
            UnitDef elf = Content.Units[Content.Races["base:elf"].VersionOf(human.Id)];
            UnitDef dwarf = Content.Units[Content.Races["base:dwarf"].VersionOf(human.Id)];
            Assert.All([elf, dwarf], other => Assert.Equal(
                (human.Price, human.Figures, human.Armour, human.Speed, human.March), (other.Price, other.Figures, other.Armour, other.Speed, other.March)));
            Assert.True(elf.Health < human.Health && human.Health < dwarf.Health);
            Assert.True(elf.Melee.Attack < human.Melee.Attack && human.Melee.Attack < dwarf.Melee.Attack);
            Assert.True(elf.Melee.IntervalMs < human.Melee.IntervalMs && human.Melee.IntervalMs < dwarf.Melee.IntervalMs);
            Assert.True(human.Ranged is not { } shots || (elf.Ranged!.Range > shots.Range && shots.Range > dwarf.Ranged!.Range));
            Assert.True(human.Ranged is not { } aim || (elf.Ranged!.Accuracy > aim.Accuracy && aim.Accuracy > dwarf.Ranged!.Accuracy));
        });
    }

    [Theory]
    [InlineData("human human human", 9)]
    [InlineData("elf dwarf dwarf", 18)]
    [InlineData("dwarf elf human", 27)]
    public void A_faction_recruits_every_type_in_the_versions_of_its_races(string races, int count)
    {
        FactionDef faction = Order with { Races = Races(races) };
        string?[] versions = [.. Content.Units.Values.Where(unit => unit.Conventional && unit.MagicFor(faction) == 0).Select(unit => unit.Race)];
        Assert.Equal(count, versions.Length);
        Assert.Equal(faction.Races.Distinct().Order(), versions.Distinct().Order());
    }

    [Fact]
    public void The_leading_race_fills_the_starting_army_and_the_garrisons()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain"), new SquadSpec("base:light-cavalry")], [new SquadSpec("base:warlord")], distance: 14) with
        {
            Sites = [new MapSite("temple", "base:temple", "Temple", 2, 10, 0, [])],
        };
        map = map with { Starts = [map.Starts[0] with { Faction = Order with { Races = Races("dwarf elf elf") } }, map.Starts[1]] };
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
        Assert.Equal(["base:captain", "base:dwarf-light-cavalry"], campaign.State.Armies[0].Squads.Select(squad => squad.Unit));

        campaign.State.Sites[0].Owner = 0;
        foreach (SquadSpec wanted in Content.Places["base:temple"].Garrison)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Equal(Content.Races["base:dwarf"].VersionOf(wanted.Unit), campaign.State.Sites[0].Guards[^1].Unit);
        }
    }

    /// <summary>The same culture is not enough if the creature also asks for a faith, and races never matter.</summary>
    [Theory]
    [InlineData("base:order", "base:celtic", 2)]
    [InlineData("base:order", "base:norse", 1)]
    [InlineData("base:chaos", "base:celtic", 3)]
    [InlineData("base:chaos", "base:norse", null)]
    public void Faith_and_culture_decide_together_who_follows_a_faction(string faith, string culture, int? magic)
    {
        UnitDef creature = Content.Units["base:ogre"] with
        {
            Follows = [new AllegianceDef("base:order", "base:norse", 1), new AllegianceDef("base:order", null, 2), new AllegianceDef(null, "base:celtic", 3)],
        };
        FactionDef faction = Order with { Faith = faith, Culture = culture };
        Assert.Equal(magic, creature.MagicFor(faction));
        Assert.Equal(magic, creature.MagicFor(faction with { Races = Races("dwarf elf elf") }));
        Assert.Equal(0, Content.Units["base:archer"].MagicFor(faction));
        Assert.Null((creature with { Follows = null }).MagicFor(faction));
    }

    [Fact]
    public void Every_level_of_magic_calls_somebody_for_every_ready_made_faction()
    {
        int most = Content.Buildings.Values.Sum(building => building.Levels.Sum(level => level.Magic));
        Assert.True(most > 0);
        foreach (FactionDef faction in Content.ReadyMadeFactions())
        {
            Assert.Equal(Enumerable.Range(0, most + 1), Content.Units.Values.Select(unit => unit.MagicFor(faction)).OfType<int>().Distinct().Order());
        }
    }

    [Fact]
    public void Blends_and_mixed_peoples_play_like_everyone_else_and_survive_saving()
    {
        FactionDef[] factions =
        [
            Order with { Id = "test:graves", Name = "Graves", Faith = "base:death-order", Races = Races("elf dwarf dwarf") },
            Order with { Id = "test:hills", Name = "Hills", Faith = "base:earth", Culture = "base:celtic", Races = Races("dwarf elf human") },
            Order with { Id = "test:fjords", Name = "Fjords", Faith = "base:earth", Culture = "base:norse", Races = Races("dwarf elf human") },
        ];
        for (ulong seed = 0; seed < 3; seed++)
        {
            MapFile map = MapGenerator.Generate(Content, new MapSettings(64, factions), seed);
            Campaign campaign = map.StartCampaign(Content, seed, humanStart: 0);
            SaveFile.Write(_file, map, campaign.State);
            Campaign loaded = SaveFile.Load(_file, Content).Campaign;
            Assert.Equal(factions.SelectMany(faction => faction.Races), loaded.State.Players.SelectMany(player => player.Faction.Races));
            foreach (Campaign played in (Campaign[])[campaign, loaded])
            {
                for (int turn = 0; turn < 40 && played.State.Winner is null; turn++)
                {
                    played.Execute(new FightAutomatically());
                    CampaignAi.PlayTurn(played);
                }
            }

            Assert.True(campaign.State.BattleCount > 0);
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        }
    }

    private static CommandResult Finish(Campaign campaign, bool isPlayed)
    {
        if (!isPlayed)
        {
            return campaign.Execute(new FightAutomatically());
        }

        Battle battle = campaign.CreatePendingBattle();
        BattleAi.PlayOut(battle);
        return campaign.FinishPendingBattle(battle);
    }

    private static string[] Races(string picks) => [.. picks.Split(' ').Select(race => "base:" + race)];
}
