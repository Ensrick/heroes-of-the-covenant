using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What can be built in a town, and what it is good for. The rules are in docs/design/settlements.md.</summary>
public class BuildingTests
{
    private const string House = "base:counting-house";
    private const string Vaults = "base:vaults";
    private const string Knights = "base:heavy-cavalry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Fact]
    public void A_building_pays_as_soon_as_it_stands_and_can_be_extended_then()
    {
        Campaign campaign = WithTowns();
        (Site site, Player player) = (campaign.State.Sites[0], campaign.State.Players[0]);
        BuildingDef house = Content.Buildings[House];
        int income = campaign.IncomeOf(site);
        Refuse(campaign, "refusal.needs-building", Vaults);
        CampaignTests.Raise(campaign, site, House);
        Assert.Equal((1000 - house.Price, income + (site.Followers * house.IncomePerWorker)), (player.Gold, campaign.IncomeOf(site)));
        Refuse(campaign, "refusal.stands-already", House);
        CampaignTests.Raise(campaign, site, Vaults);
        Assert.Equal([.. Content.Places["base:capital"].Buildings!, House, Vaults], site.Buildings);
    }

    [Fact]
    public void What_extends_another_building_waits_for_it()
    {
        Campaign campaign = WithTowns();
        Site site = campaign.State.Sites[0];
        Refuse(campaign, "refusal.needs-building", Vaults);
        Assert.DoesNotContain(Content.Buildings[Vaults], campaign.OffersAt(site));
        Assert.Contains(Content.Buildings["base:light-armoury"], campaign.OffersAt(site));
        Assert.All(campaign.OffersAt(site), building => Assert.True(building.After is not { } before || site.Buildings.Contains(before), building.Id));

        // The tower stands for the hall of the mages, and everything in their guild waits for it.
        Refuse(campaign, "refusal.needs-building", "base:library");
        Assert.Equal(["base:mages-tower"], campaign.OffersAt(site).Where(building => building.District == GuildContent.Mages).Select(building => building.Id));
    }

    [Fact]
    public void A_smaller_town_has_no_room_for_the_highest_tiers()
    {
        Campaign campaign = WithTowns("base:town");
        (Site town, Site capital, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        Assert.Equal(BuildingDef.HighestTier, campaign.BuildingsFor(capital).Max(building => building.Tier));
        Assert.InRange(campaign.BuildingsFor(town).Count, 1, campaign.BuildingsFor(capital).Count - 1);
        Assert.All(campaign.BuildingsFor(town), building => Assert.InRange(building.Tier, 1, campaign.PlaceOf(town).Ceiling));
        Assert.All(campaign.BuildingsFor(village), building => Assert.Equal((1, true), (building.Tier, building.Pays)));
    }

    [Fact]
    public void Building_is_refused_with_a_reason()
    {
        Campaign campaign = WithTowns();
        Refuse(campaign, "refusal.nothing-to-build", "test:nothing");
        Refuse(campaign, "refusal.no-room-to-build", "base:barracks", site: "village");
        Refuse(campaign, "refusal.not-your-place", House, site: "nowhere");
        campaign.GiveGold(0, Content.Buildings[House].Price - 1);
        Refuse(campaign, "refusal.no-gold", House);
        campaign.GiveGold(0, 1000);
        campaign.State.Sites[0].Owner = 1;
        Refuse(campaign, "refusal.not-your-place", House);
    }

    [Fact]
    public void Whoever_takes_a_town_gets_its_buildings()
    {
        Campaign campaign = WithTowns();
        Site site = campaign.State.Sites[0];
        CampaignTests.Raise(campaign, site, House);
        (int ours, int theirs) = (campaign.IncomeOf(0) - campaign.IncomeOf(site), campaign.IncomeOf(1));
        campaign.Execute(new EndTurn());
        campaign.State.Armies[1].Position = new GridPoint(4, 14);
        campaign.GiveGold(1, 1000);
        site.Home.Clear();
        Assert.Contains(new SiteTaken(site.Id, 0, 1), campaign.Execute(new MoveArmy(campaign.State.Armies[1].Id, site.Position)).Events);

        // Whoever has not fled works there for the new owner.
        Assert.Contains(House, site.Buildings);
        Assert.Equal(site.Followers, campaign.WorkAt(site).Sum(industry => industry.Workers));
        Assert.Equal((ours, theirs + campaign.IncomeOf(site)), (campaign.IncomeOf(0), campaign.IncomeOf(1)));

        // It can go on building there at once.
        Assert.True(campaign.Execute(new ConstructBuilding(site.Id, Vaults)).IsDone);
    }

    /// <summary>A town has to do with its own guilds. Everywhere else the people of its owner come as soon as any town of theirs has the guild for them.</summary>
    [Fact]
    public void Guilds_unlock_troops_in_their_own_town_and_at_all_other_places_of_the_realm()
    {
        Campaign campaign = WithTowns();
        (Site first, Site second, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        Assert.Equal("refusal.no-building", campaign.Execute(new RecruitSquad(first.Id, Knights)).Refusal);
        Assert.Equal("refusal.no-building", campaign.Execute(new RecruitSquad(village.Id, Knights)).Refusal);

        first.Buildings.AddRange(["base:stables", "base:destriers"]);
        Assert.Contains(Content.Units[Knights], campaign.RecruitableTroops(first));
        Assert.DoesNotContain(Content.Units[Knights], campaign.RecruitableTroops(second));
        Assert.Equal("refusal.no-building", campaign.Execute(new RecruitSquad(second.Id, Knights)).Refusal);
        Assert.True(campaign.Execute(new RecruitSquad(village.Id, Knights)).IsDone);
        Assert.True(campaign.Execute(new RecruitSquad(first.Id, Knights)).IsDone);

        // Without a town nobody comes, not even to a village.
        first.Owner = second.Owner = 1;
        Assert.Empty(campaign.RecruitableTroops(village));
    }

    /// <summary>
    /// The hall of a guild lets its hero join, in the town that has it and at the villages of the realm. In a pack without halls any
    /// building of the guild does.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_first_building_of_a_guild_lets_its_hero_join(bool hasHalls)
    {
        Campaign campaign = WithTowns(content: hasHalls ? Content : GuildContent.WithoutHalls);
        (Site first, Site second, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        first.Buildings.Remove("base:barracks");
        Assert.Equal(hasHalls, first.Buildings.Contains(GuildContent.Hall));
        first.Buildings.AddRange(hasHalls ? [] : ["base:stables"]);
        second.Buildings.Add("base:mages-tower");
        Assert.Equal(["base:rogue", "base:warrior"], Heroes(first));
        Assert.Equal(["base:mage", "base:rogue", "base:warrior"], Heroes(second));
        Assert.Equal(["base:mage", "base:rogue", "base:warrior"], Heroes(village));
        Assert.Equal("refusal.no-building", campaign.Execute(new RecruitSquad(first.Id, "base:mage")).Refusal);
        Assert.True(campaign.Execute(new RecruitSquad(second.Id, "base:mage")).IsDone);

        // They come after the troops.
        Assert.All(campaign.RecruitableTroops(second).TakeLast(3), unit => Assert.NotNull(unit.District));

        string[] Heroes(Site site) => [.. campaign.RecruitableTroops(site).Where(unit => unit.District is not null).Select(unit => unit.Id).Order(StringComparer.Ordinal)];
    }

    /// <summary>A hero who stays in a town trains the recruits of their guild there, and nobody else.</summary>
    [Fact]
    public void A_hero_who_stays_in_a_town_trains_the_recruits_of_their_guild()
    {
        Campaign campaign = WithTowns();
        (Site first, Site second) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (UnitDef infantry, UnitDef archer) = (Content.Units["base:light-infantry"], Content.Units["base:archer"]);
        Army army = campaign.State.Armies.First(army => army.Owner == 0);
        army.Position = first.Position;
        Assert.Equal(1, campaign.LevelOfRecruits(first, infantry));

        army.Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:warrior", level: 1));
        Assert.Equal((1 + Content.Rules.HeroTraining, 1), (campaign.LevelOfRecruits(first, infantry), campaign.LevelOfRecruits(first, archer)));
        Assert.Equal(1, campaign.LevelOfRecruits(second, infantry));

        army.Position = second.Position;
        Assert.Equal((1, 1 + Content.Rules.HeroTraining), (campaign.LevelOfRecruits(first, infantry), campaign.LevelOfRecruits(second, infantry)));
    }

    [Fact]
    public void Training_raises_the_level_of_recruits_from_the_same_district()
    {
        Campaign campaign = WithTowns();
        (Site first, Site second, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        first.Buildings.AddRange(["base:drill-ground", "base:weapon-masters"]);
        int level = 1 + Content.Buildings["base:drill-ground"].Training + Content.Buildings["base:weapon-masters"].Training;
        UnitDef infantry = Content.Units["base:light-infantry"];
        Assert.Equal((level, 1), (campaign.LevelOfRecruits(first, infantry), campaign.LevelOfRecruits(first, Content.Units["base:archer"])));
        Assert.Equal((1, level), (campaign.LevelOfRecruits(second, infantry), campaign.LevelOfRecruits(village, infantry)));

        SquadRecruited recruited = Assert.Single(campaign.Execute(new RecruitSquad(first.Id, infantry.Id)).Events.OfType<SquadRecruited>());
        Assert.Equal(level, campaign.FindArmy(recruited.Army)!.Squads.Single(squad => squad.Id == recruited.Squad).Level);
    }

    /// <summary>Both towns have followers enough for all their room. Without the village nobody new comes to them.</summary>
    [Fact]
    public void A_garrison_district_makes_room_for_more_guards()
    {
        Campaign campaign = WithTowns();
        (Site first, Site second) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        campaign.State.Sites[2].Owner = Player.Nobody;
        string[] quarters = ["base:guardhouse", "base:guards-quarters"];
        first.Buildings.AddRange(quarters);
        int more = quarters.Sum(building => Content.Buildings[building].Room);
        Assert.Equal((campaign.PlaceOf(first).Room + more, campaign.PlaceOf(second).Room), (campaign.RoomAt(first), campaign.RoomAt(second)));
        (first.Followers, second.Followers) = (campaign.RoomAt(first), campaign.RoomAt(second));
        CampaignTests.PlayRound(campaign);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((campaign.RoomAt(first), campaign.RoomAt(second)), (first.Guards.Count, second.Guards.Count));
        Assert.Equal((0, 0), (first.Followers, second.Followers));
    }

    /// <summary>They have spells and creatures for every step of the mages' guild.</summary>
    [Fact]
    public void A_ready_made_faction_has_a_use_for_every_building()
    {
        foreach (FactionDef faction in Content.ReadyMadeFactions())
        {
            Campaign campaign = WithTowns(people: faction);
            Assert.Equal(Content.Buildings.Count, campaign.BuildingsFor(campaign.State.Sites[0]).Count);
        }
    }

    /// <summary>
    /// In a content pack a faith can have no spells, and a people no creatures. Nobody pays for a building that does nothing. Healers
    /// are of use for everybody, an Enchanter for all who carry something, and a school for its champions. So are the towers that they need.
    /// </summary>
    [Fact]
    public void A_town_offers_nothing_that_its_owner_cannot_use()
    {
        FrozenDictionary<string, UnitDef> soldiers = Content.Units.Where(unit => unit.Value.TakesFollower).ToFrozenDictionary();
        foreach (FactionDef people in Content.ReadyMadeFactions())
        {
            Campaign campaign = WithTowns(people: people, content: Content with { Units = soldiers, Spells = FrozenDictionary<string, SpellDef>.Empty });
            IReadOnlyList<BuildingDef> offered = campaign.BuildingsFor(campaign.State.Sites[0]);
            Assert.DoesNotContain(offered, building => Content.Spells.Values.Any(spell => spell.Building == building.Id));
            Assert.Equal(["base:enchanter", "base:enchanter-2", "base:enchanter-3", "base:healers", "base:mages-school", "base:mages-school-2", "base:mages-school-3", "base:mages-tower", "base:mages-tower-2", "base:mages-tower-3"], offered.Where(building => building.District == Content.Buildings["base:mages-tower"].District).Select(building => building.Id).Order(StringComparer.Ordinal));
            Assert.Contains(Content.Buildings[Vaults], offered);

            // The computer gets along without them, and everybody can still join elsewhere.
            CampaignTests.PlayRound(campaign);
            Assert.NotEmpty(campaign.RecruitableTroops(campaign.State.Sites[0]));
        }
    }

    /// <summary>Recruits come first for whoever has nobody to recruit. The computer saves for the guild if it has to.</summary>
    [Fact]
    public void The_computer_builds_a_guild_first_when_nobody_would_join_it()
    {
        Campaign campaign = WithTowns();
        campaign.State.Sites.ForEach(site => site.Buildings.Clear());
        BuildingBegan first = CampaignAi.PlayTurn(campaign).OfType<BuildingBegan>().First();
        Assert.Contains(Content.Units.Values, unit => unit.Building is { } own && Content.NeededFor(Content.Buildings[own], []).Any(step => step.Id == first.Building));
    }

    /// <summary>
    /// Rivals bring the troops of their own branch, and not only those whom everybody has from the beginning. Norse people mostly go
    /// for the barracks and medieval Europeans for the stables, but not always. At first they fill an army with whoever can come,
    /// so it takes a while until it shows.
    /// </summary>
    [Fact]
    public void The_computer_brings_troops_that_fit_its_people()
    {
        OpponentRules opponent = Content.Rules.Opponent with { CreatureOdds = 0 };
        Dictionary<string, int> branches = [];
        int own = 0;
        int all = 0;
        foreach ((string culture, string favourite) in new[] { ("base:norse", "base:barracks"), ("base:medieval-european", "base:stables") })
        {
            branches.Clear();
            for (ulong seed = 0; seed < 12; seed++)
            {
                FactionDef people = Map("base:capital").Starts[0].Faction with { Culture = culture };
                Campaign campaign = WithTowns(people: people, content: Content with { Rules = Content.Rules with { Opponent = opponent } }, seed: seed);
                campaign.State.Armies.Where(army => army.Owner == 1).SelectMany(army => army.Squads).ToList().ForEach(squad => squad.Level = 60);
                for (int step = 0; step < 90 && campaign.State.Turn <= 20 && campaign.State.Winner is null; step++)
                {
                    if (campaign.State.ActivePlayer == 1)
                    {
                        campaign.Execute(new EndTurn());
                        continue;
                    }

                    campaign.GiveGold(0, 5000);
                    foreach (string building in CampaignAi.PlayTurn(campaign).OfType<SquadRecruited>().Select(recruited => Content.Units[recruited.Unit])
                        .Where(unit => unit is { Conventional: true, Building: not null }).Select(unit => unit.Building!))
                    {
                        all++;
                        if (!Content.Places.Values.Any(start => start.Buildings?.Contains(building) == true))
                        {
                            own++;
                            string branch = Content.WayTo(Content.Buildings[building])[0].Id;
                            branches[branch] = branches.GetValueOrDefault(branch) + 1;
                        }
                    }
                }
            }

            Assert.True(branches.GetValueOrDefault(favourite) == branches.Values.Max() && branches.Count > 1, $"{culture}: {string.Join(", ", branches)}");
        }

        Assert.True(own * 10 > all * 4, $"{own} of {all} recruits are troops that not everybody has");
    }

    /// <summary>
    /// For a whole campaign the computer buys buildings for troops in a single branch, whichever it is. Only once that is complete,
    /// one that wants creatures begins with theirs. Whoever goes for what two guilds have together begins with a branch of one of them,
    /// and buys in no third one either.
    /// </summary>
    /// <param name="shared">The first building of the district of two guilds for which this computer goes, or null for one that goes for none.</param>
    [Theory]
    [InlineData(0, null)]
    [InlineData(FixedMath.Whole, null)]
    [InlineData(0, "base:monument")]
    [InlineData(FixedMath.Whole, "base:shared-hall")]
    public void The_computer_buys_buildings_for_troops_in_one_branch_after_the_other(int creatureOdds, string? shared)
    {
        // Nobody wants workshops here, because those can need the hall of another guild.
        OpponentRules opponent = Content.Rules.Opponent with { BuildingOdds = FixedMath.Whole, FocusOdds = FixedMath.Whole, CreatureOdds = creatureOdds, WorkshopsAfter = int.MaxValue };
        (Campaign campaign, IReadOnlyList<string> wanted) = Enumerable.Range(1, 200)
            .Select(seed => WithTowns(content: Content with { Rules = Content.Rules with { Opponent = opponent } }, seed: (ulong)seed))
            .Select(game => (game, CampaignAi.FocusOf(game.ViewOf(0), 0)!)).First(game => shared is null ? game.Item2.Count == 1 : game.Item2[0] == shared);
        campaign.State.Sites.ForEach(site => site.Buildings.Clear());

        // The rival stays where it is and is far too strong to attack, so that nothing ends the game early. So much gold hires dozens of
        // mercenaries, who could win even then, so this computer also wants to be a hundred times as strong before it tries.
        campaign.State.Players[0].RivalOdds = 100 * FixedMath.Whole;
        campaign.State.Armies.Where(army => army.Owner == 1).SelectMany(army => army.Squads).ToList().ForEach(squad => squad.Level = 60);
        List<string> roots = [];
        List<string> halls = [];
        int built = 0;
        for (int step = 0; step < 200 && campaign.State.Turn <= 60 && campaign.State.Winner is null; step++)
        {
            if (campaign.State.ActivePlayer == 1)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            campaign.GiveGold(0, 10_000);
            foreach (BuildingFinished finished in CampaignAi.PlayTurn(campaign).OfType<BuildingFinished>().Where(finished => finished.Player == 0))
            {
                built++;
                halls.AddRange(((string[])[GuildContent.Hall, GuildContent.Lodge]).Where(hall => hall == finished.Building));
                if (Content.Units.Values.Any(unit => unit.Building == finished.Building))
                {
                    roots.Add(Content.BranchOf(Content.Buildings[finished.Building]).Id);
                }
            }
        }

        Assert.True(roots.Count >= 3, $"{roots.Count} of {built} buildings bring troops, until turn {campaign.State.Turn}");
        string own = roots[0];
        string[] others = [.. roots.SkipWhile(root => root == own)];
        Assert.Equal(wanted[^1], own);
        if (shared is null)
        {
            Assert.All(others, root => Assert.Equal("base:mages-tower", root));
            Assert.Equal(creatureOdds > 0 && own != "base:mages-tower", others.Length > 0);

            // It only pays for the hall that its branch needs.
            Assert.Equal(own == "base:mages-tower" ? null : Content.FirstOf(Content.Buildings[own].District)!.Id, halls.Distinct().SingleOrDefault());
            return;
        }

        Assert.Contains(shared, others);
        Assert.All(others, root => Assert.True(wanted.Contains(root) || (creatureOdds > 0 && root == "base:mages-tower"), $"{root} is neither of {string.Join(" and ", wanted)}"));

        // Here it needs the hall of the other guild as well, but never one of a guild that has nothing to do with it.
        Assert.Equal(Content.NeededFor(Content.Buildings[shared], []).Select(step => step.Id).Where(id => id is GuildContent.Hall or GuildContent.Lodge).Order(), halls.Distinct().Order());
    }

    [Fact]
    public void The_computer_trains_only_troops_that_it_can_recruit()
    {
        Campaign campaign = WithTowns(content: Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { BuildingOdds = FixedMath.Whole } } });
        campaign.State.Sites.ForEach(site => site.Buildings.RemoveAll(building => building is not (GuildContent.Hall or "base:barracks")));

        // A small army keeps gold for its next squad, so there has to be enough for that and for a building.
        campaign.GiveGold(0, 3000);
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, building => building.Training > 0);
        Assert.Equal(["base:drill-ground"], events.OfType<BuildingBegan>().Select(built => built.Building));
    }

    [Fact]
    public void A_save_keeps_the_buildings()
    {
        MapFile map = Map("base:capital");
        Campaign campaign = WithTowns();
        CampaignTests.Raise(campaign, campaign.State.Sites[0], House);
        string file = Path.Combine(Path.GetTempPath(), $"covenant-{Guid.NewGuid():N}.json");
        try
        {
            SaveFile.Write(file, map, campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            Assert.True(loaded.Execute(new ConstructBuilding("first", Vaults)).IsDone);

            foreach (string spoiled in (string[])[House, "test:nothing"])
            {
                campaign.State.Sites[0].Buildings.Add(spoiled);
                SaveFile.Write(file, map, campaign.State);
                Assert.Contains("the same building twice, or one that", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
                campaign.State.Sites[0].Buildings.RemoveAt(campaign.State.Sites[0].Buildings.Count - 1);
            }
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static void Refuse(Campaign campaign, string reason, string building, string site = "first")
    {
        ulong before = campaign.State.Hash();
        Assert.Equal(reason, campaign.Execute(new ConstructBuilding(site, building)).Refusal);
        Assert.Equal(before, campaign.State.Hash());
    }

    /// <summary>The first player has 1000 gold, two towns and a village. Both towns begin with what a capital has.</summary>
    /// <param name="first">The kind of the first town.</param>
    /// <param name="people">Who the first player is, or Order.</param>
    private static Campaign WithTowns(string first = "base:capital", FactionDef? people = null, GameContent? content = null, ulong seed = 1)
    {
        MapFile map = Map(first);
        map = map with { Starts = [map.Starts[0] with { Faction = people ?? map.Starts[0].Faction }, map.Starts[1]] };
        Campaign campaign = map.StartCampaign(content ?? Content, seed, humanStart: 0);
        campaign.State.Sites.ForEach(site => site.Owner = 0);
        campaign.GiveGold(0, 1000);
        return campaign;
    }

    private static MapFile Map(string first) =>
        CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 24) with
        {
            Sites =
            [
                new MapSite("first", first, "First town", 4, 12, 0, []),
                new MapSite("second", "base:capital", "Second town", 16, 12, 0, []),
                new MapSite("village", "base:village", "Village", 24, 12, 0, []),
            ],
        };
}
