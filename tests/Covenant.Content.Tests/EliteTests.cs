using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What two guilds build together, and the few and dear squads that come from there. The rules are in docs/design/settlements.md.</summary>
public sealed class EliteTests
{
    private static readonly GameContent Content = GuildContent.OpenSet;

    private static readonly BuildingDef[] Shared = [.. Content.Buildings.Values.Where(building => Content.IsShared(building.District)).OrderBy(building => building.Id, StringComparer.Ordinal)];

    private static readonly UnitDef[] Elites = [.. Content.Units.Values.Where(unit => unit.Elite && unit.Id == unit.Type).OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];

    /// <summary>
    /// The main building brings nobody, not even a hero. Every other step brings one squad and does nothing else, unless it is a service
    /// for the whole town, like a place to scry or an academy.
    /// </summary>
    [Fact]
    public void Each_step_brings_one_squad_and_nothing_else()
    {
        Assert.Equal(Shared.Where(building => !Content.IsMain(building) && !Content.IsService(building)).Select(building => building.Id), Elites.Select(unit => unit.Building!).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(Content.Units.Values, unit => unit.Building is { } from && Content.IsMain(Content.Buildings[from]) && Content.IsShared(Content.Buildings[from].District));
        Assert.DoesNotContain(Content.Units.Values, unit => unit.District is { } guild && Content.IsShared(guild));
        Assert.All(Shared, building => Assert.Equal((0, 0, 0, 0, false), (building.Training, building.Room, building.Mana, building.Healing, building.Pays || building.WorksForSquads)));
    }

    /// <summary>The first step needs both guilds one step larger, the second and the third need them as large as they can be, and an industry is never needed.</summary>
    [Fact]
    public void Both_guilds_have_to_be_there_and_no_industry()
    {
        foreach (BuildingDef building in Shared)
        {
            BuildingDef[] others = [.. Content.NeededFor(building, []).Where(step => step.District != building.District)];
            string[] guilds = [.. others.Select(step => step.District).Distinct()];
            int larger = building.Rebuilds ? 3 : 2;
            Assert.Equal(2, guilds.Length);
            Assert.DoesNotContain(Content.NeededFor(building, []), step => step.Pays);
            Assert.All(guilds, guild => Assert.Equal(larger, others.Count(step => step.District == guild && Content.WayTo(step)[0] == Content.FirstOf(guild))));
        }
    }

    /// <summary>The author of the game has decided that they are few and strong, and that the riders do less harm and take more the heavier they are.</summary>
    [Fact]
    public void They_are_few_and_strong()
    {
        UnitDef[] ordinary = [.. Content.Units.Values.Where(unit => unit is { Conventional: true, Elite: false, Race: "base:human" })];
        Assert.All(Elites, elite => Assert.InRange(elite.Figures, 2, 3));
        Assert.All(Elites, elite => Assert.All(ordinary.Where(unit => unit.Role == elite.Role), unit => Assert.True(elite.Price >= unit.Price && elite.Price * unit.Figures > unit.Price * elite.Figures, $"{elite.Id} and {unit.Id}")));

        UnitDef[] riders = [.. Elites.Where(unit => unit.Role == UnitRole.Cavalry).OrderBy(unit => Content.Buildings[unit.Building!].Tier)];
        Assert.All(riders.Zip(riders.Skip(1)), pair =>
        {
            Assert.True((long)pair.First.Melee.Attack * pair.Second.Melee.IntervalMs > (long)pair.Second.Melee.Attack * pair.First.Melee.IntervalMs, $"{pair.Second.Id} strikes harder than {pair.First.Id}");
            Assert.True(Combat.EffectiveHealth(pair.First.Health, pair.First.Armour) < Combat.EffectiveHealth(pair.Second.Health, pair.Second.Armour), $"{pair.Second.Id} is softer than {pair.First.Id}");
            Assert.True(pair.First.Armour < pair.Second.Armour, pair.Second.Id);
        });
    }

    /// <summary>
    /// Captains send nobody after shooters who are too fast for them. With only a little less speed ordinary archers would stand in front of
    /// an elite squad and shoot it down, and nobody would do anything about them.
    /// </summary>
    [Fact]
    public void None_on_foot_is_so_slow_that_captains_give_up_on_an_archer()
    {
        foreach (RaceDef race in Content.Races.Values)
        {
            UnitDef archer = Content.Units[race.VersionOf("base:archer")];
            Assert.All(Elites.Where(elite => elite.Role == UnitRole.Infantry).Select(elite => Content.Units[race.VersionOf(elite.Id)]),
                elite => Assert.True((long)archer.Speed * FixedMath.Whole <= (long)elite.Speed * BattleTargets.MuchFaster, $"{archer.Id} with {archer.Speed} gets away from {elite.Id} with {elite.Speed}"));
        }
    }

    /// <summary>
    /// The same rule the other way round: elite shooters who are too fast for all infantry would stand in front of it for a whole battle. Of the
    /// ordinary troops only rangers can do that.
    /// </summary>
    [Fact]
    public void No_shooter_among_them_gets_away_from_infantry()
    {
        foreach (RaceDef race in Content.Races.Values)
        {
            UnitDef slowest = Elites.Where(elite => elite.Role == UnitRole.Infantry).Select(elite => elite.Id).Append("base:heavy-infantry").Select(type => Content.Units[race.VersionOf(type)]).MinBy(unit => unit.Speed)!;
            UnitDef[] shooters = [.. Elites.Where(elite => elite.Ranged is not null).Select(elite => Content.Units[race.VersionOf(elite.Id)])];
            Assert.NotEmpty(shooters);
            Assert.All(shooters, shooter => Assert.True((long)shooter.Speed * FixedMath.Whole <= (long)slowest.Speed * BattleTargets.MuchFaster, $"{shooter.Id} with {shooter.Speed} gets away from {slowest.Id} with {slowest.Speed}"));
        }
    }

    /// <summary>
    /// Whoever chooses a branch of a single guild throws no die for a second one. Only the way to what two guilds have together leads
    /// through others, and then one of theirs is chosen as well.
    /// </summary>
    [Fact]
    public void Computers_throw_no_die_for_a_second_branch_that_they_do_not_need()
    {
        IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, 2, 1);
        Campaign campaign = MapGenerator.Generate(Content, new MapSettings(MapSettings.SizeFor(2), factions), 1).StartCampaign(Content, 1, humanStart: null);
        int[] seen = new int[4];
        for (ulong seed = 0; seed < 300; seed++)
        {
            Rng dice = new(seed);
            Rng counted = new(seed);
            IReadOnlyList<string>? branches = CampaignAi.FocusOf(campaign.ViewOf(0), 0, dice);
            int thrown = 0;
            while (counted.Save() != dice.Save())
            {
                counted.NextUInt();
                Assert.True(++thrown <= 3, $"seed {seed}: more than three dice");
            }

            bool isShared = branches is not null && Content.IsShared(Content.Buildings[branches[0]].District);
            Assert.Equal(branches is null ? 0 : isShared ? 2 : 1, branches?.Count ?? 0);
            Assert.Equal(branches is null ? 1 : isShared ? 3 : 2, thrown);
            seen[thrown]++;
        }

        // Whether anybody goes without a branch is a number in the rules, but both kinds of branches have to be among so many.
        Assert.True(seen[2] > 0 && seen[3] > 0, string.Join(", ", seen));
    }

    /// <summary>They cost a follower and take gear as everybody else does, but no hero has to lead them there and none has to be promoted.</summary>
    [Fact]
    public void They_join_without_any_hero()
    {
        MapFile map = CampaignTests.Map(new MapSite("home", "base:capital", "Home", 4, 4, 0, []));
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
        Site home = campaign.State.Sites[0];
        campaign.State.Armies.RemoveAll(army => army.Owner == 0);
        campaign.State.Players[0].Lord = null;
        home.Buildings.AddRange(Shared.SelectMany(building => Content.NeededFor(building, [])).Select(step => step.Id).Distinct().Except(home.Buildings).ToArray());
        foreach (UnitDef elite in Elites)
        {
            home.Followers = 1;
            campaign.GiveGold(0, 5000);
            string version = Content.VersionFor(campaign.State.Players[0].Faction, elite.Id);
            Assert.True(campaign.Execute(new RecruitSquad(home.Id, version)).IsDone, version);
            Assert.Equal(0, home.Followers);
            CampaignTests.PlayRound(campaign);
        }

        Assert.All(campaign.State.Armies.Where(army => army.Owner == 0).SelectMany(army => army.Squads), squad => Assert.Contains(Content.Units[squad.Unit].Type, Elites.Select(unit => unit.Id)));
    }

    /// <summary>A new guard costs no gold, so nobody who is as dear as this becomes one by staying at home.</summary>
    [Fact]
    public void Nobody_of_them_guards_a_town_by_themselves()
    {
        MapFile map = CampaignTests.Map(new MapSite("home", "base:capital", "Home", 4, 4, 0, []), new MapSite("village", "base:village", "Village", 8, 8, 0, []));
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
        Site home = campaign.State.Sites[0];
        home.Buildings.AddRange(Content.Buildings.Keys.Except(home.Buildings).ToArray());
        IReadOnlyList<UnitDef> guards = campaign.GuardsOffered(home, campaign.State.Sites[1]);
        Assert.NotEmpty(guards);
        Assert.DoesNotContain(guards, unit => unit.Elite);
    }

    /// <summary>The list of recruits goes on as before, and whoever is dear and comes late stands behind the ordinary troops.</summary>
    [Fact]
    public void They_stand_behind_the_ordinary_troops()
    {
        FactionDef people = Content.ReadyMadeFactions()[0];
        UnitDef[] all = [.. Content.RecruitsOf(people)];
        Assert.Equal(GuildContent.WithoutShared.RecruitsOf(people).Select(unit => unit.Id), all.Where(unit => !unit.Elite).Select(unit => unit.Id));
        UnitDef[] troops = [.. all.Where(unit => unit.District is null)];
        Assert.Equal(troops.OrderBy(unit => unit.Elite).Select(unit => unit.Id), troops.Select(unit => unit.Id));
    }

    /// <summary>
    /// The district of two guilds is a branch like the others. The way there is long, so a computer that goes for it has a branch of one
    /// of the two guilds as well, and is not without troops of its own until then. In the end it leads the squads for which it has built all of that.
    /// </summary>
    [Fact]
    public void Computers_go_for_them_and_have_troops_of_their_own_before()
    {
        OpponentRules opponent = Content.Rules.Opponent with { FavouredLots = 1, CreatureOdds = 0, WorkshopsAfter = int.MaxValue };
        GameContent content = Content with { Rules = Content.Rules with { Opponent = opponent } };
        int goals = 0;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            Campaign campaign = CampaignTests.Map(new MapSite("home", "base:capital", "Home", 4, 4, 0, [])).StartCampaign(content, seed, humanStart: null);
            campaign.State.Armies.Where(army => army.Owner == 1).SelectMany(army => army.Squads).ToList().ForEach(squad => squad.Level = 60);
            List<string> roots = [];
            List<string> joined = [];
            for (int step = 0; step < 160 && campaign.State is { Winner: null, Turn: <= 45 }; step++)
            {
                if (campaign.State.ActivePlayer != 0)
                {
                    campaign.Execute(new EndTurn());
                    continue;
                }

                // Most of its army falls every turn, or there would be no room left for anybody who comes this late.
                campaign.State.Armies.Where(army => army.Owner == 0).ToList().ForEach(army => army.Squads.RemoveRange(1, Math.Max(0, army.Squads.Count - 3)));
                campaign.State.Sites[0].Followers = Math.Max(10, campaign.State.Sites[0].Followers);
                campaign.GiveGold(0, 5000);
                IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign);
                roots.AddRange(events.OfType<BuildingBegan>().Select(began => began.Building).OfType<string>()
                    .Where(id => content.Units.Values.Any(unit => unit.Building == id)).Select(id => content.BranchOf(content.Buildings[id]).Id));
                joined.AddRange(events.OfType<SquadRecruited>().Select(recruited => content.Units[recruited.Unit]).Where(unit => unit.Elite).Select(unit => unit.Id));
            }

            string[] shared = [.. roots.Distinct().Where(root => content.IsShared(content.Buildings[root].District))];
            if (shared.Length == 0)
            {
                Assert.Empty(joined);
                continue;
            }

            goals++;
            Assert.True(roots.Distinct().Except(shared).Count() == 1, $"seed {seed}: {string.Join(", ", roots)}");
            Assert.NotEqual(shared[0], roots[0]);
            Assert.True(joined.Count > 0, $"seed {seed}: {string.Join(", ", campaign.State.Sites[0].Buildings)}");
        }

        Assert.InRange(goals, 1, 7);
    }
}
