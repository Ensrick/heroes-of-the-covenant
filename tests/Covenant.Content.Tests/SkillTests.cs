using System.Collections.Frozen;
using System.Text.Json.Nodes;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What champions learn, what they are best at, and what that does for their army.</summary>
public class SkillTests
{
    private const string Captain = "base:captain";
    private const string Fighting = "base:fighting";
    private const string Archery = "base:archery";
    private const string Protection = "base:protection";
    private const string Logistics = "base:logistics";
    private const string Scouting = "base:scouting";
    private const string Healing = "base:healing";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly SkillRules Rules = Content.Rules.Skills;

    /// <summary>Ids of all that somebody can choose or have as their own. <see cref="StudyTests"/> are about the others.</summary>
    private static readonly string[] Chosen = [.. Content.Skills.Values.Where(skill => !skill.SchoolOnly).Select(skill => skill.Id).Order(StringComparer.Ordinal)];
    private static readonly GridPoint Camp = new(8, 4);

    /// <summary>Two armies that differ only in how well their captain knows a skill, after a night of rest.</summary>
    [Fact]
    public void Every_rank_of_a_skill_does_what_its_numbers_say()
    {
        foreach ((SkillDef skill, int rank) in Content.Skills.Values.SelectMany(skill => Enumerable.Range(1, Rules.OwnRanks), (skill, rank) => (skill, rank)))
        {
            (Campaign with, Campaign without) = (Rested(skill.Id, rank), Rested(skill.Id, 0));
            (Army army, Army other) = (with.State.Armies[0], without.State.Armies[0]);
            Assert.Equal(rank, with.RankOf(army.Squads[0], skill.Id));
            Assert.Equal(rank * skill.March, with.FullMovement(army.Squads) - without.FullMovement(other.Squads));
            Assert.Equal(rank * skill.Sight, SightOf(with) - SightOf(without));
            for (int squad = 0; squad < army.Squads.Count; squad++)
            {
                Assert.Equal(rank * skill.March, army.Squads[squad].Movement - other.Squads[squad].Movement);
                UnitDef unit = Content.Units[army.Squads[squad].Unit];
                int full = unit.Health * unit.Figures;
                Assert.Equal(FixedMath.ApplyBasisPoints(full, Content.Rules.HealingPerTurn + (rank * skill.Healing)), army.Squads[squad].FigureHealth.Sum() - 1);
            }

            BattleSquad[] changed = InBattle(with);
            BattleSquad[] normal = InBattle(without);
            for (int squad = 0; squad < changed.Length; squad++)
            {
                SquadChange change = ChangeOf(skill, rank, changed[squad].Unit, isChampion: squad == 0);
                FactionDef faction = with.State.Players[0].Faction;
                SquadChange others = SquadChange.Sum([.. Content.ChangesOf(faction, changed[squad].Unit), .. Content.KitChangesOf(changed[squad].Unit, faction)]);
                Assert.Equal(Math.Min(change.Armour, Combat.MostArmour - normal[squad].Armour), changed[squad].Armour - normal[squad].Armour);
                Assert.Equal(FixedMath.ApplyBasisPoints(changed[squad].Unit.Melee.Attack, FixedMath.Whole + others.Attack + others.Blows + change.Attack), changed[squad].MeleeAttack);
            }
        }
    }

    /// <summary>So every squad has something from exactly one of them, and which one is worth more depends on the army.</summary>
    [Fact]
    public void Archery_helps_all_who_can_shoot_and_protection_everybody_else()
    {
        string[] units = [Captain, "base:rogue", "base:armoured-archer", "base:mounted-archer", "base:heavy-infantry", "base:light-cavalry"];
        Campaign campaign = Start([.. units.Select(unit => new SquadSpec(unit))]);
        Teach(campaign.State.Armies[0].Squads[1], Healing);
        Teach(campaign.State.Armies[0].Squads[0], Healing);
        BattleSquad[] normal = InBattle(campaign);

        campaign = Start([.. units.Select(unit => new SquadSpec(unit))]);
        Teach(campaign.State.Armies[0].Squads[1], Healing);
        Teach(campaign.State.Armies[0].Squads[0], Healing, Archery, Protection);
        BattleSquad[] taught = InBattle(campaign);
        Assert.Equal(units.Length, taught.Length);
        foreach ((BattleSquad with, BattleSquad without) in taught.Zip(normal))
        {
            bool canShoot = with.Unit.Ranged is not null;
            Assert.Equal((canShoot, !canShoot), (with.MeleeAttack > without.MeleeAttack, with.Armour > without.Armour));
            Assert.Equal(canShoot, with.RangedAttack > without.RangedAttack);
        }

        Assert.Equal(3, taught.Count(squad => squad.Unit.Ranged is not null));
    }

    [Fact]
    public void Of_each_skill_only_the_best_in_an_army_counts()
    {
        Campaign campaign = Start([new SquadSpec(Captain), new SquadSpec("base:warrior"), new SquadSpec("base:light-cavalry")]);
        List<Squad> squads = campaign.State.Armies[0].Squads;
        int alone = squads.Min(squad => Content.Units[squad.Unit].March);
        Teach(squads[0], Logistics, Logistics);
        Teach(squads[1], Protection, Logistics);
        Assert.Equal(alone + (2 * Content.Skills[Logistics].March), campaign.FullMovement(squads));
        Assert.Equal([new KnownSkill(Content.Skills[Logistics], 2, squads[0].Id), new KnownSkill(Content.Skills[Protection], 1, squads[1].Id)], campaign.SkillsOf(squads));

        // Whoever marches off takes along what they know, and those who stay go on with what is left.
        Assert.Equal(Content.Units[squads[1].Unit].March + Content.Skills[Logistics].March, campaign.FullMovement([squads[1]]));
        Assert.Equal(Content.Units[squads[2].Unit].March, campaign.FullMovement([squads[2]]));

        // Different skills add up, and so does an artifact.
        campaign.State.Artifacts.Add(new Artifact { Id = "base:light-boots", Bearer = squads[1].Id });
        Assert.Equal(alone + (2 * Content.Skills[Logistics].March) + Content.Artifacts["base:light-boots"].March, campaign.FullMovement(squads));
    }

    /// <summary>It helps nobody else, so it does not matter that somebody else knows it too.</summary>
    [Fact]
    public void Everybody_who_knows_how_to_fight_does()
    {
        Campaign campaign = Start([new SquadSpec(Captain), new SquadSpec("base:warrior"), new SquadSpec("base:heavy-infantry")]);
        List<Squad> squads = campaign.State.Armies[0].Squads;
        Teach(squads[0], Fighting, Fighting);
        Teach(squads[1], Healing, Fighting);
        BattleSquad[] fighting = InBattle(campaign);
        int each = Content.Skills[Fighting].Bearer!.Attack;
        Assert.Equal(FixedMath.ApplyBasisPoints(fighting[0].Unit.Melee.Attack, FixedMath.Whole + (2 * each)), fighting[0].MeleeAttack);
        Assert.Equal(FixedMath.ApplyBasisPoints(fighting[1].Unit.Melee.Attack, FixedMath.Whole + each), fighting[1].MeleeAttack);
        SquadChange shields = SquadChange.Sum(Content.KitChangesOf(fighting[2].Unit, campaign.State.Players[0].Faction));
        Assert.Equal(fighting[2].Unit.Armour + shields.Armour, fighting[2].Armour);
    }

    [Fact]
    public void Scouts_find_more_gold_in_what_they_take_with_and_without_a_fight()
    {
        const int Gold = 200;
        foreach (string? guard in (string?[])[null, "base:goblin"])
        {
            Campaign campaign = Start([new SquadSpec(Captain, 5), new SquadSpec("base:heavy-cavalry", 5)], Lair(Gold, guard));
            Teach(campaign.State.Armies[0].Squads[0], Scouting, Scouting);
            int before = campaign.State.Players[0].Gold;
            Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, Camp)).IsDone);
            IReadOnlyList<CampaignEvent> events = guard is null ? [] : campaign.Execute(new FightAutomatically()).Events;
            int expected = Gold + FixedMath.ApplyBasisPoints(Gold, 2 * Content.Skills[Scouting].Loot);
            Assert.True(expected > Gold);
            Assert.Equal(expected, campaign.State.Players[0].Gold - before);
            Assert.All(events.OfType<BattleResolved>(), battle => Assert.Equal(expected, battle.Loot));
            Assert.Equal(0, campaign.State.Sites[0].Loot);
        }
    }

    [Fact]
    public void Every_level_brings_a_choice_until_there_is_nothing_left_to_learn()
    {
        Campaign campaign = Start([new SquadSpec(Captain), new SquadSpec("base:heavy-infantry", 5)]);
        Squad captain = campaign.State.Armies[0].Squads[0];
        Teach(captain, Healing);
        Assert.Equal((0, 0), (campaign.ChoicesLeft(captain), campaign.ChoicesLeft(campaign.State.Armies[0].Squads[1])));
        Assert.Equal("refusal.nothing-to-learn", Learn(captain, Archery));

        captain.Level = 4;
        Assert.Equal(3, campaign.ChoicesLeft(captain));
        Assert.Equal(new SkillLearned(0, captain.Id, Archery, 1), campaign.Execute(new LearnSkill(captain.Id, Archery)).Events.OfType<SkillLearned>().Single());
        Assert.Null(Learn(captain, Archery));
        Assert.Equal("refusal.nothing-to-learn", Learn(captain, Archery));
        Assert.Equal(1, campaign.ChoicesLeft(captain));

        // Only what is their own has a third rank, and they knew the first one already.
        captain.Level = 100;
        Assert.Null(Learn(captain, Healing));
        Assert.Null(Learn(captain, Healing));
        Assert.Equal((Rules.OwnRanks, Rules.Ranks), (campaign.RankOf(captain, Healing), campaign.RankOf(captain, Archery)));
        Assert.DoesNotContain(campaign.LearnableBy(captain), skill => skill.Id is Archery or Healing);
        while (campaign.ChoicesLeft(captain) > 0)
        {
            Assert.Null(Learn(captain, campaign.LearnableBy(captain)[0].Id));
        }

        Assert.Empty(campaign.LearnableBy(captain));
        Assert.Equal(((Chosen.Length - 1) * Rules.Ranks) + Rules.OwnRanks - 1, captain.Skills.Count);

        string? Learn(Squad squad, string skill) => campaign.Execute(new LearnSkill(squad.Id, skill)).Refusal;
    }

    /// <summary>A small army that beats a large one can bring somebody several levels at once. Nothing of that is lost, and nobody chooses for a person.</summary>
    [Fact]
    public void Three_levels_in_one_battle_are_three_choices()
    {
        Campaign campaign = Start([new SquadSpec(Captain), new SquadSpec("base:heavy-cavalry", 5)], rival: new SquadSpec("base:goblin"));
        Squad captain = campaign.State.Armies[0].Squads[0];
        captain.Experience = Combat.ExperienceFor(Content.Rules, 4) - 1;
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
        Assert.Contains(new SquadLevelled(captain.Id, 4), campaign.Execute(new FightAutomatically()).Events);
        Assert.Equal((3, 0), (campaign.ChoicesLeft(captain), captain.Skills.Count));
    }

    /// <summary>Whoever moves first has never begun a turn, and all others have. Both get what their champions know once.</summary>
    [Fact]
    public void Everybody_goes_as_far_on_the_first_turn_as_on_any_other()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec(Captain), new SquadSpec("base:heavy-infantry")], [new SquadSpec("base:warlord")], distance: 24);
        Campaign campaign = map.StartCampaign(WithOnly(Content.Skills[Logistics]), 1, humanStart: 0);
        foreach (int player in (int[])[0, 1, Player.Nobody, 0])
        {
            Assert.Equal(player, campaign.State.ActivePlayer);
            foreach (List<Squad> squads in campaign.State.Armies.Where(army => army.Owner == player).Select(army => army.Squads))
            {
                Assert.Equal(squads.Min(squad => Content.Units[squad.Unit].March) + Content.Skills[Logistics].March, campaign.FullMovement(squads));
                Assert.Equal(campaign.FullMovement(squads), CampaignView.MovementLeft(squads));
            }

            campaign.Execute(new EndTurn());
        }
    }

    /// <summary>The open set has no such skill, but a pack can bring one.</summary>
    [Fact]
    public void Mana_from_a_skill_is_for_everybody_who_casts_and_knows_it()
    {
        SkillDef calm = new("mod:calm", "Calm", Mana: 30);
        Campaign campaign = CampaignTests.Duel([new SquadSpec("base:mage"), new SquadSpec("base:mage"), new SquadSpec(Captain), new SquadSpec("base:archer")], [new SquadSpec("base:warlord")], distance: 24)
            .StartCampaign(WithOnly(calm), 1, humanStart: 0);
        List<Squad> squads = campaign.State.Armies[0].Squads;
        squads[0].Skills.Add(calm.Id);
        CampaignTests.PlayRound(campaign);
        Assert.Equal([2 * calm.Mana, calm.Mana, 0, 0], squads.Select(squad => squad.Mana - Combat.ManaOf(Content.Rules, Content.Units[squad.Unit], squad.Level, lent: 0)));
        Assert.True(calm.HelpsAlone && Content.Skills[Fighting].HelpsAlone && !Content.Skills[Archery].HelpsAlone);
    }

    [Fact]
    public void Only_a_champion_of_ones_own_can_learn_and_a_refusal_changes_nothing()
    {
        Campaign campaign = Start([new SquadSpec(Captain, 2), new SquadSpec("base:heavy-infantry", 2)]);
        (List<Squad> ours, List<Squad> theirs) = (campaign.State.Armies[0].Squads, campaign.State.Armies[1].Squads);
        theirs[0].Level = 2;
        ulong before = campaign.State.Hash();
        Assert.Equal("refusal.cannot-learn", campaign.Execute(new LearnSkill(theirs[0].Id, Archery)).Refusal);
        Assert.Equal("refusal.cannot-learn", campaign.Execute(new LearnSkill(ours[1].Id, Archery)).Refusal);
        Assert.Equal("refusal.cannot-learn", campaign.Execute(new LearnSkill(12345, Archery)).Refusal);
        Assert.Equal("refusal.nothing-to-learn", campaign.Execute(new LearnSkill(ours[0].Id, "mod:cooking")).Refusal);
        Assert.Equal(before, campaign.State.Hash());
    }

    [Fact]
    public void Champions_of_one_side_differ_as_long_as_there_are_skills_left()
    {
        for (ulong seed = 1; seed <= 5; seed++)
        {
            Campaign campaign = Start([.. Enumerable.Repeat(new SquadSpec(Captain), Chosen.Length), new SquadSpec("base:heavy-infantry")], seed: seed);
            List<Squad> squads = campaign.State.Armies[0].Squads;
            Assert.Equal(Chosen, squads.SkipLast(1).Select(squad => squad.Specialization).Order(StringComparer.Ordinal));
            Assert.All(squads.SkipLast(1), squad => Assert.Equal(1, campaign.RankOf(squad, squad.Specialization!)));
            Assert.Null(squads[^1].Specialization);
        }

        string[] first = [.. Enumerable.Range(1, 30).Select(seed => Start([new SquadSpec(Captain)], seed: (ulong)seed).State.Armies[0].Squads[0].Specialization!)];
        Assert.Equal(Chosen.Length, first.Distinct().Count());
    }

    /// <summary>The first lord, recruits, and those who come by the plan of a map. <see cref="CaptiveTests"/> look at captives.</summary>
    [Fact]
    public void Whoever_joins_has_a_specialization_from_the_first_day()
    {
        MapEvent help = new("help", "Help", 4, 5, new EventCause(Player: 0, Turn: 2), new EventEffect("Here we are.", Troops: [new SquadSpec("base:mage", 4)]));
        MapFile map = CampaignTests.Map(new MapSite("town", "base:capital", "Town", 4, 4, 0, [])) with { Events = [help] };
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [new SquadSpec(Captain)] }, map.Starts[1]] }).StartCampaign(Content, 1, humanStart: 0);
        campaign.GiveGold(0, 10_000);
        Site town = campaign.State.Sites[0];
        UnitDef hero = campaign.RecruitsAt(town).First(unit => unit.District is not null && unit.Id != "base:mage");
        town.Buildings.AddRange(Content.Buildings.Values.Where(building => building.District == hero.District).Select(building => building.Id).Except(town.Buildings));
        Assert.True(campaign.Execute(new RecruitSquad(town.Id, hero.Id)).IsDone);
        CampaignTests.PlayRound(campaign);
        Squad[] champions = [.. campaign.ChampionsOf(0)];
        Assert.Equal(3, champions.Length);
        Assert.Equal(3, champions.Select(squad => squad.Specialization).OfType<string>().Distinct().Count());

        // Whoever joins at a higher level has all of its choices still open.
        Assert.Equal(3, campaign.ChoicesLeft(champions.Single(squad => squad.Unit == "base:mage")));
    }

    [Fact]
    public void The_computer_learns_at_once_and_never_for_a_person()
    {
        HashSet<string> chosen = [];
        for (ulong seed = 1; seed <= 12; seed++)
        {
            Campaign campaign = Start([new SquadSpec(Captain, 4), new SquadSpec("base:heavy-infantry")], seed: seed, rival: new SquadSpec("base:warlord", 4));
            Squad rival = campaign.State.Armies[1].Squads[0];
            Assert.Equal(3, campaign.ChoicesLeft(rival));
            campaign.Execute(new EndTurn());
            IReadOnlyList<CampaignEvent> events = CampaignTests.PlayOthers(campaign);
            Assert.Equal(3, events.OfType<SkillLearned>().Count(learned => learned.Player == 1));
            Assert.Equal((0, 3), (campaign.ChoicesLeft(rival), campaign.ChoicesLeft(campaign.State.Armies[0].Squads[0])));
            Assert.Empty(campaign.State.Armies[0].Squads[0].Skills);
            chosen.UnionWith(rival.Skills);
        }

        Assert.True(chosen.Count >= 4, $"It only ever chose {string.Join(" and ", chosen)}.");
    }

    /// <summary>What it draws by is worth more the more squads there are that gain from it, and nothing if somebody knows it already.</summary>
    [Fact]
    public void The_computer_wants_what_helps_the_army_that_the_champion_is_in()
    {
        // Even an army of infantry wants Protection only one time in six, so it takes many games to tell more from less.
        string[] forShooters = ChosenBy("base:armoured-archer");
        string[] forInfantry = ChosenBy("base:light-infantry");
        Assert.InRange(TimesOf(Archery, forShooters), (2 * TimesOf(Archery, forInfantry)) + 1, forShooters.Length);
        Assert.InRange(TimesOf(Protection, forInfantry), (2 * TimesOf(Protection, forShooters)) + 1, forInfantry.Length);

        // The other captain knows both ranks of everything but fighting.
        Campaign campaign = Start([new SquadSpec(Captain, 2), new SquadSpec(Captain)]);
        List<Squad> squads = campaign.State.Armies[0].Squads;
        Teach(squads[0], Healing);
        Teach(squads[1], Scouting, Archery, Archery, Protection, Protection, Logistics, Logistics, Scouting, Scouting, Healing, Healing);
        Assert.Equal(new LearnSkill(squads[0].Id, Fighting), CampaignAi.Decide(campaign.ViewOf(0)));

        // A report can tell it what to leave out.
        Assert.Equal(new LearnSkill(squads[0].Id, Logistics), CampaignAi.Decide(campaign.ViewOf(0), learns: skill => skill.Id == Logistics));
        Assert.IsNotType<LearnSkill>(CampaignAi.Decide(campaign.ViewOf(0), learns: _ => false));

        static string[] ChosenBy(string troops) => [.. Enumerable.Range(1, 200).Select(seed =>
        {
            Campaign campaign = Start([new SquadSpec(Captain, 2), .. Enumerable.Repeat(new SquadSpec(troops), 6)], seed: (ulong)seed);
            return CampaignAi.Decide(campaign.ViewOf(0)) is LearnSkill lesson ? lesson.Skill : string.Empty;
        })];

        static int TimesOf(string skill, string[] chosen) => chosen.Count(other => other == skill);
    }

    [Fact]
    public void The_same_seed_and_the_same_choices_give_the_same_game()
    {
        ulong[] hashes = [.. Enumerable.Range(0, 2).Select(_ =>
        {
            Campaign campaign = CampaignTests.Duel([new SquadSpec(Captain, 5), new SquadSpec("base:archer")], [new SquadSpec("base:warlord", 5), new SquadSpec("base:goblin")], distance: 24)
                .StartCampaign(Content, 7, humanStart: null);
            int learned = 0;
            for (int turn = 0; turn < 30 && campaign.State.Winner is null; turn++)
            {
                learned += CampaignAi.PlayTurn(campaign).OfType<SkillLearned>().Count();
            }

            Assert.True(learned >= 8, $"They have learned only {learned} times.");
            return campaign.State.Hash();
        })];
        Assert.Equal(hashes[0], hashes[1]);
    }

    /// <summary>Like the level of a squad: what is in sight is as it is, and what is not is as it was.</summary>
    [Fact]
    public void Whoever_sees_a_champion_sees_what_they_know()
    {
        Campaign campaign = Start([new SquadSpec(Captain)], rival: new SquadSpec("base:warlord", 3));
        (Squad ours, Squad theirs) = (campaign.State.Armies[0].Squads[0], campaign.State.Armies[1].Squads[0]);
        Teach(ours, Fighting);
        Teach(theirs, Archery, Protection);
        PlayerView view = campaign.ViewOf(0);
        Assert.Equal([Archery, Protection], view.SkillsOf(view.State.Armies.Single(army => army.Owner == 1).Squads).Select(known => known.Skill.Id));

        // Any command makes everybody look around, and then the rival leaves and learns something else.
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(5, 4)));
        campaign.State.Armies[1].Position = new GridPoint(28, 28);
        theirs.Skills.Add(Healing);
        Squad remembered = campaign.ViewOf(0).OutOfSight.Single().Squads.Single();
        Assert.Equal(Archery, remembered.Specialization);
        Assert.Equal([Protection], remembered.Skills);
    }

    [Fact]
    public void A_save_from_before_there_were_skills_brings_every_choice()
    {
        string file = Path.Combine(Path.GetTempPath(), $"covenant-{Guid.NewGuid():N}.json");
        MapFile map = CampaignTests.Duel([new SquadSpec(Captain, 3), new SquadSpec("base:archer")], [new SquadSpec("base:warlord", 2)], distance: 24);
        Campaign campaign = map.StartCampaign(Content, 3, humanStart: 0);
        try
        {
            campaign.Execute(new LearnSkill(campaign.State.Armies[0].Squads[0].Id, Archery));
            SaveFile.Write(file, map, campaign.State);
            Assert.Equal(campaign.State.Hash(), SaveFile.Load(file, Content).Campaign.State.Hash());

            JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
            foreach (JsonNode? squad in save["state"]!["armies"]!.AsArray().SelectMany(army => army!["squads"]!.AsArray()))
            {
                Assert.True(squad!.AsObject().Remove("specialization") && squad.AsObject().Remove("skills"));
            }

            File.WriteAllText(file, save.ToJsonString());
            Campaign older = SaveFile.Load(file, Content).Campaign;
            Assert.Equal([2, 1], older.State.Armies.Select(army => older.ChoicesLeft(army.Squads[0])));
            Assert.All(older.State.Armies, army => Assert.NotNull(army.Squads[0].Specialization));

            Assert.Contains("no loaded pack provides the skill 'mod:cooking'", Spoiled(squads => squads[0].Skills.Add("mod:cooking")), StringComparison.Ordinal);
            Assert.Contains("no loaded pack provides the skill 'mod:cooking'", Spoiled(squads => squads[0].Specialization = "mod:cooking"), StringComparison.Ordinal);
            Assert.Contains("only champions learn any", Spoiled(squads => squads[1].Skills.Add(Archery)), StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(file);
        }

        string Spoiled(Action<List<Squad>> spoil)
        {
            Campaign broken = map.StartCampaign(Content, 3, humanStart: 0);
            spoil(broken.State.Armies[0].Squads);
            SaveFile.Write(file, map, broken.State);
            return Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message;
        }
    }

    /// <summary>A pack can leave them out. Then nobody has any, and the computer plays as if there never were any.</summary>
    [Fact]
    public void A_game_without_skills_has_none()
    {
        Campaign campaign = CampaignTests.Duel([new SquadSpec(Captain, 5)], [new SquadSpec("base:warlord", 5)], distance: 24).StartCampaign(TestContent.WithoutSkills, 1, humanStart: null);
        for (int turn = 0; turn < 60 && campaign.State.Winner is null; turn++)
        {
            Assert.All(campaign.State.Armies.SelectMany(army => army.Squads), squad => Assert.Equal((null, 0, 0), (squad.Specialization, squad.Skills.Count, campaign.ChoicesLeft(squad))));
            Assert.Empty(CampaignAi.PlayTurn(campaign).OfType<SkillLearned>());
        }
    }

    private static Campaign Start(IReadOnlyList<SquadSpec> squads, MapSite? site = null, ulong seed = 1, SquadSpec? rival = null)
    {
        // Large enough that nobody sees around the world.
        MapFile map = CampaignTests.Duel(squads, [rival ?? new SquadSpec("base:warlord")], distance: 6) with { Rows = [.. Enumerable.Repeat(new string('.', 64), 64)] };
        return (site is null ? map : map with { Sites = [site] }).StartCampaign(Content, seed, humanStart: 0);
    }

    /// <summary>With a single skill it is everybody's specialization.</summary>
    private static GameContent WithOnly(SkillDef skill) => Content with { Skills = new[] { skill }.ToFrozenDictionary(other => other.Id) };

    private static MapSite Lair(int loot, string? guard) => new("camp", "base:bandit-camp", "Camp", Camp.X, Camp.Y, loot, guard is null ? [] : [new SquadSpec(guard)]);

    private static void Teach(Squad champion, string own, params string[] learned)
    {
        champion.Specialization = own;
        champion.Skills.Clear();
        champion.Skills.AddRange(learned);
    }

    /// <summary>A badly wounded army that has slept, led by a captain who knows nothing but this skill, or not even that.</summary>
    private static Campaign Rested(string skill, int rank)
    {
        GameContent content = Content with { Skills = Content.Skills.Values.Where(other => other.Id == skill && rank > 0).Select(other => other with { SchoolOnly = false }).ToFrozenDictionary(other => other.Id) };
        MapFile map = CampaignTests.Duel(
            [new SquadSpec(Captain), new SquadSpec("base:rogue"), new SquadSpec("base:heavy-infantry"), new SquadSpec("base:armoured-archer")], [new SquadSpec("base:warlord")], distance: 6);
        Campaign campaign = (map with { Rows = [.. Enumerable.Repeat(new string('.', 64), 64)] }).StartCampaign(content, 1, humanStart: 0);
        List<Squad> squads = campaign.State.Armies[0].Squads;

        // Everybody has to have something of their own, and there is only one skill. So the rogue has it too, but knows it no better.
        if (rank > 0)
        {
            Assert.Equal((skill, skill), (squads[0].Specialization, squads[1].Specialization));
            squads[0].Skills.AddRange(Enumerable.Repeat(skill, rank - 1));
        }

        foreach (Squad squad in squads)
        {
            squad.FigureHealth.Clear();
            squad.FigureHealth.Add(1);
        }

        CampaignTests.PlayRound(campaign);
        return campaign;
    }

    /// <summary>What this many ranks of the captain change about a squad. The rogue beside them knows only the first rank, and needs it only for themselves.</summary>
    private static SquadChange ChangeOf(SkillDef skill, int rank, UnitDef unit, bool isChampion) => SquadChange.Sum(
    [
        .. Enumerable.Repeat(skill.Army, skill.Shoots is null || skill.Shoots == unit.Ranged is not null ? rank : 0).OfType<SquadChange>(),
        .. Enumerable.Repeat(skill.Bearer, isChampion ? rank : unit.Role == UnitRole.Champion ? 1 : 0).OfType<SquadChange>(),
    ]);

    /// <summary>How far the first army sees, in movement points.</summary>
    private static int SightOf(Campaign campaign) => Torus.StraightStep * Enumerable.Range(0, 32).Last(distance => campaign.Sees(0, new GridPoint(4, 4 + distance)));

    private static BattleSquad[] InBattle(Campaign campaign)
    {
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
        return [.. campaign.CreatePendingBattle().Squads.Where(squad => squad.Side == Battle.Attacker)];
    }
}
