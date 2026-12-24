using System.Collections.Frozen;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What a culture, and a second and third pick of a race, change in a fight. The rules are in docs/design/factions.md.</summary>
public sealed class CustomsTests : IDisposable
{
    private const string Archers = "base:archer";
    private const string Infantry = "base:light-infantry";
    private const string Riders = "base:light-cavalry";
    private const string Elves = "base:elf-archer";

    private static readonly SquadChange Fierce = new(Speed: 700, Attack: 800);
    private static readonly SquadChange Armoured = new(Armour: 9);
    private static readonly SquadChange Twice = new(Attack: 200);
    private static readonly SquadChange Thrice = new(Attack: 400, Interval: -300);

    private static readonly GameContent Open = TestContent.WithoutSkills;

    /// <summary>The open set, but one culture and one race have the numbers above, and all others have none. A shield changes nothing either.</summary>
    private static readonly GameContent Content = Open with
    {
        Rules = Open.Rules with { Equipment = new EquipmentRules() },
        Cultures = Open.Cultures.Values.Select(culture => culture with { Customs = culture.Id == "base:celtic" ? [new CustomDef(Fierce), new CustomDef(Armoured, UnitRole.Cavalry)] : null })
            .ToFrozenDictionary(culture => culture.Id),
        Races = Open.Races.Values.Select(race => race with { Deeper = race.Id == "base:elf" ? [Twice, Thrice] : null }).ToFrozenDictionary(race => race.Id),
    };

    private static readonly FactionDef Celts = Open.Factions["base:order"] with { Culture = "base:celtic", Races = ["base:human", "base:elf", "base:elf"] };
    private static readonly FactionDef Norse = Celts with { Culture = "base:norse", Races = ["base:human", "base:human", "base:human"] };

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_custom_concerns_all_conventional_troops_or_only_those_of_one_role()
    {
        Assert.Equal([Fierce], Content.ChangesOf(Celts, Content.Units[Infantry]));
        Assert.Equal([Fierce, Armoured], Content.ChangesOf(Celts, Content.Units[Riders]));
        Assert.Empty(Content.ChangesOf(Celts with { Culture = "base:norse" }, Content.Units[Riders]));
    }

    /// <summary>Creatures, outsiders, heroes and mercenaries have none.</summary>
    [Fact]
    public void Only_conventional_troops_have_the_customs_of_a_culture() =>
        Assert.All(Content.Units.Values, unit => Assert.Equal(unit.Conventional, Content.ChangesOf(Celts, unit).Count > 0));

    [Theory]
    [InlineData("elf human dwarf", 0)]
    [InlineData("human elf elf", 200)]
    [InlineData("elf dwarf elf", 200)]
    [InlineData("elf elf elf", 400)]
    [InlineData("human human human", 0)]
    public void Further_picks_of_a_race_change_its_own_troops_and_nobody_else(string races, int attack)
    {
        FactionDef faction = Celts with { Culture = "base:norse", Races = [.. races.Split(' ').Select(race => $"base:{race}")] };
        Assert.Equal(attack, SquadChange.Sum(Content.ChangesOf(faction, Content.Units[Elves])).Attack);
        Assert.Empty(Content.ChangesOf(faction, Content.Units["base:dwarf-archer"]));
        Assert.Empty(Content.ChangesOf(faction, Content.Units[Archers]));
    }

    /// <summary>The faction that a squad fights for decides, also for troops of a race that it has not picked, from a town of others.</summary>
    [Fact]
    public void Squads_fight_by_the_customs_of_the_faction_that_they_fight_for()
    {
        BattleSquad[] celts = [.. Attack(Celts, Player.Nobody).Squads.Where(squad => squad.Side == Battle.Attacker)];
        CheckNumbers(celts[0], new SquadChange());
        CheckNumbers(celts[1], Fierce);
        CheckNumbers(celts[2], SquadChange.Sum([Fierce, Twice]));
        CheckNumbers(celts[3], new SquadChange());

        BattleSquad[] norse = [.. Attack(Norse, Player.Nobody).Squads.Where(squad => squad.Side == Battle.Attacker)];
        Assert.All(norse, squad => CheckNumbers(squad, new SquadChange()));
    }

    [Fact]
    public void Guards_fight_by_the_customs_of_the_owner_of_their_place_and_those_of_nobody_have_none()
    {
        CheckNumbers(Attack(Norse, owner: 1).Squads.Single(squad => squad.Side == Battle.Defender), SquadChange.Sum([Fierce, Armoured]));
        CheckNumbers(Attack(Celts, Player.Nobody).Squads.Single(squad => squad.Side == Battle.Defender), new SquadChange());
    }

    [Fact]
    public void Customs_and_artifacts_add_up()
    {
        const string Banner = "base:war-banner";
        SquadChange banner = Content.Artifacts[Banner].Army!;
        BattleSquad[] squads = [.. Attack(Celts, Player.Nobody, Banner).Squads.Where(squad => squad.Side == Battle.Attacker)];
        CheckNumbers(squads[1], SquadChange.Sum([banner, Fierce]));
        CheckNumbers(squads[3], banner);
    }

    /// <summary>Everybody knows a culture by something else, and it stays small.</summary>
    [Fact]
    public void Every_culture_of_the_open_set_has_customs_of_its_own_that_change_nothing_by_more_than_a_tenth()
    {
        Assert.All(Open.Cultures.Values, culture => Assert.NotEmpty(culture.Customs ?? []));
        Assert.Equal(Open.Cultures.Count, Open.Cultures.Values.Select(culture => string.Join(' ', culture.Customs!)).Distinct().Count());
        Assert.All(Open.Cultures.Values.SelectMany(culture => culture.Customs!), custom => Assert.All(Numbers(custom.Change), number => Assert.InRange(number, -1000, 1000)));
    }

    /// <summary>It has been decided that armour is the same for all races of the open set, so no pick changes it. A pack can do otherwise.</summary>
    [Fact]
    public void Every_race_of_the_open_set_gets_better_with_a_second_pick_and_again_with_a_third_but_its_armour_stays()
    {
        foreach (RaceDef race in Open.Races.Values)
        {
            int[] second = Numbers(race.Deeper![0]);
            int[] third = Numbers(race.Deeper[1]);
            Assert.All(second, number => Assert.InRange(number, 0, 1000));
            Assert.All(second.Zip(third), pair => Assert.InRange(pair.Second, pair.First, 1000));
            Assert.True(second.Sum() > 0 && third.Sum() > second.Sum(), $"{race.Id} should gain something with each pick.");
            Assert.All(race.Deeper, change => Assert.Equal(0, change.Armour));
        }
    }

    /// <summary>Also those of the race whose troops are the ones in the unit files.</summary>
    [Fact]
    public void Further_picks_reach_all_conventional_types_of_every_race()
    {
        foreach (RaceDef race in Open.Races.Values)
        {
            RaceDef other = Open.Races.Values.First(other => other != race);
            UnitDef[] troops = [.. Open.Units.Values.Where(unit => unit.Conventional && unit.Race == race.Id)];
            Assert.Equal(Open.Units.Values.Count(unit => unit.Conventional) / Open.Races.Count, troops.Length);
            foreach (UnitDef unit in troops)
            {
                Assert.DoesNotContain(Open.ChangesOf(Celts with { Races = [race.Id, other.Id, other.Id] }, unit), race.Deeper!.Contains);
                Assert.Contains(race.Deeper![0], Open.ChangesOf(Celts with { Races = [race.Id, other.Id, race.Id] }, unit));
                Assert.Contains(race.Deeper[1], Open.ChangesOf(Celts with { Races = [race.Id, race.Id, race.Id] }, unit));
            }
        }
    }

    [Theory]
    [InlineData("cultures.json", """{ "id": "mod:folk", "name": "Folk", "races": ["base:human"], "customs": [{ "change": { "armour": 301 } }] }""", "mod:folk: customs.armour is 301, outside")]
    [InlineData("cultures.json", """{ "id": "mod:folk", "name": "Folk", "races": ["base:human"], "customs": [{ "role": "creature", "change": { "armour": 3 } }] }""", "mod:folk: customs concern conventional troops")]
    [InlineData("races.json", """{ "id": "base:human", "name": "Human", "deeper": [{ "speed": 100 }] }""", "base:human: deeper needs 2 entries")]
    [InlineData("races.json", """{ "id": "base:human", "name": "Human", "deeper": [{ "speed": 100 }, { "range": 10001 }] }""", "base:human: deeper.range is 10001, outside")]
    public void Customs_that_make_no_sense_say_what_is_wrong(string file, string record, string expected)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(_folder, file), $"[{record}]");
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    /// <summary>All numbers of a change so that more is better, with a point of armour as much as a hundredth of the others.</summary>
    private static int[] Numbers(SquadChange change) => [change.Speed, change.Attack, 100 * change.Armour, -change.Interval, change.Range];

    private static void CheckNumbers(BattleSquad squad, SquadChange change)
    {
        UnitDef unit = squad.Unit;
        Assert.Equal(
            (Changed(unit.Speed, change.Speed), Changed(unit.Melee.Attack, change.Attack), unit.Armour + change.Armour, Changed(unit.Melee.IntervalMs, change.Interval)),
            (squad.Speed, squad.MeleeAttack, squad.Armour, squad.MeleeInterval));

        static int Changed(int value, int share) => FixedMath.ApplyBasisPoints(value, FixedMath.Whole + share);
    }

    /// <summary>A captain, infantry, elves and wolves of these people attack a camp with one squad of riders on guard.</summary>
    /// <param name="owner">Whom the camp belongs to: the second player, who is always a Celt, or nobody.</param>
    private static Battle Attack(FactionDef people, int owner, string? artifact = null)
    {
        MapFile map = CampaignTests.Map(new MapSite("camp", "base:bandit-camp", "Camp", 8, 4, 0, [new SquadSpec(Riders)]));
        Campaign campaign = (map with
        {
            Starts =
            [
                new MapStart(people, 4, 4, [new SquadSpec("base:captain"), new SquadSpec(Infantry), new SquadSpec(Elves), new SquadSpec("base:wolf")]),
                map.Starts[1] with { Faction = map.Starts[1].Faction with { Culture = Celts.Culture } },
            ],
        }).StartCampaign(Content, seed: 1, humanStart: null);
        campaign.State.Artifacts.Clear();
        if (artifact is not null)
        {
            campaign.State.Artifacts.Add(new Artifact { Id = artifact, Bearer = campaign.State.Players[0].Lord });
        }

        campaign.State.Sites[0].Owner = owner;
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(8, 4))).IsDone);
        return campaign.CreatePendingBattle();
    }
}
