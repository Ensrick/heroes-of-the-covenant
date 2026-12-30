using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>Which creatures and outsiders join whom. The lists are in docs/design/factions.md.</summary>
public class CreatureTests
{
    private const string Guild = "base:mages-guild";
    private const string OfTheFaith = "base:larger-circle";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>All pairs of a faith and a culture. Races never matter for creatures.</summary>
    private static readonly FactionDef[] Peoples =
    [
        .. Content.Faiths.Values.SelectMany(_ => Content.Cultures.Values, (faith, culture) =>
            Factions.Create(Content, $"test:{faith.Id[5..]}-{culture.Id[5..]}", faith, culture, [.. Enumerable.Repeat(culture.Races[0], FactionDef.RacePicks)])),
    ];

    private static readonly string[] Circles =
        [.. Content.Units.Values.Where(unit => !unit.TakesFollower).Select(unit => unit.Building!).Distinct().OrderBy(building => Content.Buildings[building].Tier)];

    /// <summary>Two would make a people stronger than the others, and none would leave a circle without any use.</summary>
    [Fact]
    public void Every_circle_calls_exactly_one_creature_for_every_faith_and_culture()
    {
        Assert.Equal(["base:summoning-circle", OfTheFaith, "base:great-circle"], Circles);
        Assert.All(Peoples, people => Assert.All(Circles, circle =>
        {
            string[] creatures = CreaturesOf(people, circle);
            Assert.True(creatures.Length == 1, $"{people.Id} has {creatures.Length} creatures from {circle}: {string.Join(", ", creatures)}");
        }));
    }

    /// <summary>The mythology of its culture brings the first and the last creature of a people, and its faith the one in between.</summary>
    [Fact]
    public void Culture_decides_about_the_first_and_the_last_creature_and_faith_about_the_one_in_between()
    {
        foreach (string circle in Circles.Where(circle => circle != OfTheFaith))
        {
            string[] ofCultures = [.. Peoples.GroupBy(people => people.Culture).Select(culture => Assert.Single(culture.SelectMany(people => CreaturesOf(people, circle)).Distinct()))];
            Assert.Equal(Content.Cultures.Count, ofCultures.Distinct().Count());
        }

        // Every faith is named, so that no creature follows from a single element.
        Assert.All(Content.Units.Values.Where(unit => unit.Building == OfTheFaith), unit => Assert.All(unit.Follows!, allegiance => Assert.NotNull(allegiance.Faith)));
        Assert.All(Peoples.GroupBy(people => people.Culture), culture => Assert.True(culture.SelectMany(people => CreaturesOf(people, OfTheFaith)).Distinct().Count() > 6, culture.Key));
    }

    [Theory]
    [InlineData("base:order")]
    [InlineData("base:earth")]
    [InlineData("base:order-earth")]
    public void Every_culture_calls_living_armour_for_order_earth_and_their_blend(string faith) =>
        Assert.All(Peoples.Where(people => people.Faith == faith), people => Assert.Equal(["base:living-armour"], CreaturesOf(people, OfTheFaith)));

    /// <summary>
    /// Valkyries and fire giants belong to the tales of the north, and water horses to those of the north and of the Celts. Peoples
    /// of the same faith from elsewhere have somebody else.
    /// </summary>
    [Theory]
    [InlineData("base:death-order", "base:norse", "base:valkyrie")]
    [InlineData("base:death-order", "base:celtic", "base:living-armour")]
    [InlineData("base:death-order", "base:medieval-european", "base:living-armour")]
    [InlineData("base:order-air", "base:norse", "base:valkyrie")]
    [InlineData("base:order-air", "base:medieval-european", "base:sun-rider")]
    [InlineData("base:fire", "base:norse", "base:fire-giant")]
    [InlineData("base:fire", "base:celtic", "base:fire-hound")]
    [InlineData("base:water", "base:norse", "base:water-horse")]
    [InlineData("base:water", "base:medieval-european", "base:water-spirit")]
    public void A_creature_of_one_mythology_only_follows_a_faith_in_its_own_culture(string faith, string culture, string creature) =>
        Assert.Equal([creature], CreaturesOf(Peoples.Single(people => people.Faith == faith && people.Culture == culture), OfTheFaith));

    /// <summary>Goblins and wolf riders are at home with Chaos and with some blends of it, and with nobody else.</summary>
    [Fact]
    public void Outsiders_only_follow_faiths_that_Chaos_is_a_part_of()
    {
        UnitDef[] outsiders = [.. Content.Units.Values.Where(unit => unit is { Mercenary: true, Follows: not null })];
        Assert.NotEmpty(outsiders);
        Assert.All(outsiders, unit =>
        {
            Assert.True(unit.TakesFollower);
            Assert.Contains(unit.Follows!, allegiance => allegiance.Faith == "base:chaos");
            Assert.All(unit.Follows!, allegiance => Assert.Contains("base:chaos", Content.Faiths[allegiance.Faith!].Elements));
        });
    }

    /// <summary>For peoples of all cultures and of many faiths the computer builds the circles and calls whoever comes out of each.</summary>
    [Theory]
    [InlineData("base:life-fire", "base:celtic")]
    [InlineData("base:death-order", "base:norse")]
    [InlineData("base:chaos-fire", "base:medieval-european")]
    [InlineData("base:air", "base:norse")]
    public void The_computer_builds_every_circle_and_calls_its_creatures(string faith, string culture)
    {
        FactionDef leader = Peoples.Single(people => people.Faith == faith && people.Culture == culture);
        Campaign campaign = AtPeace(leader, Content.Rules.Opponent with { FocusOdds = 0 }, seed: 1);
        HashSet<string> called = [];
        string[] wanted = [.. Circles.SelectMany(circle => CreaturesOf(leader, circle))];
        while (!called.IsSupersetOf(wanted))
        {
            Assert.True(campaign.State.Turn < 60, $"only {string.Join(" and ", called)} came until turn {campaign.State.Turn}");
            if (campaign.State.ActivePlayer == 1)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            // Gold for everything, and hardly anybody left from the turn before, so that new squads are wanted all the time. How many
            // are left differs, because the computer draws lots by the number of its squads and buildings, and would draw the same ones.
            campaign.GiveGold(0, 5000);
            int left = 1 + (campaign.State.Turn % 9);
            campaign.State.Armies.Where(army => army.Owner == 0 && army.Squads.Count > left).ToList().ForEach(army => army.Squads.RemoveRange(left, army.Squads.Count - left));
            called.UnionWith(CampaignAi.PlayTurn(campaign, building => building.District == Guild).OfType<SquadRecruited>()
                .Select(recruited => recruited.Unit).Where(unit => !Content.Units[unit].TakesFollower));
        }
    }

    /// <summary>
    /// Whatever branch it builds first, a player who wants creatures gets a tower and a circle beside it. Which buildings it draws
    /// first is luck, so in one or two of twelve games that takes until turn 22 to 26, however many followers it begins with.
    /// </summary>
    [Fact]
    public void A_computer_that_wants_creatures_calls_them_soon_in_every_game()
    {
        int[] turns = [.. Enumerable.Range(1, 12).Select(TurnOfTheFirst)];
        string when = $"the first creatures came on turns {string.Join(", ", turns)}";
        Assert.True(turns.Count(turn => turn <= 16) >= 10, when);
        Assert.True(turns.Max() <= 26, when);

        static int TurnOfTheFirst(int seed)
        {
            Campaign campaign = AtPeace(Peoples[seed], Content.Rules.Opponent with { CreatureOdds = FixedMath.Whole, CreaturesAfter = 0 }, (ulong)seed);
            while (campaign.State.Turn < 40)
            {
                if (campaign.State.ActivePlayer == 1)
                {
                    campaign.Execute(new EndTurn());
                }
                else if (CampaignAi.PlayTurn(campaign).OfType<SquadRecruited>().Any(recruited => !Content.Units[recruited.Unit].TakesFollower))
                {
                    break;
                }
            }

            return campaign.State.Turn;
        }
    }

    /// <summary>The first player has a capital and a temple, and nobody ever comes to disturb them.</summary>
    /// <summary>
    /// Whoever rules nothing but a town that hates them and a temple can only call creatures. So they build what calls those, whatever
    /// their own branch is, and never a guild for troops who would not come.
    /// </summary>
    [Fact]
    public void The_computer_calls_creatures_when_nobody_else_would_join_it()
    {
        FactionDef leader = Peoples.First(people => people.Faith == "base:life");
        FactionDef enemies = Peoples.First(people => people.Faith == "base:death");
        for (ulong seed = 1; seed <= 6; seed++)
        {
            Campaign campaign = AtPeace(leader, Content.Rules.Opponent, seed);
            Site town = campaign.State.Sites[0];
            town.People = enemies;
            town.Buildings.Clear();
            Assert.Equal(Attitude.Hostile, campaign.AttitudeAt(town, 0));
            List<string> built = [];
            bool hasCalled = false;
            while (!hasCalled)
            {
                Assert.True(campaign.State.Turn < 20, $"seed {seed}: only {string.Join(", ", built)} until turn {campaign.State.Turn}");
                if (campaign.State.ActivePlayer == 1)
                {
                    campaign.Execute(new EndTurn());
                    continue;
                }

                // Mercenaries on the road would join it, so nobody is out there.
                campaign.State.Travellers.Clear();
                campaign.GiveGold(0, 1000);
                IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign);
                built.AddRange(events.OfType<BuildingFinished>().Select(finished => finished.Building));
                hasCalled = events.OfType<SquadRecruited>().Any();
            }

            Assert.All(built, building => Assert.DoesNotContain(Content.Units.Values, unit => unit is { Conventional: true } && unit.Building == building));
        }
    }

    private static Campaign AtPeace(FactionDef leader, OpponentRules opponent, ulong seed)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord", 60)], distance: 28) with
        {
            Sites = [new MapSite("capital", "base:capital", "Capital", 4, 4, 0, []), new MapSite("temple", "base:temple", "Temple", 8, 4, 0, [])],
        };
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Faction = leader }, map.Starts[1]] })
            .StartCampaign(Content with { Rules = Content.Rules with { Opponent = opponent } }, seed, humanStart: null);
        campaign.State.Sites.ForEach(site => site.Owner = 0);
        return campaign;
    }

    private static string[] CreaturesOf(FactionDef people, string circle) =>
        [.. Content.RecruitsOf(people).Where(unit => unit.Building == circle).Select(unit => unit.Id)];
}
