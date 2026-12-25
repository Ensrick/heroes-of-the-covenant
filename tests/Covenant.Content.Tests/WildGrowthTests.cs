using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Those who hold a place that belongs to nobody grow stronger as long as nobody beats them.</summary>
public class WildGrowthTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly WildRules Rules = Content.Rules.Wild;

    /// <summary>Everybody gains levels, but only where it is dangerous already somebody joins them.</summary>
    [Fact]
    public void Guards_of_nobody_gain_levels_and_dangerous_lairs_more_creatures()
    {
        Campaign campaign = WithPlaces("base:village", "base:wolf-den", "base:troll-cave");
        Site[] places = [.. campaign.State.Sites];
        PlayUntil(campaign, Rules.TurnsPerLevel);
        Assert.All(places.SelectMany(site => site.Guards), squad => Assert.Equal(1, squad.Level));
        CampaignTests.PlayRound(campaign);
        foreach (Site site in places)
        {
            PlaceDef place = campaign.PlaceOf(site);
            Assert.All(site.Guards, squad => Assert.Equal((2, Combat.ExperienceFor(Content.Rules, 2)), (squad.Level, squad.Experience)));
            Assert.Equal(place.Guards.Count + (place.Tier > 1 ? 1 : 0), site.Guards.Count);
            Assert.Equal(place.Guards.Select(squad => squad.Unit), site.Guards.Take(place.Guards.Count).Select(squad => squad.Unit));
            Assert.All(site.Guards, squad => Assert.Contains(squad.Unit, KinOf(place).SelectMany(kin => kin).Select(kin => kin.Unit)));

            // Nobody is wounded by growing.
            Assert.Equal(site.Guards.Sum(campaign.WorthOf), campaign.StrengthOf(site.Guards));
        }
    }

    [Fact]
    public void A_lair_does_not_fill_up_without_end()
    {
        Campaign campaign = WithPlaces("base:troll-cave");
        Site cave = campaign.State.Sites[0];
        int most = Rules.SquadsPerTier * (Content.Places["base:troll-cave"].Tier - 1);
        PlayUntil(campaign, (Rules.TurnsPerLevel * (most + 2)) + 1);
        Assert.Equal(most, cave.Guards.Count);
        Assert.InRange(most, 1, MapFile.MostGuards);
        Assert.Equal(1 + ((campaign.State.Turn - 1) / Rules.TurnsPerLevel), cave.Guards[0].Level);
    }

    /// <summary>Whoever makes a map can put more creatures into a lair than would ever come together there. All of them stay.</summary>
    [Fact]
    public void Nobody_joins_a_lair_that_is_full_from_the_beginning()
    {
        PlaceDef den = Content.Places["base:old-barrow"];
        SquadSpec[] many = [.. Enumerable.Repeat(den.Guards[0], Rules.RoomIn(den) + 1)];
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(SiteFor(den.Id, 0, many)));
        Site lair = campaign.State.Sites[0];
        Assert.False(campaign.AreJoinedByOthers(lair));
        PlayUntil(campaign, Rules.TurnsPerLevel + 1);
        Assert.Equal(many.Select(squad => (squad.Unit, 2)), lair.Guards.Select(squad => (squad.Unit, squad.Level)));
    }

    /// <summary>Whoever waits finds more gold, but only for those who are new. Those whom an army has nearly beaten bring no more than others.</summary>
    [Fact]
    public void They_guard_as_much_more_gold_as_they_are_worth_more()
    {
        Campaign campaign = WithPlaces("base:troll-cave", "base:village");
        Site cave = campaign.State.Sites[0];
        PlaceDef place = campaign.PlaceOf(cave);
        cave.Guards.RemoveRange(1, cave.Guards.Count - 1);
        (int before, int loot) = (campaign.WorthOf(cave.Guards[0]), cave.Loot);
        PlayUntil(campaign, Rules.TurnsPerLevel + 1);
        int gained = cave.Guards.Sum(campaign.WorthOf) - before;
        int usual = WorthOf(place.Guards);
        Assert.InRange(cave.Loot - loot, (gained * place.UsualLoot / usual) - 1, (gained * place.UsualLoot / usual) + 1);
        Assert.Equal(0, campaign.State.Sites[1].Loot);
    }

    [Fact]
    public void Guards_of_players_only_grow_by_fighting()
    {
        Campaign campaign = WithPlaces("base:village");
        Site village = campaign.State.Sites[0];
        village.Owner = 0;
        PlayUntil(campaign, Rules.TurnsPerLevel + 1);
        Assert.All(village.Guards, squad => Assert.Equal(1, squad.Level));

        // When that player is out of the game, it belongs to nobody, until somebody else gets it.
        village.Owner = Player.Nobody;
        PlayUntil(campaign, (2 * Rules.TurnsPerLevel) + 1);
        Assert.All(village.Guards, squad => Assert.Equal(2, squad.Level));
        village.Owner = 1;
        PlayUntil(campaign, (3 * Rules.TurnsPerLevel) + 1);
        Assert.All(village.Guards, squad => Assert.Equal(2, squad.Level));
    }

    /// <summary>Whoever moves in late is as experienced as those who were never beaten, and as many others have joined them.</summary>
    [Fact]
    public void Newcomers_are_as_strong_as_if_they_had_always_been_there()
    {
        Campaign campaign = WithPlaces("base:wolf-den", "base:wolf-den", "base:troll-cave", "base:troll-cave");
        (Site[] old, Site[] refilled) = ([campaign.State.Sites[0], campaign.State.Sites[2]], [campaign.State.Sites[1], campaign.State.Sites[3]]);
        foreach (Site lair in refilled)
        {
            lair.Guards.Clear();
            (lair.Loot, lair.EmptyUntil) = (0, (2 * Rules.TurnsPerLevel) + 1);
        }

        PlayUntil(campaign, (2 * Rules.TurnsPerLevel) + 2);
        Compare();
        PlayUntil(campaign, (3 * Rules.TurnsPerLevel) + 1);
        Compare();

        void Compare()
        {
            foreach ((Site always, Site late) in old.Zip(refilled))
            {
                int joined = always.Guards.Count - campaign.PlaceOf(always).Guards.Count;
                Assert.Equal(always.Guards.TakeLast(joined).Select(squad => (squad.Unit, squad.Level)), late.Guards.TakeLast(joined).Select(squad => (squad.Unit, squad.Level)));
                Assert.Contains(KinOf(campaign.PlaceOf(late)), kin => kin.Select(squad => squad.Unit).SequenceEqual(late.Guards.SkipLast(joined).Select(squad => squad.Unit)));
                Assert.InRange(late.Loot, always.Loot / 2, always.Loot * 2);
            }
        }
    }

    /// <summary>What sets out from a lair leaves most of it at home, however many live there by then.</summary>
    [Fact]
    public void Bands_do_not_grow_like_their_lair()
    {
        Campaign campaign = WithPlaces("base:troll-cave");
        PlayUntil(campaign, 10 * Rules.TurnsPerLevel);
        Army[] bands = [.. campaign.State.Armies.Where(army => army.Owner == Player.Nobody)];
        Assert.NotEmpty(bands);
        Assert.All(bands, band => Assert.Contains(KinOf(Content.Places["base:troll-cave"]), kin => kin.Count == band.Squads.Count));
        Assert.True(campaign.State.Sites[0].Guards.Count > KinOf(Content.Places["base:troll-cave"]).Max(kin => kin.Count));
    }

    /// <summary>A random world gives every start the same places. They stay equally hard for everybody.</summary>
    [Fact]
    public void No_start_is_better_off_than_others_later_either()
    {
        Campaign campaign = MapGenerator.Generate(Content, new MapSettings(96, Content.ReadyMadeFactions()), seed: 3).StartCampaign(Content, 3, humanStart: 0);
        foreach (Site site in campaign.State.Sites)
        {
            site.EmptyUntil = null;
        }

        PlayUntil(campaign, (3 * Rules.TurnsPerLevel) + 1);
        Site[][] twins = [.. campaign.State.Sites.Where(site => site.Owner == Player.Nobody).Chunk(campaign.State.Players.Count)];
        Assert.All(twins, pair => Assert.Single(pair.Select(site => $"{site.Place} {site.Loot}: {string.Join(", ", site.Guards.Select(squad => $"{squad.Unit} {squad.Level}"))}").Distinct()));
        Assert.Contains(twins, pair => pair[0].Guards.Count > campaign.PlaceOf(pair[0]).Guards.Count);
    }

    /// <summary>
    /// Somebody who is slow needs places that the army they began with can still take: those who are worth no more than two thirds of
    /// it. The guards of the temple are half as strong as that army from the first turn on, and never become stronger than all of it.
    /// Villages and towns are for those who grow. The check only counts levels, so here they really grow, and come out as strong as
    /// it says.
    /// </summary>
    [Fact]
    public void Whoever_never_grows_still_beats_what_is_close_to_their_start()
    {
        Assert.Empty(LairChecks.OfGrowth(Content));
        PlaceDef[] close = [.. Content.Places.Values.Where(place => place is { Tier: 1, Kind: not (PlaceKind.Town or PlaceKind.Village) })];
        Campaign campaign = CampaignTests.Start(CampaignTests.Map([.. close.Select((place, number) => SiteFor(place.Id, number, KinOf(place).MaxBy(WorthOf)!))]));
        PlayUntil(campaign, LairChecks.LastTurn + 1);
        Assert.Equal(close.Select(place => LairChecks.WorthOf(Content, KinOf(place).MaxBy(WorthOf)!, LairChecks.LastTurn / Rules.TurnsPerLevel)), campaign.State.Sites.Select(site => campaign.StrengthOf(site.Guards)));
    }

    /// <summary>Nobody reads anywhere that it happened, and what they saw long ago stays on their map as it was.</summary>
    [Fact]
    public void Only_whoever_looks_learns_that_a_place_has_grown()
    {
        Campaign campaign = WithPlaces("base:troll-cave", "base:wolf-den", "base:troll-cave");
        (Site near, Site far) = (campaign.State.Sites[0], campaign.State.Sites[2]);
        campaign.State.Armies[0].Position = campaign.Map.Grid.Offset(near.Position, new GridPoint(-2, 0));
        PlayUntil(campaign, Rules.TurnsPerLevel);
        List<CampaignEvent> events = CampaignTests.PlayRound(campaign);
        Assert.All(events, news => Assert.True(news is TurnBegan or BandSetOut, $"{news}"));

        PlayerView view = campaign.ViewOf(0);
        Assert.True(view.IsInSight(near.Position) && !view.IsInSight(far.Position));
        int before = Content.Places["base:troll-cave"].Guards.Count;
        Assert.Equal((before + 1, before), (GuardsAt(near).Count, GuardsAt(far).Count));
        Assert.Equal((2, 1), (GuardsAt(near)[0].Level, GuardsAt(far)[0].Level));

        // Whoever knows the rule can tell how old that is.
        Assert.Equal((Rules.TurnsPerLevel + 1, Rules.TurnsPerLevel + 1), (campaign.State.Turn, view.SeenOn(Known(near))));
        Assert.Equal((false, true), (view.HaveGrownSince(Known(near), view.SeenOn(Known(near))), view.HaveGrownSince(Known(far), view.SeenOn(Known(far)))));
        Assert.True(view.HaveGrownSince(Known(far), Rules.TurnsPerLevel));
        Assert.False(view.HaveGrownSince(Known(far), Rules.TurnsPerLevel + 1));

        Site Known(Site site) => view.State.Sites.Single(known => known.Id == site.Id);
        List<Squad> GuardsAt(Site site) => Known(site).Guards;
    }

    /// <summary>A save from before this rule holds the same things, so its guards simply grow from now on.</summary>
    [Fact]
    public void A_game_that_was_saved_goes_on_in_the_same_way()
    {
        MapFile map = MapGenerator.Generate(Content, new MapSettings(64, Content.ReadyMadeFactions()), seed: 5);
        Campaign campaign = map.StartCampaign(Content, 5, humanStart: 0);
        PlayUntil(campaign, Rules.TurnsPerLevel - 2);
        string file = Path.GetTempFileName();
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        File.Delete(file);
        PlayUntil(campaign, (2 * Rules.TurnsPerLevel) + 1);
        PlayUntil(loaded, (2 * Rules.TurnsPerLevel) + 1);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
    }

    private static IEnumerable<IReadOnlyList<SquadSpec>> KinOf(PlaceDef place) => (place.OtherGuards ?? []).Prepend(place.Guards);

    private static int WorthOf(IEnumerable<SquadSpec> squads) => squads.Sum(squad => Combat.WorthOf(Content.Rules, Content.Units[squad.Unit], squad.Level));

    /// <summary>These places in a row, each with its usual guards and loot, on a field where nobody comes by.</summary>
    private static Campaign WithPlaces(params string[] places) =>
        CampaignTests.Start(CampaignTests.Map([.. places.Select((id, number) => SiteFor(id, number, Content.Places[id].Guards))]));

    private static MapSite SiteFor(string id, int number, IReadOnlyList<SquadSpec> guards) =>
        new($"place-{number}", id, id, 4 + (6 * (number % 7)), 16 + (24 * (number / 7)), Content.Places[id].UsualLoot, guards);

    /// <summary>Everybody only ends their turns, so bands stay where they set out.</summary>
    private static void PlayUntil(Campaign campaign, int turn)
    {
        while (campaign.State.Turn < turn)
        {
            CampaignTests.PlayRound(campaign);
        }
    }
}
