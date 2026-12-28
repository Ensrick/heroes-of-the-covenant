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

    /// <summary>Each element of a faith counts for itself and against its opposite, so that opposites cancel out.</summary>
    [Fact]
    public void A_faith_resists_its_elements_and_suffers_from_their_opposites()
    {
        Assert.Equal([("base:chaos", -2000), ("base:order", 2000)], Resists(Order));
        Assert.Equal([("base:chaos", -1000), ("base:death", -1000), ("base:life", 1000), ("base:order", 1000)], Resists(Order with { Faith = "base:life-order" }));
        Assert.All(Resists(Order with { Faith = "base:life-death" }), pair => Assert.Equal(0, pair.Value));

        static (string Element, int Value)[] Resists(FactionDef faction) =>
            [.. Content.ResistanceOf(faction).OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => (pair.Key, pair.Value))];
    }

    /// <summary>Everyone in a battle resists what the faction that they fight for resists. Creatures resist nothing.</summary>
    [Fact]
    public void Squads_in_a_battle_resist_what_their_faction_resists()
    {
        Campaign campaign = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 2).StartCampaign(Content, seed: 1, humanStart: null);
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
        Battle battle = campaign.CreatePendingBattle();
        BattleSquad order = battle.Squads.Single(squad => squad.Side == Battle.Attacker);
        BattleSquad chaos = battle.Squads.Single(squad => squad.Side == Battle.Defender);
        Assert.Equal((2000, -2000), (order.ResistanceTo("base:order"), order.ResistanceTo("base:chaos")));
        Assert.Equal((-2000, 2000), (chaos.ResistanceTo("base:order"), chaos.ResistanceTo("base:chaos")));
        Assert.Equal(0, order.ResistanceTo("base:fire"));
    }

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
            [new SquadSpec("base:captain"), new SquadSpec("base:captain"), new SquadSpec("base:light-cavalry"), new SquadSpec("base:light-cavalry")], [new SquadSpec("base:goblin")], distance: 6);
        map = map with { Starts = [map.Starts[0] with { Faction = Order with { Races = Races(races) } }, map.Starts[1]] };
        foreach (bool isPlayed in (bool[])[false, true])
        {
            Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
            campaign.State.Players[0].Lord = campaign.State.Armies[0].Squads[1].Id;

            // Nobody learns anything from an enemy who only runs away.
            campaign.State.Armies[1].HasFled = true;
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
        Assert.Equal((9, 9), (types.Count(type => !type.Elite), types.Count(type => type.Elite)));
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
    [InlineData("human human human", 18)]
    [InlineData("elf dwarf dwarf", 36)]
    [InlineData("dwarf elf human", 54)]
    public void A_faction_recruits_every_type_in_the_versions_of_its_races(string races, int count)
    {
        FactionDef faction = Order with { Races = Races(races) };
        string?[] versions = [.. Content.RecruitsOf(faction).Where(unit => unit.Conventional).Select(unit => unit.Race)];
        Assert.Equal(count, versions.Length);
        Assert.Equal(faction.Races.Distinct().Order(), versions.Distinct().Order());
    }

    /// <summary>Whoever guards a town later on comes from its guilds, in the version of the same race.</summary>
    [Fact]
    public void The_leading_race_fills_the_starting_army_and_the_garrisons()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain"), new SquadSpec("base:light-cavalry")], [new SquadSpec("base:warlord")], distance: 28) with
        {
            Sites = [new MapSite("capital", "base:capital", "Capital", 4, 4, 0, [])],
        };
        map = map with { Starts = [map.Starts[0] with { Faction = Order with { Races = Races("dwarf elf elf") } }, map.Starts[1]] };
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
        RaceDef dwarves = Content.Races["base:dwarf"];
        Assert.Equal(["base:captain", "base:dwarf-light-cavalry"], campaign.State.Armies[0].Squads.Select(squad => squad.Unit));
        List<Squad> guards = campaign.State.Sites[0].Guards;
        Assert.Equal(Content.Places["base:capital"].Garrison.Select(squad => dwarves.VersionOf(squad.Unit)), guards.Select(squad => squad.Unit));

        guards.RemoveAt(0);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(dwarves.VersionOf("base:light-infantry"), guards[^1].Unit);
    }

    /// <summary>The map editor offers every version as well. Whoever is named with their race keeps it, whoever leads.</summary>
    [Theory]
    [InlineData("elf elf elf")]
    [InlineData("dwarf elf elf")]
    [InlineData("human human human")]
    public void A_map_can_name_the_troops_of_a_race(string races)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain"), new SquadSpec("base:elf-archer"), new SquadSpec("base:archer")], [new SquadSpec("base:warlord")], distance: 28);
        map = map with { Starts = [map.Starts[0] with { Faction = Order with { Races = Races(races) } }, map.Starts[1]] };
        Assert.Empty(map.Check(Content));
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
        Assert.Equal(
            ["base:captain", "base:elf-archer", Content.Races[Races(races)[0]].VersionOf("base:archer")],
            campaign.State.Armies[0].Squads.Select(squad => squad.Unit));
    }

    /// <summary>The same culture is not enough if the creature also asks for a faith, and races never matter.</summary>
    [Theory]
    [InlineData("base:order", "base:norse", true, true, false)]
    [InlineData("base:order", "base:celtic", false, true, true)]
    [InlineData("base:chaos", "base:celtic", false, false, true)]
    [InlineData("base:chaos", "base:norse", false, false, false)]
    public void Faith_and_culture_decide_together_who_follows_a_faction(string faith, string culture, bool both, bool faithAlone, bool cultureAlone)
    {
        FactionDef faction = Order with { Faith = faith, Culture = culture };
        foreach ((AllegianceDef allegiance, bool follows) in (ValueTuple<AllegianceDef, bool>[])[
            (new AllegianceDef("base:order", "base:norse"), both), (new AllegianceDef("base:order"), faithAlone), (new AllegianceDef(Culture: "base:celtic"), cultureAlone)])
        {
            UnitDef creature = Content.Units["base:ogre"] with { Follows = [allegiance] };
            Assert.Equal(follows, creature.IsFor(faction));
            Assert.Equal(follows, creature.IsFor(faction with { Races = Races("dwarf elf elf") }));
        }

        Assert.False((Content.Units["base:ogre"] with { Follows = null }).IsFor(faction));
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
            MapFile map = MapGenerator.Generate(Content, new MapSettings(128, factions), seed);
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

    /// <summary>
    /// Everybody can recruit light infantry, a creature and two heroes here, and likes none of them better. So a quarter of all recruits
    /// are light infantry. With several races there are more versions of it to choose from, and still no more of it. Its lord is a mage
    /// from this town, or it would call one first of all because of the tower.
    /// </summary>
    [Theory]
    [InlineData("human human human")]
    [InlineData("dwarf elf elf")]
    [InlineData("human elf dwarf")]
    public void The_computer_calls_creatures_and_heroes_as_often_for_every_mix_of_races(string races)
    {
        const int Games = 400;
        MapFile map = CampaignTests.Duel([new SquadSpec("base:mage")], [new SquadSpec("base:warlord")], distance: 28) with
        {
            Sites = [new MapSite("capital", "base:capital", "Capital", 6, 4, 0, [])],
        };
        map = map with { Starts = [map.Starts[0] with { Faction = Order with { Races = Races(races) } }, map.Starts[1]] };
        UnitDef[] recruits = [.. Enumerable.Range(0, Games).Select(RecruitOf)];
        UnitDef[] soldiers = [.. recruits.Where(unit => unit.Conventional)];
        Assert.InRange(soldiers.Length, Games / 5, Games * 3 / 10);
        Assert.All(Races(races).GroupBy(race => race), picks =>
            Assert.InRange(soldiers.Count(unit => unit.Race == picks.Key), soldiers.Length * picks.Count() / 4, soldiers.Length * picks.Count() * 5 / 12));

        UnitDef RecruitOf(int seed)
        {
            OpponentRules opponent = Content.Rules.Opponent with { CreatureOdds = 0, OwnOdds = 0 };
            Campaign campaign = map.StartCampaign(Content with { Rules = Content.Rules with { Opponent = opponent } }, (ulong)seed, humanStart: null);
            Site capital = campaign.State.Sites[0];
            (capital.Owner, capital.Followers) = (0, 10);
            capital.Buildings.Clear();
            capital.Buildings.AddRange([GuildContent.Hall, "base:barracks", "base:mages-tower", "base:summoning-circle"]);
            campaign.State.Armies.Single(army => army.Owner == 0).Squads[0].HomeTown = capital.Id;
            campaign.GiveGold(0, 10_000);
            return Content.Units[Assert.IsType<RecruitSquad>(CampaignAi.Decide(campaign.ViewOf(0), _ => false)).Unit];
        }
    }

    /// <summary>
    /// Chaos has goblins beside the light infantry of the barracks. They come instead of some of the infantry, so half of all recruits are still
    /// the two heroes and a quarter are the creature.
    /// </summary>
    [Fact]
    public void Outsiders_cost_the_computer_no_heroes()
    {
        const int Games = 400;
        MapFile map = CampaignTests.Duel([new SquadSpec("base:mage")], [new SquadSpec("base:captain")], distance: 28) with
        {
            Sites = [new MapSite("capital", "base:capital", "Capital", 6, 4, 0, [])],
        };
        map = map with { Starts = [map.Starts[0] with { Faction = Order with { Faith = "base:chaos" } }, map.Starts[1]] };
        GameContent content = Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { CreatureOdds = 0, OwnOdds = 0 } } };
        UnitDef[] recruits = [.. Enumerable.Range(0, Games).Select(RecruitOf)];

        Assert.InRange(recruits.Count(unit => unit.Role == UnitRole.Champion), Games * 9 / 20, Games * 11 / 20);
        Assert.InRange(recruits.Count(unit => unit.Building == "base:barracks"), Games / 5, Games * 3 / 10);
        Assert.InRange(recruits.Count(unit => unit.Id == "base:goblin"), Games / 12, Games / 6);

        UnitDef RecruitOf(int seed)
        {
            Campaign campaign = map.StartCampaign(content, (ulong)seed, humanStart: null);
            Site capital = campaign.State.Sites[0];
            (capital.Owner, capital.Followers) = (0, 10);
            capital.Buildings.Clear();
            capital.Buildings.AddRange([GuildContent.Hall, "base:barracks", "base:mages-tower", "base:summoning-circle"]);
            campaign.State.Armies.Single(army => army.Owner == 0).Squads[0].HomeTown = capital.Id;
            campaign.GiveGold(0, 10_000);
            return Content.Units[Assert.IsType<RecruitSquad>(CampaignAi.Decide(campaign.ViewOf(0), _ => false)).Unit];
        }
    }

    /// <summary>
    /// Reports find out what a kind of troops is worth with a computer that pays for nobody else. It has to build what they come from first,
    /// and then saves its gold for them.
    /// </summary>
    [Fact]
    public void A_computer_can_be_told_whom_to_pay_for()
    {
        FactionDef[] peoples = [.. Content.ReadyMadeFactions().Take(2)];
        foreach (string wanted in (string[])["base:warrior", "base:mage"])
        {
            Campaign campaign = MapGenerator.Generate(Content, new MapSettings(MapSettings.SizeFor(players: 2), peoples), 3).StartCampaign(Content, seed: 3, humanStart: null);
            List<SquadRecruited> recruited = [];
            while (campaign.State.Turn <= 20 && campaign.State.Winner is null)
            {
                int player = campaign.State.ActivePlayer;
                IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, joins: player == 0 ? unit => unit.Id == wanted : null);
                Assert.True(player != 0 || !events.OfType<MercenaryHired>().Any());
                recruited.AddRange(player == 0 ? events.OfType<SquadRecruited>() : []);
            }

            Assert.True(recruited.Count > 1, $"{recruited.Count} of {wanted} in {campaign.State.Turn} turns");
            Assert.All(recruited, joined => Assert.Equal(wanted, joined.Unit));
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
