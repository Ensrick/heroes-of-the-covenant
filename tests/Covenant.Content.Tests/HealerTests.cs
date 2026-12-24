using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What healers do for an army, how they bring back champions, and when the computer has them do it. The rules are in docs/design/settlements.md, "Healers".</summary>
public sealed class HealerTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Warrior = "base:warrior";
    private const string Light = "base:light-infantry";
    private const string Riders = "base:heavy-cavalry";
    private const string Healers = "base:healers";
    private const string Tower = "base:mages-tower";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-healers-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>They give back three tenths of the full health, as rest does, and are paid a tenth of what that is worth.</summary>
    [Fact]
    public void An_army_is_healed_for_a_tenth_of_what_its_wounds_are_worth()
    {
        Campaign campaign = Start([Captain, Riders, Light]);
        (Army army, Site home, Player player) = (campaign.State.Armies[0], campaign.State.Sites[0], campaign.State.Players[0]);
        Assert.Equal((3000, 0), (campaign.HealingAt(home), campaign.HealingAt(campaign.State.Sites[1])));

        // Half of the riders are left, the infantry has lost a tenth, and the captain has not been in the battle.
        Squad riders = army.Squads[1];
        riders.FigureHealth.RemoveRange(0, riders.FigureHealth.Count / 2);
        int left = riders.FigureHealth.Sum();
        Wound(army.Squads[2], 9000);
        HealingOffer offer = campaign.HealingOfferAt(home);
        Assert.Equal([riders, army.Squads[2]], offer.Squads);
        int worth = (Content.Units[Riders].Price * 3 / 10) + (Content.Units[Light].Price / 10);
        Assert.InRange(offer.Price, (worth / 10) - 1, (worth / 10) + 1);

        CommandResult result = campaign.Execute(new HealArmy("home"));
        Assert.Equal([new ArmyHealed(0, "home", army.Id, 2)], result.Events);
        Assert.Equal(1000 - offer.Price, player.Gold);
        Assert.InRange(riders.FigureHealth.Sum() - left, (FullHealthOf(riders) * 3 / 10) - 10, (FullHealthOf(riders) * 3 / 10) + 10);
        Assert.Equal(FullHealthOf(army.Squads[2]), army.Squads[2].FigureHealth.Sum());

        // Whoever was with them stays, and all others can march on.
        Assert.Equal([false, true, true], army.Squads.Select(squad => squad.StaysToday));
        Assert.Equal([false, true, true], army.Squads.Select(squad => squad.Movement == 0));
    }

    [Fact]
    public void They_work_for_everybody_once_in_a_turn()
    {
        Campaign campaign = Start([Captain, Riders]);
        (Army army, Site home) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        Wound(army.Squads[1], 1000);
        Assert.True(campaign.Execute(new HealArmy("home")).IsDone);
        ulong hash = campaign.State.Hash();
        Assert.Equal("refusal.healed-today", campaign.Execute(new HealArmy("home")).Refusal);
        Assert.Equal((0, "refusal.healed-today"), (campaign.HealingOfferAt(home).Price, campaign.HealingOfferAt(home).Refusal));
        Assert.Equal(hash, campaign.State.Hash());

        // Somebody else there can still come to them, and tomorrow everybody can.
        Wound(army.Squads[0], 5000);
        Assert.Equal([army.Squads[0]], campaign.HealingOfferAt(home).Squads);
        CampaignTests.PlayRound(campaign);
        Assert.Equal([false, false], army.Squads.Select(squad => squad.HealedToday));
        Assert.Equal(army.Squads, campaign.HealingOfferAt(home).Squads);
    }

    [Fact]
    public void Nobody_is_healed_where_it_cannot_be()
    {
        Campaign campaign = Start([Captain, Riders]);
        (Army army, Site home) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        campaign.State.Sites[1].Buildings.AddRange([Tower, Healers]);
        ulong before = campaign.State.Hash();
        Refuse("refusal.nobody-wounded", "home");
        Refuse("refusal.not-your-place", "away");
        Refuse("refusal.not-your-place", "nowhere");
        Assert.Equal(before, campaign.State.Hash());

        army.Squads.ForEach(squad => Wound(squad, 5000));
        campaign.State.Players[0].Gold = 1;
        Refuse("refusal.no-gold", "home");
        army.Squads.ForEach(squad => squad.Movement = 0);
        Refuse("refusal.too-tired", "home");

        // Whoever has stayed for the smiths has time for them, too.
        campaign.State.Players[0].Gold = 1000;
        army.Squads[1].StaysToday = true;
        Assert.Equal([army.Squads[1]], campaign.HealingOfferAt(home).Squads);
        home.Buildings.Remove(Healers);
        Refuse("refusal.no-healers", "home");
        home.Buildings.Add(Healers);
        army.Position = new GridPoint(6, 4);
        Refuse("refusal.no-army-here", "home");

        void Refuse(string refusal, string site) => Assert.Equal(refusal, campaign.Execute(new HealArmy(site)).Refusal);
    }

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
        campaign.State.Players[0].Gold = price - 1;
        Assert.Equal("refusal.no-gold", campaign.Execute(new BringBackHero("home", hero.Id)).Refusal);
        campaign.State.Players[0].Gold = price;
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

        // The healers have done for them what they can do today. Rest and healers do the rest of it.
        Assert.Equal("refusal.healed-today", campaign.Execute(new HealArmy("home")).Refusal);
        CampaignTests.PlayRound(campaign);
        Assert.True(campaign.Execute(new HealArmy("home")).IsDone);
        Assert.InRange(back.FigureHealth[0], FullHealthOf(back) * 55 / 100, FullHealthOf(back) * 65 / 100);
        Assert.Equal(home.Position, army.Position);
    }

    [Fact]
    public void Nobody_comes_back_twice_or_where_nobody_can_help_them()
    {
        Campaign campaign = Start([Captain]);
        (Army army, Site home) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        campaign.State.Sites[1].Buildings.AddRange([Tower, Healers]);
        Squad hero = Fall(campaign, Warrior, level: 1);
        ulong before = campaign.State.Hash();
        Refuse("refusal.not-your-place", "away", hero.Id);
        Refuse("refusal.nobody-fallen", "home", army.Squads[0].Id);
        home.Buildings.Remove(Healers);
        Refuse("refusal.no-healers", "home", hero.Id);
        home.Buildings.Add(Healers);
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

    /// <summary>What they carried belongs to whoever has it now. If it lies at the place where they come back, they take it like everybody else.</summary>
    [Fact]
    public void Artifacts_stay_where_they_are()
    {
        Campaign campaign = Start([Captain]);
        string artifact = Content.Artifacts.Keys.Order(StringComparer.Ordinal).First();
        campaign.State.Artifacts.Clear();
        campaign.State.Artifacts.Add(new Artifact { Id = artifact, Bearer = campaign.State.Armies[1].Squads[0].Id });
        Squad hero = Fall(campaign, Warrior, level: 2);
        Assert.True(campaign.Execute(new BringBackHero("home", hero.Id)).IsDone);
        Assert.Empty(campaign.ArtifactsOf([hero]));
        Assert.Equal(campaign.State.Armies[1].Squads[0].Id, campaign.State.Artifacts[0].Bearer);
    }

    [Fact]
    public void A_save_keeps_who_has_been_healed_today()
    {
        Campaign campaign = Start([Captain, Riders]);
        ulong untouched = campaign.State.Hash();
        campaign.State.Armies[0].Squads[1].HealedToday = true;
        Assert.NotEqual(untouched, campaign.State.Hash());
        Fall(campaign, Warrior, level: 4);
        string file = Path.Combine(_folder, "healed.save.json");
        SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal([false, true], loaded.State.Armies[0].Squads.Select(squad => squad.HealedToday));

        // Files from before healers say nothing about any of it. Nobody has fallen then, and nobody was healed.
        File.WriteAllText(file, string.Join('\n', File.ReadAllLines(file).Where(line => !line.Contains("\"healedToday\"", StringComparison.Ordinal))));
        loaded = SaveFile.Load(file, Content).Campaign;
        Assert.All(loaded.State.Armies.SelectMany(army => army.Squads), squad => Assert.False(squad.HealedToday));
        loaded.State.Players[0].Fallen.Clear();
        Assert.Equal("refusal.nobody-fallen", loaded.Execute(new BringBackHero("home", 1)).Refusal);
    }

    /// <summary>They are of use for every people, also for one that has no spells of its own.</summary>
    [Fact]
    public void Everybody_can_build_them_once_there_is_a_tower()
    {
        Campaign campaign = Start([Captain]);
        Site home = campaign.State.Sites[0];
        home.Buildings.RemoveAll(building => building is Tower or Healers);
        BuildingDef healers = Content.Buildings[Healers];
        Assert.True(Content.DoesSomething(healers, [], []));
        Assert.Equal([Tower, Healers], Content.NeededFor(healers, home.Buildings).Select(building => building.Id));
        Assert.Equal(LackKind.Building, Assert.Single(campaign.WhyNot(home, healers)).Kind);
        home.Buildings.Add(Tower);
        Assert.Contains(healers, campaign.OffersAt(home));
        Assert.True(campaign.Execute(new ConstructBuilding("home", Healers)).IsDone);
        Assert.Equal(1000 - healers.Price, campaign.State.Players[0].Gold);
        Assert.Equal(0, campaign.HealingAt(home));
    }

    /// <summary>An army that is hardly hurt goes on. One that is stays for the healers, even if it could march.</summary>
    [Theory]
    [InlineData(8000, false)]
    [InlineData(5000, true)]
    public void The_computer_has_an_army_healed_that_is_badly_wounded(int left, bool stays)
    {
        Campaign campaign = Computer(squads: 6, gold: 200);
        Squad[] wounded = [.. campaign.State.Armies[1].Squads];
        Array.ForEach(wounded, squad => Wound(squad, left));
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, _ => false);
        Assert.Equal(stays, events.Any(happened => happened is ArmyHealed));
        Assert.All(wounded, squad => Assert.Equal(stays, squad.HealedToday));
    }

    /// <summary>Healers can help nobody while their place is damaged. The computer neither asks them nor builds others for that.</summary>
    [Fact]
    public void Nobody_is_healed_where_a_rogue_has_damaged_the_place()
    {
        Campaign campaign = Computer(squads: 6, gold: 3000);
        (Army army, Site home) = (campaign.State.Armies[1], campaign.State.Sites[1]);
        home.IsResting = true;
        Squad hero = Fall(campaign, Captain, level: 5, player: 1);
        army.Squads.ForEach(squad => Wound(squad, 5000));
        HealingOffer offer = campaign.HealingOfferAt(home);
        Assert.Equal((0, 0, "refusal.damaged"), (offer.Squads.Count, offer.Price, offer.Refusal));
        Assert.Equal("refusal.damaged", campaign.Execute(new HealArmy("away")).Refusal);
        Assert.Equal("refusal.damaged", campaign.Execute(new BringBackHero("away", hero.Id)).Refusal);
        Assert.Equal([home], campaign.HealersOf(1));
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, building => building.Healing > 0);
        Assert.DoesNotContain(events, happened => happened is ArmyHealed or HeroReturned or BuildingBegan);
        Assert.Contains(events, happened => happened is TurnBegan);

        // Healers elsewhere come first until then.
        campaign.State.Sites[0].Owner = 1;
        Assert.Equal([campaign.State.Sites[0], home], campaign.HealersOf(1));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(20, false)]
    public void The_computer_comes_home_to_its_healers_if_they_are_close(int tiles, bool comes)
    {
        Campaign campaign = Computer(squads: 6, gold: 200);
        (Army army, Site home) = (campaign.State.Armies[1], campaign.State.Sites[1]);
        army.Position = new GridPoint(home.Position.X - tiles, home.Position.Y);
        Squad[] wounded = [.. army.Squads];
        Array.ForEach(wounded, squad => Wound(squad, 5000));
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, _ => false);
        Assert.Equal(comes, events.Any(happened => happened is ArmyHealed));
        Assert.All(wounded, squad => Assert.Equal(comes, squad.HealedToday));
    }

    /// <summary>It pays no more for a champion than the premium allows, for whatever they have learned.</summary>
    [Theory]
    [InlineData(1, 10_000, true)]
    [InlineData(1, 5_000, false)]
    [InlineData(20, 10_000, true)]
    [InlineData(20, 5_000, false)]
    public void The_computer_brings_back_champions_who_are_worth_their_price(int level, int premium, bool returns)
    {
        Campaign campaign = Computer(squads: 6, gold: 3000, Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { HeroPremium = premium } } });
        campaign.State.Armies[1].Position = new GridPoint(24, 28);
        Squad hero = Fall(campaign, Captain, level, player: 1);
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, _ => false);
        Assert.Equal(returns ? [hero.Id] : [], events.OfType<HeroReturned>().Select(happened => happened.Squad));
        Assert.Equal(returns ? 0 : 1, campaign.State.Players[1].Fallen.Count);
    }

    /// <summary>Whoever has lost nobody of value only builds them with gold to spare: there has to be enough for a new champion as well.</summary>
    [Theory]
    [InlineData(6, 3, 200, true)]
    [InlineData(6, 2, 200, false)]
    [InlineData(12, 0, 2000, true)]
    [InlineData(12, 0, 200, false)]
    public void The_computer_builds_healers_when_it_needs_them(int squads, int fallen, int gold, bool builds)
    {
        Campaign campaign = Computer(squads, gold);
        Site home = campaign.State.Sites[1];
        home.Buildings.Remove(Healers);
        home.Followers = 5;
        if (fallen > 0)
        {
            Fall(campaign, Captain, fallen, player: 1);
        }

        Assert.Equal(builds, CampaignAi.PlayTurn(campaign, building => building.Id == Healers).Contains(new BuildingBegan(1, "away", Healers, campaign.State.Turn + 4)));

        // They are never built twice, not even while they are under way.
        Assert.InRange(home.UnderWay.Count, 0, 1);
        home.UnderWay.Clear();
        home.Buildings.Add(Healers);
        CampaignTests.PlayRound(campaign);
        campaign.Execute(new EndTurn());
        campaign.State.Players[1].Gold = gold;
        Assert.DoesNotContain(CampaignAi.PlayTurn(campaign, building => building.Id == Healers), happened => happened is BuildingBegan);
    }

    /// <summary>Only for a champion who had learned something. For everybody else it waits until a tower stands for another reason.</summary>
    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void The_computer_begins_with_what_healers_need(int fallen, bool begins)
    {
        Campaign campaign = Computer(squads: 12, gold: 2000, Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { BuildingOdds = 0 } } });
        campaign.State.Sites[1].Buildings.RemoveAll(building => building is Tower or Healers);
        Fall(campaign, Captain, fallen, player: 1);
        Assert.Equal(begins ? [Tower] : [], CampaignAi.PlayTurn(campaign, building => building.Id is Tower or Healers).OfType<BuildingBegan>().Select(began => began.Building));
    }

    [Fact]
    public void Rules_for_healers_that_make_no_sense_say_what_is_wrong()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        foreach ((string file, string before, string after, string problem) in ((string, string, string, string)[])
        [
            ("rules.json", "\"healers\": { \"price\": 1000", "\"healers\": { \"price\": -1", "rules: healers.price is -1, outside 0 to 100000"),
            ("rules.json", "\"perLevel\": 100 }", "\"perLevel\": -100 }", "rules: healers.perLevel is -100, outside 0 to 100000"),
            ("rules.json", "\"healAt\": 3333", "\"healAt\": 33330", "rules: opponent.healAt is 33330, outside 0 to 10000"),
            ("buildings.json", "\"healing\": 3000", "\"healing\": 10001", "base:healers: healing is 10001, outside 0 to 10000"),
        ])
        {
            string own = File.ReadAllText(Path.Combine(Folders.BaseContent, file));
            Assert.Contains(before, own, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own);
        }
    }

    /// <summary>The army of a player stands at its capital with a tower and healers. The player has 1000 gold.</summary>
    private static Campaign Start(IReadOnlyList<string> squads, GameContent? content = null)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] }).StartCampaign(content ?? Content, seed: 1, humanStart: 0);
        campaign.State.Players[0].Gold = 1000;
        campaign.State.Sites[0].Buildings.AddRange([Tower, Healers]);
        campaign.State.Travellers.Clear();
        return campaign;
    }

    /// <summary>The same for the computer, who moves next, with a captain and otherwise only light infantry.</summary>
    private static Campaign Computer(int squads, int gold, GameContent? content = null)
    {
        Campaign campaign = Start([Captain, Light], content);
        campaign.State.Sites[1].Buildings.AddRange([Tower, Healers]);
        campaign.State.Players[1].Gold = 0;
        Army army = campaign.State.Armies[1];
        army.Squads.Clear();
        army.Squads.AddRange(Enumerable.Range(0, squads).Select(number => Squad.Fresh(Content, campaign.State.TakeId(), number == 0 ? Captain : Light, level: 1)));
        campaign.State.Players[1].Lord = army.Squads[0].Id;
        campaign.Execute(new EndTurn());
        Assert.Equal(1, campaign.State.ActivePlayer);
        campaign.State.Players[1].Gold = gold;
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

    /// <summary>Leaves this share of the health of everybody in a squad, in basis points.</summary>
    private static void Wound(Squad squad, int left)
    {
        for (int figure = 0; figure < squad.FigureHealth.Count; figure++)
        {
            squad.FigureHealth[figure] = Math.Max(1, FixedMath.ApplyBasisPoints(squad.FigureHealth[figure], left));
        }
    }

    private static int FullHealthOf(Squad squad)
    {
        UnitDef unit = Content.Units[squad.Unit];
        return unit.Figures * Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level);
    }
}
