using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What champions study at the schools of guilds, and what ends it. The rules are in docs/design/settlements.md, "Schools".</summary>
public sealed class StudyTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Warrior = "base:warrior";
    private const string Rogue = "base:rogue";
    private const string Mage = "base:mage";
    private const string Infantry = "base:heavy-infantry";
    private const string Fighting = "base:fighting";
    private const string Protection = "base:protection";
    private const string Logistics = "base:logistics";
    private const string Archery = "base:archery";
    private const string Healing = "base:healing";
    private const string Concentration = "base:concentration";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly StudyRules Rules = Content.Rules.Studies;
    private static readonly int Ranks = Content.Rules.Skills.Ranks;
    private static readonly int OwnRanks = Content.Rules.Skills.OwnRanks;
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);
    private static readonly string[] Academy = StepsOf("base:warriors-guild");
    private static readonly string[] Rogues = StepsOf("base:thieves-guild");
    private static readonly string[] Mages = StepsOf("base:mages-guild");

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-studies-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Gold now, the rank some turns later, and until then they stay with the others and lose nothing.</summary>
    [Fact]
    public void A_champion_learns_a_rank_for_gold_and_time()
    {
        Campaign campaign = Start([Captain, Infantry], Academy[0]);
        (Site home, Squad captain) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads[0]);
        StudyOffer offer = campaign.StudyAt(home, captain, Content.Skills[Logistics]);
        Assert.Equal(new StudyOffer(Content.Skills[Logistics], 1, Rules.First, Rules.Turns, null), offer);
        int march = campaign.FullMovement([captain]);
        CommandResult result = campaign.Execute(new StudySkill("home", captain.Id, Logistics));
        int until = campaign.State.Turn + Rules.Turns;
        Assert.Equal([new StudyBegan(0, "home", captain.Id, Logistics, until)], result.Events);
        Assert.Equal(new Study("home", Logistics, until, Rules.First), captain.Study);
        Assert.Equal(10_000 - Rules.First, campaign.State.Players[0].Gold);
        Assert.Equal("refusal.studying", campaign.Execute(new StudySkill("home", captain.Id, Protection)).Refusal);
        for (int turn = 1; turn < Rules.Turns; turn++)
        {
            Assert.DoesNotContain(CampaignTests.PlayRound(campaign), happened => happened is StudyFinished or StudyEnded);
            Assert.Equal((0, march), (campaign.RankOf(captain, Logistics), captain.Movement));
        }

        // They know it from the morning on, so they march farther on the same day.
        Assert.Contains(new StudyFinished(0, "home", captain.Id, Logistics, 1), CampaignTests.PlayRound(campaign));
        Assert.Null(captain.Study);
        Assert.Equal([Logistics], captain.Studied);
        Assert.Equal((1, march + Content.Skills[Logistics].March), (campaign.RankOf(captain, Logistics), captain.Movement));
    }

    /// <summary>A further rank is cheaper than a new skill, and everything costs more for whoever has studied before.</summary>
    [Fact]
    public void Nobody_learns_everything_because_each_rank_costs_more()
    {
        Campaign campaign = Start([Captain], Academy);
        (Site home, Squad captain) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads[0]);
        captain.Skills.Add(Fighting);
        Assert.Equal((Rules.First, Rules.Next), (PriceOf(Protection), PriceOf(Fighting)));
        Study(campaign, captain, Protection);
        Assert.Equal((Rules.Next + Rules.More, Rules.First + Rules.More, Rules.Next + Rules.More), (PriceOf(Protection), PriceOf(Logistics), PriceOf(Fighting)));
        Study(campaign, captain, Protection);
        Assert.Equal((Rules.Next + (2 * Rules.More), Rules.First + (2 * Rules.More)), (PriceOf(Protection), PriceOf(Logistics)));

        int PriceOf(string skill) => campaign.StudyAt(home, captain, Content.Skills[skill]).Price;
    }

    /// <summary>What they choose at new levels stays as much as it was, and both add up.</summary>
    [Fact]
    public void Studied_ranks_add_to_chosen_ones_and_take_no_choice_away()
    {
        Campaign campaign = Start([Captain], Academy[0]);
        Squad captain = campaign.State.Armies[0].Squads[0];
        captain.Level = 4;
        Study(campaign, captain, Protection);
        Assert.Equal(3, campaign.ChoicesLeft(captain));
        Assert.Equal(new SkillLearned(0, captain.Id, Protection, 2), campaign.Execute(new LearnSkill(captain.Id, Protection)).Events[0]);
        Assert.Equal((2, 2), (campaign.RankOf(captain, Protection), campaign.ChoicesLeft(captain)));
        Assert.DoesNotContain(Content.Skills[Protection], campaign.LearnableBy(captain));
        Assert.Equal("refusal.nothing-to-learn", campaign.Execute(new LearnSkill(captain.Id, Protection)).Refusal);
        Assert.Contains(Protection, campaign.SkillsOf([captain]).Select(known => known.Skill.Id));
    }

    /// <summary>A rank that has been paid is as good as learned, so a new level offers nothing that would make it worth nothing.</summary>
    [Fact]
    public void Nobody_pays_for_a_rank_that_they_have_or_cannot_use()
    {
        Campaign campaign = Start([Captain], Academy[0], Academy[1]);
        (Site home, Squad captain) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads[0]);
        captain.Level = 3;
        captain.Skills.Add(Protection);
        Assert.True(campaign.Execute(new StudySkill("home", captain.Id, Protection)).IsDone);
        Assert.DoesNotContain(Content.Skills[Protection], campaign.LearnableBy(captain));
        Assert.Equal("refusal.nothing-to-learn", campaign.Execute(new LearnSkill(captain.Id, Protection)).Refusal);
        Wait(campaign);
        Assert.Equal(Ranks, campaign.RankOf(captain, Protection));

        // Only the last step teaches more than two ranks of what is not their own.
        ulong before = campaign.State.Hash();
        Assert.Equal(new StudyOffer(Content.Skills[Protection], Ranks, 0, 0, "refusal.needs-masters"), campaign.StudyAt(home, captain, Content.Skills[Protection]));
        Assert.Equal("refusal.needs-masters", campaign.Execute(new StudySkill("home", captain.Id, Protection)).Refusal);
        Assert.Equal(before, campaign.State.Hash());

        // Three choices of one skill are still not more than two ranks, and nobody loses what a master has taught them.
        home.Buildings.Add(Academy[2]);
        Study(campaign, captain, Protection);
        Assert.Equal((OwnRanks, OwnRanks), (campaign.RankOf(captain, Protection), campaign.HighestRankOf(captain, Protection)));
        Assert.Equal("refusal.nothing-more", campaign.StudyAt(home, captain, Content.Skills[Protection]).Refusal);
    }

    /// <summary>Of what is their own they know three ranks in any case, so they need no masters for it.</summary>
    [Fact]
    public void The_own_skill_is_studied_to_the_end_at_the_first_step()
    {
        Campaign campaign = Start([Captain], Academy[0]);
        (Site home, Squad captain) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads[0]);
        captain.Specialization = Protection;
        Study(campaign, captain, Protection);
        Study(campaign, captain, Protection);
        Assert.Equal(OwnRanks, campaign.RankOf(captain, Protection));
        Assert.Equal("refusal.nothing-more", campaign.StudyAt(home, captain, Content.Skills[Protection]).Refusal);
    }

    /// <summary>Captains and warlords come without a guild, and the warriors take them in. Nobody studies at the school of others.</summary>
    [Fact]
    public void Everybody_studies_at_the_school_of_their_own_guild()
    {
        Campaign campaign = Start([Captain, Warrior, Rogue, Mage, Infantry], [.. Academy, .. Rogues, .. Mages]);
        (Site home, List<Squad> squads) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads);
        Assert.Equal(squads.Take(4), campaign.StudentsAt(home));
        Assert.Equal([Fighting, Logistics, Protection], Taught(squads[0]));
        Assert.Equal(Taught(squads[0]), Taught(squads[1]));
        Assert.Equal([Archery, "base:scouting"], Taught(squads[2]));
        Assert.Equal([Concentration, Healing], Taught(squads[3]));
        Assert.Equal("refusal.not-taught", campaign.Execute(new StudySkill("home", squads[1].Id, Archery)).Refusal);
        Assert.Equal("refusal.not-taught", campaign.Execute(new StudySkill("home", squads[1].Id, "mod:cooking")).Refusal);
        Assert.Equal("refusal.cannot-learn", campaign.Execute(new StudySkill("home", squads[4].Id, Protection)).Refusal);
        home.Buildings.RemoveAll(Academy.Contains);
        Assert.Equal(squads.Skip(2).Take(2), campaign.StudentsAt(home));
        Assert.Equal("refusal.no-school", campaign.Execute(new StudySkill("home", squads[1].Id, Protection)).Refusal);

        string[] Taught(Squad squad) => [.. campaign.StudiesAt(home, squad).Select(offer => offer.Skill.Id)];
    }

    [Fact]
    public void Nobody_studies_where_it_cannot_be_and_a_refusal_changes_nothing()
    {
        Campaign campaign = Start([Captain], Academy);
        (Army army, Site home) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        (int captain, int rival) = (army.Squads[0].Id, campaign.State.Armies[1].Squads[0].Id);
        campaign.State.Sites[1].Buildings.AddRange(Academy);
        ulong before = campaign.State.Hash();
        Refuse("refusal.not-your-place", "away", rival);
        Refuse("refusal.not-your-place", "nowhere", captain);
        Refuse("refusal.not-at-school", "home", rival);
        Refuse("refusal.not-at-school", "home", 12345);
        Assert.Equal(before, campaign.State.Hash());
        campaign.GiveGold(0, Rules.First - 1);
        Refuse("refusal.no-gold", "home", captain);
        campaign.GiveGold(0, 1000);
        home.IsResting = true;
        Refuse("refusal.damaged", "home", captain);
        home.IsResting = false;
        army.Position = new GridPoint(6, 4);
        Refuse("refusal.not-at-school", "home", captain);
        Assert.Equal("refusal.not-at-school", campaign.StudyAt(home, army.Squads[0], Content.Skills[Protection]).Refusal);

        void Refuse(string refusal, string site, int squad) => Assert.Equal(refusal, campaign.Execute(new StudySkill(site, squad, Protection)).Refusal);
    }

    /// <summary>Others can go without them. Whoever marches knows nothing of it afterwards, and the gold is gone.</summary>
    [Fact]
    public void Marching_ends_it_and_the_gold_is_lost()
    {
        Campaign campaign = Start([Captain, Warrior, Infantry], Academy);
        Army army = campaign.State.Armies[0];
        (Squad captain, Squad warrior, Squad infantry) = (army.Squads[0], army.Squads[1], army.Squads[2]);
        Begin(captain, Protection);
        Begin(warrior, Logistics);
        Assert.Equal([infantry], CampaignView.FreeToMarch(army));
        CommandResult result = campaign.Execute(new MoveArmy(army.Id, new GridPoint(6, 4), [infantry.Id]));
        Assert.True(result.IsDone);
        Assert.DoesNotContain(result.Events, happened => happened is StudyEnded);
        Assert.True(captain.Study is not null && warrior.Study is not null);

        result = campaign.Execute(new MoveArmy(army.Id, new GridPoint(5, 4), [warrior.Id]));
        Assert.Contains(new StudyEnded(0, "home", warrior.Id, Logistics, Rules.First), result.Events);
        Assert.True(warrior is { Study: null, Studied.Count: 0 } && captain.Study is not null);
        Assert.Equal(10_000 - (2 * Rules.First), campaign.State.Players[0].Gold);

        // An attack on somebody next to the town takes them away as well, also if they lose it.
        Army rivals = campaign.State.Armies.Single(other => other.Owner == 1);
        rivals.Position = new GridPoint(4, 5);
        rivals.Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:ogre", level: 9));
        Assert.Contains(new StudyEnded(0, "home", captain.Id, Protection, Rules.First), campaign.Execute(new MoveArmy(army.Id, rivals.Position)).Events);

        void Begin(Squad squad, string skill) => Assert.True(campaign.Execute(new StudySkill("home", squad.Id, skill)).IsDone);
    }

    /// <summary>What they know already stays theirs.</summary>
    [Fact]
    public void Losing_the_town_ends_it_and_so_does_death()
    {
        Campaign campaign = Start([Captain, Warrior], Academy);
        (Site home, Squad captain, Squad warrior) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads[0], campaign.State.Armies[0].Squads[1]);
        Study(campaign, captain, Logistics);
        Assert.True(campaign.Execute(new StudySkill("home", captain.Id, Protection)).IsDone);
        Assert.True(campaign.Execute(new StudySkill("home", warrior.Id, Protection)).IsDone);
        home.Owner = 1;
        IReadOnlyList<CampaignEvent> events = campaign.Execute(new EndTurn()).Events;
        Assert.Equal([captain.Id, warrior.Id], events.OfType<StudyEnded>().Select(ended => ended.Squad));
        Assert.Null(captain.Study);
        Assert.Equal([Logistics], captain.Studied);

        // Whoever falls takes along what they know, and nothing that they were only studying.
        campaign = Start([Captain, Warrior], Academy);
        (home, captain) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads[0]);
        Study(campaign, captain, Logistics);
        Assert.True(campaign.Execute(new StudySkill("home", captain.Id, Protection)).IsDone);
        home.Home.Clear();
        home.Guards.Clear();
        campaign.State.Armies[0].Squads.ForEach(squad => squad.FigureHealth[0] = 1);

        // Another army keeps the player in the game, or nothing would be left of anybody.
        campaign.State.Armies.Add(new Army { Id = campaign.State.TakeId(), Owner = 0, Position = new GridPoint(16, 16), Squads = [Squad.Fresh(Content, campaign.State.TakeId(), "base:light-infantry", level: 1)] });
        Army rivals = campaign.State.Armies[1];
        rivals.Squads.AddRange(Enumerable.Range(0, 5).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:ogre", level: 9)));
        rivals.Position = new GridPoint(5, 4);
        campaign.State.ActivePlayer = 1;
        rivals.Squads.ForEach(squad => squad.Movement = 1000);
        Assert.True(campaign.Execute(new MoveArmy(rivals.Id, home.Position)).IsDone);
        CampaignTests.FightToTheEnd(campaign, Battle.Defender);
        Squad fallen = campaign.State.Players[0].Fallen.Single(entry => entry.Hero.Id == captain.Id).Hero;
        Assert.Null(fallen.Study);
        Assert.Equal([Logistics], fallen.Studied);
        Assert.Equal(1, campaign.RankOf(fallen, Logistics));
    }

    /// <summary>As with everything that is being built there: nobody teaches in a damaged town, and nothing is lost.</summary>
    [Fact]
    public void Damage_to_the_town_makes_it_take_longer()
    {
        DeedRules deeds = Content.Rules.Deeds!;
        GameContent lucky = Content with { Rules = Content.Rules with { Deeds = deeds with { Odds = [10_000] } } };
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { X = Away.X + 1, Y = Away.Y + 1, Squads = [new SquadSpec(Rogue)] }, map.Starts[1] with { Squads = [new SquadSpec(Captain)] }] }).StartCampaign(lucky, seed: 1, humanStart: 0);
        (Army thief, Squad captain) = (campaign.State.Armies[0], campaign.State.Armies[1].Squads[0]);
        captain.Study = new Study("away", Protection, 5, Rules.First);
        string sabotage = Content.Abilities.Values.Single(ability => ability.Deed == DeedKind.Sabotage).Id;
        Assert.Null(campaign.Execute(new DoDeed(thief.Id, thief.Squads[0].Id, sabotage, "away")).Refusal);
        Assert.Equal(new Study("away", Protection, 5 + deeds.SabotagedTurns, Rules.First), captain.Study);
    }

    /// <summary>Whoever sees a champion sees what they know, and not what they are doing at home.</summary>
    [Fact]
    public void Rivals_see_what_a_champion_has_learned_and_not_what_they_study()
    {
        Campaign campaign = Start([Captain], Academy);
        Squad captain = campaign.State.Armies[0].Squads[0];
        Study(campaign, captain, Protection);
        Assert.True(campaign.Execute(new StudySkill("home", captain.Id, Logistics)).IsDone);
        campaign.State.Armies[1].Position = new GridPoint(6, 4);
        campaign.Execute(new ArrangeArmy(campaign.State.Armies[0].Id, captain.Id, 0));
        CampaignTests.PlayRound(campaign);
        Squad seen = campaign.ViewOf(1).FindArmy(campaign.State.Armies[0].Id)!.Squads[0];
        Assert.Equal((null, 1), (seen.Study, campaign.RankOf(seen, Protection)));
        Assert.NotNull(campaign.ViewOf(0).FindArmy(campaign.State.Armies[0].Id)!.Squads[0].Study);
        Assert.True(captain.HasSecrets && !seen.HasSecrets);
    }

    [Fact]
    public void A_save_keeps_all_of_it_and_an_old_one_goes_on()
    {
        Campaign campaign = Start([Captain, Warrior], Academy);
        Squad captain = campaign.State.Armies[0].Squads[0];
        ulong untouched = campaign.State.Hash();
        captain.Studied.Add(Logistics);
        ulong studied = campaign.State.Hash();
        captain.Study = new Study("home", Protection, 3, 150);
        Assert.Equal(3, new[] { untouched, studied, campaign.State.Hash() }.Distinct().Count());
        string file = Path.Combine(_folder, "studies.save.json");
        SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal((captain.Study, 1), (loaded.State.Armies[0].Squads[0].Study, loaded.RankOf(loaded.State.Armies[0].Squads[0], Logistics)));
        Assert.Contains(CampaignTests.PlayRound(loaded).Concat(CampaignTests.PlayRound(loaded)), happened => happened is StudyFinished);

        // Files from before schools say nothing about any of it.
        captain.Study = null;
        captain.Studied.Clear();
        SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
        File.WriteAllText(file, File.ReadAllText(file).Replace("\"studied\": [],", string.Empty, StringComparison.Ordinal).Replace("\"study\": null,", string.Empty, StringComparison.Ordinal));
        Assert.DoesNotContain("\"stud", File.ReadAllText(file).Replace("\"studies\"", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(untouched, loaded.State.Hash());
        CampaignTests.PlayRound(loaded);
    }

    [Fact]
    public void A_save_in_which_somebody_studies_where_they_are_not_is_refused()
    {
        foreach ((Action<Squad, Squad> change, string problem) in ((Action<Squad, Squad>, string)[])
        [
            ((captain, _) => captain.Study = new Study("away", Protection, 3, 150), "studies somewhere else"),
            ((captain, _) => captain.Study = new Study("home", Protection, 100_000, 150), "studies somewhere else"),
            ((captain, _) => captain.Study = new Study("home", "mod:cooking", 3, 150), "no loaded pack provides the skill 'mod:cooking'"),
            ((captain, _) => captain.Studied.Add("mod:cooking"), "no loaded pack provides the skill 'mod:cooking'"),
            ((_, infantry) => infantry.Studied.Add(Protection), "only champions learn any"),
        ])
        {
            Campaign campaign = Start([Captain, Infantry], Academy);
            change(campaign.State.Armies[0].Squads[0], campaign.State.Armies[0].Squads[1]);
            string file = Path.Combine(_folder, "wrong.save.json");
            SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
            Assert.Contains(problem, Assert.ThrowsAny<Exception>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
        }
    }

    /// <summary>Warriors and rogues could do nothing with more mana, so nobody is offered it who does not go to the school of the mages.</summary>
    [Fact]
    public void What_only_schools_teach_is_never_offered_at_a_new_level()
    {
        Campaign campaign = Start([Mage, Captain], Mages[0], Mages[1]);
        Squad mage = campaign.State.Armies[0].Squads[0];
        mage.Level = 3;
        Assert.DoesNotContain(Content.Skills[Concentration], campaign.LearnableBy(mage));
        Assert.Equal("refusal.nothing-to-learn", campaign.Execute(new LearnSkill(mage.Id, Concentration)).Refusal);
        int mana = campaign.FullMana(0, mage);
        Study(campaign, mage, Concentration);
        Assert.Equal(mana + Content.Skills[Concentration].Mana, campaign.FullMana(0, mage));
        Assert.Equal(campaign.FullMana(0, mage), mage.Mana);
        for (ulong seed = 1; seed <= 20; seed++)
        {
            Assert.All(StartWith([Mage, Captain, Rogue], seed).State.Armies[0].Squads, squad => Assert.NotEqual(Concentration, squad.Specialization));
        }
    }

    private static string[] StepsOf(string guild) => [.. Content.Buildings.Values.Where(building => building.IsSchool && building.District == guild).OrderBy(building => building.Tier).Select(building => building.Id)];

    /// <summary>A champion studies one rank from the beginning to the end.</summary>
    private static void Study(Campaign campaign, Squad champion, string skill)
    {
        Assert.Null(campaign.Execute(new StudySkill("home", champion.Id, skill)).Refusal);
        Wait(campaign);
        Assert.Null(champion.Study);
    }

    private static void Wait(Campaign campaign)
    {
        for (int turn = 0; turn < Rules.Turns; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        campaign.GiveGold(0, 10_000);
    }

    /// <summary>
    /// The army of a player stands at its capital, in which these buildings stand. The player has 10,000 gold, and nobody else is near. What
    /// is their own nobody can study at a school here.
    /// </summary>
    private static Campaign Start(IReadOnlyList<string> squads, params string[] buildings)
    {
        Campaign campaign = StartWith(squads, seed: 1);
        campaign.State.Sites[0].Buildings.AddRange(buildings);
        foreach (Squad champion in campaign.State.Armies[0].Squads.Where(squad => squad.Specialization is not null))
        {
            champion.Specialization = champion.Unit == Rogue ? Healing : Archery;
        }

        return campaign;
    }

    private static Campaign StartWith(IReadOnlyList<string> squads, ulong seed)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] }).StartCampaign(Content, seed, humanStart: 0);
        campaign.GiveGold(0, 10_000);
        campaign.State.Travellers.Clear();
        return campaign;
    }
}
