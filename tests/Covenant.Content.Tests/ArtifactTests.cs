using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Where artifacts are found, who carries them, and what they do.</summary>
public class ArtifactTests
{
    private const string Banner = "base:war-banner";

    private static readonly GameContent Content = TestContent.WithoutSkills;
    private static readonly GridPoint Cave = new(8, 4);

    /// <summary>
    /// Every merchant sets out with one of them, so the lairs hold the others. However many merchants there are, they carry at
    /// most half of them, and chance decides who does.
    /// </summary>
    [Fact]
    public void Every_artifact_lies_in_a_dangerous_lair_of_its_own_unless_a_merchant_carries_it()
    {
        GameContent crowded = Content with { Rules = Content.Rules with { Travellers = Content.Rules.Travellers with { Merchants = 5 } } };
        int forSale = Content.Artifacts.Values.Count(artifact => artifact.Price > 0) / 2;
        Assert.True(Content.Rules.Travellers.Merchants * 2 <= forSale, "Two players should meet a merchant with an artifact each.");
        foreach (GameContent content in (GameContent[])[Content, crowded])
        {
            HashSet<string> finds = [];
            HashSet<string> carriers = [];
            for (ulong seed = 1; seed <= 5; seed++)
            {
                Campaign campaign = MapGenerator.Generate(content, new MapSettings(128, content.ReadyMadeFactions()), seed).StartCampaign(content, seed, humanStart: 0);
                Artifact[] artifacts = [.. campaign.State.Artifacts.OrderBy(artifact => artifact.Id, StringComparer.Ordinal)];
                Traveller[] merchants = [.. campaign.State.Travellers.Where(traveller => traveller.Kind == TravellerKind.Merchant)];
                string[] carried = [.. merchants.Select(merchant => merchant.Artifact).OfType<string>()];
                Assert.Equal(Math.Min(content.Rules.Travellers.Merchants * campaign.State.Players.Count, forSale), carried.Length);
                Assert.Equal(content.Artifacts.Keys.Order(StringComparer.Ordinal), artifacts.Select(artifact => artifact.Id).Concat(carried).Order(StringComparer.Ordinal));
                Assert.Equal(artifacts.Length, artifacts.Select(artifact => artifact.Site).Distinct().Count());
                Assert.All(artifacts, artifact => Assert.True(campaign.CanHoldArtifact(campaign.State.Sites.Single(site => site.Id == artifact.Site))));
                finds.Add(string.Join(' ', artifacts.Select(artifact => artifact.Site)));
                carriers.Add(string.Join(' ', merchants.Select(merchant => merchant.Artifact is null ? 0 : 1)));
            }

            Assert.True(finds.Count > 1, "Every world hides them in the same places.");
            Assert.True(ReferenceEquals(content, Content) ? carriers.Count == 1 : carriers.Count > 1, "Chance should decide who carries one, and only when not everyone can.");
        }
    }

    /// <summary>Others can clear the lair, but then the artifact waits there for a champion.</summary>
    [Fact]
    public void Only_a_champion_can_take_an_artifact()
    {
        Campaign campaign = Start([new SquadSpec("base:captain"), new SquadSpec("base:heavy-infantry")]);
        Artifact banner = campaign.State.Artifacts.Single();
        Army army = campaign.State.Armies[0];
        (int captain, int infantry) = (army.Squads[0].Id, army.Squads[1].Id);
        Assert.Empty(campaign.ViewOf(0).State.Artifacts);

        Assert.DoesNotContain(campaign.Execute(new MoveArmy(army.Id, Cave, [infantry])).Events, happened => happened is ArtifactTaken);
        Assert.Equal(("cave", null), (banner.Site, banner.Bearer));
        Assert.Contains(banner, campaign.ViewOf(0).State.Artifacts);
        Assert.Empty(campaign.ViewOf(1).State.Artifacts);

        Assert.Contains(new ArtifactTaken(0, Banner, captain), campaign.Execute(new MoveArmy(army.Id, Cave)).Events);
        Assert.Equal((null, captain), (banner.Site, banner.Bearer));
    }

    [Fact]
    public void A_champion_takes_what_the_champion_carried_whom_they_have_beaten()
    {
        Campaign campaign = Start([new SquadSpec("base:captain", 5), new SquadSpec("base:heavy-cavalry", 5), new SquadSpec("base:heavy-cavalry", 5)]);
        Artifact banner = CarriedBy(campaign, campaign.State.Players[1].Lord);
        Beat(campaign, campaign.State.Armies[0]);
        Assert.Equal(campaign.State.Players[0].Lord, banner.Bearer);
    }

    /// <summary>Nobody else can pick it up, so it has to come back into the world in some other way.</summary>
    [Fact]
    public void A_lost_artifact_turns_up_in_a_dangerous_lair_that_fills_again()
    {
        Campaign campaign = Start([new SquadSpec("base:captain", 5), new SquadSpec("base:heavy-cavalry", 5), new SquadSpec("base:heavy-cavalry", 5)]);
        Artifact banner = CarriedBy(campaign, campaign.State.Players[1].Lord);
        Army riders = campaign.State.Armies[0];
        Army captain = new() { Id = campaign.State.TakeId(), Owner = 0, Position = new GridPoint(4, 24), Squads = [riders.Squads[0]] };
        riders.Squads.RemoveAt(0);
        campaign.State.Armies.Add(captain);
        Beat(campaign, riders);
        Assert.Equal((null, null), (banner.Site, banner.Bearer));

        Site cave = campaign.State.Sites[0];
        cave.EmptyUntil = campaign.State.Turn;
        Assert.Single(CampaignTests.PlayRound(campaign).OfType<LairFilled>());
        Assert.Equal((cave.Id, null), (banner.Site, banner.Bearer));
    }

    /// <summary>Two armies that differ only in what their captain carries.</summary>
    [Fact]
    public void Artifacts_do_what_their_numbers_say()
    {
        foreach (ArtifactDef artifact in Content.Artifacts.Values)
        {
            (Campaign with, Campaign without) = (Rested(artifact.Id), Rested(null));
            (Army army, Army other) = (with.State.Armies[0], without.State.Armies[0]);
            Assert.Equal(artifact.March, with.FullMovement(army.Squads) - without.FullMovement(other.Squads));
            Assert.Equal(artifact.Sight, Sight(with) - Sight(without));
            for (int squad = 0; squad < army.Squads.Count; squad++)
            {
                bool isBearer = squad == 0;
                Assert.Equal(artifact.March, army.Squads[squad].Movement - other.Squads[squad].Movement);
                Assert.Equal(isBearer ? artifact.Mana : 0, army.Squads[squad].Mana - other.Squads[squad].Mana);
                Assert.Equal(artifact.Healing > 0, army.Squads[squad].FigureHealth.Sum() > other.Squads[squad].FigureHealth.Sum());
            }

            BattleSquad[] changed = InBattle(with);
            BattleSquad[] normal = InBattle(without);
            for (int squad = 0; squad < changed.Length; squad++)
            {
                // It comes on top of what the culture and the races of the army change, and what its squads carry.
                SquadChange change = SquadChange.Sum(new[] { artifact.Army, squad == 0 ? artifact.Bearer : null }.OfType<SquadChange>());
                SquadChange all = SquadChange.Sum([change, .. Content.ChangesOf(with.State.Players[0].Faction, changed[squad].Unit), .. Content.KitChangesOf(changed[squad].Unit, with.State.Players[0].Faction)]);
                Assert.Equal(change.Armour, changed[squad].Armour - normal[squad].Armour);
                Assert.Equal(Share(changed[squad].Unit.Melee.Attack, all.Attack + all.Blows), changed[squad].MeleeAttack);
                Assert.Equal(Share(changed[squad].Unit.Speed, all.Speed), changed[squad].Speed);
            }
        }

        static int Share(int value, int more) => FixedMath.ApplyBasisPoints(value, FixedMath.Whole + more);

        static int Sight(Campaign campaign) => Torus.StraightStep * Enumerable.Range(0, 24).Last(distance => campaign.Sees(0, new GridPoint(4, 4 + distance)));

        static BattleSquad[] InBattle(Campaign campaign)
        {
            campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
            return [.. campaign.CreatePendingBattle().Squads.Where(squad => squad.Side == Battle.Attacker)];
        }
    }

    /// <summary>A wounded army after a night of rest.</summary>
    private static Campaign Rested(string? artifact)
    {
        Campaign campaign = Start([new SquadSpec("base:captain"), new SquadSpec("base:heavy-infantry")]);
        campaign.State.Artifacts.Clear();
        if (artifact is not null)
        {
            campaign.State.Artifacts.Add(new Artifact { Id = artifact, Bearer = campaign.State.Players[0].Lord });
        }

        campaign.State.Armies[0].Squads.ForEach(squad => squad.FigureHealth[0] = 1);
        CampaignTests.PlayRound(campaign);
        return campaign;
    }

    /// <summary>The first player stands before a cave that holds the banner and nobody guards, the second one right behind it.</summary>
    private static Campaign Start(IReadOnlyList<SquadSpec> squads)
    {
        MapFile map = CampaignTests.Duel(squads, [new SquadSpec("base:warlord")], distance: 6);
        MapStart third = new(map.Starts[1].Faction with { Culture = map.Starts[0].Faction.Culture }, 28, 28, map.Starts[1].Squads);
        map = map with
        {
            Starts = [.. map.Starts, third],
            Sites = [new MapSite("cave", "base:troll-cave", "Cave", Cave.X, Cave.Y, 0, [])],
        };
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
        campaign.State.Artifacts.Clear();
        campaign.State.Artifacts.Add(new Artifact { Id = Banner, Site = "cave" });
        return campaign;
    }

    private static Artifact CarriedBy(Campaign campaign, int? bearer)
    {
        Artifact artifact = campaign.State.Artifacts.Single();
        (artifact.Site, artifact.Bearer) = (null, bearer);
        return artifact;
    }

    /// <summary>Sends an army against the second player, who loses their lord by it.</summary>
    private static void Beat(Campaign campaign, Army army)
    {
        Army rival = campaign.ArmyOfLord(1)!;
        rival.HasFled = true;
        campaign.Execute(new MoveArmy(army.Id, rival.Position));
        campaign.Execute(new FightAutomatically());
        Assert.True(campaign.State.Players[1].IsDefeated);
    }
}
