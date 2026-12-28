using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What players know of the world, and what they do not.</summary>
public class SightTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly int Sight = Content.Rules.Sight.Army / Torus.StraightStep;

    [Fact]
    public void Players_begin_with_their_homeland_and_know_nothing_else()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        PlayerView view = campaign.ViewOf(0);
        Torus grid = campaign.Map.Grid;
        GridPoint home = campaign.State.Armies[0].Position;
        Assert.All(
            Enumerable.Range(0, grid.Count).Select(grid.PointAt),
            tile => Assert.Equal(grid.Distance(home, tile) <= Content.Rules.Sight.Homeland, view.IsExplored(tile)));
        Assert.Same(campaign.State.Armies[0], Assert.Single(view.State.Armies));
    }

    /// <summary>Nobody should have to search for the place that their game begins with.</summary>
    [Fact]
    public void Everyone_knows_a_temple_from_the_start_in_every_random_world()
    {
        MapSettings settings = new(64, Content.ReadyMadeFactions());
        for (ulong seed = 0; seed < 20; seed++)
        {
            Campaign campaign = MapGenerator.Generate(Content, settings, seed).StartCampaign(Content, seed, humanStart: 0);
            Assert.All(
                Enumerable.Range(0, campaign.State.Players.Count).Select(campaign.ViewOf),
                view => Assert.Contains(view.State.Sites, site => view.PlaceOf(site).Kind == PlaceKind.Temple));
        }
    }

    [Fact]
    public void Armies_are_only_seen_from_close_by()
    {
        (Campaign campaign, Army other) = Facing(Sight, Crowd);
        Assert.Contains(other, campaign.ViewOf(0).State.Armies);
        (campaign, other) = Facing(Sight + 1, Crowd);
        Assert.DoesNotContain(other, campaign.ViewOf(0).State.Armies);
    }

    /// <summary>They are farther away than they can be seen from by a single tile. Then it is the number of squads that counts.</summary>
    [Theory]
    [InlineData(1, "base:goblin")]
    [InlineData(2, "base:goblin", "base:goblin")]
    [InlineData(3, "base:goblin", "base:goblin", "base:goblin")]
    [InlineData(1, "base:ranger", "base:goblin", "base:ranger")]
    public void Small_armies_are_seen_from_less_far_away(int noticed, params string[] units)
    {
        int tiles = (Content.Rules.Sight.Smallest + (noticed * Content.Rules.Sight.PerSquad)) / Torus.StraightStep;
        Assert.True(tiles < Sight);
        (Campaign campaign, Army other) = Facing(tiles, units);
        Assert.Contains(other, campaign.ViewOf(0).State.Armies);
        (campaign, other) = Facing(tiles + 1, units);
        Assert.DoesNotContain(other, campaign.ViewOf(0).State.Armies);

        // The land there is in sight all the same.
        Assert.True(campaign.ViewOf(0).IsInSight(other.Position));

        // The map asks this before it shows an army walk, so that nobody sees where one came from in the dark.
        GridPoint before = other.Position;
        Assert.False(campaign.ViewOf(0).Sees(0, other, before));
        other.Position = campaign.Map.Grid.Offset(before, new GridPoint(-1, 0));
        PlayerView view = campaign.ViewOf(0);
        Assert.True(view.Sees(0, other, other.Position) && !view.Sees(0, other, before) && view.Sees(1, other, before));
    }

    /// <summary>A champion who leads quietly halves the distance. A second one changes nothing, and nobody comes closer than to those who hide best.</summary>
    [Fact]
    public void An_army_with_a_rogue_is_seen_from_half_as_far()
    {
        string[] four = [.. Enumerable.Repeat("base:goblin", 4)];
        CampaignView campaign = Facing(3, four).Campaign;
        int VisibilityOf(params string[] units) => campaign.VisibilityOf(Facing(3, units).Other.Squads);
        Assert.Equal(12 * Torus.StraightStep, VisibilityOf(four));
        Assert.Equal(6 * Torus.StraightStep, VisibilityOf([.. four, "base:rogue"]));
        Assert.Equal(6 * Torus.StraightStep, VisibilityOf(["base:rogue", .. four, "base:rogue"]));
        Assert.Equal(3 * Torus.StraightStep, VisibilityOf("base:goblin", "base:rogue"));
        Assert.Equal(CampaignView.SmallestVisibility, VisibilityOf("base:rogue"));

        // A pack can let them lead even more quietly, but only up to that.
        AbilityDef quieter = campaign.Content.Abilities["base:quiet-march"] with { Quiet = 1000 };
        GameContent other = campaign.Content with { Abilities = campaign.Content.Abilities.ToFrozenDictionary(pair => pair.Key, pair => pair.Value.Quiet > 0 ? quieter : pair.Value) };
        (Campaign near, Army led) = Facing(3, "base:goblin", "base:rogue");
        Assert.Equal(CampaignView.SmallestVisibility, new Campaign(other, near.Map, near.State).VisibilityOf(led.Squads));

        // Nobody has to know why. They just do not see it.
        (Campaign close, Army army) = Facing(6, [.. four, "base:rogue"]);
        Assert.Contains(army, close.ViewOf(0).State.Armies);
        (close, army) = Facing(7, [.. four, "base:rogue"]);
        Assert.DoesNotContain(army, close.ViewOf(0).State.Armies);
        Assert.Contains(army, close.ViewOf(1).State.Armies);
    }

    /// <summary>Whoever is hard to see hides together with all others who are, so elite ones are no better at it.</summary>
    [Theory]
    [InlineData("base:ranger", "base:ranger")]
    [InlineData("base:elite-hunter", "base:elite-hunter")]
    [InlineData("base:elite-hunter", "base:ranger")]
    public void Rangers_among_themselves_are_only_seen_from_two_tiles_away(params string[] hidden)
    {
        (Campaign campaign, Army rangers) = Facing(3, hidden);
        Assert.DoesNotContain(rangers, campaign.ViewOf(0).State.Armies);
        (campaign, rangers) = Facing(2, hidden);
        Assert.Contains(rangers, campaign.ViewOf(0).State.Armies);
        rangers.Position = new GridPoint(6, 6);
        Assert.Contains(rangers, campaign.ViewOf(0).State.Armies);
    }

    [Fact]
    public void An_army_stops_when_it_sees_another_one_for_the_first_time()
    {
        (Campaign campaign, Army other) = Facing(Sight + 8, Crowd);
        Army army = campaign.State.Armies[0];
        army.Squads[0].Movement = 10_000;
        GridPoint goal = new(4 + Sight, 4);
        CommandResult result = campaign.Execute(new MoveArmy(army.Id, goal));
        Assert.Contains(new ArmyHalted(army.Id, other.Position), result.Events);
        Assert.Equal(Sight * Torus.StraightStep, campaign.Map.Grid.Distance(army.Position, other.Position));

        // Now its player knows, so the same order again means it.
        Assert.DoesNotContain(campaign.Execute(new MoveArmy(army.Id, goal)).Events, happened => happened is ArmyHalted);
        Assert.Equal(goal, army.Position);
    }

    [Fact]
    public void An_army_stops_when_its_goal_is_better_guarded_than_its_player_knew()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(new MapSite("den", "base:wolf-den", "Den", 8 + Sight, 4, 100, [new SquadSpec("base:wolf")])));
        (Army army, Site den) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        army.Squads[0].Movement = 10_000;
        den.Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:ogre", level: 1));
        Assert.Single(campaign.ViewOf(0).DefendersAt(den.Position));
        Assert.Contains(new ArmyHalted(army.Id, den.Position), campaign.Execute(new MoveArmy(army.Id, den.Position)).Events);
        Assert.Equal((2, null), (campaign.ViewOf(0).DefendersAt(den.Position).Count, campaign.State.Pending));
        Assert.Equal(Sight * Torus.StraightStep, campaign.Map.Grid.Distance(army.Position, den.Position));

        campaign.Execute(new MoveArmy(army.Id, den.Position));
        Assert.Equal(new PendingBattle(army.Id, den.Position), campaign.State.Pending);
    }

    [Fact]
    public void An_army_finds_its_way_around_what_it_discovers()
    {
        // A wall of water beyond the known land. The only gap is ten tiles to the south.
        Campaign campaign = WithWater(tile => tile.X == 8 + Sight && tile.Y != 14);
        Army army = campaign.State.Armies[0];
        GridPoint goal = new(10 + Sight, 4);
        TravelPlan guess = campaign.ViewOf(0).PlanTravel(army, goal)!;
        Assert.Equal(6 + Sight, guess.Path.Steps.Count);

        ArmyMoved[] steps = [.. campaign.Execute(new MoveArmy(army.Id, goal)).Events.OfType<ArmyMoved>()];
        Assert.Equal(goal, army.Position);
        Assert.True(steps.Length > guess.Path.Steps.Count);
        Assert.All(steps, step => Assert.True(campaign.Map.TerrainAt(step.To).IsPassable));
    }

    [Fact]
    public void An_order_into_the_unknown_ends_where_the_land_does()
    {
        Campaign campaign = WithWater(tile => tile.X >= 8 + Sight && tile.X < 40);
        Army army = campaign.State.Armies[0];
        GridPoint goal = new(16 + Sight, 4);
        Assert.False(campaign.ViewOf(0).IsExplored(goal));
        Assert.True(campaign.Execute(new MoveArmy(army.Id, goal)).IsDone);
        Assert.True(campaign.ViewOf(0).IsExplored(goal) && army.Position.X > 4);
        Assert.Equal("refusal.no-path", campaign.Execute(new MoveArmy(army.Id, goal)).Refusal);
    }

    [Fact]
    public void Players_remember_places_as_they_last_saw_them()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(new MapSite("den", "base:wolf-den", "Den", 6 + Sight, 4, 100, [new SquadSpec("base:wolf")])));
        (Army army, Site den) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        campaign.State.Turn = 5;
        (den.Owner, den.EmptyUntil) = (1, 9);
        den.Guards.Clear();
        PlayerView view = campaign.ViewOf(0);
        Site remembered = view.SiteAt(den.Position)!;
        Assert.Equal((Player.Nobody, 1, 1), (remembered.Owner, remembered.Guards.Count, view.SeenOn(remembered)));

        campaign.Execute(new MoveArmy(army.Id, new GridPoint(6, 4)));
        view = campaign.ViewOf(0);
        remembered = view.SiteAt(den.Position)!;
        Assert.Equal((1, 0, 5), (remembered.Owner, remembered.Guards.Count, view.SeenOn(remembered)));

        // That it is empty can be seen. How long it will stay so cannot.
        Assert.NotNull(remembered.EmptyUntil);
        Assert.NotEqual(den.EmptyUntil, remembered.EmptyUntil);
    }

    /// <summary>Only until their next turn, and only where nobody can see that it is gone.</summary>
    [Fact]
    public void Players_remember_where_an_army_went_out_of_sight()
    {
        (Campaign campaign, Army other) = Facing(Sight, Crowd);
        (Army army, GridPoint last) = (campaign.State.Armies[0], other.Position);
        Assert.Empty(campaign.ViewOf(0).OutOfSight);

        campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 8)));
        Army seen = Assert.Single(campaign.ViewOf(0).OutOfSight);
        Assert.Equal((other.Id, last), (seen.Id, seen.Position));
        Assert.NotSame(other, seen);
        Assert.Empty(campaign.OutOfSight);

        other.Position = new GridPoint(28, 28);
        Assert.Equal(last, Assert.Single(campaign.ViewOf(0).OutOfSight).Position);
        CampaignTests.PlayRound(campaign);
        Assert.Empty(campaign.ViewOf(0).OutOfSight);
    }

    /// <summary>
    /// Whoever stands at a place of their own is most likely still there later. The player only finds out that it is gone when they see the place
    /// again, and it is no news of this turn any more. Nobody remembers an army for longer that stood at a place of somebody else.
    /// </summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(Player.Nobody, false)]
    public void Players_remember_who_stood_at_a_place_of_their_own(int owner, bool isRemembered)
    {
        GridPoint place = new(4 + Sight, 4);
        MapFile map = CampaignTests.Duel([new SquadSpec("base:light-cavalry")], [.. Crowd.Select(unit => new SquadSpec(unit))], Sight);
        Campaign campaign = CampaignTests.Start(map with { Sites = [new MapSite("temple", "base:temple", "Temple", place.X, place.Y, 0, [])] });
        (Army army, Army other) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        campaign.State.Sites[0].Owner = owner;
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(6, 4)));
        Assert.Equal(other, campaign.ArmyAt(place));
        Assert.Null(campaign.ViewOf(0).LastSeenAt(place));
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 12)));
        CampaignTests.PlayRound(campaign);
        other.Position = new GridPoint(28, 28);

        PlayerView view = campaign.ViewOf(0);
        Assert.Empty(view.OutOfSight);
        Assert.Equal(isRemembered ? other.Id : null, view.LastSeenAt(place)?.Id);
        Assert.Null(campaign.LastSeenAt(place));
        Assert.Equal(isRemembered ? Crowd.Length : 0, campaign.State.Players[0].Knowledge.Armies.Sum(seen => seen.Squads.Count));

        campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 4)));
        Assert.Null(campaign.ViewOf(0).LastSeenAt(place));
        Assert.Empty(campaign.State.Players[0].Knowledge.Armies);
    }

    [Fact]
    public void Players_forget_an_army_where_they_see_that_it_is_gone()
    {
        (Campaign campaign, Army other) = Facing(Sight, Crowd);
        Army army = campaign.State.Armies[0];
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 8)));
        other.Position = new GridPoint(28, 28);
        Assert.Single(campaign.ViewOf(0).OutOfSight);
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 4)));
        Assert.Empty(campaign.ViewOf(0).OutOfSight);
    }

    /// <summary>The land where the army stood stays in sight, but from here nobody can tell whether so few are still there.</summary>
    [Fact]
    public void Players_do_not_forget_a_small_army_that_they_can_no_longer_make_out()
    {
        (Campaign campaign, Army other) = Facing(6, "base:goblin");
        (Army army, GridPoint last) = (campaign.State.Armies[0], other.Position);
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(2, 4)));
        PlayerView view = campaign.ViewOf(0);
        Assert.True(view.IsInSight(last));
        Assert.Equal(last, Assert.Single(view.OutOfSight).Position);
    }

    [Fact]
    public void Word_of_a_loss_reaches_the_last_owner_wherever_they_are()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(new MapSite("village", "base:village", "Village", 28, 20, 0, [])));
        (Army thief, Site village) = (campaign.State.Armies[1], campaign.State.Sites[0]);
        village.Owner = 0;
        thief.Position = new GridPoint(28, 22);
        campaign.Execute(new EndTurn());
        Assert.Contains(thief, campaign.ViewOf(0).State.Armies);

        Assert.Contains(new SiteTaken(village.Id, 0, 1), campaign.Execute(new MoveArmy(thief.Id, village.Position)).Events);
        PlayerView view = campaign.ViewOf(0);
        Assert.False(view.IsInSight(village.Position));
        Assert.Equal(1, view.SiteAt(village.Position)!.Owner);
        Assert.DoesNotContain(thief, view.State.Armies);
    }

    /// <summary>The computer decides by this view alone, so this is also why it cannot cheat.</summary>
    [Fact]
    public void A_view_gives_nothing_away_that_its_player_cannot_see()
    {
        Campaign campaign = MapGenerator.Generate(Content, new MapSettings(128, Content.ReadyMadeFactions()), seed: 1).StartCampaign(Content, 1, humanStart: null);
        while (campaign.State.Turn < 12 || campaign.State.ActivePlayer != 0 || !campaign.State.Armies.Except(campaign.ViewOf(0).State.Armies).Any())
        {
            Assert.InRange(campaign.State.Turn, 1, 20);
            CampaignAi.Step(campaign);
        }

        PlayerView view = campaign.ViewOf(0);
        ulong known = view.State.Hash();
        CampaignCommand decision = CampaignAi.Decide(view);
        CampaignState state = campaign.State;
        Assert.NotEqual(state.Seed, view.State.Seed);

        state.NextId += 100;
        state.BattleCount += 7;
        campaign.GiveGold(1, campaign.GoldOf(1) + 1000);
        Army[] hidden = [.. state.Armies.Except(view.State.Armies)];
        Assert.NotEmpty(hidden);
        Assert.All(hidden, army => army.Squads[0].Level++);
        foreach (Site site in state.Sites.Where(site => site.Owner != 0))
        {
            site.Loot += 100;
            site.Recruited++;
            site.UnderWay.Add(new Construction(null, 1, 99, 0));
            if (!view.IsInSight(site.Position))
            {
                (site.Owner, site.EmptyUntil) = (1, 99);
                site.Guards.Clear();
            }
        }

        Assert.Equal(known, campaign.ViewOf(0).State.Hash());
        Assert.Equal(decision, CampaignAi.Decide(campaign.ViewOf(0)));
        Torus grid = campaign.Map.Grid;
        Assert.Single(Enumerable.Range(0, grid.Count).Select(grid.PointAt).Where(tile => !view.IsExplored(tile)).Select(view.Map.TerrainAt).Distinct());
    }

    /// <summary>First nobody has ever seen the land out there. Then the computer knows it all, but the rival came there later.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_computer_looks_for_a_rival_until_it_finds_them(bool hasSeenEverything)
    {
        Campaign campaign = WithWater(_ => false);
        byte[] seen = campaign.State.Players[0].Knowledge.Seen;
        for (int tile = 0; hasSeenEverything && tile < seen.Length; tile += sizeof(ushort))
        {
            seen[tile] = 1;
        }

        Assert.Single(campaign.ViewOf(0).State.Armies);
        while (campaign.State.Pending is null)
        {
            Assert.InRange(campaign.State.Turn, 1, 12);
            campaign.Execute(campaign.State.ActivePlayer == 0 ? CampaignAi.Decide(campaign.ViewOf(0)) : new EndTurn());
        }
    }

    /// <summary>The map of a player is only drawn once, and grows with what they explore. After a save is loaded it is drawn anew.</summary>
    [Fact]
    public void The_map_of_a_player_is_the_same_however_it_was_drawn()
    {
        Campaign campaign = MapFile.Load(Path.Combine(Folders.BaseContent, "maps", "first-steps.map.json"), Content).StartCampaign(Content, seed: 3, humanStart: null);
        for (int turn = 0; turn < 12; turn++)
        {
            CampaignAi.PlayTurn(campaign);
            Campaign loaded = new(Content, campaign.Map, campaign.State);
            for (int player = 0; player < campaign.State.Players.Count; player++)
            {
                (WorldMap grown, WorldMap drawn) = (campaign.ViewOf(player).Map, loaded.ViewOf(player).Map);
                Assert.All(Enumerable.Range(0, grown.Grid.Count).Select(grown.Grid.PointAt), tile => Assert.Same(drawn.TerrainAt(tile), grown.TerrainAt(tile)));
            }
        }
    }

    /// <summary>
    /// One report plays each side by a campaign of its own, because they decide by different numbers. What one of them explores,
    /// the other one has to draw as well.
    /// </summary>
    [Fact]
    public void Two_campaigns_with_one_state_draw_the_same_map()
    {
        Campaign first = WithWater(_ => false);
        Campaign second = new(first.Content, first.Map, first.State);
        Army army = first.State.Armies[0];
        int known = CountDrawn();
        for (int step = 1; step <= 4; step++)
        {
            Campaign mover = step % 2 == 0 ? first : second;
            GridPoint goal = mover.Map.Grid.Offset(army.Position, new GridPoint(0, 3));
            Assert.Null(mover.Execute(new MoveArmy(army.Id, goal)).Refusal);
            Assert.Equal(goal, army.Position);
            int now = CountDrawn();
            Assert.True(now > known);
            known = now;
        }

        int CountDrawn()
        {
            Torus grid = first.Map.Grid;
            foreach (PlayerView view in (PlayerView[])[first.ViewOf(0), second.ViewOf(0)])
            {
                Assert.All(Enumerable.Range(0, grid.Count).Select(grid.PointAt), tile => Assert.Equal(view.IsExplored(tile), view.Map.TerrainAt(tile) != PlayerView.Unexplored));
            }

            return Enumerable.Range(0, grid.Count).Count(first.State.Players[0].Knowledge.IsExplored);
        }
    }

    /// <summary>Whoever only looks at the closest unknown tile, or counts what cannot be seen from there, paces up and down.</summary>
    [Fact]
    public void A_scouting_army_never_walks_in_circles_on_the_same_day()
    {
        Campaign campaign = MapGenerator.Generate(Content, new MapSettings(128, Content.ReadyMadeFactions()), seed: 2).StartCampaign(Content, 2, humanStart: null);
        campaign.State.Sites.Clear();
        campaign.State.Armies.RemoveAll(army => army.Owner != 0);
        Army army = campaign.State.Armies.Single();
        HashSet<GridPoint> today = [];
        int known = 0;
        while (campaign.State.Turn <= 15)
        {
            CampaignCommand command = campaign.State.ActivePlayer == 0 ? CampaignAi.Decide(campaign.ViewOf(0)) : new EndTurn();
            campaign.Execute(command);
            Assert.True(command is EndTurn || today.Add(army.Position));
            if (command is EndTurn)
            {
                today = [army.Position];
            }
        }

        known = Enumerable.Range(0, campaign.Map.Grid.Count).Count(tile => campaign.State.Players[0].Knowledge.IsExplored(tile));
        Assert.InRange(known, campaign.Map.Grid.Count / 3, campaign.Map.Grid.Count);
    }

    /// <summary>The player is only led to what they do not know yet. Nothing tells them that somebody waits there.</summary>
    [Fact]
    public void Players_can_ask_where_there_is_new_land_to_see()
    {
        Campaign campaign = MapFile.Load(Path.Combine(Folders.BaseContent, "maps", "first-steps.map.json"), Content).StartCampaign(Content, 1, humanStart: 0);
        Army army = campaign.State.Armies.Single(army => army.Owner == 0);
        campaign.State.Armies.RemoveAll(other => other != army);
        for (int march = 0; march < 400 && campaign.ViewOf(0).WhereToLook(army.Position) is { } lookout; march++)
        {
            PlayerView view = campaign.ViewOf(0);
            Assert.Contains(view.Map.Grid.TilesWithin(lookout, Content.Rules.Sight.Army), tile => !view.IsExplored(tile));

            // Nobody can hold the army up on this tour.
            army.Position = lookout;
            Assert.True(campaign.Execute(new EndTurn()).IsDone && campaign.Execute(new EndTurn()).IsDone);
        }

        // All that is left is what nobody can see from anywhere. The rival is among what the player has found.
        PlayerView all = campaign.ViewOf(0);
        Assert.Null(all.WhereToLook(army.Position));
        Assert.Contains(all.State.Sites, site => site.Owner == 1);
    }

    /// <summary>A click on a line of the list leads there, also around a place of a rival. In these two worlds a guarded place would be the best lookout.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Nobody_is_led_into_a_battle_to_see_new_land(ulong seed)
    {
        MapFile map = MapGenerator.Generate(Content, new MapSettings(96, Factions.ForGame(Content, 3, seed)), seed);
        Campaign campaign = map.StartCampaign(Content, seed, humanStart: 0);
        Army army = campaign.State.Armies.First(army => army.Owner == 0);
        campaign.State.Armies.RemoveAll(other => other != army);
        for (int march = 0; march < 10; march++)
        {
            PlayerView view = campaign.ViewOf(0);
            GridPoint[] lookouts = [.. view.State.Sites.Select(site => site.Position).Prepend(army.Position).Select(view.WhereToLook).OfType<GridPoint>()];
            Assert.Equal(view.State.Sites.Count + 1, lookouts.Length);
            Assert.DoesNotContain(lookouts, tile => view.OwnerAt(tile) != 0 && view.DefendersAt(tile).Count > 0);
            army.Position = lookouts[0];
            campaign.State.Turn++;
            campaign.Begin();
        }
    }

    /// <summary>So many that everyone sees them who sees the land where they stand.</summary>
    private static string[] Crowd => [.. Enumerable.Repeat("base:light-cavalry", 8)];

    /// <summary>The first player faces an army of the second one, this many tiles away.</summary>
    private static (Campaign Campaign, Army Other) Facing(int distance, params string[] units)
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Duel([new SquadSpec("base:light-cavalry")], [.. units.Select(unit => new SquadSpec(unit))], distance));
        return (campaign, campaign.State.Armies[1]);
    }

    /// <summary>A world in which the first player knows no more than what they see from where they start. Their army is in no hurry.</summary>
    private static Campaign WithWater(Func<GridPoint, bool> isWater)
    {
        MapFile map = CampaignTests.Map();
        map = map with
        {
            Legend = new Dictionary<string, string>(map.Legend) { ["~"] = "base:sea" },
            Rows = [.. map.Rows.Select((row, y) => new string([.. row.Select((tile, x) => isWater(new GridPoint(x, y)) ? '~' : tile)]))],
        };
        GameContent content = Content with { Rules = Content.Rules with { Sight = Content.Rules.Sight with { Homeland = 0 } } };
        Campaign campaign = map.StartCampaign(content, 1, humanStart: 0);
        campaign.State.Armies[0].Squads[0].Movement = 10_000;
        return campaign;
    }
}
