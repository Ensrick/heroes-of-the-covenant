using System.Collections.Frozen;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>How temples bring back champions who have fallen, and when the computer has them do it. The rules are in docs/design/settlements.md, "Temples".</summary>
public sealed class TempleTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Warrior = "base:warrior";
    private const string Light = "base:light-infantry";
    private const string Temple = "base:town-temple";
    private const string Banner = "base:war-banner";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);
    private static readonly GameRules NobodySurvives = Content.Rules with { Injuries = new InjuryRules { Champions = new(0, 0, 0), Squads = new(0, 0, 0) } };

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-temples-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(1, 300)]
    [InlineData(3, 500)]
    [InlineData(5, 700)]
    [InlineData(10, 1200)]
    public void A_champion_costs_more_to_bring_back_for_every_level(int level, int price)
    {
        Campaign campaign = Start([Captain]);
        Squad hero = Fall(campaign, Warrior, level);
        Assert.Equal(price, campaign.PriceOfReturn(hero));
        campaign.GiveGold(0, price - 1);
        Assert.Equal("refusal.no-gold", campaign.Execute(new BringBackHero("home", hero.Id)).Refusal);
        campaign.GiveGold(0, price);
        Assert.True(campaign.Execute(new BringBackHero("home", hero.Id)).IsDone);
        Assert.Equal(0, campaign.State.Players[0].Gold);
    }

    /// <summary>Whoever was the lord comes back as a champion like any other. If there is no other lord by then, the player can choose them again.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_lord_comes_back_as_a_hero(bool hasNewLord)
    {
        Campaign campaign = Start([Captain, Warrior]);
        (Army army, Player player, Site home) = (campaign.State.Armies[0], campaign.State.Players[0], campaign.State.Sites[0]);
        Squad lord = army.Squads[0];
        (lord.Level, lord.Experience) = (3, 900);
        lord.Skills.AddRange(campaign.LearnableBy(lord).Take(2).Select(skill => skill.Id));
        (int id, string? own, string[] skills) = (lord.Id, lord.Specialization, [.. lord.Skills]);
        army.Squads.Remove(lord);
        lord.FigureHealth.Clear();
        player.Fallen.Add(new FallenHero(1, lord));
        (player.Lord, player.HasLostLord) = (null, true);
        if (hasNewLord)
        {
            Assert.True(campaign.Execute(new PromoteLord(army.Squads[0].Id)).IsDone);
        }

        CommandResult result = campaign.Execute(new BringBackHero("home", id));
        Assert.Equal([new HeroReturned(0, "home", army.Id, home.Position, id, Captain, 3)], result.Events);
        Assert.Empty(player.Fallen);
        Squad back = army.Squads[^1];
        Assert.Equal((id, 3, 900, own, 0, true), (back.Id, back.Level, back.Experience, back.Specialization, back.Movement, back.StaysToday));
        Assert.Equal(skills, back.Skills);
        Assert.Equal([1], back.FigureHealth);
        Assert.Equal(hasNewLord ? army.Squads[0].Id : null, player.Lord);
        Assert.Equal(hasNewLord ? "refusal.has-lord" : null, campaign.Execute(new PromoteLord(id)).Refusal);

        // They have no strength left for healers today. Tomorrow those can help them like everybody else.
        home.Buildings.AddRange(["base:mages-tower", "base:healers"]);
        Assert.Equal("refusal.healed-today", campaign.Execute(new HealArmy("home")).Refusal);
        CampaignTests.PlayRound(campaign);
        Assert.True(campaign.Execute(new HealArmy("home")).IsDone);
        Assert.Equal(home.Position, army.Position);
    }

    /// <summary>Healers once did this as well. They only heal the living now.</summary>
    [Fact]
    public void Nobody_comes_back_twice_or_without_a_temple()
    {
        Campaign campaign = Start([Captain]);
        (Army army, Site home) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        campaign.State.Sites[1].Buildings.Add(Temple);
        Squad hero = Fall(campaign, Warrior, level: 1);
        ulong before = campaign.State.Hash();
        Refuse("refusal.not-your-place", "away", hero.Id);
        Refuse("refusal.nobody-fallen", "home", army.Squads[0].Id);
        home.Buildings.Remove(Temple);
        home.Buildings.AddRange(["base:mages-tower", "base:healers"]);
        Refuse("refusal.nobody-returns", "home", hero.Id);
        home.Buildings.RemoveRange(home.Buildings.Count - 2, 2);
        home.Buildings.Add(Temple);
        Assert.Equal(before, campaign.State.Hash());

        // Without an army there they are one of their own.
        army.Position = new GridPoint(8, 4);
        CommandResult result = campaign.Execute(new BringBackHero("home", hero.Id));
        Army alone = campaign.ArmyAt(home.Position)!;
        Assert.Equal([hero], alone.Squads);
        Assert.Equal(alone.Id, Assert.IsType<HeroReturned>(Assert.Single(result.Events)).Army);
        Refuse("refusal.nobody-fallen", "home", hero.Id);

        void Refuse(string refusal, string site, int id) => Assert.Equal(refusal, campaign.Execute(new BringBackHero(site, id)).Refusal);
    }

    /// <summary>Every later stage stands together with the first one. In the Great Temple nothing has to be built.</summary>
    [Fact]
    public void The_first_temple_is_enough_and_so_is_the_great_one()
    {
        Assert.Equal([Temple], Content.Buildings.Values.Where(building => building.BringsBack).Select(building => building.Id));
        Assert.All(Content.Buildings.Values.Where(building => building.District == "base:temple-district"), building => Assert.Equal(Temple, Content.WayTo(building)[0].Id));

        Campaign campaign = Start([Captain], new MapSite("great", "base:temple", "Temple", 12, 4, 0, []));
        campaign.State.Sites[0].Buildings.Remove(Temple);
        Site great = campaign.State.Sites[2];
        great.Owner = 0;
        Squad hero = Fall(campaign, Warrior, level: 1);
        Assert.Equal([great], campaign.TemplesFor(0, hero, new GridPoint(4, 4)));
        Assert.True(campaign.Execute(new BringBackHero("great", hero.Id)).IsDone);

        // It serves whoever holds it.
        great.Owner = 1;
        Assert.Equal([great], campaign.TemplesFor(1, Fall(campaign, Warrior, level: 1, player: 1), new GridPoint(4, 4)));
        Assert.Empty(campaign.TemplesFor(0, hero, new GridPoint(4, 4)));
    }

    /// <summary>
    /// A town keeps the faith of its people. Its temple only brings back those who share it, unless there is no place where one of
    /// their own could stand.
    /// </summary>
    [Fact]
    public void The_faith_decides_where_somebody_comes_back()
    {
        Campaign campaign = Start([Captain], new MapSite("town", "base:town", "Town", 20, 4, 0, []));
        (Site home, Site town) = (campaign.State.Sites[0], campaign.State.Sites[2]);
        FactionDef others = Content.Factions["base:chaos"];
        (town.Owner, town.People) = (0, others);
        town.Buildings.Add(Temple);
        Squad ours = Fall(campaign, Warrior, level: 1);
        Squad theirs = Squad.Fresh(Content, campaign.State.TakeId(), Warrior, 1, others.Faith);
        theirs.FigureHealth.Clear();
        campaign.State.Players[0].Fallen.Add(new FallenHero(1, theirs));
        Assert.Equal((campaign.State.Players[0].Faction.Faith, others.Faith), (campaign.FaithAt(home), campaign.FaithAt(town)));
        Assert.Equal([home], TemplesFor(ours));
        Assert.Equal([town], TemplesFor(theirs));
        Assert.Equal("refusal.other-faith", campaign.Execute(new BringBackHero("home", theirs.Id)).Refusal);
        Assert.Equal("refusal.other-faith", campaign.Execute(new BringBackHero("town", ours.Id)).Refusal);

        // There could be a temple of theirs, so they wait for that one.
        town.Buildings.Clear();
        Assert.Empty(TemplesFor(theirs));
        Assert.Equal((town, Temple), (campaign.TemplesToBuild(0, theirs)[0].Site, campaign.TemplesToBuild(0, theirs)[0].Way.Single().Id));
        Assert.Empty(campaign.TemplesToBuild(0, ours));

        // Whoever has no town of their faith any more is taken in elsewhere, whichever of the two that is.
        town.Owner = Player.Nobody;
        Assert.Equal([home], TemplesFor(theirs));
        (home.Owner, town.Owner) = (Player.Nobody, 0);
        town.Buildings.Add(Temple);
        Assert.Equal([town], TemplesFor(ours));
        Assert.True(campaign.Execute(new BringBackHero("town", ours.Id)).IsDone);

        IReadOnlyList<Site> TemplesFor(Squad hero) => campaign.TemplesFor(0, hero, home.Position);
    }

    /// <summary>Where their own side holds the field, nobody has to pick anything up, and it is not lost either.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Artifacts_come_back_with_whoever_fell_in_a_victory(bool isWon)
    {
        Campaign campaign = Start([Captain, .. Enumerable.Repeat("base:heavy-cavalry", isWon ? 6 : 1)], content: Content with { Rules = NobodySurvives });
        (Army army, Army rival, Player player) = (campaign.State.Armies[0], campaign.State.Armies[1], campaign.State.Players[0]);
        Squad lord = army.Squads[0];
        lord.FigureHealth[0] = 1;
        rival.Squads.Clear();
        rival.Squads.AddRange(Enumerable.Range(0, isWon ? 2 : 8).Select(number => Squad.Fresh(Content, campaign.State.TakeId(), !isWon && number == 0 ? Captain : "base:ogre", level: 1)));
        rival.Position = new GridPoint(8, 4);
        campaign.State.Artifacts.Clear();
        campaign.State.Artifacts.Add(new Artifact { Id = Banner, Bearer = lord.Id });
        Assert.True(campaign.Execute(new MoveArmy(army.Id, rival.Position)).IsDone);

        // They go ahead alone.
        Battle battle = campaign.CreatePendingBattle();
        while (battle.Squads[0].IsActive && !battle.IsOver)
        {
            foreach (BattleSquad squad in battle.Squads)
            {
                battle.Give(new BattleCommand(squad.Side, squad.Index, squad.Side == Battle.Defender ? SquadOrder.AttackSquad(0) : squad.Index == 0 ? SquadOrder.AttackSquad(battle.Squads[^1].Index) : SquadOrder.Hold));
            }

            battle.Step();
        }

        BattleAi.PlayOut(battle);
        Assert.Equal(isWon ? BattleOutcome.AttackerWins : BattleOutcome.DefenderWins, battle.Outcome);
        Assert.True(campaign.FinishPendingBattle(battle).IsDone);
        Artifact banner = campaign.State.Artifacts.Single();
        Assert.Equal(lord, Assert.Single(player.Fallen).Hero);
        Assert.Equal(isWon ? lord.Id : rival.Squads[0].Id, banner.Bearer);
        Assert.Equal(isWon, campaign.ViewOf(0).State.Artifacts.Exists(artifact => artifact.Bearer == lord.Id));

        // Later battles and saves change nothing about it.
        string file = Path.Combine(_folder, "banner.save.json");
        SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
        campaign = SaveFile.Load(file, Content).Campaign;
        Assert.True(campaign.Execute(new BringBackHero("home", lord.Id)).IsDone);
        Assert.Equal(isWon ? [Banner] : [], campaign.ArtifactsOf(campaign.ArmyAt(new GridPoint(4, 4))!.Squads).Select(artifact => artifact.Id));
    }

    /// <summary>Of a lord it tells as it always did.</summary>
    [Fact]
    public void The_chronicle_tells_who_fell_and_who_came_back()
    {
        Campaign campaign = Start([Captain, Warrior], content: Content with { Rules = NobodySurvives });
        (Army army, Army rival) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Squad warrior = army.Squads[1];
        army.Squads.ForEach(squad => squad.FigureHealth[0] = 1);
        rival.Squads.AddRange(Enumerable.Range(0, 4).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:ogre", level: 3)));
        rival.Position = new GridPoint(8, 4);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, rival.Position)).IsDone);

        // Nobody orders a retreat.
        Battle battle = campaign.CreatePendingBattle();
        while (!battle.IsOver)
        {
            foreach (BattleSquad squad in battle.Squads.Where(squad => squad.IsActive))
            {
                battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.AttackSquad(battle.Squads.First(other => other.Side != squad.Side && other.IsActive).Index)));
            }

            battle.Step();
        }

        Assert.True(campaign.FinishPendingBattle(battle).IsDone);
        Assert.True(campaign.Execute(new BringBackHero("home", warrior.Id)).IsDone);
        List<ChronicleEntry> entries = campaign.State.Players[0].Chronicle.Entries;
        Assert.Equal([ChronicleKind.Battle, ChronicleKind.HeroFell, ChronicleKind.LordFell, ChronicleKind.HeroReturned], entries.Select(entry => entry.Kind));
        Assert.Equal((1, "Warrior"), (entries[1].Who, Assert.Single(entries[1].Units!)));
        Assert.Equal(("Home", "Warrior"), (Assert.Single(entries[3].Places!).Name, Assert.Single(entries[3].Units!)));
        Assert.All(entries, entry => Assert.True(entry.IsWhole));
    }

    /// <summary>It pays no more for a champion than the premium allows, for whatever they have learned.</summary>
    [Theory]
    [InlineData(1, 10_000, true)]
    [InlineData(1, 5_000, false)]
    [InlineData(20, 16_000, true)]
    [InlineData(20, 10_000, false)]
    public void The_computer_brings_back_champions_who_are_worth_their_price(int level, int premium, bool returns)
    {
        Campaign campaign = Computer(squads: 6, gold: 3000, Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { HeroPremium = premium } } });
        campaign.State.Armies[1].Position = new GridPoint(24, 28);
        Squad hero = Fall(campaign, Captain, level, player: 1);
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, _ => false);
        Assert.Equal(returns ? [hero.Id] : [], events.OfType<HeroReturned>().Select(happened => happened.Squad));
        Assert.Equal(returns ? 0 : 1, campaign.State.Players[1].Fallen.Count);
    }

    /// <summary>Whoever comes back knows more than somebody new, so the dead come before a mage for hire. With enough gold both come.</summary>
    [Fact]
    public void The_computer_brings_back_the_dead_before_it_hires_a_mage()
    {
        Campaign campaign = Computer(squads: 6, gold: 3000);
        campaign.State.Armies[1].Position = new GridPoint(24, 28);
        campaign.State.Sites[1].Buildings.Add("base:mages-tower");
        Fall(campaign, Captain, level: 3, player: 1);
        string?[] came = [.. CampaignAi.PlayTurn(campaign, _ => false).Select(happened => (happened as HeroReturned)?.Unit ?? (happened as SquadRecruited)?.Unit).Where(unit => unit is not null).Take(2)];
        Assert.Equal((Captain, 2), (came[0], came.Length));
        Assert.True(Content.Units[came[1]!].Mana > 0);
    }

    /// <summary>
    /// Weapons and armour that workshops have made better and an Enchanter has enchanted wait with a hero who is dead, in saves as well, and
    /// come back with them. In the base content champions take none, but a pack can let them.
    /// </summary>
    [Fact]
    public void What_a_hero_wears_waits_with_them()
    {
        GameContent content = Content with
        {
            Units = Content.Units.ToFrozenDictionary(unit => unit.Key, unit => unit.Key == Captain ? unit.Value with { Arms = new ArmsDef() } : unit.Value),
        };
        Campaign campaign = Start([Captain, Captain, Light], content: content);
        (Player player, Site home, Army army) = (campaign.State.Players[0], campaign.State.Sites[0], campaign.State.Armies[0]);
        home.Buildings.AddRange([.. Workshops.Of(2, GearKinds.Weapon), .. Workshops.Of(1, GearKinds.Armour), "base:enchanter", "base:enchanter-2"]);
        Squad hero = army.Squads[1];
        Assert.True(campaign.Execute(new ForgeKit("home", hero.Id)).IsDone);
        Assert.True(campaign.Execute(new EnchantKit("home", hero.Id)).IsDone);
        Kit kit = hero.Kit!;
        Assert.Equal((2, 1, 2, 1), (kit.StepsOf(GearKind.Weapon), kit.StepsOf(GearKind.Armour), kit.EnchantmentOf(GearKind.Weapon), kit.EnchantmentOf(GearKind.Armour)));

        // The army goes to somebody whom it cannot beat, with nobody but the one who wears all that.
        army.Squads.RemoveAll(squad => squad != hero);
        Army ogres = campaign.State.Armies[1];
        ogres.Squads.Clear();
        ogres.Squads.AddRange(Enumerable.Range(0, 6).Select(_ => Squad.Fresh(content, campaign.State.TakeId(), "base:ogre", level: 5)));
        (ogres.Position, hero.Movement, hero.StaysToday) = (new GridPoint(6, 4), Content.Units[Captain].March, false);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, ogres.Position)).IsDone);
        CampaignTests.FightToTheEnd(campaign, Battle.Attacker);
        Assert.Equal((hero.Id, kit), (Assert.Single(player.Fallen).Hero.Id, player.Fallen[0].Hero.Kit));

        string file = Path.Combine(_folder, "save.json");
        SaveFile.Write(file, CampaignTests.Map([Home, Away]), campaign.State);
        Campaign loaded = SaveFile.Load(file, content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        loaded.GiveGold(0, 1000);
        Assert.True(loaded.Execute(new BringBackHero("home", hero.Id)).IsDone);
        Assert.Equal(kit, loaded.FindSquad(hero.Id)!.Kit);
        Assert.Equal("refusal.nothing-better", loaded.SmithOfferFor(loaded.FindSquad(hero.Id)!, loaded.State.Sites[0]).Refusal);
    }

    /// <summary>A temple is closed like everything else while its place is damaged. Whoever has another one goes there today.</summary>
    [Fact]
    public void Nobody_comes_back_at_a_damaged_place()
    {
        Campaign campaign = Start([Captain], new MapSite("second", "base:capital", "Second", 20, 4, 0, []));
        (Site home, Site second, Player player) = (campaign.State.Sites[0], campaign.State.Sites[2], campaign.State.Players[0]);
        (second.Owner, second.People) = (0, player.Faction);
        Squad hero = Fall(campaign, Warrior, level: 1);
        home.IsResting = true;
        ulong before = campaign.State.Hash();
        Assert.Equal("refusal.damaged", campaign.Execute(new BringBackHero("home", hero.Id)).Refusal);
        Assert.Equal(before, campaign.State.Hash());

        // It still is a temple, so nobody is told to build another one, and it comes last as soon as there is one.
        Assert.Equal([home], campaign.TemplesFor(0, hero, home.Position));
        second.Buildings.Add(Temple);
        Assert.Equal([second, home], campaign.TemplesFor(0, hero, home.Position));
        Assert.True(campaign.Execute(new BringBackHero("second", hero.Id)).IsDone);
    }

    /// <summary>The computer waits until the temple is open again. It does not build another one only because of that.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_computer_brings_nobody_back_at_a_damaged_place(bool isDamaged)
    {
        Campaign campaign = Computer(squads: 6, gold: 3000);
        campaign.State.Armies[1].Position = new GridPoint(24, 28);
        campaign.State.Sites[1].IsResting = isDamaged;
        Fall(campaign, Captain, level: 5, player: 1);
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, building => building.Id == Temple);
        Assert.Equal(!isDamaged, events.Any(happened => happened is HeroReturned));
        Assert.DoesNotContain(events, happened => happened is BuildingBegan);
        Assert.NotEqual(1, campaign.State.ActivePlayer);
    }

    /// <summary>Without a temple it builds one, but only for a champion who had learned something, and never two of them.</summary>
    [Theory]
    [InlineData(3, 400, true)]
    [InlineData(2, 400, false)]
    [InlineData(3, 50, false)]
    public void The_computer_builds_a_temple_for_a_good_champion(int level, int gold, bool builds)
    {
        Campaign campaign = Computer(squads: 6, gold);
        Site home = campaign.State.Sites[1];
        home.Buildings.Remove(Temple);

        // Without anybody who would work there, it does not pay.
        home.Followers = 0;
        Fall(campaign, Captain, level, player: 1);
        Assert.Equal(builds ? [Temple] : [], CampaignAi.PlayTurn(campaign, building => building.Id == Temple).OfType<BuildingBegan>().Select(began => began.Building));
        Assert.Equal(builds ? 1 : 0, home.UnderWay.Count);
        CampaignTests.PlayRound(campaign);
        campaign.Execute(new EndTurn());
        campaign.GiveGold(1, builds ? 500 : 0);
        Assert.DoesNotContain(CampaignAi.PlayTurn(campaign, building => building.Id == Temple), happened => happened is BuildingBegan);
    }

    /// <summary>Whoever has no temple but another champion goes on with that one as the lord.</summary>
    [Fact]
    public void The_computer_follows_another_lord_meanwhile()
    {
        Campaign campaign = Computer(squads: 3, gold: 0);
        (Army army, Player player) = (campaign.State.Armies[1], campaign.State.Players[1]);
        Squad other = Squad.Fresh(Content, campaign.State.TakeId(), Warrior, level: 2);
        army.Squads[0] = other;
        (player.Lord, player.HasLostLord) = (null, true);
        Assert.Contains(new LordPromoted(1, other.Id), CampaignAi.PlayTurn(campaign, _ => false));
    }

    /// <summary>Otherwise its players would only find out when their hero is dead.</summary>
    [Fact]
    public void A_pack_whose_healers_would_have_to_do_it_says_what_is_missing()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        string own = File.ReadAllText(Path.Combine(Folders.BaseContent, "buildings.json"));
        File.WriteAllText(Path.Combine(_folder, "buildings.json"), own.Replace("\"bringsBack\": true", "\"bringsBack\": false", StringComparison.Ordinal));
        string problem = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message;
        Assert.Equal("base:healers: healers no longer bring fallen heroes back, so some building needs '\"bringsBack\": true', like the first temple of a town.", problem);

        // A pack that says nothing about temples builds on those that are there.
        File.WriteAllText(Path.Combine(_folder, "buildings.json"), """[{ "id": "mod:chapel", "like": "base:town-temple", "name": "Chapel" }]""");
        Assert.Contains("mod:chapel", Returning(), StringComparison.Ordinal);

        string Returning() => string.Join(' ', ContentLoader.Load(Folders.BaseContent, _folder).Buildings.Values.Where(building => building.BringsBack).Select(building => building.Id));
    }

    [Fact]
    public void Rules_about_injuries_that_make_no_sense_say_what_is_wrong()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        string own = File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json"));
        foreach ((string before, string after, string problem) in ((string, string, string)[])
        [
            ("\"first\": 2500", "\"first\": -1", "rules: injuries.champions.first is -1, outside 0 to 10000"),
            ("\"perLevel\": 200", "\"perLevel\": -200", "rules: injuries.squads.perLevel is -200, outside 0 to 10000"),
            ("\"perLevel\": 200, \"most\": 7500", "\"perLevel\": 200, \"most\": 10001", "rules: injuries.squads.most is 10001, outside 0 to 10000"),
        ])
        {
            Assert.Contains(before, own, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, "rules.json"), own.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
        }
    }

    /// <summary>The army of a player stands at its capital with a temple. The player has 1000 gold.</summary>
    private static Campaign Start(IReadOnlyList<string> squads, MapSite? more = null, GameContent? content = null)
    {
        MapFile map = CampaignTests.Map([Home, Away, .. more is null ? (MapSite[])[] : [more]]);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] }).StartCampaign(content ?? Content, seed: 1, humanStart: 0);
        campaign.GiveGold(0, 1000);
        campaign.State.Sites[0].Buildings.Add(Temple);
        campaign.State.Travellers.Clear();
        return campaign;
    }

    /// <summary>The same for the computer, who moves next, with a captain and otherwise only light infantry.</summary>
    private static Campaign Computer(int squads, int gold, GameContent? content = null)
    {
        Campaign campaign = Start([Captain, Light], content: content);
        campaign.State.Sites[1].Buildings.Add(Temple);
        campaign.GiveGold(1, 0);
        Army army = campaign.State.Armies[1];
        army.Squads.Clear();
        army.Squads.AddRange(Enumerable.Range(0, squads).Select(number => Squad.Fresh(Content, campaign.State.TakeId(), number == 0 ? Captain : Light, level: 1)));
        campaign.State.Players[1].Lord = army.Squads[0].Id;
        campaign.Execute(new EndTurn());
        Assert.Equal(1, campaign.State.ActivePlayer);
        campaign.GiveGold(1, gold);
        return campaign;
    }

    /// <summary>A champion of a player who has fallen on the first turn.</summary>
    private static Squad Fall(Campaign campaign, string unit, int level, int player = 0)
    {
        Squad hero = Squad.Fresh(Content, campaign.State.TakeId(), unit, level);
        hero.FigureHealth.Clear();
        campaign.State.Players[player].Fallen.Add(new FallenHero(1, hero));
        return hero;
    }
}
