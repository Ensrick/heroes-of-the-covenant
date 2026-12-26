using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// How the computer looks after its armies and places. It leads the first player here, who can march sixteen tiles. Nobody
/// defends their homes, so every place has exactly the guards that a test gives it.
/// </summary>
public class DefenceTests
{
    private static readonly GameContent Content = TestContent.WithoutHomes;
    private static readonly SquadSpec[] Weak = [new SquadSpec("base:captain")];
    private static readonly SquadSpec[] Strong = [new SquadSpec("base:warlord"), .. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry"), 5)];

    /// <summary>The lair is easy prey, but it lies within a march of the enemy. The temple does not.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_army_keeps_out_of_reach_of_a_much_stronger_enemy(bool isStrong)
    {
        GridPoint den = new(20, 8);
        Campaign campaign = Start(Weak, new GridPoint(8, 8), isStrong ? Strong : Weak, new GridPoint(26, 12), Temple(8, 8), Den(den));
        Assert.Equal(!isStrong, CampaignAi.PlayTurn(campaign).OfType<BattleResolved>().Any(battle => battle.Target == den));
        if (isStrong)
        {
            (Army army, Army enemy) = (campaign.State.Armies[0], campaign.State.Armies[1]);
            Assert.True(campaign.TravelCosts(enemy).CostOf(army.Position) > campaign.FullMovement(enemy.Squads));
        }
    }

    /// <summary>The temple is within a march of the enemy too. But it is closest to new troops, and it has guards when there was time to gather some.</summary>
    [Theory]
    [InlineData(16, 16)]
    [InlineData(8, 8)]
    public void An_army_in_danger_withdraws_to_a_place_of_its_own(int x, int y)
    {
        Campaign campaign = Start(Weak, new GridPoint(x, y), Strong, new GridPoint(18, 18), Temple(8, 8));
        CampaignAi.PlayTurn(campaign);
        Assert.Equal(new GridPoint(8, 8), campaign.State.Armies[0].Position);
    }

    /// <summary>
    /// Both enemies are worth less than the army, and neither has any mana left. But the mages have all of theirs back in their
    /// next turn, and that is when they attack.
    /// </summary>
    [Theory]
    [InlineData("base:mage", 1, true)]
    [InlineData("base:light-infantry", 2, false)]
    public void Casters_are_a_danger_even_when_they_have_no_mana_left(string unit, int squads, bool isDanger)
    {
        SquadSpec infantry = new("base:light-infantry");
        GridPoint den = new(20, 8);
        Campaign campaign = Start(
            [.. Weak, .. Enumerable.Repeat(infantry, 4), new SquadSpec("base:skirmisher")], new GridPoint(8, 8),
            [.. Weak, infantry, .. Enumerable.Repeat(new SquadSpec(unit), squads)], new GridPoint(26, 12), Temple(8, 8), Den(den));
        campaign.State.Armies.ForEach(army => army.Squads.ForEach(squad => squad.Mana = 0));
        Assert.True(campaign.StrengthOf(campaign.State.Armies[1].Squads) < campaign.StrengthOf(campaign.State.Armies[0].Squads));
        Assert.Equal(!isDanger, CampaignAi.PlayTurn(campaign).OfType<BattleResolved>().Any(battle => battle.Target == den));
    }

    /// <summary>The lair is closer, but it can wait.</summary>
    [Theory]
    [InlineData(18, 4, true)]
    [InlineData(4, 16, false)]
    public void An_enemy_close_to_a_village_comes_first(int x, int y, bool isClose)
    {
        (GridPoint enemy, GridPoint den) = (new(x, y), new(10, 6));
        SquadSpec[] raiders = [.. Weak, .. Enumerable.Repeat(new SquadSpec("base:light-infantry"), 3)];
        Campaign campaign = Start(Strong, new GridPoint(4, 4), raiders, enemy, new MapSite("village", "base:village", "Village", 28, 8, 0, []), Den(den));
        Assert.Contains(campaign.ViewOf(0).State.Armies, army => army.Position == enemy);
        Assert.Equal(isClose ? enemy : den, CampaignAi.PlayTurn(campaign).OfType<BattleResolved>().First().Target);
    }

    /// <summary>Two armies of the same strength. On an easy level the computer waits until it is clearly stronger.</summary>
    [Fact]
    public void A_rival_on_an_easy_level_only_attacks_who_is_clearly_weaker()
    {
        GridPoint enemy = new(14, 8);
        foreach (DifficultyDef level in Content.Rules.Difficulties)
        {
            Campaign campaign = Start(Weak, new GridPoint(8, 8), Weak, enemy, Temple(8, 8));
            campaign.State.Players[0].RivalOdds = level.RivalOdds;
            Assert.Equal(level.RivalOdds is null, CampaignAi.PlayTurn(campaign).OfType<BattleResolved>().Any(battle => battle.Target == enemy));
        }

        Assert.Contains(Content.Rules.Difficulties, level => level.RivalOdds > Content.Rules.Opponent.RivalOdds);
    }

    /// <summary>The lair is easy prey for a single squad, but the lord has enough squads already, and alone it would soon be lost.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Squads_that_the_leading_army_does_not_need_gather_at_home_first(int squads, bool isEnough)
    {
        (GridPoint home, GridPoint den) = (new(8, 8), new(24, 8));
        Campaign campaign = Start(Full(Content.Rules.Opponent.FullArmy), new GridPoint(4, 20), Weak, new GridPoint(28, 20), Capital(home), Den(den));
        campaign.State.Armies[0].Squads.ForEach(squad => squad.Movement = 0);
        Army others = Follow(campaign, new GridPoint(18, 8), squads);
        IReadOnlyList<CampaignEvent> happened = CampaignAi.PlayTurn(campaign);
        Assert.True(isEnough == happened.OfType<BattleResolved>().Any(battle => battle.Target == den), string.Join("\n", happened));
        if (!isEnough)
        {
            Assert.Equal(home, others.Position);
        }
    }

    /// <summary>It costs nothing to walk into a village without guards.</summary>
    [Fact]
    public void A_single_squad_still_takes_what_nobody_defends()
    {
        GridPoint village = new(24, 8);
        Campaign campaign = Start(Full(Content.Rules.Opponent.FullArmy), new GridPoint(4, 20), Weak, new GridPoint(28, 20), Capital(new GridPoint(8, 8)),
            new MapSite("village", "base:village", "Village", village.X, village.Y, 0, []));
        campaign.State.Armies[0].Squads.ForEach(squad => squad.Movement = 0);
        Follow(campaign, new GridPoint(18, 8), 1);
        Assert.Contains(CampaignAi.PlayTurn(campaign).OfType<SiteTaken>(), taken => taken is { Site: "village", To: 0 });
    }

    /// <summary>Without a town nobody grows any more. So the last army goes for the town that it lost, however strong the guards are.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Who_has_lost_every_town_risks_everything_for_one(bool isLast)
    {
        GridPoint lost = new(4, 4);
        Campaign campaign = Start(Weak, new GridPoint(12, 8), Weak, new GridPoint(28, 28), Capital(lost), Temple(12, 8), new MapSite("town", "base:town", "Town", 12, 20, 0, []));
        campaign.State.Sites[0].Owner = 1;
        campaign.State.Sites[0].Guards.AddRange(Enumerable.Range(0, 4).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", 1)));
        campaign.State.Sites[1].Owner = 0;
        campaign.State.Sites[2].Owner = isLast ? 1 : 0;
        campaign.State.Sites[2].People = Content.ReadyMadeFactions().First(people => Content.AttitudeOf(people.Faith, campaign.State.Players[0].Faction.Faith) == (isLast ? Attitude.Hostile : Attitude.Loyal));
        IReadOnlyList<CampaignEvent> happened = CampaignAi.PlayTurn(campaign);
        Assert.True(isLast == happened.OfType<BattleResolved>().Any(battle => battle.Target == lost), string.Join("\n", happened));
    }

    /// <summary>Guards of nobody who are too strong are no way back into the game. Then the last battle is one against the rival.</summary>
    [Theory]
    [InlineData("base:light-infantry", 1, true)]
    [InlineData("base:heavy-cavalry", 4, false)]
    public void The_last_battle_is_not_wasted_on_guards_of_nobody(string guard, int squads, bool isWorthIt)
    {
        (GridPoint lost, GridPoint free) = (new(4, 4), new(12, 12));
        Campaign campaign = Start(Weak, new GridPoint(12, 8), Weak, new GridPoint(28, 28), Capital(lost), Temple(12, 8), new MapSite("town", "base:town", "Town", free.X, free.Y, 0, []));
        (Site capital, Site town) = (campaign.State.Sites[0], campaign.State.Sites[2]);
        capital.Owner = 1;
        capital.Guards.AddRange(Enumerable.Range(0, 4).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", 1)));
        campaign.State.Sites[1].Owner = 0;
        town.Guards.AddRange(Enumerable.Range(0, squads).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), guard, 1)));
        town.People = campaign.State.Players[0].Faction;
        IReadOnlyList<CampaignEvent> happened = CampaignAi.PlayTurn(campaign);
        Assert.True(happened.OfType<BattleResolved>().FirstOrDefault()?.Target == (isWorthIt ? free : lost), string.Join("\n", happened));
    }

    /// <summary>A village more or less does not end a war.</summary>
    [Fact]
    public void A_full_army_takes_the_town_of_a_rival_before_a_closer_village()
    {
        Campaign campaign = Start(Full(Content.Rules.Opponent.FullArmy), new GridPoint(8, 8), Weak, new GridPoint(40, 40), Temple(8, 8),
            new MapSite("village", "base:village", "Village", 13, 8, 0, []), new MapSite("town", "base:town", "Town", 8, 17, 0, []));
        campaign.State.Sites[1].Owner = 1;
        campaign.State.Sites[2].Owner = 1;
        Assert.Equal("town", CampaignAi.PlayTurn(campaign).OfType<SiteTaken>().First().Site);
    }

    /// <summary>They would need luck to win with nine tenths of the strength of the others, and an army more or less decides a war.</summary>
    [Theory]
    [InlineData(10, false)]
    [InlineData(11, true)]
    public void Nobody_attacks_an_army_that_is_a_little_stronger(int squads, bool dares)
    {
        GridPoint enemy = new(14, 8);
        Campaign campaign = Start(Full(squads), new GridPoint(8, 8), Full(11), enemy, Temple(8, 8));
        Assert.InRange(campaign.StrengthOf(campaign.State.Armies[0].Squads) * 100 / campaign.StrengthOf(campaign.State.Armies[1].Squads), 90, 100);
        Assert.Equal(dares, CampaignAi.PlayTurn(campaign).OfType<BattleResolved>().Any(battle => battle.Target == enemy));
    }

    /// <summary>
    /// A small army and the guards of a village are as strong as each other. An army in the open is worth that risk at once, but a village only
    /// after somebody has waited for it for long. On an easy level nobody ever takes the risk.
    /// </summary>
    [Fact]
    public void Who_attacks_the_places_of_a_rival_comes_with_more_until_they_have_waited_for_long()
    {
        OpponentRules rules = Content.Rules.Opponent;
        Assert.True(rules.SiegeOdds > FixedMath.Whole && FixedMath.Whole >= rules.RivalOdds);
        int waits = rules.LatestPatience + ((rules.SiegeOdds - FixedMath.Whole) / rules.SiegeHaste);
        Assert.False(Dares(turn: 1, squads: 4));
        Assert.True(Dares(turn: 1, squads: 6));
        Assert.True(Dares(turn: waits, squads: 4));
        Assert.False(Dares(turn: waits, squads: 4, DifficultyOdds()));

        // Nobody is so impatient that they attack somebody who is clearly stronger.
        Assert.False(Dares(turn: 10 * waits, squads: 2));

        static int DifficultyOdds() => Content.Rules.Difficulties.Max(level => level.RivalOdds ?? 0);

        static bool Dares(int turn, int squads, int? rivalOdds = null)
        {
            SquadSpec infantry = new("base:heavy-infantry");
            Campaign campaign = Start([.. Enumerable.Repeat(infantry, squads)], new GridPoint(8, 8), Weak, new GridPoint(40, 40), Temple(8, 8),
                new MapSite("village", "base:village", "Village", 13, 8, 0, []));
            Site village = campaign.State.Sites[1];
            village.Owner = 1;
            village.Guards.AddRange(Enumerable.Range(0, 4).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), infantry.Unit, 1)));
            campaign.State.Turn = turn;
            campaign.State.Players[0].RivalOdds = rivalOdds;
            See(campaign, village);
            return CampaignAi.Dares(campaign.ViewOf(0), campaign.State.Armies[0], village);
        }
    }

    /// <summary>The lord of the rival is much closer than their town. But whoever cannot reach them today would only follow them for ever.</summary>
    [Theory]
    [InlineData(1600, true)]
    [InlineData(100, false)]
    public void Who_hunts_only_goes_for_armies_that_they_can_reach_today(int march, bool isWithinReach)
    {
        (GridPoint start, GridPoint enemy, GridPoint town) = (new(8, 8), new(11, 8), new(8, 40));
        Campaign campaign = Start(Full(Content.Rules.Opponent.FullArmy), start, Weak, enemy, Temple(40, 24), new MapSite("town", "base:town", "Town", town.X, town.Y, 0, []));
        campaign.State.Sites[1].Owner = 1;
        See(campaign, campaign.State.Sites[1]);
        Army army = campaign.State.Armies[0];
        army.Squads.ForEach(squad => squad.Movement = march);
        PlayerView view = campaign.ViewOf(0);
        Assert.Contains(view.State.Armies, other => other.Position == enemy);
        Assert.Equal(isWithinReach, campaign.TravelCosts(army).IsWithin(enemy, CampaignView.MovementLeft(army.Squads)));
        Assert.Equal(isWithinReach ? enemy : town, CampaignAi.Explain(view, army).Next?.Place);
    }

    /// <summary>
    /// A strong army stood in the town of a rival when somebody last saw it. Whoever hunts does not come back for the town alone, but beats
    /// creatures until they are stronger. After some turns they no longer count on it that the army is still there.
    /// </summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(0, false)]
    [InlineData(-1, true)]
    public void Who_is_too_weak_for_a_town_grows_stronger_before_they_come_back(int turnsLeft, bool comesBack)
    {
        (GridPoint town, GridPoint den, GridPoint enemy) = (new(30, 8), new(4, 24), new(44, 44));
        Campaign campaign = Start(Full(Content.Rules.Opponent.FullArmy), new GridPoint(8, 8), Weak, enemy, Temple(8, 8),
            new MapSite("town", "base:town", "Town", town.X, town.Y, 0, []), Den(den));
        campaign.State.Sites[1].Owner = 1;
        See(campaign, campaign.State.Sites[1]);
        Knowledge known = campaign.State.Players[0].Knowledge;
        known.Armies.Add(new Army
        {
            Id = campaign.State.Armies[1].Id,
            Owner = 1,
            Position = town,
            Squads = [.. Enumerable.Range(0, 14).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", 5))],
        });
        campaign.State.Turn += Content.Rules.Opponent.Remembers - turnsLeft;
        PlayerView view = campaign.ViewOf(0);
        Site place = view.SiteAt(town)!;
        Assert.Empty(view.DefendersAt(town));
        Assert.Equal(comesBack ? 0 : 14, CampaignAi.ExpectedAt(view, place).Count);
        Assert.Equal(comesBack, CampaignAi.Dares(view, campaign.State.Armies[0], place));
        Assert.Equal(comesBack ? town : den, CampaignAi.Explain(view, campaign.State.Armies[0]).Next?.Place);
    }

    /// <summary>
    /// Once the leading army has some squads, the smallest one no longer joins it, but finds out where a rival lives. The town belonged to nobody when somebody
    /// last looked, and that was long ago. Whoever knows a town of a rival looks for no other.
    /// </summary>
    [Theory]
    [InlineData(-1, 10, false, CampaignAi.Aim.Join)]
    [InlineData(0, 10, false, CampaignAi.Aim.Seek)]
    [InlineData(0, 3, false, CampaignAi.Aim.Join)]
    [InlineData(0, 10, true, CampaignAi.Aim.Join)]
    public void The_smallest_army_looks_for_the_towns_of_rivals(int more, int turn, bool isKnown, CampaignAi.Aim aim)
    {
        GridPoint town = new(30, 8);
        Campaign campaign = Start(Full(Content.Rules.Opponent.ScoutAfter + more), new GridPoint(4, 20), Weak, new GridPoint(40, 40), Capital(new GridPoint(8, 8)),
            new MapSite("town", "base:town", "Town", town.X, town.Y, 0, []));
        (campaign.State.Turn, campaign.State.Sites[1].Owner) = (turn, isKnown ? 1 : Player.Nobody);
        See(campaign, campaign.State.Sites[1]);
        (Army large, Army small) = (Follow(campaign, new GridPoint(16, 10), 2), Follow(campaign, new GridPoint(16, 8), 1));
        PlayerView view = campaign.ViewOf(0);
        Assert.Equal(CampaignAi.Aim.Join, CampaignAi.Explain(view, large).Next?.Aim);
        CampaignAi.Goal? next = CampaignAi.Explain(view, small).Next;
        Assert.Equal(aim, next?.Aim);
        Assert.Equal(aim == CampaignAi.Aim.Seek, campaign.Map.Grid.Distance(next!.Value.Place, town) <= Content.Rules.Sight.Army);
    }

    /// <summary>Their lord wants them, but stands on an island. The lair is easy prey for them, and still they leave it alone.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Squads_who_cannot_reach_their_lord_gather_at_home_first(int squads, bool isEnough)
    {
        (GridPoint home, GridPoint den) = (new(8, 8), new(24, 8));
        MapFile map = CampaignTests.Map(Capital(home), Den(den));
        GridPoint island = new(12, 20);
        map = map with
        {
            Legend = new Dictionary<string, string>(map.Legend) { ["~"] = "base:sea" },
            Rows = [.. map.Rows.Select((row, y) => string.Concat(row.Select((tile, x) => Math.Max(Math.Abs(x - island.X), Math.Abs(y - island.Y)) == 2 ? '~' : tile)))],
            Starts = [new MapStart(map.Starts[0].Faction, island.X, island.Y, Weak), map.Starts[1] with { X = 40, Y = 40 }],
        };
        Campaign campaign = Begin(map);
        Army others = Follow(campaign, new GridPoint(18, 8), squads);
        Assert.Equal(Pathfinder.Unreachable, campaign.TravelCosts(others).CostOf(campaign.State.Armies[0].Position));
        IReadOnlyList<CampaignEvent> happened = CampaignAi.PlayTurn(campaign);
        Assert.True(isEnough == happened.OfType<BattleResolved>().Any(battle => battle.Target == den), string.Join("\n", happened));
        if (!isEnough)
        {
            Assert.Equal(home, others.Position);
        }
    }

    /// <summary>New squads would stand where the lord has to go, and that army wants nobody else.</summary>
    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    public void Nobody_joins_where_a_full_army_comes_for_an_artifact(int more, bool joins)
    {
        Campaign campaign = Start(Full(Content.Rules.Opponent.FullArmy + more), new GridPoint(4, 20), Weak, new GridPoint(28, 20), Capital(new GridPoint(8, 8)));
        campaign.GiveGold(0, 100_000);
        campaign.State.Artifacts.Add(new Artifact { Id = Content.Artifacts.Keys.Order(StringComparer.Ordinal).First(), Site = campaign.State.Sites[0].Id });
        campaign.State.Armies[0].Squads.ForEach(squad => squad.Movement = 0);
        Assert.Equal(joins, CampaignAi.PlayTurn(campaign, _ => false).OfType<SquadRecruited>().Any());
    }

    private static SquadSpec[] Full(int squads) => [new SquadSpec("base:warlord"), .. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry"), squads - 1)];

    private static MapSite Capital(GridPoint position) => new("capital", "base:capital", "Capital", position.X, position.Y, 0, []);

    private static MapSite Temple(int x, int y) => new("temple", "base:temple", "Temple", x, y, 0, []);

    private static MapSite Den(GridPoint position) => new("den", "base:wolf-den", "Den", position.X, position.Y, 100, [new SquadSpec("base:wolf")]);

    private static Campaign Start(SquadSpec[] ours, GridPoint position, SquadSpec[] theirs, GridPoint enemy, params MapSite[] sites)
    {
        MapFile map = CampaignTests.Map(sites);
        map = map with { Starts = [map.Starts[0] with { Squads = ours }, map.Starts[1] with { Squads = theirs, X = enemy.X, Y = enemy.Y }] };
        Assert.Empty(map.Check(Content));
        Campaign campaign = Begin(map);
        campaign.State.Armies[0].Position = position;
        return campaign;
    }

    /// <summary>Another army of the first player.</summary>
    private static Army Follow(Campaign campaign, GridPoint position, int squads)
    {
        Army army = new()
        {
            Id = campaign.State.TakeId(),
            Owner = 0,
            Position = position,
            Squads = [.. Enumerable.Range(0, squads).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", 1))],
        };
        campaign.State.Armies.Add(army);
        return army;
    }

    /// <summary>The first player hears how a place is now, whether anybody of theirs is close to it or not.</summary>
    private static void See(Campaign campaign, Site site)
    {
        List<SeenSite> known = campaign.State.Players[0].Knowledge.Sites;
        known.RemoveAll(seen => seen.Site.Id == site.Id);
        known.Add(new SeenSite(campaign.State.Turn, site));
    }

    /// <summary>The first player has the first site, but no gold. Nobody has anything left to explore.</summary>
    private static Campaign Begin(MapFile map)
    {
        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: null);
        campaign.State.Sites[0].Owner = 0;
        Player player = campaign.State.Players[0];
        campaign.GiveGold(0, 0);
        for (int tile = 0; tile < player.Knowledge.Seen.Length; tile += sizeof(ushort))
        {
            player.Knowledge.Seen[tile] = 1;
        }

        return campaign;
    }
}
