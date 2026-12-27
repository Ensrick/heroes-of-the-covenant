using System.Text.Json.Nodes;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Weapons, armour, bows and arrows that an Enchanter has enchanted: what they are good for, who gets them, and for how much.</summary>
public sealed class EnchantingTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Riders = "base:heavy-cavalry";
    private const string Archers = "base:archer";
    private const string Wolves = "base:wolf";

    /// <summary>What the Enchanter of a place is called with one, two and three steps.</summary>
    private static readonly string[] Enchanters = ["base:enchanter", "base:enchanter-2", "base:enchanter-3"];

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly BlessingDef Rules = Content.Rules.Equipment.Blessing!;
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-enchanter-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// Both have to stand in the same town, and the one with fewer steps decides, for every kind of things on its own. The weapons, the
    /// armour and the bows and arrows of an archer say so all at once.
    /// </summary>
    [Theory]
    [InlineData(0, 3, 3, 3)]
    [InlineData(1, 3, 1, 0)]
    [InlineData(2, 1, 2, 3)]
    [InlineData(3, 3, 0, 2)]
    [InlineData(3, 3, 3, 3)]
    public void Things_are_enchanted_as_often_as_both_the_Enchanter_and_their_workshop_can(int enchanter, int weapon, int armour, int bow)
    {
        Campaign campaign = Start(enchanter, [Captain, Archers]);
        Site home = campaign.State.Sites[0];
        home.Buildings.AddRange([.. Workshops.Of(weapon, GearKinds.Weapon), .. Workshops.Of(armour, GearKinds.Armour), .. Workshops.Of(bow, GearKinds.Bow), .. Workshops.Of(1, GearKinds.Arrows)]);

        // What stands in another town of the same player does not help here.
        campaign.State.Sites[1].Owner = 0;
        Furnish(campaign.State.Sites[1], smiths: 3, enchanter: 3);
        int[] expected = [.. ((int[])[weapon, armour, bow, 1]).Select(steps => Math.Min(enchanter, steps))];
        Assert.Equal(enchanter, campaign.EnchanterAt(home));
        Assert.Equal(expected, Kit.Kinds.Select(kind => campaign.EnchantmentAt(home, kind)));
        Assert.Equal(Kit.Kinds.Where(kind => expected[(int)kind] > 0).Together(), campaign.EnchantedAt(home));

        Squad archers = campaign.State.Armies[0].Squads[1];
        KitOffer offer = campaign.EnchantOfferFor(archers, home);
        CommandResult result = campaign.Execute(new EnchantKit("home", archers.Id));
        Assert.Equal(enchanter == 0 ? "refusal.no-enchanter" : null, result.Refusal);
        Assert.Equal(expected, Kit.Kinds.Select(kind => archers.Kit?.EnchantmentOf(kind) ?? 0));
        Assert.All(Kit.Kinds, kind => Assert.Equal(0, archers.Kit?.StepsOf(kind) ?? 0));
        Assert.Equal(offer.Then, archers.Kit);
        Assert.Equal(enchanter == 0 ? [] : [new KitEnchanted(0, "home", archers.Id, archers.Kit!, Before: null)], result.Events);
        Assert.Equal(1000 - PriceFor(Archers, expected), campaign.State.Players[0].Gold);
        Assert.Equal((offer.Price, offer.Price), (offer.ForEnchanter, PriceFor(Archers, expected)));
    }

    /// <summary>Whoever only wants to pay for some of it gets the rest another time, and pays as much for it then.</summary>
    [Fact]
    public void Every_kind_can_be_enchanted_on_its_own()
    {
        Campaign campaign = Start(2, [Captain, Archers, Heavy], smiths: 2);
        (Squad archers, Squad heavy) = (campaign.State.Armies[0].Squads[1], campaign.State.Armies[0].Squads[2]);
        archers.Kit = new Kit(1, Blessing: 1);
        Assert.True(campaign.Execute(new EnchantKit("home", archers.Id, GearKinds.Bow | GearKinds.Armour)).IsDone);
        Assert.Equal(new Kit(1, Blessing: 1, EnchantedArmour: 2, EnchantedBow: 2), archers.Kit);
        Assert.Equal(1000 - PriceFor(Archers, [0, 1, 1, 0]), campaign.State.Players[0].Gold);
        Assert.Equal("refusal.nothing-better", campaign.Execute(new EnchantKit("home", archers.Id, GearKinds.Bow)).Refusal);
        KitEnchanted rest = Assert.IsType<KitEnchanted>(Assert.Single(campaign.Execute(new EnchantKit("home", archers.Id)).Events));
        Assert.Equal((new Kit(1, Blessing: 2), new Kit(1, Blessing: 1, EnchantedArmour: 2, EnchantedBow: 2)), (rest.Kit, rest.Before));

        // Infantry has no use for a bow, and nobody asks for nothing.
        Assert.Equal("refusal.not-for-them", campaign.Execute(new EnchantKit("home", heavy.Id, GearKinds.Bow | GearKinds.Arrows)).Refusal);
        Assert.Equal("refusal.no-smith", campaign.Execute(new EnchantKit("home", heavy.Id, GearKinds.None)).Refusal);
        Assert.Null(heavy.Kit);
    }

    [Theory]
    [InlineData(Archers, 300)]
    [InlineData(Light, 200)]
    [InlineData(Heavy, 200)]
    [InlineData(Riders, 200)]
    public void A_step_costs_a_small_share_of_the_squad(string unit, int share)
    {
        Campaign campaign = Start(3, [Captain, unit], smiths: 3);
        Squad squad = campaign.State.Armies[0].Squads[1];
        Site home = campaign.State.Sites[0];
        foreach (int level in (int[])[1, 3])
        {
            (squad.Kit, squad.Level) = (null, level);
            Assert.Equal((FixedMath.ApplyBasisPoints(campaign.WorthOf(squad), 3 * share), null), PriceOf());
            squad.Kit = new Kit(3, Blessing: 2);
            Assert.Equal((FixedMath.ApplyBasisPoints(campaign.WorthOf(squad), share), null), PriceOf());
            squad.Kit = new Kit(0, Blessing: 3);
            Assert.Equal((0, "refusal.nothing-better"), PriceOf());
        }

        (int Price, string? Refusal) PriceOf() => campaign.EnchantOfferFor(squad, home) is var offer ? (offer.Price, offer.Refusal) : default;
    }

    [Fact]
    public void Nothing_is_enchanted_where_it_cannot_be()
    {
        Campaign campaign = Start(1, [Captain, Wolves, Light, Archers], smiths: 1);
        Army army = campaign.State.Armies[0];
        Furnish(campaign.State.Sites[1], smiths: 3, enchanter: 3);
        ulong before = campaign.State.Hash();
        Refuse("refusal.takes-no-gear", "home", army.Squads[0]);
        Refuse("refusal.takes-no-gear", "home", army.Squads[1]);
        Refuse("refusal.not-your-place", "away", army.Squads[2]);
        Refuse("refusal.no-army-here", "home", campaign.State.Armies[1].Squads[0]);
        Assert.Equal(before, campaign.State.Hash());

        campaign.GiveGold(0, 1);
        Refuse("refusal.no-gold", "home", army.Squads[2]);

        // An Enchanter without any workshop has nothing to work on, however that has come about.
        campaign.State.Sites[0].Buildings.RemoveAll(building => Content.Buildings[building].Crafts is not null);
        Refuse("refusal.no-smith", "home", army.Squads[2]);
        campaign.State.Sites[0].Buildings.AddRange(Workshops.Of(1));
        army.Squads[2].Movement = 0;
        Refuse("refusal.too-tired", "home", army.Squads[2]);
        army.Position = new GridPoint(6, 4);
        Refuse("refusal.no-army-here", "home", army.Squads[3]);
        Assert.Empty(campaign.EnchantOffersAt(campaign.State.Sites[0]));
        Assert.All(army.Squads, squad => Assert.Null(squad.Kit));

        void Refuse(string refusal, string site, Squad squad) => Assert.Equal(refusal, campaign.Execute(new EnchantKit(site, squad.Id)).Refusal);
    }

    /// <summary>Whoever stays for the workshops has time for the Enchanter, whichever comes first, and neither spoils what the other has done.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Workshops_and_Enchanter_work_for_the_same_squad_on_one_day(bool smithsFirst)
    {
        Campaign campaign = Start(2, [Captain, Heavy], smiths: 2);
        (Army army, Site home) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        Squad heavy = army.Squads[1];
        KitOffer both = campaign.EquipOffersAt(home)[1];

        // Two steps of weapons and two of armour, from each of the two.
        Assert.Equal((2 * Workshops.StepFor(Content, Heavy), PriceFor(Heavy, [2, 2, 0, 0]), null), (both.ForSmiths, both.ForEnchanter, both.Refusal));
        Assert.Equal((0, "refusal.takes-no-gear"), (campaign.EquipOffersAt(home)[0].Price, campaign.EquipOffersAt(home)[0].Refusal));

        CampaignCommand[] orders = [new ForgeKit("home", heavy.Id), new EnchantKit("home", heavy.Id)];
        ulong hash = campaign.State.Hash();
        foreach (CampaignCommand order in smithsFirst ? orders : [.. orders.Reverse()])
        {
            Assert.True(campaign.Execute(order).IsDone);
            Assert.NotEqual(hash, campaign.State.Hash());
            hash = campaign.State.Hash();
        }

        Assert.Equal((2, 2, Grip.Shield), (heavy.Kit!.Craft, heavy.Kit.Blessing, heavy.Kit.Grip));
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
        Campaign campaign = Start(0, [Captain, Light, Heavy], smiths: 1);
        Site home = campaign.State.Sites[0];
        (Squad light, Squad heavy) = (campaign.State.Armies[0].Squads[1], campaign.State.Armies[0].Squads[2]);
        Assert.Equal([null, "refusal.no-enchanter"], ((KitOffer[])[campaign.EquipOffersAt(home)[1], campaign.EnchantOffersAt(home)[1]]).Select(offer => offer.Refusal));
        home.Buildings.Add(Enchanters[0]);
        light.Kit = new Kit(1, Blessing: 1);
        heavy.Movement = 0;
        Assert.Equal(["refusal.takes-no-gear", "refusal.nothing-better", "refusal.too-tired"], campaign.EquipOffersAt(home).Select(offer => offer.Refusal));

        light.Kit = new Kit(0, Blessing: 1);
        KitOffer offer = campaign.EquipOffersAt(home)[1];
        Assert.Equal((null, 0, Workshops.StepFor(Content, Light)), (offer.Refusal, offer.ForEnchanter, offer.ForSmiths));
        Assert.Equal(new Kit(1, Grip: Grip.Shield, Blessing: 1), offer.Then);
    }

    /// <summary>Two elements once or one of them twice: that makes no difference to whoever resists nothing.</summary>
    [Theory]
    [InlineData("base:order", 1)]
    [InlineData("base:life-order", 2)]
    public void The_elements_are_those_of_the_faith(string faith, int elements)
    {
        FactionDef people = Content.Factions["base:order"] with { Faith = faith };
        UnitDef archers = Content.Units[Archers];
        StrikingMagic magic = Content.MagicOf(people, archers, new Kit(0, Blessing: 2))!;
        foreach (IReadOnlyDictionary<string, int> of in (IReadOnlyDictionary<string, int>[])[magic.Blows, magic.Shots])
        {
            Assert.Equal(elements, of.Count);
            Assert.Equal(2 * 2 * 600, of.Values.Sum());
            Assert.Equal(Content.Faiths[faith].Elements.Distinct().Order(StringComparer.Ordinal), of.Keys.Order(StringComparer.Ordinal));
        }

        Assert.Null(Content.MagicOf(people, archers, new Kit(3)));
        Assert.Null(Content.MagicOf(people, archers, null));
        Assert.Null(Content.MagicOf(null, archers, new Kit(0, Blessing: 2)));
        LookDef look = Content.LookOf(Content.Units[Heavy], people, new Kit(0, Blessing: 2));
        Assert.Equal((2, Content.Elements[Content.Faiths[faith].Elements[0]].Color), (look.Blessing, look.Glow));
        Assert.Null(Content.LookOf(Content.Units[Heavy], people, new Kit(3)).Glow);

        // Nobody sees by the armour of a squad that it is enchanted, but its number says so.
        look = Content.LookOf(Content.Units[Heavy], people, new Kit(0, EnchantedArmour: 3));
        Assert.Equal((3, null), (look.Blessing, look.Glow));
    }

    /// <summary>Enchanted weapons only help blows. The bow and the arrows help shots, each of them half as much, and armour neither.</summary>
    [Fact]
    public void Every_kind_only_helps_with_what_it_is_for()
    {
        FactionDef order = Content.Factions["base:order"];
        UnitDef archers = Content.Units[Archers];
        Assert.Equal([(2400, 0, 0), (0, 0, 3000), (0, 1200, 0), (0, 1200, 0)], Kit.Kinds.Select(kind => ChangesOf(new Kit(0).WithEnchanted(kind, 2))));
        Assert.Equal((2400, 2400, 3000), ChangesOf(new Kit(0, Blessing: 2)));

        // Whoever has no bow gets nothing out of one.
        Assert.Null(Content.MagicOf(order, Content.Units[Heavy], new Kit(0, EnchantedBow: 3, EnchantedArrows: 3)));

        (int Blows, int Shots, int Resistance) ChangesOf(Kit kit) => Content.MagicOf(order, archers, kit) is var magic && Content.ResistanceOf(order, archers, kit) is { } resists
            ? (magic?.Blows.Values.Sum() ?? 0, magic?.Shots.Values.Sum() ?? 0, resists.GetValueOrDefault("base:fire") - Content.ResistanceOf(order).GetValueOrDefault("base:fire")) : default;
    }

    [Fact]
    public void Armour_spares_its_squad_harm_from_every_element()
    {
        FactionDef order = Content.Factions["base:order"];
        UnitDef heavy = Content.Units[Heavy];
        IReadOnlyDictionary<string, int> usual = Content.ResistanceOf(order);
        IReadOnlyDictionary<string, int> better = Content.ResistanceOf(order, heavy, new Kit(0, Blessing: 2))!;
        Assert.Equal(Content.Elements.Keys.Order(StringComparer.Ordinal), better.Keys.Order(StringComparer.Ordinal));
        Assert.All(better, pair => Assert.Equal(usual.GetValueOrDefault(pair.Key) + 3000, pair.Value));
        Assert.Equal(usual, Content.ResistanceOf(order, heavy, new Kit(3)));
        Assert.Equal(usual, Content.ResistanceOf(order, heavy, null));
        Assert.Equal(usual, Content.ResistanceOf(order, heavy, new Kit(0, Blessing: 3, EnchantedArmour: 0)));

        // Nobody is ever safe from spells.
        GameContent holy = Content with { Rules = Content.Rules with { Equipment = Content.Rules.Equipment with { Blessing = Rules with { Armour = Rules.Armour! with { Change = new MagicChange(Resistance: 3000) } } } } };
        IReadOnlyDictionary<string, int> most = holy.ResistanceOf(order, heavy, new Kit(0, Blessing: 3))!;
        Assert.Equal((Content.Rules.Resistance.Most, 7000), (most["base:fire"], most["base:chaos"]));
        Assert.Equal(Content.Rules.Resistance.Most, most.Values.Max());
    }

    [Fact]
    public void They_fight_with_it_at_once()
    {
        Campaign campaign = Start(2, [Captain, Riders], smiths: 2);
        (Army army, Army rival) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Squad riders = army.Squads[1];
        (int strength, int worth) = (campaign.StrengthOf([riders]), campaign.WorthOf(riders));
        Assert.Equal((0, 0), InBattle());
        ulong plain = Encounter().Hash();
        Assert.True(campaign.Execute(new EnchantKit("home", riders.Id)).IsDone);

        // Chaos suffers a fifth more from the element of Order.
        Assert.Equal((2 * 2 * 600 * 12 / 10, 2 * 1500), InBattle());
        Assert.NotEqual(plain, Encounter().Hash());
        Assert.InRange(campaign.StrengthOf([riders]) - strength, worth * 3 / 100, worth * 15 / 100);

        // It is seen like the level.
        rival.Position = new GridPoint(6, 4);
        Assert.Equal(2, campaign.ViewOf(1).FindArmy(army.Id)!.Squads[1].Kit!.Blessing);

        Encounter Encounter() => campaign.EncounterAt(rival.Position, army.Squads, army.Owner);

        (int Magic, int Resistance) InBattle()
        {
            Battle battle = Encounter().Begin(seed: 1, number: 0);
            BattleSquad ours = battle.Squads.Single(squad => squad.SquadId == riders.Id);
            return (ours.MagicAgainst(battle.Squads.First(squad => squad.Side == Battle.Defender), shoots: false), ours.ResistanceTo("base:fire"));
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

    /// <summary>Whoever is armed better already is still glad of a set that is enchanted, and keeps what it has.</summary>
    [Fact]
    public void A_set_leaves_its_magic_to_a_better_armed_squad()
    {
        Campaign campaign = Start(0, [Captain, Heavy]);
        Squad heavy = campaign.State.Armies[0].Squads[1];
        Kit good = new(3, WeaponShape.Hammer, Grip.BothHands);
        Kit found = new(1, WeaponShape.Sword, Grip.Shield, Blessing: 1);
        heavy.Kit = good;
        int gain = campaign.GainFrom(found, heavy);
        Assert.Equal(0, campaign.GainFrom(found with { Blessing = 0 }, heavy));
        Assert.InRange(gain, 1, campaign.WorthOf(heavy) * 9 / 100);
        campaign.State.Players[0].NewSets.Add(new NewSet(heavy.Id, found));
        campaign.Execute(new EndTurn());
        Assert.Equal(good with { Blessing = 1 }, heavy.Kit);
        Assert.Equal(0, campaign.GainFrom(found, heavy));

        // It takes only what is more than it has, kind by kind.
        heavy.Kit = good with { Blessing = 0, EnchantedArmour = 2 };
        Assert.True(campaign.GainFrom(found, heavy) > 0);
        Assert.Equal(good with { Blessing = 1, EnchantedArmour = 2 }, GameContent.WornBy(Content.Units[Heavy], Content.PutOn(heavy.Kit, found, Content.Units[Heavy])!));
    }

    /// <summary>What was found today counts for the Enchanter as well.</summary>
    [Fact]
    public void Nobody_pays_an_Enchanter_for_what_they_have_found_already()
    {
        Campaign campaign = Start(1, [Captain, Riders], smiths: 1);
        Squad riders = campaign.State.Armies[0].Squads[1];
        List<NewSet> found = campaign.State.Players[0].NewSets;
        found.Add(new NewSet(riders.Id, new Kit(1, Blessing: 1)));
        Assert.Equal("refusal.has-new-set", campaign.Execute(new EnchantKit("home", riders.Id)).Refusal);
        found[0] = new NewSet(riders.Id, new Kit(1));
        Assert.True(campaign.Execute(new EnchantKit("home", riders.Id)).IsDone);
        campaign.Execute(new EndTurn());
        Assert.Equal(new Kit(1, Blessing: 1), riders.Kit);
    }

    /// <summary>
    /// One set in four, out of lairs and from merchants alike, as many steps as it is well made. It is the last that chance decides about a
    /// set, so everything else is as it would be without any magic.
    /// </summary>
    [Fact]
    public void Now_and_then_a_set_is_enchanted()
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
            int enchanted = sets.Count(set => set.Blessing > 0);
            Assert.InRange(enchanted, sets.Length * 18 / 100, sets.Length * 32 / 100);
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
    public void A_merchant_asks_more_for_an_enchanted_set()
    {
        Campaign campaign = Start(0, [Captain, Riders]);
        Site home = campaign.State.Sites[0];
        campaign.State.Travellers.Add(new Traveller { Kind = TravellerKind.Merchant, Host = 0, Site = home.Id, Position = home.Position, Until = 100 });
        campaign.State.Travellers[0].Sets.AddRange([new Kit(2), new Kit(2, Blessing: 2)]);
        Assert.Equal([50, 70], campaign.SetOffersAt(home).Select(offer => offer.Price));
    }

    [Fact]
    public void Saves_keep_it_and_older_ones_know_nothing_of_it()
    {
        Campaign campaign = Start(1, [Captain, Heavy, Archers], smiths: 1);
        Army army = campaign.State.Armies[0];
        Assert.True(campaign.Execute(new EnchantKit("home", army.Squads[2].Id)).IsDone);
        army.Squads[1].Kit = new Kit(2, WeaponShape.Mace, Grip.BothHands, 3, EnchantedArmour: 1);
        string file = Save(campaign);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal((army.Squads[1].Kit, army.Squads[2].Kit), (loaded.State.Armies[0].Squads[1].Kit, loaded.State.Armies[0].Squads[2].Kit));

        // The day on which they were enchanted goes on: the workshops would still find time for them.
        Assert.True(loaded.State.Armies[0].Squads[2].StaysToday);

        // A file from before one could enchant every kind on its own says nothing about them, and means all of it.
        JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
        Assert.True(((JsonObject)save["state"]!["armies"]![0]!["squads"]![1]!["kit"]!).Remove("enchantedArmour"));
        File.WriteAllText(file, save.ToJsonString());
        Kit all = SaveFile.Load(file, Content).Campaign.State.Armies[0].Squads[1].Kit!;
        Assert.All(Kit.Kinds, kind => Assert.Equal(3, all.EnchantmentOf(kind)));
        foreach (JsonObject squad in save["state"]!["armies"]![0]!["squads"]!.AsArray().OfType<JsonObject>())
        {
            Assert.True(squad.Remove("staysToday"));
            (squad["kit"] as JsonObject)?.Remove("blessing");
        }

        save["state"]!["armies"]![0]!["squads"]![2]!["kit"]!["craft"] = 1;
        File.WriteAllText(file, save.ToJsonString());
        Army older = SaveFile.Load(file, Content).Campaign.State.Armies[0];
        Assert.Equal((new Kit(2, WeaponShape.Mace, Grip.BothHands), new Kit(1), false), (older.Squads[1].Kit, older.Squads[2].Kit, older.Squads[2].StaysToday));

        foreach (Kit impossible in (Kit[])[new(0), new(0, Blessing: 4), new(1, Blessing: -1), new(1, EnchantedBow: 4), new(1, EnchantedArmour: -1), new(0, EnchantedArrows: 0)])
        {
            army.Squads[2].Kit = impossible;
            Assert.Contains("carries weapons and armour that it cannot have", Assert.Throws<ContentException>(() => SaveFile.Load(Save(campaign), Content)).Message, StringComparison.Ordinal);
        }

        army.Squads[2].Kit = null;
        campaign.State.Players[0].NewSets.Add(new NewSet(army.Squads[2].Id, new Kit(0, Blessing: 1)));
        Assert.Contains("found weapons and armour that cannot exist", Assert.Throws<ContentException>(() => SaveFile.Load(Save(campaign), Content)).Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// It goes to the workshops first, and to the Enchanter on the same day. That only does what is worth its price, kind by kind: hardly
    /// anything that hurts a squad is a spell, so armour is not.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_computer_has_enchanted_what_is_worth_its_price(int enchanter)
    {
        Campaign campaign = Computer(squads: 9, gold: 400, smiths: 1, enchanter);
        Army army = campaign.State.Armies[1];
        Squad[] infantry = [.. army.Squads.Where(squad => squad.Unit == Light)];

        // Nobody else can join.
        campaign.State.Sites[1].Followers = 0;
        GridPoint home = army.Position;
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign);
        Assert.Equal(home, army.Position);
        Assert.Equal((infantry.Length, enchanter * infantry.Length), (events.OfType<KitImproved>().Count(), events.OfType<KitEnchanted>().Count()));
        Assert.All(infantry, squad => Assert.Equal((1, 1, enchanter, 0), (squad.Kit!.StepsOf(GearKind.Weapon), squad.Kit.StepsOf(GearKind.Armour), squad.Kit.EnchantmentOf(GearKind.Weapon), squad.Kit.EnchantmentOf(GearKind.Armour))));
        Assert.True(events.Index().LastOrDefault(happened => happened.Item is KitImproved).Index <= events.Index().FirstOrDefault(happened => happened.Item is KitEnchanted).Index || enchanter == 0);
    }

    [Fact]
    public void The_computer_would_rather_have_more_squads_first()
    {
        Assert.DoesNotContain(CampaignAi.PlayTurn(Computer(squads: 3, gold: 400, smiths: 1, enchanter: 1)), happened => happened is KitEnchanted);
        Assert.DoesNotContain(CampaignAi.PlayTurn(Computer(squads: 9, gold: 0, smiths: 1, enchanter: 1)), happened => happened is KitEnchanted);
    }

    [Fact]
    public void Rules_for_enchanting_that_make_no_sense_say_what_is_wrong()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        foreach ((string file, string before, string after, string problem) in ((string, string, string, string)[])
        [
            ("rules.json", "\"blows\": 600 }", "\"blows\": -1 }", "rules: equipment.blessing.weapon.change.blows is -1, outside 0 to 10000"),
            ("rules.json", "\"bow\": { \"change\": { \"shots\": 300 }", "\"bow\": { \"change\": { \"shots\": 10001 }", "rules: equipment.blessing.bow.change.shots is 10001, outside 0 to 10000"),
            ("rules.json", "\"resistance\": 1500 }", "\"resistance\": 10001 }", "rules: equipment.blessing.armour.change.resistance is 10001, outside 0 to 10000"),
            ("rules.json", "\"resistance\": 1500 }", "}", "rules: equipment.blessing.armour.change says what changes, and it is empty."),
            ("rules.json", "\"blows\": 600 }, \"price\": 100", "\"blows\": 600 }, \"price\": 0", "rules: equipment.blessing.weapon.price is 0, outside 1 to 10000"),
            ("rules.json", "\"odds\": 2500\n", "\"odds\": 25000\n", "rules: equipment.blessing.odds is 25000, outside 0 to 10000"),
            ("rules.json", "\"blessingPrice\": 10", "\"blessingPrice\": -5", "rules: travellers.blessingPrice is -5, outside 0 to 100000"),
            ("buildings.json", "\"enchants\": 1", "\"enchants\": 11", "base:enchanter: enchants is 11, outside 0 to 10"),
        ])
        {
            string own = File.ReadAllText(Path.Combine(Folders.BaseContent, file));
            Assert.Contains(before, own, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own);
        }
    }

    /// <summary>
    /// Until every kind could be enchanted on its own, all of it was one number that a temple gave. A pack that still says so would
    /// change nothing without anybody noticing, so it is told which word nobody knows any more.
    /// </summary>
    [Theory]
    [InlineData("rules.json", "\"weapon\": { \"change\": { \"blows\": 600 }, \"price\": 100 }", "\"attack\": 200, \"resistance\": 500, \"worth\": 130, \"price\": 300", "attack")]
    [InlineData("rules.json", "\"weapon\": { \"change\": { \"blows\": 600 }, \"price\": 100 }", "\"resistance\": 500", "resistance")]
    [InlineData("rules.json", "\"weapon\": { \"change\": { \"blows\": 600 }, \"price\": 100 }", "\"worth\": 130", "worth")]
    [InlineData("rules.json", "\"weapon\": { \"change\": { \"blows\": 600 }, \"price\": 100 }", "\"price\": 300", "price")]
    [InlineData("rules.json", "\"change\": { \"blows\": 600 }", "\"change\": { \"attack\": 200 }", "attack")]
    [InlineData("buildings.json", "\"enchants\": 1", "\"blessing\": 1", "blessing")]
    public void A_pack_with_the_words_of_consecration_is_told_so(string file, string before, string after, string word)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        string own = File.ReadAllText(Path.Combine(Folders.BaseContent, file));
        Assert.Contains(before, own, StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(_folder, file), own.Replace(before, after, StringComparison.Ordinal));
        string problem = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message;
        Assert.Contains(file, problem, StringComparison.Ordinal);
        Assert.Contains($"'{word}'", problem, StringComparison.Ordinal);
    }

    /// <summary>A whole army with enchanted things wins more, and about as much more as its strength says. The balance report measures it exactly.</summary>
    [Fact]
    public void An_army_with_enchanted_weapons_wins_more()
    {
        UnitDef[] troops = [.. ((string[])[Light, Heavy, Archers, Riders]).Select(unit => Content.Units[unit])];
        int edge = Appraiser.EdgeOfTenPercent(Content.Rules, troops, 200, seed: 1);
        FactionDef order = Content.Factions["base:order"] with { Grip = Grip.BothHands };
        int lead = Appraiser.LeadOf(Content, order, troops, 200, edge, seed: 1, new Kit(0, Blessing: 3)) - Appraiser.LeadOf(Content, order, troops, 200, edge, seed: 1);
        Assert.InRange(lead, 200, 1500);
    }

    /// <summary>What a squad of level 1 pays for so many steps of each kind, in the order of the kinds.</summary>
    private static int PriceFor(string unit, int[] steps) =>
        steps.Sum() == 0 ? 0 : Math.Max(1, FixedMath.ApplyBasisPoints(Content.Units[unit].Price, Kit.Kinds.Sum(kind => steps[(int)kind] * Rules.Of(kind)!.Price)));

    /// <summary>The army of a player stands at its capital, where the Enchanter and the workshops for every kind have so many steps. The player has 1000 gold.</summary>
    private static Campaign Start(int enchanter, IReadOnlyList<string> squads, int smiths = 0)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] }).StartCampaign(Content, seed: 1, humanStart: 0);
        campaign.GiveGold(0, 1000);
        Furnish(campaign.State.Sites[0], smiths, enchanter);
        campaign.State.Travellers.Clear();
        return campaign;
    }

    /// <summary>The same for the computer, who moves next, with a captain and otherwise only light infantry.</summary>
    private static Campaign Computer(int squads, int gold, int smiths, int enchanter)
    {
        Campaign campaign = Start(0, [Captain, Light]);
        Furnish(campaign.State.Sites[1], smiths, enchanter);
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

    /// <summary>A capital may begin with a workshop, and here nothing else of the kind may stand.</summary>
    private static void Furnish(Site site, int smiths, int enchanter)
    {
        site.Buildings.RemoveAll(building => Content.Buildings[building].WorksForSquads);
        site.Buildings.AddRange([.. Workshops.Of(smiths), .. Enchanters[..enchanter]]);
    }

    private string Save(Campaign campaign)
    {
        string file = Path.Combine(_folder, "enchanter.save.json");
        SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
        return file;
    }
}
