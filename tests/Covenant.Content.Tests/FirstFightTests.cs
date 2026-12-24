using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// What the first fights should be like, see "First fights" in docs/design/balance.md: no walk, and no trap either. Places that are
/// weak, half as strong as the first army, and dangerous all lie close to every start.
/// </summary>
public class FirstFightTests
{
    private const int BattlesPerGroup = 12;

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly MapFile FirstSteps = MapFile.LoadAll(Content, [Folders.BaseContent])[0];

    /// <summary>
    /// The faith decides with which army somebody begins. For each of them the guards of a temple are worth about half of it, and
    /// never so much that a computer player would leave its own temple alone.
    /// </summary>
    [Fact]
    public void The_first_temple_is_worth_half_of_the_army_of_every_faith()
    {
        PlaceDef temple = Content.Places.Values.Single(place => place.Kind == PlaceKind.Temple);
        Campaign campaign = FirstSteps.StartCampaign(Content, seed: 1, humanStart: null);
        Assert.All(Content.Faiths.Values, faith =>
        {
            int ours = campaign.StrengthOf(SquadsOf(faith.StartingArmy ?? Content.Rules.StartingArmy));
            Assert.All((temple.OtherGuards ?? []).Prepend(temple.Guards), guards =>
            {
                int theirs = campaign.StrengthOf(SquadsOf(guards));
                Assert.InRange(theirs * 100 / ours, 40, 62);
                Assert.InRange((long)theirs * Content.Rules.Opponent.SiteOdds, 0, (long)ours * FixedMath.Whole);
            });
        });
    }

    /// <summary>On First Steps a captain wins at the temple, but not for nothing. Whoever just runs at the guards loses far more.</summary>
    [Fact]
    public void The_first_temple_costs_a_captain_something_and_the_careless_far_more()
    {
        PlaceDef temple = Content.Places.Values.Single(place => place.Kind == PlaceKind.Temple);
        List<Ending> led = [];
        List<Ending> rushed = [];
        Campaign campaign = FirstSteps.StartCampaign(Content, seed: 1, humanStart: null);
        Site site = campaign.State.Sites.First(site => site.Place == temple.Id);
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner != Player.Nobody))
        {
            foreach (IReadOnlyList<SquadSpec> guards in (temple.OtherGuards ?? []).Prepend(temple.Guards))
            {
                site.Guards.Clear();
                site.Guards.AddRange(SquadsOf(guards));
                Encounter encounter = campaign.EncounterAt(site.Position, army.Squads, army.Owner);
                Ending[] ends = [.. Fight(encounter, isCareless: false)];
                led.AddRange(ends);

                // No luck and no hill makes the same attack a disaster.
                int most = FixedMath.Whole - ends.Select(ending => ending.Strength).Order().ElementAt(ends.Length / 10);
                Assert.True(most <= LostBy([.. ends]) * 1.6 * FixedMath.Whole / 100, $"{most / 100}% lost against {string.Join(", ", guards)}, and {LostBy([.. ends]):F0}% on average");
                rushed.AddRange(Fight(new Encounter(Content.Rules, [.. encounter.Attackers.Select(squad => squad with { Spells = null })], encounter.Defenders), isCareless: true));
            }
        }

        Assert.InRange(led.Count(ending => ending.Result > 0) * 100 / led.Count, 90, 100);
        Assert.InRange(LostBy(led), 15, 35);
        Assert.InRange(LostBy(rushed), LostBy(led) * 1.5, 100);
        Assert.InRange(LostBy(rushed), 35, 100);
    }

    /// <summary>
    /// Within three turns of every start there are several places that cost nearly nothing, some that cost something, and at least
    /// one that is dangerous and worth it. Nobody has to go there first. Villages are none of the weak ones, because many defend them.
    /// </summary>
    [Fact]
    public void Every_start_has_weak_places_and_a_dangerous_one_close_by()
    {
        MapFile[] worlds = [FirstSteps, .. Enumerable.Range(0, 30).AsParallel().WithDegreeOfParallelism(4).Select(seed =>
            MapGenerator.Generate(Content, new MapSettings(MapSettings.SizeFor(2 + (2 * (seed % 2))), Factions.ForGame(Content, 2 + (2 * (seed % 2)), (ulong)seed)), (ulong)seed))];
        Assert.All(worlds, world =>
        {
            Campaign campaign = world.StartCampaign(Content, seed: 1, humanStart: null);
            Assert.All(campaign.State.Armies.Where(army => army.Owner != Player.Nobody), army =>
            {
                int reach = 3 * campaign.FullMovement(army.Squads);
                TravelField ways = campaign.TravelCosts(army, reach);
                (Site Site, int Share)[] near = [.. campaign.State.Sites.Where(site => site.Owner == Player.Nobody && site.Guards.Count > 0 && ways.IsWithin(site.Position, reach))
                    .Select(site => (site, campaign.StrengthOf(site.Guards) * 100 / campaign.StrengthOf(army.Squads)))];
                Assert.InRange(near.Count(place => place.Share <= 35), 3, 100);
                Assert.Contains(near, place => place.Share is >= 40 and <= 60);
                Assert.Contains(near, place => place.Share is >= 55 and <= 75 && place.Site.Loot >= 300);
            });
        });
    }

    private static List<Squad> SquadsOf(IEnumerable<SquadSpec> group) => [.. group.Select((squad, index) => Squad.Fresh(Content, 1_000_000 + index, squad.Unit, squad.Level))];

    private static IEnumerable<Ending> Fight(Encounter encounter, bool isCareless) => Enumerable.Range(0, BattlesPerGroup).Select(number =>
    {
        Battle battle = encounter.Begin(seed: 1, number);
        BattleAi[] captains = [new(Battle.Attacker), new(Battle.Defender)];
        while (!battle.IsOver)
        {
            if (isCareless)
            {
                Careless.Act(battle, Battle.Attacker);
            }
            else
            {
                captains[Battle.Attacker].Act(battle);
            }

            captains[Battle.Defender].Act(battle);
            battle.Step();
        }

        return encounter.EndingOf(battle, Battle.Attacker, lord: null);
    });

    /// <summary>In percent of the strength of the army.</summary>
    private static double LostBy(List<Ending> endings) => 100 - (endings.Average(ending => ending.Strength) * 100 / FixedMath.Whole);
}
