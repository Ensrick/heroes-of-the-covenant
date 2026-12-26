using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using static Covenant.Content.Tests.GuildContent;

namespace Covenant.Content.Tests;

/// <summary>Why a building cannot begin in a town, and the one that a player aims at. The rules are in docs/design/settlements.md.</summary>
public sealed class NeedTests : IDisposable
{
    private const string Academy = "test:academy";
    private const string Barracks = "base:barracks";
    private const string Smithy = "base:smithy";
    private const string AnyStep = "Building base:light-armoury or base:heavy-armoury or base:coursers or base:destriers";

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_town_says_everything_that_a_building_waits_for()
    {
        (Campaign campaign, Site capital, Site village) = WithVillage();
        Assert.Equal($"{AnyStep}, Building base:smithy", Lacks(capital, Academy));
        capital.Buildings.Add(Smithy);
        Assert.Equal(AnyStep, Lacks(capital, Academy));
        capital.UnderWay.Add(new Construction("base:light-armoury", 1, 3, 75));
        Assert.Equal(AnyStep, Lacks(capital, Academy));
        Assert.Equal("UnderWay", Lacks(capital, "base:light-armoury"));
        capital.Buildings.Add("base:light-armoury");
        capital.UnderWay.Clear();
        Assert.Equal(string.Empty, Lacks(capital, Academy));
        capital.Buildings.Add(Academy);
        Assert.Equal("Stands", Lacks(capital, Academy));

        // A smaller town has room for less, and a village only for what gives work.
        Assert.Equal("NoRoom, Building base:warriors-hall", Lacks(village, Barracks));
        village.Place = "base:town";
        Assert.Equal("NoRoom, Building base:larger-library", Lacks(village, "base:great-library"));
        Assert.Equal("Building base:warriors-hall", Lacks(village, Barracks));

        string Lacks(Site town, string building) => string.Join(", ", campaign.WhyNot(town, campaign.Content.Buildings[building])
            .Select(lack => $"{lack.Kind} {string.Join(" or ", lack.AnyOf.Select(option => option.Id))}".TrimEnd()));
    }

    /// <summary>Without anybody who comes from them, circles do nothing, and neither do those who train whoever comes. A tower still teaches spells.</summary>
    [Fact]
    public void What_nobody_has_any_use_for_is_never_offered()
    {
        GameContent quiet = WithAcademy with { Units = WithAcademy.Units.Values.Where(unit => unit.TakesFollower).ToFrozenDictionary(unit => unit.Id) };
        (Campaign campaign, Site capital, _) = WithVillage(quiet);
        capital.Buildings.Add(Tower);
        Assert.Equal([LackKind.NoUse], campaign.WhyNot(capital, quiet.Buildings["base:summoning-circle"]).Select(lack => lack.Kind));
        Assert.DoesNotContain(quiet.Buildings["base:tamers"], campaign.BuildingsFor(capital));
        Assert.Contains(quiet.Buildings["base:library"], campaign.OffersAt(capital));
        Assert.Equal("refusal.nothing-to-build", campaign.Execute(new ConstructBuilding(capital.Id, "base:summoning-circle")).Refusal);

        // The hall itself would do nothing if nothing else needed it.
        Assert.Contains(quiet.Buildings[Hall], campaign.BuildingsFor(capital));
        BuildingDef[] guild = [.. campaign.BuildingsFor(capital).Where(building => building.District == Warriors)];
        Assert.Equal(quiet.Buildings[Hall], guild[0]);
    }

    /// <summary>Wherever a building could stand, and whatever stands already.</summary>
    [Fact]
    public void A_town_offers_exactly_what_nothing_keeps_from_beginning()
    {
        (Campaign campaign, Site capital, Site village) = WithVillage();
        for (int step = 0; campaign.OffersAt(capital) is { Count: > 0 } offers; step++)
        {
            foreach (Site town in new[] { capital, village })
            {
                Assert.Equal(
                    campaign.OffersAt(town).Select(building => building.Id).Order(StringComparer.Ordinal),
                    campaign.Content.Buildings.Values.Where(building => campaign.WhyNot(town, building).Count == 0).Select(building => building.Id).Order(StringComparer.Ordinal));
            }

            CampaignTests.Raise(campaign, capital, offers[step % offers.Count].Id);
            campaign.GiveGold(0, 10_000);
        }

        Assert.Equal(campaign.BuildingsFor(capital).Select(building => building.Id).Order(StringComparer.Ordinal), capital.Buildings.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void An_order_is_refused_with_the_reason_and_gold_comes_last()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        Player player = campaign.State.Players[0];
        campaign.GiveGold(0, 0);
        Refuse("refusal.stands-already", new ConstructBuilding(capital.Id, Barracks));
        Refuse("refusal.no-room-to-build", new ConstructBuilding("village", Barracks));
        Refuse("refusal.needs-building", new ConstructBuilding(capital.Id, Academy));
        Refuse("refusal.nothing-to-build", new ConstructBuilding(capital.Id, "test:nothing"));
        capital.Buildings.AddRange([Smithy, "base:light-armoury"]);
        campaign.GiveGold(0, campaign.Content.Buildings[Academy].Price - 1);
        Refuse("refusal.no-gold", new ConstructBuilding(capital.Id, Academy));
        campaign.GiveGold(0, campaign.GoldOf(0) + 1);
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, Academy)).IsDone);
        Refuse("refusal.stands-already", new ConstructBuilding(capital.Id, Academy));

        void Refuse(string reason, CampaignCommand order) => AssertRefused(campaign, reason, order);
    }

    /// <summary>
    /// Whatever it wants, it begins with what that needs, and never asks for anything that a town would refuse. In half of the games
    /// nothing stands in its town, as in a village that has grown.
    /// </summary>
    [Fact]
    public void The_computer_builds_everything_in_its_order()
    {
        int halls = 0;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            OpponentRules opponent = WithAcademy.Rules.Opponent with { FocusOdds = FixedMath.Whole };
            Campaign campaign = Map().StartCampaign(WithAcademy with { Rules = WithAcademy.Rules with { Opponent = opponent } }, seed, humanStart: null);
            Site capital = campaign.State.Sites[0];
            campaign.State.Sites.ForEach(site => site.Owner = 0);
            campaign.State.Armies.Where(army => army.Owner == 1).SelectMany(army => army.Squads).ToList().ForEach(squad => squad.Level = 60);
            if (seed % 2 == 0)
            {
                capital.Buildings.Clear();
            }

            while (campaign.State.Turn <= 25 && campaign.State.Winner is null)
            {
                campaign.GiveGold(0, Math.Max(campaign.GoldOf(0), 300));
                CampaignCommand order = campaign.State.ActivePlayer == 0 ? CampaignAi.Decide(campaign.ViewOf(0)) : new EndTurn();
                CommandResult result = campaign.Execute(order);
                Assert.True(result.IsDone || order is not ConstructBuilding, $"seed {seed}, turn {campaign.State.Turn}: {order} is refused with {result.Refusal}");
                if (!result.IsDone)
                {
                    campaign.Execute(new EndTurn());
                }
            }

            Assert.True(campaign.RecruitableTroops(capital).Count > 0, $"seed {seed}: nobody can join, with {string.Join(", ", capital.Buildings)}");
            Assert.All(campaign.State.Players, player => Assert.Null(player.Goal));
            halls += seed % 2 == 0 && capital.Buildings.Intersect([Hall, Lodge]).Any() ? 1 : 0;
        }

        Assert.True(halls > 0, "it never built a hall");
    }

    [Fact]
    public void A_player_can_aim_at_whatever_can_stand_there_one_day()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        Player player = campaign.State.Players[0];
        campaign.GiveGold(0, 0);
        ulong before = campaign.State.Hash();
        BuildingGoal goal = new(capital.Id, "base:great-library");
        Assert.Equal((true, 0), (campaign.Execute(new SetGoal(goal)).IsDone, campaign.State.Players[0].Gold));
        Assert.Equal(goal, player.Goal);
        ulong aiming = campaign.State.Hash();
        Assert.NotEqual(before, aiming);

        // Another one takes its place, and without any the state is what it was before.
        Assert.True(campaign.Execute(new SetGoal(goal with { Building = Academy })).IsDone);
        Assert.NotEqual(aiming, campaign.State.Hash());
        Assert.True(campaign.Execute(new SetGoal(null)).IsDone);
        Assert.Null(player.Goal);
        Assert.Equal(before, campaign.State.Hash());

        capital.UnderWay.Add(new Construction(Smithy, 0, 2, 75));
        AssertRefused(campaign, "refusal.stands-already", new SetGoal(new BuildingGoal(capital.Id, Barracks)));
        AssertRefused(campaign, "refusal.stands-already", new SetGoal(new BuildingGoal(capital.Id, Smithy)));
        AssertRefused(campaign, "refusal.no-room-to-build", new SetGoal(new BuildingGoal("village", Academy)));
        AssertRefused(campaign, "refusal.nothing-to-build", new SetGoal(new BuildingGoal(capital.Id, "test:nothing")));
        AssertRefused(campaign, "refusal.not-your-place", new SetGoal(new BuildingGoal("nowhere", Academy)));
        campaign.State.Sites[1].Owner = 1;
        AssertRefused(campaign, "refusal.not-your-place", new SetGoal(new BuildingGoal("village", "base:brewery")));
    }

    [Fact]
    public void A_goal_ends_when_the_building_stands()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        Player player = campaign.State.Players[0];
        BuildingGoal goal = new(capital.Id, "base:library");
        Assert.True(campaign.Execute(new SetGoal(goal)).IsDone);
        Finish(Tower);
        Assert.Equal(goal, player.Goal);
        Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, goal.Building)).IsDone);
        Assert.True(campaign.Execute(new CallOffBuilding(capital.Id, goal.Building)).IsDone);
        Assert.Equal(goal, player.Goal);
        Finish(goal.Building);
        Assert.Null(player.Goal);

        void Finish(string building)
        {
            Assert.True(campaign.Execute(new ConstructBuilding(capital.Id, building)).IsDone);
            while (!capital.Buildings.Contains(building))
            {
                Assert.Equal(goal, player.Goal);
                CampaignTests.PlayRound(campaign);
            }
        }
    }

    [Theory]
    [InlineData("capital", Academy, false)]
    [InlineData("village", "base:brewery", true)]
    public void A_goal_ends_when_its_place_is_lost(string place, string building, bool isKept)
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        Assert.True(campaign.Execute(new SetGoal(new BuildingGoal(place, building))).IsDone);
        campaign.State.Armies[0].Position = new GridPoint(30, 30);
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Army rivals = campaign.State.Armies[1];
        rivals.Position = campaign.Map.Grid.Offset(capital.Position, new GridPoint(1, 0));
        capital.Guards.Clear();
        capital.Home.Clear();
        Assert.Contains(new SiteTaken(capital.Id, 0, 1), campaign.Execute(new MoveArmy(rivals.Id, capital.Position)).Events);
        Assert.Equal(isKept, campaign.State.Players[0].Goal is not null);
    }

    [Fact]
    public void Nobody_else_knows_a_goal()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        Assert.True(campaign.Execute(new SetGoal(new BuildingGoal(capital.Id, Academy))).IsDone);
        Assert.NotNull(campaign.ViewOf(0).State.Players[0].Goal);
        Assert.Null(campaign.ViewOf(1).State.Players[0].Goal);
    }

    /// <summary>Saves from before there were goals say nothing about them, and open as before.</summary>
    [Fact]
    public void A_saved_game_keeps_the_goal()
    {
        (Campaign campaign, Site capital, _) = WithVillage();
        Player player = campaign.State.Players[0];
        string old = Save();
        string text = File.ReadAllText(old);
        Assert.Contains("\"goal\": null,", text, StringComparison.Ordinal);
        File.WriteAllText(old, text.Replace("\"goal\": null,", string.Empty, StringComparison.Ordinal));
        Assert.Equal(campaign.State.Hash(), SaveFile.Load(old, WithAcademy).Campaign.State.Hash());
        BuildingGoal goal = new(capital.Id, Academy);
        Assert.True(campaign.Execute(new SetGoal(goal)).IsDone);
        Campaign loaded = SaveFile.Load(Save(), WithAcademy).Campaign;
        Assert.Equal((goal, campaign.State.Hash()), (loaded.State.Players[0].Goal, loaded.State.Hash()));

        foreach (BuildingGoal wrong in (BuildingGoal[])[goal with { Building = "test:nothing" }, goal with { Building = Barracks }, goal with { Site = "nowhere" }])
        {
            player.Goal = wrong;
            Assert.Contains("a player wants a building", Assert.Throws<ContentException>(() => SaveFile.Load(Save(), WithAcademy)).Message, StringComparison.Ordinal);
        }

        player.Goal = goal;
        capital.Owner = 1;
        Assert.Contains("a player wants a building", Assert.Throws<ContentException>(() => SaveFile.Load(Save(), WithAcademy)).Message, StringComparison.Ordinal);

        string Save()
        {
            string file = Path.Combine(_folder, $"{Guid.NewGuid():N}.json");
            SaveFile.Write(file, Map(), campaign.State);
            return file;
        }
    }

    private static void AssertRefused(Campaign campaign, string reason, CampaignCommand order)
    {
        ulong before = campaign.State.Hash();
        Assert.Equal(reason, campaign.Execute(order).Refusal);
        Assert.Equal(before, campaign.State.Hash());
    }

    private static MapFile Map() => CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28) with
    {
        Sites = [new MapSite("capital", "base:capital", "Capital", 8, 16, 0, []), new MapSite("village", "base:village", "Village", 14, 16, 0, [])],
    };

    /// <summary>The first player has a capital, where the halls, the barracks and the range stand, a village, and gold for everything.</summary>
    private static (Campaign Campaign, Site Capital, Site Village) WithVillage(GameContent? content = null)
    {
        Campaign campaign = Map().StartCampaign(content ?? WithAcademy, seed: 1, humanStart: 0);
        (Site capital, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (capital.Owner, village.Owner) = (0, 0);
        campaign.GiveGold(0, 10_000);

        // After any order the player has looked around from there.
        Assert.True(campaign.Execute(new SetGoal(null)).IsDone);
        return (campaign, capital, village);
    }
}
