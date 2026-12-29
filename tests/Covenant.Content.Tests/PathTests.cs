using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What champions become besides what they are, how, and what ends it. The rules are in docs/design/settlements.md, "Paths".</summary>
public sealed class PathTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Warrior = "base:warrior";
    private const string Rogue = "base:rogue";
    private const string Mage = "base:mage";
    private const string Infantry = "base:heavy-infantry";
    private const string WarriorAndMage = "base:warrior-and-mage";
    private const string MageAndWarrior = "base:mage-and-warrior";
    private const string RogueAndMage = "base:rogue-and-mage";
    private const string MageAndRogue = "base:mage-and-rogue";
    private const string PureWarrior = "base:warrior";
    private const string PureRogue = "base:rogue";
    private const string PureMage = "base:mage";
    private const string Monument = "base:magic-academy";
    private const string Shared = "base:shared-academy";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly PathRules Rules = Content.Rules.Paths;
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-paths-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Gold now, the first step some turns later, and never another path. Whatever they were before they still are.</summary>
    [Fact]
    public void A_champion_takes_one_path_once_and_for_good()
    {
        Campaign campaign = Start([Warrior, Infantry], Monument, "base:warriors-hall-3");
        (Site home, Squad warrior) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads[0]);
        Goods upkeep = campaign.NeedsOf(0, warrior);
        Assert.Equal(new PathOffer(Content.Paths[WarriorAndMage], Rules.Price, Rules.Turns, null), campaign.PathAt(home, warrior, Content.Paths[WarriorAndMage]));
        Assert.Equal([PureWarrior, WarriorAndMage], campaign.PathsAt(home, warrior).Select(offer => offer.Path.Id));
        CommandResult result = campaign.Execute(new TakePath("home", warrior.Id, WarriorAndMage));
        int until = campaign.State.Turn + Rules.Turns;
        Assert.Equal([new PathBegan(0, "home", warrior.Id, WarriorAndMage, until)], result.Events);
        Assert.Equal(new Study("home", null, until, Rules.Price, WarriorAndMage), warrior.Study);
        Assert.Equal(10_000 - Rules.Price, campaign.State.Players[0].Gold);
        Assert.Equal("refusal.studying", campaign.Execute(new TakePath("home", warrior.Id, PureWarrior)).Refusal);
        for (int turn = 1; turn < Rules.Turns; turn++)
        {
            Assert.DoesNotContain(CampaignTests.PlayRound(campaign), happened => happened is PathTaken or PathEnded);
            Assert.Equal((null, 0), (warrior.Path, warrior.PathStep));
        }

        Assert.Contains(new PathTaken(0, "home", warrior.Id, WarriorAndMage), CampaignTests.PlayRound(campaign));
        Assert.Equal((WarriorAndMage, 1, null), (warrior.Path, warrior.PathStep, warrior.Study));
        Assert.Equal((Warrior, upkeep), (warrior.Unit, campaign.NeedsOf(0, warrior)));
        Assert.Contains("base:tend-the-wounded", Known(campaign, warrior));
        Assert.Empty(campaign.PathsAt(home, warrior));
        Assert.Equal("refusal.has-path", campaign.Execute(new TakePath("home", warrior.Id, PureWarrior)).Refusal);
    }

    [Fact]
    public void Nobody_takes_a_path_where_it_cannot_be_and_a_refusal_changes_nothing()
    {
        Campaign campaign = Start([Warrior, Mage, Infantry], Monument);
        (Army army, Site home) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        (Squad warrior, int rival) = (army.Squads[0], campaign.State.Armies[1].Squads[0].Id);
        campaign.State.Sites[1].Buildings.Add(Monument);
        ulong before = campaign.State.Hash();
        Refuse("refusal.not-your-place", "away", rival, WarriorAndMage);
        Refuse("refusal.not-at-school", "home", rival, WarriorAndMage);
        Refuse("refusal.other-path", "home", warrior.Id, MageAndWarrior);
        Refuse("refusal.other-path", "home", army.Squads[2].Id, WarriorAndMage);
        Refuse("refusal.path-not-taught", "home", warrior.Id, PureWarrior);
        Refuse("refusal.path-not-taught", "home", warrior.Id, "mod:cook");
        Assert.Equal(before, campaign.State.Hash());
        warrior.Level = Rules.Level - 1;
        Refuse("refusal.level-for-path", "home", warrior.Id, WarriorAndMage);
        warrior.Level = Rules.Level;
        campaign.GiveGold(0, Rules.Price - 1);
        Refuse("refusal.no-gold", "home", warrior.Id, WarriorAndMage);
        campaign.GiveGold(0, 1000);
        home.IsResting = true;
        Refuse("refusal.damaged", "home", warrior.Id, WarriorAndMage);
        home.IsResting = false;
        army.Position = new GridPoint(6, 4);
        Refuse("refusal.not-at-school", "home", warrior.Id, WarriorAndMage);

        void Refuse(string refusal, string site, int squad, string path) => Assert.Equal(refusal, campaign.Execute(new TakePath(site, squad, path)).Refusal);
    }

    /// <summary>Each academy serves both of its guilds, and what somebody learns depends on what they were before.</summary>
    [Theory]
    [InlineData(Warrior, WarriorAndMage, Monument, new[] { "base:tend-the-wounded" }, new[] { "base:tend-the-wounded", "base:ward" }, new[] { "base:tend-the-wounded", "base:ward" })]
    [InlineData(Captain, WarriorAndMage, Monument, new[] { "base:tend-the-wounded" }, new[] { "base:tend-the-wounded", "base:ward" }, new[] { "base:tend-the-wounded", "base:ward" })]
    [InlineData(
        Mage, MageAndWarrior, Monument, new[] { "base:stand-together" }, new[] { "base:leads-from-the-front", "base:stand-together" },
        new[] { "base:heavy-blows", "base:leads-from-the-front", "base:stand-together" })]
    [InlineData(Rogue, RogueAndMage, Shared, new[] { "base:ward" }, new[] { "base:tend-the-wounded", "base:ward" }, new[] { "base:tend-the-wounded", "base:ward" })]
    [InlineData(
        Mage, MageAndRogue, Shared, new[] { "base:quiet-march" }, new[] { "base:hide", "base:quiet-march" }, new[] { "base:hide", "base:quiet-march", "base:sabotage", "base:steal" })]
    public void What_an_academy_teaches_everybody_on_its_path_knows(string unit, string path, string academy, string[] first, string[] second, string[] third)
    {
        Campaign campaign = Start([unit], academy);
        (Site home, Squad champion) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads[0]);
        string[] own = Known(campaign, champion);
        Take(campaign, champion, path);
        Assert.Equal(first, Learned());

        // The next steps come by themselves, wherever they are, on the morning after the academy is larger.
        campaign.State.Armies[0].Position = new GridPoint(10, 10);
        home.Buildings.Add($"{academy}-2");
        Assert.Contains(new PathGrew(0, champion.Id, path, 2), CampaignTests.PlayRound(campaign));
        Assert.Equal(second, Learned());
        home.Buildings.Add($"{academy}-3");
        Assert.Contains(new PathGrew(0, champion.Id, path, 3), CampaignTests.PlayRound(campaign));
        Assert.Equal(third, Learned());

        // Nobody forgets any of it, and whoever sets out later has all of it at once.
        home.Buildings.RemoveAll(building => building.StartsWith(academy, StringComparison.Ordinal));
        Assert.DoesNotContain(CampaignTests.PlayRound(campaign), happened => happened is PathGrew);
        Assert.Equal(third, Learned());
        campaign = Start([unit], academy, $"{academy}-2", $"{academy}-3");
        champion = campaign.State.Armies[0].Squads[0];
        Take(campaign, champion, path);
        Assert.Equal((3, third.Length), (champion.PathStep, Learned().Length));

        string[] Learned() => [.. Known(campaign, champion).Except(own)];
    }

    /// <summary>Warriors and rogues never cast. Their mana is there for the wounded only, and makes nobody look like a mage.</summary>
    [Theory]
    [InlineData(Warrior, WarriorAndMage, Monument)]
    [InlineData(Rogue, RogueAndMage, Shared)]
    public void Nobody_who_casts_nothing_learns_a_spell(string unit, string path, string academy)
    {
        Campaign campaign = Start([unit, Infantry], academy, $"{academy}-2", $"{academy}-3", "base:mages-tower", "base:library");
        (Army army, Squad champion) = (campaign.State.Armies[0], campaign.State.Armies[0].Squads[0]);
        Take(campaign, champion, path);
        int mana = Combat.AtLevel(Content.Rules, Content.Units[unit], Content.Paths[path].Steps.Sum(step => step.Mana), champion.Level);
        Assert.Equal((mana, mana), (campaign.FullMana(0, champion), champion.Mana));
        Assert.Empty(campaign.SpellsOf(0, champion));
        Assert.False(campaign.HasCaster(0));
        int strength = campaign.StrengthOf([champion]);
        champion.Mana = 0;
        Assert.Equal(strength, campaign.StrengthOf([champion]));
        champion.Mana = mana;

        List<int> health = army.Squads[1].FigureHealth;
        int full = health[0];
        health[0] = 1;
        int tended = campaign.TendingOf(champion);
        Assert.True(tended > 0);
        CampaignTests.PlayRound(campaign);
        Assert.True(health[0] == full || health[0] >= 1 + tended);

        // An old save took the mana of everybody who casts nothing. Theirs stays.
        campaign.ForgetMana();
        Assert.Equal(mana, champion.Mana);
        champion.Path = null;
        campaign.ForgetMana();
        Assert.Equal(0, champion.Mana);
    }

    /// <summary>The third step of a hall makes its own champions better at what they can do, and gives them nothing of others.</summary>
    [Theory]
    [InlineData(Captain, PureWarrior, "base:warriors-hall-3")]
    [InlineData(Rogue, PureRogue, "base:thieves-hall-3")]
    [InlineData(Mage, PureMage, "base:mages-tower-3")]
    public void A_pure_path_makes_more_of_what_a_champion_can_do(string unit, string path, string hall)
    {
        Campaign campaign = Start([unit], hall);
        Squad champion = campaign.State.Armies[0].Squads[0];
        (AbilityDef[] before, int mana, int strength) = ([.. campaign.AbilitiesOf(champion)], campaign.FullMana(0, champion), campaign.StrengthOf([champion]));
        Take(campaign, champion, path);
        PathStepDef step = Content.Paths[path].Steps.Single();
        Assert.Equal(before.Select(ability => ability.BetterBy(step.Better)), campaign.AbilitiesOf(champion));
        Assert.Equal(before.Select(ability => ability.Id).Order(StringComparer.Ordinal), Known(campaign, champion));
        Assert.All(campaign.AbilitiesOf(champion).Zip(before), pair => Assert.True(pair.First.Hide is not null ? pair.First == pair.Second : pair.First.Worth >= pair.Second.Worth && pair.First.Better == step.Better));

        // What makes a better rogue helps on the map and not in a battle.
        Assert.Equal(path != PureRogue, campaign.StrengthOf([champion]) > strength);
        Assert.Equal(step.Mana > 0, campaign.FullMana(0, champion) > mana);
    }

    /// <summary>
    /// All that helps grows, and what is bad about it stays. A quieter march is one that others see from closer by. Whoever hides does it like
    /// everybody else.
    /// </summary>
    [Fact]
    public void Better_is_more_of_the_good_and_not_of_the_bad()
    {
        AbilityDef stand = Content.Abilities["base:stand-together"];
        Assert.Equal((stand.Change!.Speed, stand.Change.Armour * 5 / 4, stand.DurationMs, stand.Radius), Of(stand.BetterBy(2500)));
        Assert.Equal(Content.Abilities["base:quiet-march"].Quiet - 1250, Content.Abilities["base:quiet-march"].BetterBy(2500).Quiet);
        Assert.Equal(Content.Abilities["base:ward"].Spared * 5 / 4, Content.Abilities["base:ward"].BetterBy(2500).Spared);
        Assert.Equal(Content.Abilities["base:hide"], Content.Abilities["base:hide"].BetterBy(2500));

        static (int, int, int, int) Of(AbilityDef ability) => (ability.Change!.Speed, ability.Change.Armour, ability.DurationMs, ability.Radius);
    }

    /// <summary>The same as for everybody who hides, see <see cref="CasterTests"/>: also a better one kills no champion before anybody can help.</summary>
    [Fact]
    public void Nobody_on_a_path_kills_a_champion_out_of_hiding()
    {
        foreach (PathDef path in Content.Paths.Values)
        {
            foreach (UnitDef unit in path.Units.Select(id => Content.Units[id]))
            {
                foreach (AbilityDef ability in Content.AbilitiesOf(unit, path.Id, path.Steps.Count).Where(ability => ability.Hide is not null))
                {
                    int blows = 1 + (Math.Max(0, ability.Hide!.StrikesHardMs - 1) / unit.Melee.IntervalMs);
                    Assert.All(Content.Units.Values.Where(other => other.Role == UnitRole.Champion), victim =>
                    {
                        int blow = Combat.ExpectedDamage(Content.Rules, unit.Melee.Attack, unit.Melee.Offence, unit, victim, victim.Armour);
                        Assert.True(blows * FixedMath.ApplyBasisPoints(blow, Content.Rules.CriticalDamage) < victim.Health, $"{unit.Id} on {path.Id} kills {victim.Id}");
                    });
                }
            }
        }
    }

    /// <summary>Whoever is on a path between two guilds is taught by both. Of what is their own nothing changes.</summary>
    [Fact]
    public void Somebody_with_a_mixed_path_studies_at_the_schools_of_both_guilds()
    {
        Campaign campaign = Start([Warrior, Warrior], Monument, "base:military-academy", "base:mages-school", "base:rogues-school");
        (Site home, List<Squad> squads) = (campaign.State.Sites[0], campaign.State.Armies[0].Squads);
        Take(campaign, squads[0], WarriorAndMage);
        Assert.Equal(["base:concentration", "base:logistics", "base:protection"], campaign.StudiesAt(home, squads[0]).Select(offer => offer.Skill.Id));
        Assert.Equal(["base:logistics", "base:protection"], campaign.StudiesAt(home, squads[1]).Select(offer => offer.Skill.Id));
        int mana = campaign.FullMana(0, squads[0]);
        Assert.Null(campaign.Execute(new StudySkill("home", squads[0].Id, "base:concentration")).Refusal);
        Assert.Equal("refusal.not-taught", campaign.Execute(new StudySkill("home", squads[1].Id, "base:concentration")).Refusal);
        Wait(campaign, Content.Rules.Studies.Turns);
        Assert.Equal(mana + Content.Skills["base:concentration"].Mana, campaign.FullMana(0, squads[0]));

        // Where only the school of the other guild stands they can study there, too.
        home.Buildings.Remove("base:military-academy");
        Assert.Equal([squads[0]], campaign.StudentsAt(home));
    }

    /// <summary>A path under way is over, and its gold is gone. They can begin again.</summary>
    [Fact]
    public void Marching_and_losing_the_town_end_it()
    {
        Campaign campaign = Start([Warrior, Infantry], Monument);
        (Army army, Squad warrior) = (campaign.State.Armies[0], campaign.State.Armies[0].Squads[0]);
        Assert.Null(campaign.Execute(new TakePath("home", warrior.Id, WarriorAndMage)).Refusal);
        Assert.Equal([army.Squads[1]], CampaignView.FreeToMarch(army));
        Assert.Contains(new PathEnded(0, "home", warrior.Id, WarriorAndMage, Rules.Price), campaign.Execute(new MoveArmy(army.Id, new GridPoint(5, 4), [warrior.Id])).Events);
        Assert.Equal((null, null), (warrior.Study, warrior.Path));

        campaign = Start([Warrior], Monument);
        warrior = campaign.State.Armies[0].Squads[0];
        Assert.Null(campaign.Execute(new TakePath("home", warrior.Id, WarriorAndMage)).Refusal);
        campaign.State.Sites[0].Owner = 1;
        Assert.Contains(CampaignTests.PlayRound(campaign), happened => happened is PathEnded ended && ended.Squad == warrior.Id);
        Assert.Null(warrior.Study);
    }

    /// <summary>What somebody is stays theirs, and what they were about to become is over.</summary>
    [Fact]
    public void Whoever_falls_comes_back_with_their_path()
    {
        Campaign campaign = Start([Warrior, Warrior], Monument);
        (Site home, List<Squad> squads) = (campaign.State.Sites[0], [.. campaign.State.Armies[0].Squads]);
        Take(campaign, squads[0], WarriorAndMage);
        Assert.Null(campaign.Execute(new TakePath("home", squads[1].Id, WarriorAndMage)).Refusal);
        home.Home.Clear();
        home.Guards.Clear();
        squads.ForEach(squad => squad.FigureHealth[0] = 1);
        campaign.State.Armies.Add(new Army { Id = campaign.State.TakeId(), Owner = 0, Position = new GridPoint(16, 16), Squads = [Squad.Fresh(Content, campaign.State.TakeId(), "base:light-infantry", level: 1)] });
        Army rivals = campaign.State.Armies[1];
        rivals.Squads.AddRange(Enumerable.Range(0, 5).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:ogre", level: 9)));
        rivals.Position = new GridPoint(5, 4);
        campaign.State.ActivePlayer = 1;
        rivals.Squads.ForEach(squad => squad.Movement = 1000);
        Assert.True(campaign.Execute(new MoveArmy(rivals.Id, home.Position)).IsDone);
        CampaignTests.FightToTheEnd(campaign, Battle.Defender);
        Squad[] fallen = [.. campaign.State.Players[0].Fallen.Select(entry => entry.Hero).OrderBy(hero => hero.Id)];
        Assert.Equal([(WarriorAndMage, 1), (null, 0)], fallen.Select(hero => (hero.Path, hero.PathStep)));
        Assert.All(fallen, hero => Assert.Null(hero.Study));
    }

    /// <summary>Whoever sees a champion sees what they are, and not what they are about to become.</summary>
    [Fact]
    public void Rivals_see_the_path_of_a_champion_and_not_one_under_way()
    {
        Campaign campaign = Start([Warrior, Warrior], Monument);
        List<Squad> squads = campaign.State.Armies[0].Squads;
        Take(campaign, squads[0], WarriorAndMage);
        Assert.Null(campaign.Execute(new TakePath("home", squads[1].Id, WarriorAndMage)).Refusal);
        campaign.State.Armies[1].Position = new GridPoint(6, 4);
        CampaignTests.PlayRound(campaign);
        CampaignView rival = campaign.ViewOf(1);
        List<Squad> seen = rival.FindArmy(campaign.State.Armies[0].Id)!.Squads;
        Assert.Equal([(WarriorAndMage, null), (null, null)], seen.Select(squad => (squad.Path, squad.Study)));
        Assert.Equal(Known(campaign, squads[0]), Known(rival, seen[0]));
    }

    [Fact]
    public void A_save_keeps_all_of_it_and_an_old_one_goes_on()
    {
        Campaign campaign = Start([Warrior, Mage], Monument);
        (Squad warrior, Squad mage) = (campaign.State.Armies[0].Squads[0], campaign.State.Armies[0].Squads[1]);
        ulong untouched = campaign.State.Hash();
        (warrior.Path, warrior.PathStep) = (WarriorAndMage, 1);
        ulong first = campaign.State.Hash();
        warrior.PathStep = 2;
        ulong second = campaign.State.Hash();
        mage.Study = new Study("home", null, 3, 200, MageAndWarrior);
        Assert.Equal(4, new[] { untouched, first, second, campaign.State.Hash() }.Distinct().Count());
        string file = Path.Combine(_folder, "paths.save.json");
        SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal((WarriorAndMage, 2, mage.Study), (loaded.State.Armies[0].Squads[0].Path, loaded.State.Armies[0].Squads[0].PathStep, loaded.State.Armies[0].Squads[1].Study));
        Assert.Contains(CampaignTests.PlayRound(loaded).Concat(CampaignTests.PlayRound(loaded)), happened => happened is PathTaken);

        // Files from before paths say nothing about them.
        (warrior.Path, warrior.PathStep, mage.Study) = (null, 0, null);
        SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
        File.WriteAllText(file, File.ReadAllText(file).Replace("\"path\": null,", string.Empty, StringComparison.Ordinal).Replace("\"pathStep\": 0,", string.Empty, StringComparison.Ordinal));
        Assert.DoesNotContain("\"path", File.ReadAllText(file), StringComparison.Ordinal);
        loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(untouched, loaded.State.Hash());
        CampaignTests.PlayRound(loaded);
    }

    [Fact]
    public void A_save_with_an_impossible_path_is_refused()
    {
        foreach ((Action<Squad, Squad> change, string problem) in ((Action<Squad, Squad>, string)[])
        [
            ((warrior, _) => (warrior.Path, warrior.PathStep) = ("mod:cook", 1), "no loaded pack provides the path 'mod:cook'"),
            ((warrior, _) => warrior.Study = new Study("home", null, 3, 200, "mod:cook"), "no loaded pack provides the path 'mod:cook'"),
            ((_, infantry) => (infantry.Path, infantry.PathStep) = (WarriorAndMage, 1), "only champions take any"),
            ((warrior, _) => warrior.Path = WarriorAndMage, "an impossible step"),
            ((warrior, _) => warrior.PathStep = 1, "an impossible step"),
            ((warrior, _) => (warrior.Path, warrior.PathStep, warrior.Study) = (WarriorAndMage, 1, new Study("home", null, 3, 200, PureWarrior)), "an impossible step"),
            ((warrior, _) => warrior.Study = new Study("home", null, 3, 200), "studies two things at once, or nothing"),
            ((warrior, _) => warrior.Study = new Study("home", "base:protection", 3, 200, PureWarrior), "studies two things at once, or nothing"),
        ])
        {
            Campaign campaign = Start([Warrior, Infantry], Monument);
            change(campaign.State.Armies[0].Squads[0], campaign.State.Armies[0].Squads[1]);
            string file = Path.Combine(_folder, "wrong.save.json");
            SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
            Assert.Contains(problem, Assert.ThrowsAny<Exception>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("paths.json", "\"units\": [\"base:rogue\"]", "\"units\": [\"base:light-infantry\"]", "base:rogue: is for champions, who fight alone, and 'base:light-infantry' is none.")]
    [InlineData("paths.json", "\"guild\": \"base:thieves-guild\"", "\"guild\": \"base:mages-guild\"", "base:mage-and-rogue: 'guild' names another guild whose schools teach them as well, and 'base:mages-guild' is none.")]
    [InlineData("paths.json", "[\"base:hide\"]", "[\"base:nothing\"]", "base:mage-and-rogue: unknown ability 'base:nothing'.")]
    [InlineData("paths.json", "[\"base:hide\"]", "[\"base:ward\"]", "base:mage-and-rogue: 'abilities' names what is new to all who take it")]
    [InlineData("paths.json", "{ \"abilities\": [\"base:heavy-blows\"], \"mana\": 60 }", "{}", "base:mage-and-warrior: step 3 gives nothing.")]
    [InlineData("paths.json", "[\"base:heavy-blows\"]", "[\"base:heavy-blows\", \"base:hide\"]", "base:mage-and-warrior: base:mage has 3 abilities for orders with it, and there is room for 2.")]
    [InlineData("paths.json", "[\"base:tend-the-wounded\"], \"mana\": 60 }, {", "[\"base:tend-the-wounded\"] }, {", "base:rogue-and-mage: base:rogue has no mana.")]
    [InlineData("rules.json", "\"sabotagedTurns\": 2", "\"sabotagedTurns\": 14", "base:rogue: with 'better' they damage a place for more than 20 turns.")]
    [InlineData("paths.json", "\"mana\": 60, \"better\": 2500", "\"mana\": -1, \"better\": 2500", "base:mage: step 1, mana is -1, outside 0 to 1000")]
    [InlineData("buildings.json", "\"paths\": [{ \"path\": \"base:rogue\", \"step\": 1 }]", "\"healing\": 0", "base:rogue: no building teaches step 1.")]
    [InlineData("buildings.json", "{ \"path\": \"base:rogue\", \"step\": 1 }", "{ \"path\": \"base:rogue\", \"step\": 2 }", "base:thieves-hall-3: teaches step 2 of 'base:rogue', and there is none.")]
    [InlineData("rules.json", "\"paths\": { \"level\": 3", "\"paths\": { \"level\": 0", "rules: paths.level is 0, outside 1 to")]
    [InlineData("rules.json", "\"price\": 100, \"turns\": 4", "\"price\": 100, \"turns\": 0", "rules: paths.turns is 0, outside 1 to")]
    public void A_path_that_makes_no_sense_says_what_is_wrong(string file, string before, string after, string problem)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        string own = File.ReadAllText(Path.Combine(Folders.BaseContent, file));
        int first = own.IndexOf(before, StringComparison.Ordinal);
        Assert.True(first >= 0, $"{file} does not say {before}");
        File.WriteAllText(Path.Combine(_folder, file), string.Concat(own.AsSpan(0, first), after, own.AsSpan(first + before.Length)));
        Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
    }

    /// <summary>No file can say that an ability is better than it is. Only a path does that.</summary>
    [Fact]
    public void Only_paths_make_an_ability_better()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(_folder, "abilities.json"), """[{ "id": "mod:shout", "name": "Shout", "units": ["base:mage"], "kind": "battle", "radius": 1000, "spared": 100, "better": 100 }]""");
        Assert.ThrowsAny<Exception>(() => ContentLoader.Load(Folders.BaseContent, _folder));
    }

    private static string[] Known(CampaignView campaign, Squad squad) => [.. campaign.AbilitiesOf(squad).Select(ability => ability.Id).Order(StringComparer.Ordinal)];

    /// <summary>A champion takes a path from the beginning to the first morning on it.</summary>
    private static void Take(Campaign campaign, Squad champion, string path)
    {
        Assert.Null(campaign.Execute(new TakePath("home", champion.Id, path)).Refusal);
        Wait(campaign, Rules.Turns);
        Assert.Equal((path, null), (champion.Path, champion.Study));
    }

    private static void Wait(Campaign campaign, int turns)
    {
        for (int turn = 0; turn < turns; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        campaign.GiveGold(0, 10_000);
    }

    /// <summary>The army of a player stands at its capital with these buildings, and all its champions have the level for a path. Nobody else is near.</summary>
    private static Campaign Start(IReadOnlyList<string> squads, params string[] buildings)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit, Content.Units[unit].Role == UnitRole.Champion ? Rules.Level : 1))] }, map.Starts[1]] })
            .StartCampaign(Content, seed: 1, humanStart: 0);
        campaign.GiveGold(0, 10_000);
        campaign.State.Travellers.Clear();
        campaign.State.Sites[0].Buildings.AddRange(buildings);
        campaign.State.Armies[0].Squads.ForEach(squad => squad.Specialization = squad.Specialization is null ? null : "base:scouting");
        return campaign;
    }
}
