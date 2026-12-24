using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Workshops that equip the army which stands at their place: how well, for whom, for how much, and when the computer has it done.</summary>
public sealed class SmithTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Light = "base:light-infantry";
    private const string Skirmisher = "base:skirmisher";
    private const string Heavy = "base:heavy-infantry";
    private const string Riders = "base:heavy-cavalry";
    private const string Archers = "base:archer";
    private const string Wolves = "base:wolf";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-smiths-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Every_step_of_the_workshops_makes_everything_a_step_better(int buildings)
    {
        Campaign campaign = Start(buildings, [Captain, Archers]);

        // What stands in another town of the same player does not help here.
        campaign.State.Sites[1].Owner = 0;
        campaign.State.Sites[1].Buildings.AddRange(Workshops.Of(3));
        Assert.All(Kit.Kinds, kind => Assert.Equal(buildings, campaign.CraftAt(campaign.State.Sites[0], kind)));
        Squad archers = campaign.State.Armies[0].Squads[1];
        CommandResult result = campaign.Execute(new ForgeKit("home", archers.Id));
        Assert.Equal(buildings == 0 ? "refusal.no-smith" : null, result.Refusal);
        Assert.Equal(buildings == 0 ? null : new Kit(buildings), archers.Kit);
        Assert.Equal(1000 - (Workshops.StepFor(Content, Archers) * buildings), campaign.State.Players[0].Gold);
    }

    /// <summary>One workshop makes things of one kind, for everybody who uses them, and says nothing about the others.</summary>
    [Theory]
    [InlineData(GearKind.Weapon, 3, 0, 0, 0)]
    [InlineData(GearKind.Armour, 0, 3, 0, 0)]
    [InlineData(GearKind.Bow, 0, 0, 3, 0)]
    [InlineData(GearKind.Arrows, 0, 0, 0, 3)]
    public void A_workshop_makes_one_kind_better(GearKind kind, int weapon, int armour, int bow, int arrows)
    {
        Campaign campaign = Start(0, [Captain, Archers, Light, Riders]);
        Site home = campaign.State.Sites[0];
        home.Buildings.AddRange(Workshops.Of(3, new[] { kind }.Together()));
        Assert.Equal(new[] { kind }.Together(), campaign.MadeAt(home));
        Assert.Equal([weapon, armour, bow, arrows], Kit.Kinds.Select(other => campaign.CraftAt(home, other)));

        // Archers fight with the weapon at their side too, and everybody has armour. But only some of them shoot.
        int gold = campaign.State.Players[0].Gold;
        foreach (Squad squad in campaign.State.Armies[0].Squads.Skip(1))
        {
            UnitDef unit = Content.Units[squad.Unit];
            bool isOfUse = kind is GearKind.Weapon or GearKind.Armour || unit.Ranged is not null;
            Assert.Equal(isOfUse ? null : "refusal.not-for-them", campaign.Execute(new ForgeKit("home", squad.Id)).Refusal);
            gold -= isOfUse ? 3 * Workshops.StepFor(Content, unit.Id, new[] { kind }.Together()) : 0;
            Assert.Equal(gold, campaign.State.Players[0].Gold);
            Assert.All(Kit.Kinds.Where(other => GameContent.Uses(unit, other)), other => Assert.Equal(other == kind ? 3 : 0, squad.Kit?.StepsOf(other) ?? 0));
        }

        // Whoever asks for something else there gets nothing.
        Assert.Equal("refusal.no-smith", campaign.Execute(new ForgeKit("home", campaign.State.Armies[0].Squads[1].Id, Kinds: GearKinds.All & ~new[] { kind }.Together())).Refusal);
    }

    [Theory]
    [InlineData(Archers)]
    [InlineData(Light)]
    [InlineData(Skirmisher)]
    [InlineData("base:mounted-archer")]
    [InlineData("base:armoured-archer")]
    [InlineData("base:light-cavalry")]
    [InlineData("base:ranger")]
    [InlineData(Heavy)]
    [InlineData(Riders)]
    public void Every_kind_has_its_price(string unit)
    {
        Campaign campaign = Start(3, [Captain, unit]);
        Squad squad = campaign.State.Armies[0].Squads[1];
        Site home = campaign.State.Sites[0];
        GearKind[] used = [.. Kit.Kinds.Where(kind => GameContent.Uses(Content.Units[unit], kind))];
        Assert.Equal(Content.Units[unit].Ranged is null ? 2 : 4, used.Length);
        int[] each = [.. used.Select(kind => Workshops.StepFor(Content, unit, new[] { kind }.Together()))];
        Assert.Equal(each, used.Select(kind => campaign.StepPriceOf(squad, kind)));
        Assert.Equal(used.Select(kind => Content.Rules.Equipment.Steps!.Of(kind)!.Price), used.Select(kind => kind switch { GearKind.Weapon => 300, GearKind.Armour => 200, _ => 150 }));

        // With a shield heavy infantry has all the armour that there is after two steps.
        int armour = unit == Heavy ? 2 : 3;
        Assert.Equal((used.Zip(each).Sum(kind => kind.Second * (kind.First == GearKind.Armour ? armour : 3)), null), PriceOf());
        squad.Kit = new Kit(armour - 1);
        Assert.Equal((used.Zip(each).Sum(kind => kind.Second * (kind.First == GearKind.Armour ? 1 : 4 - armour)), null), PriceOf());
        squad.Kit = new Kit(3);
        Assert.Equal((0, "refusal.nothing-better"), PriceOf());

        // A squad that has learned something is worth more, and so are its weapons.
        squad.Kit = null;
        int usual = PriceOf().Price;
        squad.Level = 3;
        Assert.True(PriceOf().Price > usual, $"{unit} costs {PriceOf().Price} gold later and {usual} now.");
        squad.Kit = new Kit(3, Armour: 0);
        Assert.InRange(PriceOf().Price, armour * ((campaign.WorthOf(squad) / 50) - 1), armour * ((campaign.WorthOf(squad) / 50) + 1));

        (int Price, string? Refusal) PriceOf() => campaign.SmithOfferFor(squad, home) is var offer ? (offer.Price, offer.Refusal) : default;
    }

    [Fact]
    public void The_first_army_of_Order_can_be_equipped_soon()
    {
        MapFile map = MapFile.LoadAll(Content, [Folders.BaseContent])[0];
        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: 0);
        Army army = campaign.State.Armies.Single(army => army.Owner == 0);
        Site capital = campaign.SiteAt(army.Position)!;
        Assert.Equal((0, GearKinds.None), (capital.Owner, campaign.MadeAt(capital)));

        // The halls and the workshops take many turns to pay for. By then there is as much gold again as at the beginning.
        int gold = campaign.State.Players[0].Gold;
        foreach (string needed in Workshops.Of(1).SelectMany(workshop => Content.NeededFor(Content.Buildings[workshop], capital.Buildings)).Select(step => step.Id).Distinct().ToArray())
        {
            campaign.State.Players[0].Gold = 1000;
            CampaignTests.Raise(campaign, capital, needed);
        }

        campaign.State.Players[0].Gold = gold;
        IReadOnlyList<KitOffer> offers = campaign.SmithOffersAt(capital);
        Assert.Equal(army.Squads, offers.Select(offer => offer.Squad));
        int price = offers.Sum(offer => offer.Price);
        Assert.InRange(price, 1, campaign.State.Players[0].Gold);
        Assert.Equal(offers.Where(offer => offer.Refusal is null), CampaignView.Affordable(offers, campaign.State.Players[0].Gold));
    }

    [Fact]
    public void They_carry_it_at_once_and_stay_for_the_rest_of_the_turn()
    {
        Campaign campaign = Start(2, [Captain, Riders]);
        (Army army, Army rival) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Squad riders = army.Squads[1];
        BattleSquad before = InBattle();
        ulong hash = campaign.State.Hash();
        CommandResult result = campaign.Execute(new ForgeKit("home", riders.Id, Grip.BothHands));
        Assert.Equal(new KitImproved(0, "home", riders.Id, new Kit(2)), Assert.Single(result.Events));
        Assert.NotEqual(hash, campaign.State.Hash());
        Assert.Equal(before.Armour + (2 * Content.Rules.Equipment.EveryStep!.Armour), InBattle().Armour);

        // They defend the place, but nobody can lead them away before the next turn. The captain can still go alone.
        GridPoint next = new(8, 4);
        Assert.Equal("refusal.no-movement", campaign.Execute(new MoveArmy(army.Id, next)).Refusal);
        Assert.Contains(riders, campaign.DefendersAt(army.Position));
        Assert.True(campaign.Execute(new MoveArmy(army.Id, next, [army.Squads[0].Id])).IsDone);
        CampaignTests.PlayRound(campaign);
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies.Single(army => army.Squads.Contains(riders)).Id, next)).IsDone);

        BattleSquad InBattle() => campaign.EncounterAt(rival.Position, army.Squads, army.Owner).Begin(seed: 1, number: 0).Squads.Single(squad => squad.SquadId == riders.Id);
    }

    [Fact]
    public void Nobody_is_equipped_where_it_cannot_be()
    {
        Campaign campaign = Start(1, [Captain, Wolves, Light, Archers]);
        Army army = campaign.State.Armies[0];
        campaign.State.Sites[1].Buildings.AddRange(Workshops.Of(3));
        ulong before = campaign.State.Hash();
        Refuse("refusal.takes-no-gear", "home", army.Squads[0]);
        Refuse("refusal.takes-no-gear", "home", army.Squads[1]);
        Refuse("refusal.not-your-place", "away", army.Squads[2]);
        Refuse("refusal.not-your-place", "nowhere", army.Squads[2]);
        Refuse("refusal.no-army-here", "home", campaign.State.Armies[1].Squads[0]);
        Assert.Equal(before, campaign.State.Hash());

        campaign.State.Players[0].Gold = Workshops.StepFor(Content, Light) - 1;
        Refuse("refusal.no-gold", "home", army.Squads[2]);
        army.Squads[2].Movement = 0;
        Refuse("refusal.too-tired", "home", army.Squads[2]);
        army.Position = new GridPoint(6, 4);
        Refuse("refusal.no-army-here", "home", army.Squads[3]);
        Assert.Empty(campaign.SmithOffersAt(campaign.State.Sites[0]));
        Assert.Equal(Workshops.StepFor(Content, Light) - 1, campaign.State.Players[0].Gold);
        Assert.All(army.Squads, squad => Assert.Null(squad.Kit));

        void Refuse(string refusal, string site, Squad squad) => Assert.Equal(refusal, campaign.Execute(new ForgeKit(site, squad.Id)).Refusal);
    }

    /// <summary>With shields or with both hands: whoever changes it pays for one step of weapons at least, and everybody else goes on as before.</summary>
    [Fact]
    public void Infantry_can_change_how_it_fights()
    {
        Campaign campaign = Start(1, [Captain, Heavy, Archers]);
        Site home = campaign.State.Sites[0];
        (Squad heavy, Squad archers) = (campaign.State.Armies[0].Squads[1], campaign.State.Armies[0].Squads[2]);
        Assert.Equal(Grip.Shield, campaign.State.Players[0].Faction.Grip);
        int weapons = Workshops.StepFor(Content, Heavy, GearKinds.Weapon);
        Assert.Equal(Enumerable.Repeat(Workshops.StepFor(Content, Heavy), 3), ((Grip?[])[null, Grip.Shield, Grip.BothHands]).Select(grip => campaign.SmithOfferFor(heavy, home, grip).Price));

        Assert.True(campaign.Execute(new ForgeKit("home", heavy.Id)).IsDone);
        Assert.Equal((1, Grip.Shield), (heavy.Kit!.Craft, heavy.Kit.Grip));
        CampaignTests.PlayRound(campaign);
        Assert.Equal("refusal.nothing-better", campaign.SmithOfferFor(heavy, home).Refusal);
        Assert.Equal("refusal.nothing-better", campaign.SmithOfferFor(heavy, home, Grip.Shield).Refusal);
        Assert.Equal(weapons, campaign.SmithOfferFor(heavy, home, Grip.BothHands).Price);

        // Whoever only makes armour has no other weapons for them.
        home.Buildings.Remove(Workshops.BranchOf(GearKind.Weapon));
        Assert.Equal("refusal.nothing-better", campaign.SmithOfferFor(heavy, home, Grip.BothHands).Refusal);
        home.Buildings.Add(Workshops.BranchOf(GearKind.Weapon));
        Assert.Equal("refusal.nothing-better", campaign.SmithOfferFor(heavy, home, Grip.BothHands, GearKinds.Armour).Refusal);

        // Better things than the workshops can make stay as good as they are.
        heavy.Kit = heavy.Kit with { Craft = 3 };
        Assert.True(campaign.Execute(new ForgeKit("home", heavy.Id, Grip.BothHands)).IsDone);
        Assert.Equal((3, Grip.BothHands), (heavy.Kit.Craft, heavy.Kit.Grip));

        // It means nothing to those who have no choice.
        archers.Kit = new Kit(1);
        Assert.Equal("refusal.nothing-better", campaign.SmithOfferFor(archers, home, Grip.BothHands).Refusal);
    }

    /// <summary>All families of a race come up equally often, whatever the squad had before, and never one that its type does not use.</summary>
    [Theory]
    [InlineData(Light, "Sword Spear Axe Mace|Hammer")]
    [InlineData(Heavy, "Sword Axe Mace|Hammer")]
    [InlineData(Skirmisher, "Sword Axe Mace|Hammer")]
    [InlineData("base:elf-light-infantry", "Sword Spear")]
    [InlineData("base:elf-heavy-infantry", "Sword")]
    [InlineData("base:dwarf-heavy-infantry", "Axe Hammer|Mace")]
    public void The_family_of_the_weapons_is_drawn(string unit, string expected)
    {
        const int Draws = 1000;
        string[][] families = [.. expected.Split(' ').Select(family => family.Split('|'))];
        Dictionary<string, int> drawn = [];
        Campaign campaign = Start(1, [Captain, unit]);
        Squad squad = campaign.State.Armies[0].Squads[1];
        for (int turn = 1; turn <= Draws; turn++)
        {
            (campaign.State.Turn, campaign.State.Players[0].Gold, squad.Kit, squad.Movement) = (turn, 1000, null, 1000);
            Assert.True(campaign.Execute(new ForgeKit("home", squad.Id)).IsDone);
            string weapon = squad.Kit!.Weapon!.Value.ToString();
            drawn[weapon] = drawn.GetValueOrDefault(weapon) + 1;
        }

        Assert.Equal(families.SelectMany(family => family).Order(StringComparer.Ordinal), drawn.Keys.Order(StringComparer.Ordinal));
        foreach (string[] family in families)
        {
            Assert.InRange(family.Sum(weapon => drawn[weapon]), Draws * 8 / 10 / families.Length, Draws * 12 / 10 / families.Length);
        }

        // Whatever it is, the role and what somebody throws stay.
        FactionDef order = campaign.State.Players[0].Faction;
        UnitDef type = Content.Units[unit];
        Assert.Equal(Content.LookOf(type, order).Shot, Content.LookOf(type, order, squad.Kit).Shot);
    }

    /// <summary>Loading a game does not change the draw, and what a player knows does not tell it.</summary>
    [Fact]
    public void Nobody_can_tell_the_draw_beforehand_and_loading_does_not_change_it()
    {
        Campaign campaign = Start(1, [Captain, .. Enumerable.Repeat(Light, 10)]);
        string file = Path.Combine(_folder, "smiths.save.json");
        SaveFile.Write(file, CampaignTests.Map(Home, Away), campaign.State);
        PlayerView view = campaign.ViewOf(0);
        WeaponShape?[] guessed = [.. DrawnIn(new Campaign(Content, campaign.Map, SaveFile.Load(file, Content).Campaign.ViewOf(0).State))];
        WeaponShape?[] loaded = [.. DrawnIn(SaveFile.Load(file, Content).Campaign)];
        WeaponShape?[] drawn = [.. DrawnIn(campaign)];
        Assert.Equal(drawn, loaded);
        Assert.NotEqual(drawn, guessed);
        Assert.NotEqual(campaign.State.Seed, view.State.Seed);

        static IEnumerable<WeaponShape?> DrawnIn(Campaign campaign)
        {
            foreach (Squad squad in campaign.State.Armies[0].Squads.Skip(1))
            {
                Assert.True(campaign.Execute(new ForgeKit("home", squad.Id)).IsDone);
                yield return squad.Kit!.Weapon;
            }
        }
    }

    /// <summary>What somebody has found in this turn is only put on when it ends. The smiths know that.</summary>
    [Fact]
    public void Nobody_pays_for_what_they_have_found_already()
    {
        Campaign campaign = Start(2, [Captain, Riders, Archers]);
        Site home = campaign.State.Sites[0];
        (Squad riders, Squad archers) = (campaign.State.Armies[0].Squads[1], campaign.State.Armies[0].Squads[2]);
        List<NewSet> found = campaign.State.Players[0].NewSets;
        found.Add(new NewSet(riders.Id, new Kit(2)));
        Assert.Equal("refusal.has-new-set", campaign.Execute(new ForgeKit("home", riders.Id)).Refusal);
        Assert.Null(campaign.SmithOfferFor(archers, home).Refusal);

        // A lesser one is of no use to those who get something better, so somebody else takes it.
        found[0] = new NewSet(riders.Id, new Kit(1));
        Assert.True(campaign.Execute(new ForgeKit("home", riders.Id)).IsDone);
        Assert.Equal(new NewSet(archers.Id, new Kit(1)), Assert.Single(found));
        Assert.True(campaign.Execute(new ForgeKit("home", archers.Id)).IsDone);
        Assert.Empty(found);
        campaign.Execute(new EndTurn());
        Assert.Equal((new Kit(2), new Kit(2)), (riders.Kit, archers.Kit));
    }

    /// <summary>With too little gold for everybody it goes from one to the next, and whoever is too dear is left out.</summary>
    [Fact]
    public void Gold_is_spent_in_the_order_of_the_army()
    {
        Campaign campaign = Start(1, [Captain, Light, Riders, Archers, Heavy]);
        IReadOnlyList<KitOffer> offers = campaign.SmithOffersAt(campaign.State.Sites[0]);
        (int light, int riders, int archers, int heavy) = (Workshops.StepFor(Content, Light), Workshops.StepFor(Content, Riders), Workshops.StepFor(Content, Archers), Workshops.StepFor(Content, Heavy));
        Assert.Equal([0, light, riders, archers, heavy], offers.Select(offer => offer.Price));
        Assert.Equal([Light, Archers], For(light + archers));
        Assert.Equal([Light, Riders], For(light + riders));
        Assert.Equal([Light, Riders, Archers, Heavy], For(light + riders + archers + heavy));
        Assert.Empty(For(Math.Min(archers, light) - 1));

        IEnumerable<string> For(int gold) => CampaignView.Affordable(offers, gold).Select(offer => offer.Squad.Unit);
    }

    [Fact]
    public void The_computer_equips_a_large_army_that_stands_with_its_smiths()
    {
        Campaign campaign = Computer(squads: 9, gold: 400);
        Army army = campaign.State.Armies[1];
        GridPoint home = army.Position;
        CampaignAi.PlayTurn(campaign);
        Assert.Equal(home, army.Position);
        Assert.All(army.Squads.Where(squad => Content.Units[squad.Unit].Arms is not null && squad.Unit == Light), squad => Assert.Equal((1, campaign.State.Players[1].Faction.Grip), (squad.Kit!.Craft, squad.Kit.Grip!.Value)));

        // Only once: it does not come back for nothing, and goes on in the next turn.
        int[] equipped = [.. army.Squads.Where(squad => squad.Kit is not null).Select(squad => squad.Id)];
        while (campaign.State.ActivePlayer != 1)
        {
            campaign.Execute(new EndTurn());
        }

        Assert.DoesNotContain(CampaignAi.PlayTurn(campaign), happened => happened is KitImproved improved && equipped.Contains(improved.Squad));
    }

    [Fact]
    public void The_computer_would_rather_have_more_squads_first()
    {
        Campaign campaign = Computer(squads: 3, gold: 400);
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign);
        Assert.Contains(events, happened => happened is SquadRecruited);
        Assert.DoesNotContain(events, happened => happened is KitImproved);

        // Nobody is left who could join it, so better weapons are the best that gold can buy.
        campaign = Computer(squads: 3, gold: 400);
        campaign.State.Sites[1].Followers = 0;
        campaign.State.Sites[1].Buildings.RemoveAll(building => Content.Units.Values.Any(unit => unit.Building == building && !unit.TakesFollower));
        Assert.Contains(CampaignAi.PlayTurn(campaign), happened => happened is KitImproved);
    }

    /// <summary>For one of nine squads nobody wastes a turn.</summary>
    [Fact]
    public void The_computer_does_not_stay_for_a_few_coins()
    {
        Assert.DoesNotContain(CampaignAi.PlayTurn(Computer(squads: 9, gold: 15)), happened => happened is KitImproved);
        Campaign campaign = Computer(squads: 9, gold: 15);
        campaign.State.Armies[1].Squads[1].Movement = 0;
        Assert.Contains(CampaignAi.PlayTurn(campaign), happened => happened is KitImproved);
    }

    /// <summary>An army that wins is seldom at home. It comes back for better weapons if it can be there today, and nothing is built for the gold.</summary>
    [Theory]
    [InlineData(4, 9, true)]
    [InlineData(20, 9, false)]
    [InlineData(4, 5, false)]
    public void The_computer_goes_to_its_smiths_when_they_are_close(int tiles, int squads, bool goes)
    {
        Campaign campaign = Computer(squads, gold: 400);
        Army army = campaign.State.Armies[1];
        Site home = campaign.State.Sites[1];
        (home.Followers, army.Position) = (0, new GridPoint(home.Position.X - tiles, home.Position.Y));
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, _ => false);
        Assert.Equal(goes, events.Any(happened => happened is KitImproved));
        if (goes)
        {
            Assert.Equal(home.Position, army.Position);
            Assert.All(army.Squads.Where(squad => squad.Unit == Light), squad => Assert.Equal(1, squad.Kit?.Craft));
        }
    }

    [Fact]
    public void Rules_for_smiths_that_make_no_sense_say_what_is_wrong()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        foreach ((string file, string before, string after, string problem) in ((string, string, string, string)[])
        [
            ("rules.json", "\"weapon\": { \"change\": { \"blows\": 1500 }, \"price\": 300 }", "\"weapon\": { \"change\": { \"blows\": 1500 }, \"price\": 0 }", "rules: equipment.steps.weapon.price is 0, outside 1 to 10000"),
            ("rules.json", "\"armour\": { \"change\": { \"armour\": 10 }, \"price\": 200 }", "\"armour\": { \"change\": { \"armour\": 10 }, \"price\": 10001 }", "rules: equipment.steps.armour.price is 10001, outside 1 to 10000"),
            ("rules.json", "\"gearAfter\": 8", "\"gearAfter\": -1", "rules: opponent.gearAfter is -1, outside 0 to 1000"),
            ("buildings.json", "\"crafts\": { \"weapon\": 1 }", "\"crafts\": { \"weapon\": 11 }", "base:weaponsmith: crafts.weapon is 11, outside 0 to 10"),
            ("buildings.json", "\"crafts\": { \"bow\": 1 }", "\"crafts\": {}", "base:bowyer: 'crafts' says what is made better there, and it is empty"),
            ("buildings.json", "\"fame\": 1", "\"fame\": 101", "base:warriors-hall-2: fame is 101, outside 0 to 100"),
        ])
        {
            string own = File.ReadAllText(Path.Combine(Folders.BaseContent, file));
            Assert.Contains(before, own, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own);
        }
    }

    /// <summary>The army of a player stands at its capital, where the workshops for every kind have so many steps. The player has 1000 gold.</summary>
    private static Campaign Start(int smiths, IReadOnlyList<string> squads)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] }).StartCampaign(Content, seed: 1, humanStart: 0);
        campaign.State.Players[0].Gold = 1000;
        campaign.State.Sites[0].Buildings.AddRange(Workshops.Of(smiths));
        campaign.State.Travellers.Clear();
        return campaign;
    }

    /// <summary>The same for the computer, who moves next, with a captain and otherwise only light infantry.</summary>
    private static Campaign Computer(int squads, int gold)
    {
        Campaign campaign = Start(1, [Captain, Light]);
        campaign.State.Sites[1].Buildings.AddRange(Workshops.Of(1));
        campaign.State.Players[1].Gold = 0;
        Army army = campaign.State.Armies[1];
        army.Squads.Clear();
        army.Squads.AddRange(Enumerable.Range(0, squads).Select(number => Squad.Fresh(Content, campaign.State.TakeId(), number == 0 ? Captain : Light, level: 1)));
        campaign.State.Players[1].Lord = army.Squads[0].Id;
        Assert.Equal(campaign.State.Sites[1].Position, army.Position);
        campaign.Execute(new EndTurn());
        Assert.Equal(1, campaign.State.ActivePlayer);
        campaign.State.Players[1].Gold = gold;
        return campaign;
    }
}
