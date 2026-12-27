using System.Collections.Frozen;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using static Covenant.Content.Tests.GuildContent;

namespace Covenant.Content.Tests;

/// <summary>The workshops and the larger halls of the guilds: what has to stand before them, what they make for whom, and what they are good for besides.</summary>
public sealed class WorkshopTests
{
    private const string Captain = "base:captain";
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Riders = "base:heavy-cavalry";
    private const string Archers = "base:archer";

    private static readonly GameContent Content = OpenSet;
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    /// <summary>What each of them costs, and everything that has to stand before it.</summary>
    [Theory]
    [InlineData("warriors-hall-2", 2, 100, 6, 0, "warriors-hall")]
    [InlineData("warriors-hall-3", 3, 150, 8, 0, "warriors-hall warriors-hall-2")]
    [InlineData("thieves-hall-2", 2, 75, 6, 0, "thieves-hall")]
    [InlineData("thieves-hall-3", 3, 125, 8, 0, "thieves-hall thieves-hall-2")]
    [InlineData("weaponsmith", 1, 75, 3, 2, "warriors-hall warriors-hall-2")]
    [InlineData("weaponsmith-2", 2, 100, 6, 2, "warriors-hall warriors-hall-2 weaponsmith")]
    [InlineData("weaponsmith-3", 3, 150, 8, 2, "warriors-hall warriors-hall-2 weaponsmith weaponsmith-2 warriors-hall-3")]
    [InlineData("armourer", 1, 75, 3, 2, "warriors-hall warriors-hall-2")]
    [InlineData("armourer-2", 2, 100, 6, 2, "warriors-hall warriors-hall-2 armourer")]
    [InlineData("armourer-3", 3, 150, 8, 2, "warriors-hall warriors-hall-2 armourer armourer-2 warriors-hall-3")]
    [InlineData("bowyer", 1, 50, 3, 1, "thieves-hall thieves-hall-2")]
    [InlineData("bowyer-2", 2, 75, 5, 1, "thieves-hall thieves-hall-2 bowyer")]
    [InlineData("bowyer-3", 3, 100, 7, 1, "thieves-hall thieves-hall-2 bowyer bowyer-2 thieves-hall-3")]
    [InlineData("fletcher", 1, 50, 3, 1, "thieves-hall thieves-hall-2")]
    [InlineData("fletcher-2", 2, 75, 5, 1, "thieves-hall thieves-hall-2 fletcher")]
    [InlineData("fletcher-3", 3, 100, 7, 1, "thieves-hall thieves-hall-2 fletcher fletcher-2 thieves-hall-3")]
    public void What_they_need_and_cost(string id, int tier, int price, int turns, int armaments, string expected)
    {
        BuildingDef building = Content.Buildings[$"base:{id}"];
        Assert.Equal((tier, price, turns, new Goods(Armaments: armaments)), (building.Tier, building.Price, building.Turns, building.Needs));
        string[] way = [.. Content.NeededFor(building, []).SkipLast(1).Select(needed => needed.Id)];
        Assert.Equal(expected, string.Join(' ', way.Select(needed => needed["base:".Length..])));

        // Nothing more is asked, and nothing less is enough. What a standing workshop has needed itself is not asked for again.
        Assert.Empty(Content.LacksOf(building, way));
        string[] halls = [.. way.Where(needed => building.Asks is not null && needed.Contains("-hall", StringComparison.Ordinal))];
        Assert.Equal(way.Where(needed => needed == building.After || halls.Contains(needed)), way.Where(needed => Content.LacksOf(building, [.. way.Except([needed])]).Count > 0));
        Assert.Equal(id.EndsWith("-2", StringComparison.Ordinal) || id.EndsWith("-3", StringComparison.Ordinal), building.Rebuilds);
        Assert.Equal(id.Contains("hall", StringComparison.Ordinal) ? 1 : 0, building.Fame);
    }

    /// <summary>Everybody can equip their army, whatever their towns live from: no farm, no market and no forge ever has to stand for it.</summary>
    [Fact]
    public void No_workshop_ever_needs_an_industry()
    {
        BuildingDef[] workshops = [.. Content.Buildings.Values.Where(building => building.Crafts is not null)];
        Assert.Equal(12, workshops.Length);
        Assert.All(workshops, workshop => Assert.All(Content.NeededFor(workshop, []), needed =>
        {
            Assert.False(needed.Pays, $"{workshop.Id} needs {needed.Id}, and followers work there.");
            Assert.True(needed.District == workshop.District, $"{workshop.Id} needs {needed.Id} of another guild.");
            Assert.True(Content.Places["base:town"].HasRoomFor(needed), $"{needed.Id} does not fit into a town.");
        }));
        Assert.All(Content.Buildings.Values.Where(building => building.Pays), industry => Assert.Null(industry.Crafts));

        // A capital with nothing but its guilds builds all of it and equips its army with the best things.
        Campaign campaign = Start([Captain, Archers]);
        Site home = campaign.State.Sites[0];
        home.Buildings.RemoveAll(building => Content.Buildings[building].Pays);
        foreach (BuildingDef workshop in workshops)
        {
            foreach (BuildingDef needed in Content.NeededFor(workshop, home.Buildings))
            {
                campaign.GiveGold(0, 10_000);
                CampaignTests.Raise(campaign, home, needed.Id);
            }
        }

        campaign.GiveGold(0, 10_000);
        Assert.True(campaign.Execute(new ForgeKit("home", campaign.State.Armies[0].Squads[1].Id)).IsDone);
        Assert.Equal(new Kit(3), campaign.State.Armies[0].Squads[1].Kit);
    }

    /// <summary>
    /// Nobody works for an army while the place is damaged, neither in the workshops nor at the Enchanter. They are still there, so nobody
    /// needs others because of it, and as soon as the damage is repaired everything is as before.
    /// </summary>
    [Fact]
    public void Nobody_is_equipped_at_a_damaged_place()
    {
        Campaign campaign = Start([Captain, Heavy]);
        Site home = campaign.State.Sites[0];
        home.Buildings.AddRange([.. Workshops.Of(1), "base:enchanter"]);
        Squad heavy = campaign.State.Armies[0].Squads[1];
        (home.Rests, home.IsResting) = (1, true);
        ulong before = campaign.State.Hash();
        Assert.Equal(["refusal.damaged", "refusal.damaged"], [campaign.SmithOfferFor(heavy, home).Refusal, campaign.EnchantOfferFor(heavy, home).Refusal]);
        Assert.All(campaign.EquipOffersAt(home), offer => Assert.Equal((0, "refusal.damaged"), (offer.Price, offer.Refusal)));
        Assert.Equal("refusal.damaged", campaign.Execute(new ForgeKit("home", heavy.Id)).Refusal);
        Assert.Equal("refusal.damaged", campaign.Execute(new EnchantKit("home", heavy.Id)).Refusal);
        Assert.Equal(before, campaign.State.Hash());
        Assert.Equal((GearKinds.All, 1), (campaign.MadeAt(home), campaign.EnchanterAt(home)));

        while (home.IsResting)
        {
            Assert.True(campaign.State.Turn < 5);
            CampaignTests.PlayRound(campaign);
        }

        Assert.True(campaign.Execute(new ForgeKit("home", heavy.Id)).IsDone);
        Assert.True(campaign.Execute(new EnchantKit("home", heavy.Id)).IsDone);
    }

    /// <summary>
    /// Armour that adds nothing any more is not offered, whatever it is that fills it up: a shield, a people with better armour, or
    /// the armour of the troops themselves.
    /// </summary>
    [Theory]
    [InlineData(Heavy, Grip.Shield, 0, 2)]
    [InlineData(Heavy, Grip.BothHands, 0, 3)]
    [InlineData(Heavy, Grip.Shield, 11, 1)]
    [InlineData(Heavy, Grip.Shield, 20, 0)]
    [InlineData(Heavy, Grip.Shield, -1, 3)]
    [InlineData(Riders, Grip.Shield, 0, 3)]
    [InlineData(Riders, Grip.Shield, 26, 2)]
    [InlineData(Light, Grip.Shield, 0, 3)]
    public void Nobody_pays_for_armour_that_adds_nothing(string unit, Grip grip, int custom, int steps)
    {
        // Everybody has the same customs here, whatever else their people do.
        GameContent content = Content with
        {
            Cultures = Content.Cultures.ToFrozenDictionary(culture => culture.Key, culture => culture.Value with { Customs = [new CustomDef(new SquadChange(Armour: custom))] }),
        };
        Campaign campaign = Start([Captain, unit], faction => faction with { Grip = grip }, content);
        Site home = campaign.State.Sites[0];
        home.Buildings.AddRange(Workshops.Of(3, GearKinds.Armour));
        Squad squad = campaign.State.Armies[0].Squads[1];
        KitOffer offer = campaign.SmithOfferFor(squad, home);
        Assert.Equal((steps * Workshops.StepFor(content, unit, GearKinds.Armour), steps == 0 ? "refusal.nothing-better" : null), (offer.Price, offer.Refusal));
        Assert.Equal(steps == 0 ? null : steps, offer.Then?.StepsOf(GearKind.Armour));
        Assert.True(steps == 3 || Combat.MostArmour <= ArmourWith(steps));
        Assert.True(steps == 0 || Combat.MostArmour > ArmourWith(steps - 1));

        int ArmourWith(int made) => content.Units[unit].Armour + custom + (content.Units[unit].Arms!.Hands && grip == Grip.Shield ? 20 : 0) + (10 * made);
    }

    /// <summary>With a shield two steps are enough for heavy infantry. Without it the third one helps, so it is offered then.</summary>
    [Fact]
    public void Another_grip_can_make_room_for_more_armour()
    {
        Campaign campaign = Start([Captain, Heavy]);
        Site home = campaign.State.Sites[0];
        home.Buildings.AddRange(Workshops.Of(3, GearKinds.Weapon | GearKinds.Armour));
        Squad heavy = campaign.State.Armies[0].Squads[1];
        Assert.True(campaign.Execute(new ForgeKit("home", heavy.Id)).IsDone);
        Assert.Equal((3, 2), (heavy.Kit!.StepsOf(GearKind.Weapon), heavy.Kit.StepsOf(GearKind.Armour)));
        CampaignTests.PlayRound(campaign);
        KitOffer both = campaign.SmithOfferFor(heavy, home, Grip.BothHands);
        Assert.Equal(Workshops.StepFor(Content, Heavy), both.Price);
        Assert.Equal((3, 3, true), (both.Then!.StepsOf(GearKind.Weapon), both.Then.StepsOf(GearKind.Armour), both.IsDrawn));
    }

    /// <summary>The offer says what comes of the order, for every type of troops, whatever is made and however the infantry shall fight.</summary>
    [Fact]
    public void An_offer_says_what_the_squad_carries_afterwards()
    {
        string[] troops = [.. Content.Units.Values.Where(unit => unit.Arms is not null).Select(unit => unit.Id).Order(StringComparer.Ordinal)];
        int done = 0;
        foreach (GearKinds kinds in Enumerable.Range(1, (int)GearKinds.All).Select(number => (GearKinds)number))
        {
            foreach (Grip? grip in new Grip?[] { null, Grip.Shield, Grip.BothHands })
            {
                // An army cannot hold all of them at once.
                foreach (string[] squads in troops.Chunk(10))
                {
                    Campaign campaign = Start([Captain, .. squads]);
                    Site home = campaign.State.Sites[0];
                    campaign.GiveGold(0, 100_000);
                    home.Buildings.AddRange([.. Workshops.Of(2, GearKinds.Weapon), .. Workshops.Of(1, GearKinds.Armour), .. Workshops.Of(3, GearKinds.Bow | GearKinds.Arrows)]);
                    foreach (Squad squad in campaign.State.Armies[0].Squads.Skip(1))
                    {
                        (Kit? before, int gold) = (squad.Kit, campaign.State.Players[0].Gold);
                        KitOffer offer = campaign.SmithOfferFor(squad, home, grip, kinds);
                        CommandResult result = campaign.Execute(new ForgeKit("home", squad.Id, grip, kinds));
                        Assert.Equal(offer.Refusal, result.Refusal);
                        Assert.Equal(offer.Price, gold - campaign.State.Players[0].Gold);
                        Assert.Equal(offer.Refusal is null ? offer.Then : before, offer.IsDrawn ? squad.Kit! with { Weapon = null } : squad.Kit);

                        // Weapons are only drawn for whoever gets new ones and has a choice.
                        Assert.Equal(offer.IsDrawn, squad.Kit?.Weapon is not null);
                        Assert.True(!offer.IsDrawn || kinds.Include(GearKind.Weapon), $"{squad.Unit} gets other weapons, but only {kinds} are made.");
                        Assert.Null(SetProblem(squad));
                        done += offer.Refusal is null ? 1 : 0;
                    }
                }
            }
        }

        Assert.True(done > 500, $"Only {done} squads were equipped.");

        // Kits have to fit: nothing of what a squad cannot use is written down.
        static string? SetProblem(Squad squad) => squad.Kit is null || squad.Kit == GameContent.WornBy(Content.Units[squad.Unit], squad.Kit) ? null : $"{squad.Unit} has {squad.Kit}";
    }

    /// <summary>What a squad puts on tonight hides only what it makes as good as the workshops do. The rest is still worth its gold.</summary>
    [Fact]
    public void A_new_set_only_hides_what_it_betters()
    {
        Campaign campaign = Start([Captain, Riders]);
        Site home = campaign.State.Sites[0];
        home.Buildings.AddRange([.. Workshops.Of(3, GearKinds.Weapon), .. Workshops.Of(1, GearKinds.Armour)]);
        Squad riders = campaign.State.Armies[0].Squads[1];
        campaign.State.Players[0].NewSets.Add(new NewSet(riders.Id, new Kit(2)));
        KitOffer offer = campaign.SmithOfferFor(riders, home);
        Assert.Equal((3 * Workshops.StepFor(Content, Riders, GearKinds.Weapon), null), (offer.Price, offer.Refusal));
        Assert.True(campaign.Execute(new ForgeKit("home", riders.Id)).IsDone);
        Assert.Equal((3, 0), (riders.Kit!.StepsOf(GearKind.Weapon), riders.Kit.StepsOf(GearKind.Armour)));

        // The set is still worth having for its armour, so they put it on and keep their weapons.
        Assert.Single(campaign.State.Players[0].NewSets);
        campaign.Execute(new EndTurn());
        Assert.Equal((3, 2), (riders.Kit.StepsOf(GearKind.Weapon), riders.Kit.StepsOf(GearKind.Armour)));
    }

    /// <summary>
    /// Each of the larger halls makes a player a little better known, once, however many towns have it. Whoever loses the last of them
    /// loses that again, and rivals count only what they have seen.
    /// </summary>
    [Fact]
    public void Larger_halls_bring_fame_once()
    {
        Campaign campaign = Start([Captain]);
        (Site home, Site away) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        away.Owner = 0;
        int usual = campaign.FameOf(0);
        home.Buildings.AddRange(["base:warriors-hall-2", "base:thieves-hall-2", "base:thieves-hall-3"]);
        Assert.Equal(usual + 3, campaign.FameOf(0));
        away.Buildings.Add("base:warriors-hall-2");
        Assert.Equal(usual + 3, campaign.FameOf(0));
        home.Owner = 1;
        Assert.Equal(usual + 1 - Content.Places["base:capital"].Fame, campaign.FameOf(0));
        Assert.Equal(Content.Places["base:capital"].Fame + 3, campaign.FameOf(1));
        Assert.Equal(0, campaign.FameOf(Player.Nobody));
    }

    /// <summary>What smiths and temples of older games have become is somewhere to be found, with every step before it.</summary>
    [Fact]
    public void What_older_buildings_become_makes_sense()
    {
        Assert.Equal(["base:armourers", "base:magic-workshops", "base:shrines", "base:smithy", "base:town-temple", "base:weaponsmiths"], Content.Buildings.Values.Where(building => building.Becomes is not null).Select(building => building.Id).Order(StringComparer.Ordinal));
        string folder = Directory.CreateTempSubdirectory("covenant-workshops-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
            string own = File.ReadAllText(Path.Combine(Folders.BaseContent, "buildings.json"));
            foreach ((string before, string after, string problem) in ((string, string, string)[])
            [
                ("[\"base:weaponsmith\", \"base:armourer\"]", "[\"base:weaponsmith\", \"base:nowhere\"]", "base:smithy: 'becomes' names other buildings, and 'base:nowhere' is none."),
                ("[\"base:weaponsmith\", \"base:armourer\"]", "[\"base:smithy\"]", "base:smithy: 'becomes' names other buildings, and 'base:smithy' is none."),
                ("[\"base:weaponsmith\", \"base:armourer\"]", "[\"base:weaponsmith\"]", "base:weaponsmiths: cannot become 'base:armourer-2', because nothing before it becomes 'base:armourer'."),
                ("\"training\": 1\n  },\n  {\n    \"id\": \"base:weapon-masters\"", "\"training\": 1, \"rebuilds\": true\n  },\n  {\n    \"id\": \"base:weapon-masters\"", "base:drill-ground: 'rebuilds' is for a building that extends another one, and this one does not."),
                ("\"after\": \"base:weaponsmith-2\"", "\"after\": \"base:weaponsmith\"", "'base:weaponsmith' is made larger as 'base:weaponsmith-2' already, and it cannot become both."),
            ])
            {
                Assert.Contains(before, own, StringComparison.Ordinal);
                File.WriteAllText(Path.Combine(folder, "buildings.json"), own.Replace(before, after, StringComparison.Ordinal));
                Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, folder)).Message, StringComparison.Ordinal);
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The army of a player stands at its capital, which has its halls but no workshops. The player has 1000 gold.</summary>
    private static Campaign Start(IReadOnlyList<string> squads, Func<FactionDef, FactionDef>? change = null, GameContent? content = null)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        MapStart start = map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit))], Faction = change is null ? map.Starts[0].Faction : change(map.Starts[0].Faction) };
        Campaign campaign = (map with { Starts = [start, map.Starts[1]] }).StartCampaign(content ?? Content, seed: 1, humanStart: 0);
        campaign.GiveGold(0, 1000);
        campaign.State.Travellers.Clear();
        return campaign;
    }
}
