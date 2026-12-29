using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>How the computer gets workshops, and how it uses them.</summary>
public sealed class WorkshopLotsTests
{
    private const string Captain = "base:captain";
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Ranger = "base:ranger";
    private const string Hall = "base:warriors-hall-2";
    private const string HallOfThieves = "base:thieves-hall-2";
    private const string Temple = "base:town-temple";
    private const string Tower = "base:mages-tower";
    private const string LargerTower = "base:mages-tower-2";
    private const string Enchanter = "base:enchanter";

    /// <summary>Whoever goes for a district of two guilds needs larger halls for that as well. Here they are only there for workshops.</summary>
    private static readonly GameContent Content = GuildContent.WithoutShared;

    /// <summary>With computers who think a hundred times as much of magic, so that what they do about it does not depend on what it is worth now.</summary>
    private static readonly GameContent FondOfMagic = Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { EnchantingWorth = 100 * FixedMath.Whole } } };
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    /// <summary>First the hall that a workshop needs, and then the one that helps most of the army. A small army needs squads more than anything else.</summary>
    [Theory]
    [InlineData(Heavy, 12, "", Hall)]
    [InlineData(Heavy, 12, Hall, "base:weaponsmith")]
    [InlineData(Heavy, 12, $"{Hall} base:weaponsmith", "base:weaponsmith-2")]
    [InlineData(Ranger, 12, "", HallOfThieves)]
    [InlineData(Ranger, 12, HallOfThieves, "base:fletcher")]
    [InlineData(Heavy, 7, "", null)]
    [InlineData(Light, 5, "", null)]
    public void An_army_gets_the_workshop_that_helps_it_the_most(string unit, int squads, string standing, string? expected)
    {
        Campaign campaign = Computer(unit, squads, gold: 5000, standing);
        Assert.Equal(expected, OrderedBy(campaign).FirstOrDefault());
    }

    /// <summary>One hall, then one workshop, and the next one only when that stands.</summary>
    [Fact]
    public void Only_one_is_built_at_a_time()
    {
        Campaign campaign = Computer(Heavy, 12, gold: 5000);
        Assert.Single(OrderedBy(campaign));
        Assert.Contains(campaign.State.Sites[1].UnderWay, work => work.Building == Hall);
        NextTurn(campaign);
        Assert.Empty(OrderedBy(campaign));
    }

    /// <summary>A champion who had learned something and is dead comes before better weapons. With enough gold it orders both on the same day.</summary>
    [Fact]
    public void A_temple_for_the_dead_comes_before_a_workshop()
    {
        Campaign campaign = Computer(Heavy, 12, gold: 5000);
        Squad hero = Squad.Fresh(Content, campaign.State.TakeId(), Captain, level: 3);
        hero.FigureHealth.Clear();
        campaign.State.Players[1].Fallen.Add(new FallenHero(1, hero));
        Assert.Equal([Temple, Hall], CampaignAi.PlayTurn(campaign).OfType<BuildingBegan>().Select(began => began.Building).Where(id => id is Temple or Hall));
    }

    /// <summary>Whoever has nearly enough waits for the rest and buys nobody until then. Whoever has far too little goes on as ever.</summary>
    [Fact]
    public void It_saves_for_two_turns_at_most()
    {
        Campaign campaign = Computer(Heavy, 12, gold: 0, "base:counting-house base:vaults base:mint");
        Site home = campaign.State.Sites[1];
        int price = Content.Buildings[Hall].Price;

        // So many work there that some gold is left over every turn, but not enough for the hall.
        home.Followers = Enumerable.Range(0, 200).First(followers =>
        {
            home.Followers = followers;
            return campaign.NetIncomeOf(1) > 0;
        });
        int income = campaign.NetIncomeOf(1);
        Assert.InRange(2 * income, 1, price - 1);
        Assert.Equal(new WorkshopLots.Wish(Order: null), WishWith(price - (2 * income)));
        Assert.Null(WishWith(price - (2 * income) - 1));
        Assert.Equal(new WorkshopLots.Wish(new ConstructBuilding(home.Id, Hall)), WishWith(price));

        WorkshopLots.Wish? WishWith(int gold)
        {
            campaign.GiveGold(1, gold);
            return WorkshopLots.Choose(campaign, 1, campaign.State.Armies[1], home, builds: null);
        }
    }

    /// <summary>Reports ask what a building is worth, with somebody who never builds it. Then it does not save for it either. Schools need larger halls too.</summary>
    [Fact]
    public void Whoever_wants_no_workshops_gets_none()
    {
        Campaign campaign = Computer(Heavy, 12, gold: 1000);
        Assert.Empty(OrderedBy(campaign, building => building is { Crafts: null, IsSchool: false }));
        Assert.Equal([HallOfThieves], OrderedBy(Computer(Ranger, 12, gold: 1000), building => building.Id != Hall));
    }

    /// <summary>
    /// The Enchanter is one more branch that a computer saves for, with the towers that it needs. It never comes before there is a workshop,
    /// because it could not do anything there.
    /// </summary>
    [Theory]
    [InlineData("", Tower)]
    [InlineData(Tower, LargerTower)]
    [InlineData($"{Tower} {LargerTower}", Enchanter)]
    [InlineData($"{Tower} {LargerTower} {Enchanter}", "base:enchanter-2")]
    public void Once_the_workshops_are_as_good_as_they_can_be_comes_the_Enchanter(string standing, string expected)
    {
        Campaign campaign = Computer(Heavy, 12, gold: 5000, $"{string.Join(' ', Workshops.Of(3))} {standing}", FondOfMagic);
        Site home = campaign.State.Sites[1];
        Assert.Equal(new WorkshopLots.Wish(new ConstructBuilding(home.Id, expected)), WorkshopLots.Choose(campaign, 1, campaign.State.Armies[1], home, builds: null));
        Assert.Null(WorkshopLots.Choose(campaign, 1, campaign.State.Armies[1], home, building => building.Enchants == 0));
    }

    [Fact]
    public void Nobody_wants_an_Enchanter_before_there_is_a_workshop()
    {
        Campaign campaign = Computer(Heavy, 12, gold: 5000, $"{Hall} {Tower} {LargerTower}", FondOfMagic);
        Site home = campaign.State.Sites[1];
        Assert.Null(WorkshopLots.Choose(campaign, 1, campaign.State.Armies[1], home, building => building.Crafts is null));
        Assert.DoesNotContain(campaign.WorkshopPlansFor(home, campaign.State.Armies[1].Squads), plan => plan.Building.Enchants > 0);
    }

    /// <summary>The first tower of the mages is good for spells and mana as well. While it is under way, the smiths need not wait.</summary>
    [Theory]
    [InlineData(Tower, false)]
    [InlineData(LargerTower, true)]
    [InlineData(Enchanter, true)]
    public void Only_what_nobody_else_has_any_use_for_makes_the_others_wait(string underWay, bool isWaiting)
    {
        Campaign campaign = Computer(Heavy, 12, gold: 5000, Hall);
        Site home = campaign.State.Sites[1];
        home.UnderWay.Add(new Construction(underWay, Begun: 1, Stands: 9, Paid: 0));
        Assert.Equal(isWaiting, WorkshopLots.Choose(campaign, 1, campaign.State.Armies[1], home, builds: null) is null);
    }

    /// <summary>
    /// Whatever a computer orders is something that the rules allow, in its own towns and with its own gold. An order that is refused ends
    /// its turn, so nobody would notice anything but a weaker opponent.
    /// </summary>
    [Fact]
    public void Nothing_that_a_computer_orders_is_refused()
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [.. map.Starts.Select(start => start with { Squads = [new SquadSpec(Captain), .. Enumerable.Repeat(new SquadSpec(Heavy), 5), .. Enumerable.Repeat(new SquadSpec(Ranger), 6)] })] })
            .StartCampaign(FondOfMagic, seed: 6, humanStart: null);
        int enchanted = 0;
        while (campaign.State is { Winner: null, Turn: < 60 })
        {
            int player = campaign.State.ActivePlayer;
            if (player != Player.Nobody && campaign.State.Players[player].Gold < 300)
            {
                campaign.GiveGold(player, 300);
            }

            CampaignCommand command = CampaignAi.Decide(player == Player.Nobody ? campaign : campaign.ViewOf(player));
            CommandResult result = campaign.Execute(command);
            Assert.True(result.IsDone, $"{command} in turn {campaign.State.Turn}: {result.Refusal}");
            enchanted += command is EnchantKit ? 1 : 0;
        }

        Assert.NotEqual(0, enchanted);
    }

    /// <summary>Those who are new get better things before they set out. It takes them one day, and then they leave.</summary>
    [Fact]
    public void New_squads_are_equipped_at_home_once()
    {
        Campaign campaign = Computer(Heavy, 8, gold: 5000, "base:weaponsmith base:armourer");
        CampaignState state = campaign.State;
        Site home = state.Sites[1];
        Army leading = state.Armies[1];
        leading.Position = StepFrom(home);
        Army others = new()
        {
            Id = state.TakeId(),
            Owner = 1,
            Position = home.Position,
            Squads = [Squad.Fresh(Content, state.TakeId(), Light, level: 1), Squad.Fresh(Content, state.TakeId(), Light, level: 1)],
        };
        state.Armies.Add(others);
        Assert.Equal(new ForgeKit("away", others.Squads[0].Id, Kinds: GearKinds.Weapon | GearKinds.Armour), KitLots.ChooseAtHome(campaign, 1, leading));
        Assert.True(campaign.Execute(KitLots.ChooseAtHome(campaign, 1, leading)!).IsDone);
        Assert.True(campaign.Execute(KitLots.ChooseAtHome(campaign, 1, leading)!).IsDone);
        Assert.Null(KitLots.ChooseAtHome(campaign, 1, leading));
        Assert.All(others.Squads, squad => Assert.Equal((1, 1, 0), (squad.Kit!.StepsOf(GearKind.Weapon), squad.Kit.StepsOf(GearKind.Armour), squad.Movement)));

        // Nobody who can march waits for somebody new.
        others.Squads.ForEach(squad => (squad.Movement, squad.StaysToday) = (Content.Units[Light].March, false));
        others.Squads.Add(Squad.Fresh(Content, state.TakeId(), Light, level: 1));
        Assert.Null(KitLots.ChooseAtHome(campaign, 1, leading));

        // And nobody waits at all as long as the first army is small.
        others.Squads.RemoveRange(0, 2);
        Assert.NotNull(KitLots.ChooseAtHome(campaign, 1, leading));
        leading.Squads.RemoveRange(1, leading.Squads.Count - 1);
        Assert.Null(KitLots.ChooseAtHome(campaign, 1, leading));
    }

    /// <summary>
    /// At a damaged place the computer equips nobody and orders no workshop, saves for none, and sends nobody there for better things. It
    /// goes on with its turn, and with its army.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nothing_happens_at_a_damaged_place(bool isDamaged)
    {
        Campaign campaign = Computer(Heavy, 12, gold: 5000, $"{Hall} base:weaponsmith");
        CampaignState state = campaign.State;
        (Site home, Army leading) = (state.Sites[1], state.Armies[1]);
        home.IsResting = isDamaged;
        Assert.Equal(isDamaged, KitLots.Choose(campaign, 1, leading) is null);
        Assert.Equal(isDamaged, WorkshopLots.Choose(campaign, 1, leading, home, builds: null) is null);
        leading.Position = StepFrom(home);
        Assert.Equal(isDamaged ? null : home, KitLots.FindSmiths(campaign, leading, campaign.TravelCosts(leading)));
        leading.Position = home.Position;
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign);
        Assert.Equal(isDamaged, !events.Any(happened => happened is KitImproved));
        Assert.True(!isDamaged || !events.Any(happened => happened is BuildingBegan { Site: "away" }));
        Assert.NotEqual(1, state.ActivePlayer);
    }

    /// <summary>
    /// A better knife is worth less to an archer than it costs, and so is a better sword to heavy cavalry, whose best blow is its charge.
    /// </summary>
    [Theory]
    [InlineData("base:archer", GearKinds.Armour | GearKinds.Bow | GearKinds.Arrows)]
    [InlineData("base:heavy-infantry", GearKinds.Weapon | GearKinds.Armour)]
    [InlineData("base:heavy-cavalry", GearKinds.Armour)]
    [InlineData("base:ranger", GearKinds.Armour | GearKinds.Bow | GearKinds.Arrows)]
    [InlineData("base:skirmisher", GearKinds.Armour | GearKinds.Bow | GearKinds.Arrows)]
    public void Nobody_gets_what_is_worth_less_than_it_costs(string unit, GearKinds expected)
    {
        Campaign campaign = Computer(unit, 9, gold: 1000, string.Join(' ', Workshops.Of(1)));
        Assert.IsType<ForgeKit>(KitLots.Choose(campaign, 1, campaign.State.Armies[1]));
        Assert.Equal(expected, ((ForgeKit)KitLots.Choose(campaign, 1, campaign.State.Armies[1])!).Kinds);
    }

    /// <summary>The halls and the workshops that a computer orders in its turn.</summary>
    private static string[] OrderedBy(Campaign campaign, Predicate<BuildingDef>? builds = null) =>
        [.. CampaignAi.PlayTurn(campaign, builds).OfType<BuildingBegan>().Select(began => began.Building).OfType<string>().Where(id => id is Hall or HallOfThieves || Content.Buildings[id].Crafts is not null)];

    private static void NextTurn(Campaign campaign)
    {
        while (campaign.State.ActivePlayer != 1)
        {
            campaign.Execute(new EndTurn());
        }
    }

    private static GridPoint StepFrom(Site site) => new(site.Position.X - 1, site.Position.Y);

    /// <summary>A computer whose turn it is, with an army of one kind at its capital, led by a captain. Nobody is left there who could join.</summary>
    /// <param name="squads">All of them, the captain as well.</param>
    /// <param name="standing">Ids of more buildings in its capital.</param>
    /// <param name="content">The open set, unless somebody else is meant to lead them.</param>
    private static Campaign Computer(string unit, int squads, int gold, string standing = "", GameContent? content = null)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [new SquadSpec(Captain)] }, map.Starts[1] with { Squads = [new SquadSpec(Captain), .. Enumerable.Repeat(new SquadSpec(unit), squads - 1)] }] })
            .StartCampaign(content ?? Content, seed: 1, humanStart: 0);
        campaign.State.Travellers.Clear();
        campaign.State.Sites[1].Buildings.AddRange(standing.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        campaign.GiveGold(1, 0);
        NextTurn(campaign);
        campaign.State.Sites[1].Followers = 0;
        campaign.GiveGold(1, gold);
        return campaign;
    }
}
