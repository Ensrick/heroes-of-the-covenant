using System.Text.Json.Nodes;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Weapons and armour that a temple has consecrated: what they are good for, who gets them, and for how much.</summary>
public sealed class ConsecrationTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Riders = "base:heavy-cavalry";
    private const string Archers = "base:archer";
    private const string Wolves = "base:wolf";

    /// <summary>What stands in a place that consecrates +1, +2 and +3.</summary>
    private static readonly string[] Temples = ["base:town-temple", "base:shrines", "base:magic-workshops"];
    private static readonly string[] Smiths = ["base:smithy", "base:weaponsmiths", "base:armourers"];

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly BlessingDef Rules = Content.Rules.Equipment.Blessing!;
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-temples-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Every_building_of_the_temple_consecrates_once_more(int buildings)
    {
        Campaign campaign = Start(buildings, [Captain, Riders]);

        // What stands in another town of the same player does not help here.
        campaign.State.Sites[1].Owner = 0;
        campaign.State.Sites[1].Buildings.AddRange(Temples);
        Assert.Equal(buildings, campaign.BlessingAt(campaign.State.Sites[0]));
        Squad riders = campaign.State.Armies[0].Squads[1];
        CommandResult result = campaign.Execute(new ConsecrateKit("home", riders.Id));
        Assert.Equal(buildings == 0 ? "refusal.no-temple" : null, result.Refusal);
        Kit? kit = buildings == 0 ? null : new Kit(0, Blessing: buildings);
        Assert.Equal(kit, riders.Kit);
        Assert.Equal(kit is null ? [] : [new KitConsecrated(0, "home", riders.Id, kit)], result.Events);
        Assert.Equal(1000 - (12 * buildings), campaign.State.Players[0].Gold);
    }

    [Theory]
    [InlineData(Archers)]
    [InlineData(Light)]
    [InlineData(Heavy)]
    [InlineData(Riders)]
    public void A_step_costs_a_small_share_of_the_squad(string unit)
    {
        Campaign campaign = Start(3, [Captain, unit]);
        Squad squad = campaign.State.Armies[0].Squads[1];
        Site home = campaign.State.Sites[0];
        foreach (int level in (int[])[1, 3])
        {
            (squad.Kit, squad.Level) = (null, level);
            int price = campaign.BlessingPriceOf(squad);
            Assert.InRange(price, (campaign.WorthOf(squad) * 3 / 100) - 1, (campaign.WorthOf(squad) * 3 / 100) + 1);
            Assert.Equal((3 * price, null), PriceOf());
            squad.Kit = new Kit(3, Blessing: 2);
            Assert.Equal((price, null), PriceOf());
            squad.Kit = new Kit(0, Blessing: 3);
            Assert.Equal((0, "refusal.nothing-better"), PriceOf());
        }

        (int Price, string? Refusal) PriceOf() => campaign.TempleOfferFor(squad, home) is var offer ? (offer.Price, offer.Refusal) : default;
    }

    [Fact]
    public void Nobody_is_consecrated_where_it_cannot_be()
    {
        Campaign campaign = Start(1, [Captain, Wolves, Light, Archers]);
        Army army = campaign.State.Armies[0];
        campaign.State.Sites[1].Buildings.AddRange(Temples);
        ulong before = campaign.State.Hash();
        Refuse("refusal.takes-no-gear", "home", army.Squads[0]);
        Refuse("refusal.takes-no-gear", "home", army.Squads[1]);
        Refuse("refusal.not-your-place", "away", army.Squads[2]);
        Refuse("refusal.no-army-here", "home", campaign.State.Armies[1].Squads[0]);
        Assert.Equal(before, campaign.State.Hash());

        campaign.State.Players[0].Gold = 1;
        Refuse("refusal.no-gold", "home", army.Squads[2]);
        army.Squads[2].Movement = 0;
        Refuse("refusal.too-tired", "home", army.Squads[2]);
        army.Position = new GridPoint(6, 4);
        Refuse("refusal.no-army-here", "home", army.Squads[3]);
        Assert.Empty(campaign.TempleOffersAt(campaign.State.Sites[0]));
        Assert.All(army.Squads, squad => Assert.Null(squad.Kit));

        void Refuse(string refusal, string site, Squad squad) => Assert.Equal(refusal, campaign.Execute(new ConsecrateKit(site, squad.Id)).Refusal);
    }

    /// <summary>Whoever stays for the smiths has time for the temple, whichever comes first, and neither spoils what the other has done.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Smiths_and_temple_work_for_the_same_squad_on_one_day(bool smithsFirst)
    {
        Campaign campaign = Start(2, [Captain, Heavy], smiths: 1);
        (Army army, Site home) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        Squad heavy = army.Squads[1];
        KitOffer both = campaign.EquipOffersAt(home)[1];
        Assert.Equal((31, 18, null), (both.ForSmiths, both.ForTemple, both.Refusal));
        Assert.Equal((0, "refusal.takes-no-gear"), (campaign.EquipOffersAt(home)[0].Price, campaign.EquipOffersAt(home)[0].Refusal));

        CampaignCommand[] orders = [new ForgeKit("home", heavy.Id), new ConsecrateKit("home", heavy.Id)];
        ulong hash = campaign.State.Hash();
        foreach (CampaignCommand order in smithsFirst ? orders : [.. orders.Reverse()])
        {
            Assert.True(campaign.Execute(order).IsDone);
            Assert.NotEqual(hash, campaign.State.Hash());
            hash = campaign.State.Hash();
        }

        Assert.Equal((1, 2, Grip.Shield), (heavy.Kit!.Craft, heavy.Kit.Blessing, heavy.Kit.Grip));
        Assert.Equal(1000 - both.Price, campaign.State.Players[0].Gold);
        Assert.Equal((0, "refusal.nothing-better"), (campaign.EquipOffersAt(home)[1].Price, campaign.EquipOffersAt(home)[1].Refusal));

        // They defend the place, but nobody leads them away today. Tomorrow they march, and are tired afterwards like everybody else.
        GridPoint next = new(8, 4);
        Assert.Equal("refusal.no-movement", campaign.Execute(new MoveArmy(army.Id, next, [heavy.Id])).Refusal);
        CampaignTests.PlayRound(campaign);
        Assert.False(heavy.StaysToday);
        heavy.Kit = null;
        heavy.Movement = 0;
        Assert.Equal("refusal.too-tired", campaign.Execute(orders[0]).Refusal);
        Assert.Equal("refusal.too-tired", campaign.Execute(orders[1]).Refusal);
    }

    /// <summary>One reason is enough for a player who asks both, and it is the one that they can do something about.</summary>
    [Fact]
    public void Together_they_refuse_only_what_neither_can_do()
    {
        Campaign campaign = Start(1, [Captain, Light, Heavy]);
        Site home = campaign.State.Sites[0];
        (Squad light, Squad heavy) = (campaign.State.Armies[0].Squads[1], campaign.State.Armies[0].Squads[2]);
        Assert.Equal([null, "refusal.no-smith"], ((KitOffer[])[campaign.EquipOffersAt(home)[1], campaign.SmithOffersAt(home)[1]]).Select(offer => offer.Refusal));
        light.Kit = new Kit(0, Blessing: 1);
        heavy.Movement = 0;
        Assert.Equal(["refusal.takes-no-gear", "refusal.nothing-better", "refusal.too-tired"], campaign.EquipOffersAt(home).Select(offer => offer.Refusal));

        home.Buildings.Add(Smiths[0]);
        KitOffer offer = campaign.EquipOffersAt(home)[1];
        Assert.Equal((null, 0, 11), (offer.Refusal, offer.ForTemple, offer.ForSmiths));
    }

    /// <summary>Two elements once or one of them twice: that makes no difference to whoever resists nothing.</summary>
    [Theory]
    [InlineData("base:order", 1)]
    [InlineData("base:life-order", 2)]
    public void The_elements_are_those_of_the_faith(string faith, int elements)
    {
        FactionDef people = Content.Factions["base:order"] with { Faith = faith };
        IReadOnlyDictionary<string, int> magic = Content.MagicOf(people, new Kit(0, Blessing: 2))!;
        Assert.Equal(elements, magic.Count);
        Assert.Equal(2 * 2 * Rules.Attack, magic.Values.Sum());
        Assert.Equal(Content.Faiths[faith].Elements.Distinct().Order(StringComparer.Ordinal), magic.Keys.Order(StringComparer.Ordinal));
        Assert.Null(Content.MagicOf(people, new Kit(3)));
        Assert.Null(Content.MagicOf(people, null));
        Assert.Null(Content.MagicOf(null, new Kit(0, Blessing: 2)));
        LookDef look = Content.LookOf(Content.Units[Heavy], people, new Kit(0, Blessing: 2));
        Assert.Equal((2, Content.Elements[Content.Faiths[faith].Elements[0]].Color), (look.Blessing, look.Glow));
        Assert.Null(Content.LookOf(Content.Units[Heavy], people, new Kit(3)).Glow);
    }

    [Fact]
    public void Armour_spares_its_squad_harm_from_every_element()
    {
        FactionDef order = Content.Factions["base:order"];
        IReadOnlyDictionary<string, int> usual = Content.ResistanceOf(order);
        IReadOnlyDictionary<string, int> better = Content.ResistanceOf(order, new Kit(0, Blessing: 2));
        Assert.Equal(Content.Elements.Keys.Order(StringComparer.Ordinal), better.Keys.Order(StringComparer.Ordinal));
        Assert.All(better, pair => Assert.Equal(usual.GetValueOrDefault(pair.Key) + 1000, pair.Value));
        Assert.Equal(usual, Content.ResistanceOf(order, new Kit(3)));
        Assert.Equal(usual, Content.ResistanceOf(order, null));

        // Nobody is ever safe from spells.
        GameContent holy = Content with { Rules = Content.Rules with { Equipment = Content.Rules.Equipment with { Blessing = Rules with { Resistance = 3000 } } } };
        IReadOnlyDictionary<string, int> most = holy.ResistanceOf(order, new Kit(0, Blessing: 3));
        Assert.Equal((Content.Rules.Resistance.Most, 7000), (most["base:fire"], most["base:chaos"]));
        Assert.Equal(Content.Rules.Resistance.Most, most.Values.Max());
    }

    [Fact]
    public void They_fight_with_it_at_once()
    {
        Campaign campaign = Start(2, [Captain, Riders]);
        (Army army, Army rival) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Squad riders = army.Squads[1];
        (int strength, int worth) = (campaign.StrengthOf([riders]), campaign.WorthOf(riders));
        Assert.Equal((0, 0), InBattle());
        ulong plain = Encounter().Hash();
        Assert.True(campaign.Execute(new ConsecrateKit("home", riders.Id)).IsDone);

        // Chaos suffers a fifth more from the element of Order.
        Assert.Equal((2 * 2 * Rules.Attack * 12 / 10, 2 * Rules.Resistance), InBattle());
        Assert.NotEqual(plain, Encounter().Hash());
        Assert.InRange(campaign.StrengthOf([riders]) - strength, (worth * 2 * Rules.Worth / FixedMath.Whole) - 1, (worth * 2 * Rules.Worth / FixedMath.Whole) + 1);

        // It is seen like the level.
        rival.Position = new GridPoint(6, 4);
        Assert.Equal(2, campaign.ViewOf(1).FindArmy(army.Id)!.Squads[1].Kit!.Blessing);

        Encounter Encounter() => campaign.EncounterAt(rival.Position, army.Squads, army.Owner);

        (int Magic, int Resistance) InBattle()
        {
            Battle battle = Encounter().Begin(seed: 1, number: 0);
            BattleSquad ours = battle.Squads.Single(squad => squad.SquadId == riders.Id);
            return (ours.MagicAgainst(battle.Squads.First(squad => squad.Side == Battle.Defender)), ours.ResistanceTo("base:fire"));
        }
    }

    /// <summary>The better of both counts for each of the two, and only what is better made changes how somebody fights.</summary>
    [Theory]
    [InlineData(0, 0, 1, 1, true)]
    [InlineData(2, 0, 1, 1, false)]
    [InlineData(1, 0, 1, 1, false)]
    [InlineData(0, 2, 1, 1, true)]
    [InlineData(1, 2, 3, 0, true)]
    public void A_set_only_makes_better(int craft, int blessing, int setCraft, int setBlessing, bool changesWeapons)
    {
        Kit? now = craft + blessing == 0 ? null : new Kit(craft, craft > 0 ? WeaponShape.Sword : null, craft > 0 ? Grip.Shield : null, blessing);
        Kit worn = Content.PutOn(now, new Kit(setCraft, WeaponShape.Axe, Grip.BothHands, setBlessing), Content.Units[Heavy])!;
        Assert.Equal((Math.Max(craft, setCraft), Math.Max(blessing, setBlessing)), (worn.Craft, worn.Blessing));
        Assert.Equal(changesWeapons ? (WeaponShape.Axe, Grip.BothHands) : (WeaponShape.Sword, Grip.Shield), (worn.Weapon!.Value, worn.Grip!.Value));
        Assert.Null(Content.PutOn(null, new Kit(1, Blessing: 1), Content.Units[Wolves]));
    }

    /// <summary>Whoever is armed better already is still glad of a set that a temple has consecrated, and keeps what it has.</summary>
    [Fact]
    public void A_set_leaves_its_consecration_to_a_better_armed_squad()
    {
        Campaign campaign = Start(0, [Captain, Heavy]);
        Squad heavy = campaign.State.Armies[0].Squads[1];
        Kit good = new(3, WeaponShape.Hammer, Grip.BothHands);
        Kit found = new(1, WeaponShape.Sword, Grip.Shield, Blessing: 1);
        heavy.Kit = good;
        int gain = campaign.GainFrom(found, heavy);
        Assert.Equal(0, campaign.GainFrom(found with { Blessing = 0 }, heavy));
        Assert.InRange(gain, 1, (campaign.WorthOf(heavy) * Rules.Worth / FixedMath.Whole) + 1);
        campaign.State.Players[0].NewSets.Add(new NewSet(heavy.Id, found));
        campaign.Execute(new EndTurn());
        Assert.Equal(good with { Blessing = 1 }, heavy.Kit);
        Assert.Equal(0, campaign.GainFrom(found, heavy));
    }

    /// <summary>What was found today counts for the temple as well.</summary>
    [Fact]
    public void Nobody_pays_a_temple_for_what_they_have_found_already()
    {
        Campaign campaign = Start(1, [Captain, Riders]);
        Squad riders = campaign.State.Armies[0].Squads[1];
        List<NewSet> found = campaign.State.Players[0].NewSets;
        found.Add(new NewSet(riders.Id, new Kit(1, Blessing: 1)));
        Assert.Equal("refusal.has-new-set", campaign.Execute(new ConsecrateKit("home", riders.Id)).Refusal);
        found[0] = new NewSet(riders.Id, new Kit(1));
        Assert.True(campaign.Execute(new ConsecrateKit("home", riders.Id)).IsDone);
        campaign.Execute(new EndTurn());
        Assert.Equal(new Kit(1, Blessing: 1), riders.Kit);
    }

    /// <summary>
    /// One set in four, out of lairs and from merchants alike, as many steps as it is well made. It is the last that chance decides about a
    /// set, so everything else is as it would be without any consecration.
    /// </summary>
    [Fact]
    public void Now_and_then_a_set_is_consecrated()
    {
        const int games = 600;
        GameContent never = Content with { Rules = Content.Rules with { Equipment = Content.Rules.Equipment with { Blessing = null } } };
        MapSite lair = new("lair", "base:cursed-keep", "Lair", 8, 4, 100, [new SquadSpec(Wolves)]);
        Kit[] lairs = [.. Found(Content)];
        Assert.Equal([.. Found(never)], Plain(lairs));
        Check(lairs);

        Kit[] wares = [.. Sold(Content)];
        Assert.Equal([.. Sold(never)], Plain(wares));
        Check(wares);

        static Kit[] Plain(IEnumerable<Kit> sets) => [.. sets.Select(set => set with { Blessing = 0 })];

        static void Check(Kit[] sets)
        {
            int blessed = sets.Count(set => set.Blessing > 0);
            Assert.InRange(blessed, sets.Length * 18 / 100, sets.Length * 32 / 100);
            Assert.All(sets, set => Assert.True(set.Blessing == 0 || set.Blessing == set.Craft));
        }

        IEnumerable<Kit> Found(GameContent content) => Enumerable.Range(1, games).Select(seed =>
        {
            Campaign campaign = CampaignTests.Map(lair).StartCampaign(content, (ulong)seed, humanStart: 0);
            campaign.State.Artifacts.Clear();
            return campaign.SetOf(campaign.State.Sites[0]);
        }).OfType<Kit>();

        IEnumerable<Kit> Sold(GameContent content)
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                Campaign campaign = CampaignTests.Map(Home, Away).StartCampaign(content, seed, humanStart: 0);
                List<Kit> seen = [];
                while (campaign.State.Turn < 40)
                {
                    CampaignTests.PlayRound(campaign);
                    foreach (Traveller traveller in campaign.State.Travellers.Where(traveller => traveller.Until == campaign.State.Turn + content.Rules.Travellers.Stay))
                    {
                        seen.AddRange(traveller.Sets);
                    }
                }

                foreach (Kit set in seen)
                {
                    yield return set;
                }
            }
        }
    }

    [Fact]
    public void A_merchant_asks_more_for_a_consecrated_set()
    {
        Campaign campaign = Start(0, [Captain, Riders]);
        Site home = campaign.State.Sites[0];
        campaign.State.Travellers.Add(new Traveller { Kind = TravellerKind.Merchant, Host = 0, Site = home.Id, Position = home.Position, Until = 100 });
        campaign.State.Travellers[0].Sets.AddRange([new Kit(2), new Kit(2, Blessing: 2)]);
        Assert.Equal([50, 60], campaign.SetOffersAt(home).Select(offer => offer.Price));
    }

    [Fact]
    public void Saves_keep_it_and_older_ones_know_nothing_of_it()
    {
        Campaign campaign = Start(1, [Captain, Heavy, Archers]);
        Army army = campaign.State.Armies[0];
        Assert.True(campaign.Execute(new ConsecrateKit("home", army.Squads[2].Id)).IsDone);
        army.Squads[1].Kit = new Kit(2, WeaponShape.Mace, Grip.BothHands, 3);
        string file = Save(campaign);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal((army.Squads[1].Kit, army.Squads[2].Kit), (loaded.State.Armies[0].Squads[1].Kit, loaded.State.Armies[0].Squads[2].Kit));

        // The day on which they were consecrated goes on: the smiths would still find time for them.
        Assert.True(loaded.State.Armies[0].Squads[2].StaysToday);

        JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
        foreach (JsonObject squad in save["state"]!["armies"]![0]!["squads"]!.AsArray().OfType<JsonObject>())
        {
            Assert.True(squad.Remove("staysToday"));
            (squad["kit"] as JsonObject)?.Remove("blessing");
        }

        save["state"]!["armies"]![0]!["squads"]![2]!["kit"]!["craft"] = 1;
        File.WriteAllText(file, save.ToJsonString());
        Army older = SaveFile.Load(file, Content).Campaign.State.Armies[0];
        Assert.Equal((new Kit(2, WeaponShape.Mace, Grip.BothHands), new Kit(1), false), (older.Squads[1].Kit, older.Squads[2].Kit, older.Squads[2].StaysToday));

        foreach (Kit impossible in (Kit[])[new(0), new(0, Blessing: 4), new(1, Blessing: -1)])
        {
            army.Squads[2].Kit = impossible;
            Assert.Contains("carries weapons and armour that it cannot have", Assert.Throws<ContentException>(() => SaveFile.Load(Save(campaign), Content)).Message, StringComparison.Ordinal);
        }

        army.Squads[2].Kit = null;
        campaign.State.Players[0].NewSets.Add(new NewSet(army.Squads[2].Id, new Kit(0, Blessing: 1)));
        Assert.Contains("found weapons and armour that cannot exist", Assert.Throws<ContentException>(() => SaveFile.Load(Save(campaign), Content)).Message, StringComparison.Ordinal);
    }

    /// <summary>What a temple gives is not worth a day of an army that has somewhere to go.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_computer_marches_first_and_asks_the_temple_only_where_its_army_stays(bool canMarch)
    {
        Campaign campaign = Computer(squads: 9, gold: 400, smiths: 0, temples: 1);
        Army army = campaign.State.Armies[1];
        campaign.State.Sites[1].Followers = 0;
        if (!canMarch)
        {
            army.Squads.ForEach(squad => squad.Movement = 0);
        }

        GridPoint home = army.Position;
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign);
        Assert.Equal(canMarch, home != army.Position);
        Assert.Equal(canMarch ? 0 : 8, events.OfType<KitConsecrated>().Count());
    }

    /// <summary>It goes to the smiths first, and to the temple on the same day.</summary>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 0)]
    public void The_computer_has_a_large_army_consecrated(int smiths, int temples)
    {
        Campaign campaign = Computer(squads: 9, gold: 400, smiths, temples);
        Army army = campaign.State.Armies[1];

        // Nobody else can join.
        campaign.State.Sites[1].Followers = 0;
        GridPoint home = army.Position;
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign);
        Assert.Equal(home, army.Position);
        Squad[] infantry = [.. army.Squads.Where(squad => squad.Unit == Light)];
        Assert.Equal((smiths * infantry.Length, temples * infantry.Length), (events.OfType<KitImproved>().Count(), events.OfType<KitConsecrated>().Count()));
        Assert.All(infantry, squad => Assert.Equal((smiths, temples), (squad.Kit!.Craft, squad.Kit.Blessing)));
        Assert.True(events.Index().LastOrDefault(happened => happened.Item is KitImproved).Index <= events.Index().FirstOrDefault(happened => happened.Item is KitConsecrated).Index || temples == 0);
    }

    [Fact]
    public void The_computer_would_rather_have_more_squads_first()
    {
        Assert.DoesNotContain(CampaignAi.PlayTurn(Computer(squads: 3, gold: 400, smiths: 0, temples: 1)), happened => happened is KitConsecrated);
        Assert.DoesNotContain(CampaignAi.PlayTurn(Computer(squads: 9, gold: 5, smiths: 0, temples: 1)), happened => happened is KitConsecrated);
    }

    [Fact]
    public void Rules_for_consecration_that_make_no_sense_say_what_is_wrong()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        foreach ((string file, string before, string after, string problem) in ((string, string, string, string)[])
        [
            ("rules.json", "\"blessing\": { \"attack\": 200", "\"blessing\": { \"attack\": -1", "rules: equipment.blessing.attack is -1, outside 0 to 10000"),
            ("rules.json", "\"resistance\": 500, \"worth\"", "\"resistance\": 10001, \"worth\"", "rules: equipment.blessing.resistance is 10001, outside 0 to 10000"),
            ("rules.json", "\"price\": 300, \"odds\"", "\"price\": 0, \"odds\"", "rules: equipment.blessing.price is 0, outside 1 to 10000"),
            ("rules.json", "\"odds\": 2500 }", "\"odds\": 25000 }", "rules: equipment.blessing.odds is 25000, outside 0 to 10000"),
            ("rules.json", "\"blessingPrice\": 5", "\"blessingPrice\": -5", "rules: travellers.blessingPrice is -5, outside 0 to 100000"),
            ("buildings.json", "\"blessing\": 1", "\"blessing\": 11", "base:town-temple: blessing is 11, outside 0 to 10"),
        ])
        {
            string own = File.ReadAllText(Path.Combine(Folders.BaseContent, file));
            Assert.Contains(before, own, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own);
        }
    }

    /// <summary>A whole army that is consecrated wins more, and about as much more as its strength says. The balance report measures it exactly.</summary>
    [Fact]
    public void An_army_with_consecrated_weapons_wins_more()
    {
        UnitDef[] troops = [.. ((string[])[Light, Heavy, Archers, Riders]).Select(unit => Content.Units[unit])];
        int edge = Appraiser.EdgeOfTenPercent(Content.Rules, troops, 200, seed: 1);
        FactionDef order = Content.Factions["base:order"] with { Grip = Grip.BothHands };
        int lead = Appraiser.LeadOf(Content, order, troops, 200, edge, seed: 1, new Kit(0, Blessing: 3)) - Appraiser.LeadOf(Content, order, troops, 200, edge, seed: 1);
        Assert.InRange(lead, 200, 1500);
    }

    /// <summary>The army of a player stands at its capital, in which so many buildings of the temple and of the smiths stand. The player has 1000 gold.</summary>
    private static Campaign Start(int temples, IReadOnlyList<string> squads, int smiths = 0)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] }).StartCampaign(Content, seed: 1, humanStart: 0);
        campaign.State.Players[0].Gold = 1000;
        Furnish(campaign.State.Sites[0], smiths, temples);
        campaign.State.Travellers.Clear();
        return campaign;
    }

    /// <summary>The same for the computer, who moves next, with a captain and otherwise only light infantry.</summary>
    private static Campaign Computer(int squads, int gold, int smiths, int temples)
    {
        Campaign campaign = Start(0, [Captain, Light]);
        Furnish(campaign.State.Sites[1], smiths, temples);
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

    /// <summary>A capital may begin with a temple, and here nothing else of the kind may stand.</summary>
    private static void Furnish(Site site, int smiths, int temples)
    {
        site.Buildings.RemoveAll(building => Content.Buildings[building] is { Craft: > 0 } or { Blessing: > 0 });
        site.Buildings.AddRange([.. Smiths[..smiths], .. Temples[..temples]]);
    }

    private string Save(Campaign campaign)
    {
        string file = Path.Combine(_folder, "temples.save.json");
        SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
        return file;
    }
}
