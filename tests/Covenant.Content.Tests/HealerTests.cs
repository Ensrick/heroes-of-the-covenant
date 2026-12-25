using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What healers do for an army, and when the computer has them do it. They bring nobody back, see <see cref="TempleTests"/>. The rules are in docs/design/settlements.md, "Healers".</summary>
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
        army.Squads.ForEach(squad => Wound(squad, 5000));
        HealingOffer offer = campaign.HealingOfferAt(home);
        Assert.Equal((0, 0, "refusal.damaged"), (offer.Squads.Count, offer.Price, offer.Refusal));
        Assert.Equal("refusal.damaged", campaign.Execute(new HealArmy("away")).Refusal);
        Assert.Equal([home], campaign.HealersOf(1));
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, building => building.Healing > 0);
        Assert.DoesNotContain(events, happened => happened is ArmyHealed or BuildingBegan);
        Assert.NotEqual(1, campaign.State.ActivePlayer);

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

    /// <summary>It only builds them with gold to spare: there has to be enough for a new champion as well. They are no help for the dead.</summary>
    [Theory]
    [InlineData(6, 3, 200, false)]
    [InlineData(12, 3, 200, false)]
    [InlineData(12, 0, 2000, true)]
    [InlineData(12, 0, 200, false)]
    public void The_computer_builds_healers_when_it_can_spare_the_gold(int squads, int fallen, int gold, bool builds)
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

    /// <summary>It waits until a tower stands for another reason.</summary>
    [Fact]
    public void The_computer_begins_nothing_else_for_healers()
    {
        Campaign campaign = Computer(squads: 12, gold: 2000, Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { BuildingOdds = 0 } } });
        campaign.State.Sites[1].Buildings.RemoveAll(building => building is Tower or Healers);
        Assert.Equal([], CampaignAi.PlayTurn(campaign, building => building.Id is Tower or Healers).OfType<BuildingBegan>().Select(began => began.Building));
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
