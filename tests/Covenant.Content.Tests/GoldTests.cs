using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>The one door for gold: whatever is bought takes its price exactly once, and nothing else changes what a player has.</summary>
public sealed class GoldTests
{
    private const string Captain = "base:captain";
    private const string Heavy = "base:heavy-infantry";
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Village = new("village", "base:village", "Village", 16, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);
    private static readonly MapSite Castle = new("castle", "base:castle", "Castle", 30, 6, 0, [new SquadSpec("base:bandit")]);

    /// <summary>For every order that costs gold: one that nothing but too little gold stands in the way of, and what it costs.</summary>
    private static readonly Dictionary<Type, Func<Campaign, (CampaignCommand Order, int Price)>> Purchases = new()
    {
        [typeof(RecruitSquad)] = campaign =>
        {
            UnitDef unit = campaign.TroopsReadyAt(HomeOf(campaign))[0];
            return (new RecruitSquad(Home.Id, unit.Id), campaign.PriceAt(HomeOf(campaign), unit));
        },
        [typeof(ConstructBuilding)] = campaign =>
        {
            BuildingDef building = campaign.OffersAt(HomeOf(campaign))[0];
            return (new ConstructBuilding(Home.Id, building.Id), building.Price);
        },
        [typeof(GrowSettlement)] = campaign => (new GrowSettlement(Village.Id), campaign.GrowthOf(campaign.State.Sites[1])!.Price),
        [typeof(EnlistGuard)] = campaign => (new EnlistGuard(Home.Id, HomeOf(campaign).Guards[0].Id), campaign.PriceOf(0, HomeOf(campaign).Guards[0])),
        [typeof(HireMercenary)] = campaign => (new HireMercenary(Home.Id, Band(campaign).Squads[0].Id), campaign.WorthOf(Band(campaign).Squads[0])),
        [typeof(BuyArtifact)] = campaign => (new BuyArtifact(Home.Id, Merchant(campaign).Artifact!), Content.Artifacts[Merchant(campaign).Artifact!].Price),
        [typeof(BuySet)] = campaign => (new BuySet(Home.Id, 0), campaign.SetOffersAt(HomeOf(campaign))[0].Price),
        [typeof(BuyTrade)] = _ => (new BuyTrade(Home.Id), Content.Rules.Travellers.TradePrice),
        [typeof(HireOnTheRoad)] = campaign => (new HireOnTheRoad(MeetOnTheRoad(campaign).Id, Band(campaign).Squads[0].Id), campaign.WorthOf(Band(campaign).Squads[0])),
        [typeof(BuyArtifactOnTheRoad)] = campaign => (new BuyArtifactOnTheRoad(MeetOnTheRoad(campaign).Id, Merchant(campaign).Artifact!), Content.Artifacts[Merchant(campaign).Artifact!].Price),
        [typeof(BuySetOnTheRoad)] = campaign => (new BuySetOnTheRoad(MeetOnTheRoad(campaign).Id, 0), campaign.SetOffersFor(campaign.State.Armies[0])[0].Price),
        [typeof(BuyTradeOnTheRoad)] = campaign => (new BuyTradeOnTheRoad(MeetOnTheRoad(campaign).Id), Content.Rules.Travellers.TradePrice),
        [typeof(ForgeKit)] = campaign =>
        {
            Squad squad = campaign.State.Armies[0].Squads[1];
            return (new ForgeKit(Home.Id, squad.Id), campaign.SmithOfferFor(squad, HomeOf(campaign)).Price);
        },
        [typeof(EnchantKit)] = campaign =>
        {
            Squad squad = campaign.State.Armies[0].Squads[1];
            return (new EnchantKit(Home.Id, squad.Id), campaign.EnchantOfferFor(squad, HomeOf(campaign)).Price);
        },
        [typeof(HealArmy)] = campaign =>
        {
            Squad wounded = campaign.State.Armies[0].Squads[1];
            wounded.FigureHealth.RemoveRange(1, wounded.FigureHealth.Count - 1);
            return (new HealArmy(Home.Id), campaign.HealingOfferAt(HomeOf(campaign)).Price);
        },
        [typeof(BringBackHero)] = campaign =>
        {
            Squad hero = Squad.Fresh(Content, campaign.State.TakeId(), Captain, level: 2);
            hero.FigureHealth.Clear();
            campaign.State.Players[0].Fallen.Add(new FallenHero(1, hero));
            return (new BringBackHero(Home.Id, hero.Id), campaign.PriceOfReturn(hero));
        },
        [typeof(Besiege)] = campaign =>
        {
            Site castle = campaign.State.Sites.Single(site => site.Id == Castle.Id);
            campaign.State.Armies[0].Position = campaign.Map.Grid.Offset(castle.Position, new GridPoint(1, 0));
            return (new Besiege(campaign.State.Armies[0].Id, castle.Id), Content.Rules.Sieges!.Price);
        },
        [typeof(StudySkill)] = campaign =>
        {
            HomeOf(campaign).Buildings.Add("base:military-academy");
            Squad captain = campaign.State.Armies[0].Squads[0];
            SkillDef protection = Content.Skills["base:protection"];
            return (new StudySkill(Home.Id, captain.Id, protection.Id), campaign.StudyAt(HomeOf(campaign), captain, protection).Price);
        },
    };

    /// <summary>Orders that cost nothing. Whoever adds one decides here or above whether it does.</summary>
    private static readonly Type[] Free =
    [
        typeof(MoveArmy), typeof(ArrangeArmy), typeof(FightAutomatically), typeof(CallOffBuilding), typeof(SetGoal), typeof(KeepFollowers), typeof(PromoteLord),
        typeof(LearnSkill), typeof(SendFollowers), typeof(AssignWorkers), typeof(DirectFollowers), typeof(GiveSet), typeof(DoDeed), typeof(Scry), typeof(RideOut), typeof(SackPlace),
        typeof(EndTurn),
    ];

    public static TheoryData<Type> Bought => [.. Purchases.Keys];

    [Theory]
    [MemberData(nameof(Bought))]
    public void Every_purchase_takes_its_price_exactly_once_and_a_refused_one_nothing(Type kind)
    {
        foreach (bool hasMore in (bool[])[false, true])
        {
            Campaign campaign = Start();
            (CampaignCommand order, int price) = Purchases[kind](campaign);
            Assert.IsType(kind, order);
            Assert.True(price > 1);
            int others = campaign.GoldOf(1);

            campaign.GiveGold(0, price - 1);
            ulong before = campaign.State.Hash();
            CommandResult refused = campaign.Execute(order);
            Assert.Equal("refusal.no-gold", refused.Refusal);
            Assert.Empty(refused.Events);
            Assert.Equal((price - 1, before), (campaign.GoldOf(0), campaign.State.Hash()));

            int left = hasMore ? price * 3 : 0;
            campaign.GiveGold(0, price + left);
            Assert.Null(campaign.Execute(order).Refusal);
            Assert.Equal((left, others), (campaign.GoldOf(0), campaign.GoldOf(1)));
        }
    }

    [Fact]
    public void Every_order_is_a_purchase_or_free()
    {
        IEnumerable<Type> orders = typeof(CampaignCommand).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(CampaignCommand)));
        Assert.Equal(orders.Select(type => type.Name).Order(StringComparer.Ordinal), Purchases.Keys.Concat(Free).Select(type => type.Name).Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Outside the rules the compiler already keeps everybody away. Within them it cannot, so this reads the compiled code. Tests could write
    /// the gold as well, but once there is more than one purse they would all have to change.
    /// </summary>
    [Fact]
    public void Only_the_door_changes_gold()
    {
        MethodInfo setter = typeof(Player).GetProperty(nameof(Player.Gold))!.SetMethod!;
        Assert.True(setter.IsAssembly);
        Assert.Equal(["Earn", "GiveGold", "Pay"], CallersInTheRules(setter));
        Assert.False(Names(typeof(GoldTests).Assembly, nameof(Player), setter.Name), "A test writes the gold of a player. Use Campaign.GiveGold.");

        // Setting up is not a rule, so the rules pay and earn instead. New games begin with it, and the check finds that.
        Assert.Empty(CallersInTheRules(typeof(Campaign).GetMethod(nameof(Campaign.GiveGold))!));
        Assert.True(Names(typeof(MapFile).Assembly, nameof(Campaign), nameof(Campaign.GiveGold)));
    }

    /// <summary>Gold is as much as before in a saved game, even if there is none.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1234)]
    public void Gold_is_saved(int gold)
    {
        Campaign campaign = Start();
        campaign.GiveGold(0, gold);
        DirectoryInfo folder = Directory.CreateTempSubdirectory("covenant-gold-");
        try
        {
            string file = Path.Combine(folder.FullName, "gold.save.json");
            SaveFile.Write(file, Map(), campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.Equal((gold, campaign.State.Hash()), (loaded.GoldOf(0), loaded.State.Hash()));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>The names of all methods in the rules that call this one of theirs.</summary>
    private static string[] CallersInTheRules(MethodInfo called)
    {
        const BindingFlags Everything = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        byte[] token = BitConverter.GetBytes(called.MetadataToken);
        return
        [
            .. called.Module.GetTypes()
                .SelectMany(type => type.GetMethods(Everything).Concat<MethodBase>(type.GetConstructors(Everything)))
                .Where(method => method.GetMethodBody()?.GetILAsByteArray() is { } code && code.AsSpan().IndexOf(token) >= 0)
                .Select(method => method.Name)
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>Whether compiled code names a method of a type that is defined elsewhere, which it has to do to call it.</summary>
    private static bool Names(Assembly code, string type, string method)
    {
        using PEReader file = new(File.OpenRead(code.Location));
        MetadataReader reader = file.GetMetadataReader();
        return reader.MemberReferences.Select(reader.GetMemberReference).Any(member => reader.GetString(member.Name) == method
            && member.Parent.Kind == HandleKind.TypeReference
            && reader.GetString(reader.GetTypeReference((TypeReferenceHandle)member.Parent).Name) == type);
    }

    private static Site HomeOf(Campaign campaign) => campaign.State.Sites[0];

    private static Traveller Band(Campaign campaign) => campaign.State.Travellers.Single(traveller => traveller.Kind == TravellerKind.Mercenaries);

    private static Traveller Merchant(Campaign campaign) => campaign.State.Travellers.Single(traveller => traveller.Kind == TravellerKind.Merchant);

    /// <summary>The army leaves the capital, and both travellers with it.</summary>
    private static Army MeetOnTheRoad(Campaign campaign)
    {
        Army army = campaign.State.Armies[0];
        army.Position = new GridPoint(11, 11);
        campaign.State.Travellers.ForEach(traveller => (traveller.Site, traveller.Position) = (null, new GridPoint(12, 12)));
        return army;
    }

    private static MapFile Map()
    {
        MapFile map = CampaignTests.Map(Home, Village, Away, Castle);
        return map with { Starts = [map.Starts[0] with { Squads = [new SquadSpec(Captain), new SquadSpec(Heavy)] }, map.Starts[1]] };
    }

    /// <summary>
    /// The first player has a village that is large enough to grow and a capital with workshops, a temple and healers. Their army stands there
    /// among mercenaries and a merchant with a set and an artifact.
    /// </summary>
    private static Campaign Start()
    {
        Campaign campaign = Map().StartCampaign(Content, seed: 1, humanStart: 0);
        Site home = HomeOf(campaign);
        (campaign.State.Sites[1].Owner, campaign.State.Sites[1].Followers) = (0, 100);
        home.Followers = 40;
        home.Buildings.AddRange(Workshops.Of(1).Append("base:town-temple").Append("base:mages-tower").Append("base:enchanter").Append("base:healers").Except(home.Buildings).ToArray());
        TravellerKind[] kinds = [TravellerKind.Mercenaries, TravellerKind.Merchant];
        Traveller[] visitors = [.. kinds.Select(kind => campaign.State.Travellers.First(traveller => traveller.Kind == kind && traveller.Host == 0))];
        campaign.State.Travellers.RemoveAll(traveller => !visitors.Contains(traveller));
        foreach (Traveller visitor in visitors)
        {
            (visitor.Site, visitor.Goal, visitor.Position, visitor.Until) = (home.Id, null, home.Position, 100);
        }

        visitors[1].Sets.Clear();
        visitors[1].Sets.Add(new Kit(2, WeaponShape.Axe, Grip.BothHands));
        return campaign;
    }
}
