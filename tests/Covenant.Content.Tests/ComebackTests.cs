using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What the computer buys while its leading army is small, at the start or after a defeat. It leads the first player here.</summary>
public class ComebackTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly OpponentRules Rules = Content.Rules.Opponent;
    private static readonly GridPoint Home = new(8, 8);

    /// <summary>Only what leads to a workshop comes before more squads, for an army that is large enough to use one. It is a single building at a time.</summary>
    [Fact]
    public void Squads_come_before_buildings_until_the_leading_army_is_nearly_full()
    {
        Assert.All(Purchases(squads: 1), purchases => Assert.IsType<SquadRecruited>(purchases[0]));
        Assert.All(Purchases(Rules.WorkshopsAfter - 1), purchases => Assert.IsType<SquadRecruited>(purchases[0]));
        Assert.All(Purchases(Rules.SquadsFirst - 1), purchases =>
        {
            Assert.Single(purchases, IsForWorkshops);
            Assert.True(IsForWorkshops(purchases[0]), $"It begins with {purchases[0]}.");
            Assert.IsType<SquadRecruited>(purchases[1]);
        });
        Assert.Contains(Purchases(Rules.SquadsFirst), purchases => IsLuxury(purchases.First(bought => !IsForWorkshops(bought))));
    }

    /// <summary>What pays for itself soon is still built, because an army needs somebody who pays for it.</summary>
    [Fact]
    public void A_small_army_does_not_stop_buildings_that_pay()
    {
        Assert.All(Purchases(squads: 1, isRich: false), purchases => Assert.Contains(purchases, happened => happened is BuildingBegan && !IsLuxury(happened)));
    }

    /// <summary>Nobody can join without a follower, so the gold may as well go into walls and guilds.</summary>
    [Fact]
    public void Without_anybody_who_could_join_it_goes_on_building()
    {
        Assert.Contains(Purchases(squads: 1, followers: 0), purchases => purchases.Any(IsLuxury));
    }

    private static SquadSpec[] Army(int squads) => [new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec("base:heavy-infantry"), squads - 1)];

    private static bool IsLuxury(CampaignEvent happened) => happened is BuildingBegan { Building: { } building } && !Content.Buildings[building].Pays;

    private static bool IsForWorkshops(CampaignEvent happened) => happened is BuildingBegan { Building: { } building } && Content.Buildings[building] is { Crafts: not null } or { Fame: > 0 };

    /// <summary>What it buys in one turn with more gold than it needs, in many worlds with other dice.</summary>
    /// <param name="isRich">Whether everything that pays for itself has been built already.</param>
    private static CampaignEvent[][] Purchases(int squads, int followers = 8, bool isRich = true) => [.. Enumerable.Range(1, 20).Select(seed =>
    {
        MapFile map = CampaignTests.Map(new MapSite("capital", "base:capital", "Capital", Home.X, Home.Y, 0, []));
        map = map with { Starts = [map.Starts[0] with { Squads = Army(squads), X = Home.X, Y = Home.Y }, map.Starts[1]] };
        Campaign campaign = map.StartCampaign(Content, (ulong)seed, humanStart: null);
        Site capital = campaign.State.Sites[0];
        (capital.Owner, capital.Followers) = (0, followers);
        while (isRich && campaign.OffersAt(capital).FirstOrDefault(building => building.Pays) is { } building)
        {
            capital.Buildings.Add(building.Id);
        }

        campaign.State.Players[0].Gold = 100_000;
        return CampaignAi.PlayTurn(campaign).Where(happened => happened is BuildingBegan or SquadRecruited).ToArray();
    })];
}
