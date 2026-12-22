using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Lairs that fill again, and the bands of creatures that set out from them.</summary>
public class WildTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly WildRules Rules = Content.Rules.Wild;
    private static readonly PlaceDef Den = Content.Places["base:wolf-den"];

    /// <summary>One visit on the right day is enough to keep them away, and owning the lair is not.</summary>
    [Fact]
    public void Creatures_move_in_unless_an_army_is_there_on_that_day()
    {
        (Campaign campaign, Site lair) = AtEmptyLair(seed: 1);
        int day = lair.EmptyUntil!.Value;
        campaign.State.Turn = day;
        CampaignTests.PlayRound(campaign);
        Assert.Empty(lair.Guards);
        Assert.InRange(lair.EmptyUntil!.Value, day + 1, day + Rules.RefillTurns);

        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(4, 4)));
        campaign.State.Turn = lair.EmptyUntil!.Value;
        Assert.Equal(0, lair.Owner);
        Assert.Contains(new LairFilled(lair.Id, 0), CampaignTests.PlayRound(campaign));
        Assert.Equal((Player.Nobody, null), (lair.Owner, lair.EmptyUntil));
        Assert.Equal(Den.Guards.Select(squad => squad.Unit), lair.Guards.Select(squad => squad.Unit));
        Assert.True(lair.Loot >= Den.LootMinimum);
    }

    /// <summary>One to forty turns, most often about twenty. This one was empty from the beginning.</summary>
    [Fact]
    public void How_long_a_lair_stays_empty_follows_a_bell_curve()
    {
        int[] turns = [.. Enumerable.Range(0, 600).Select(seed => AtEmptyLair((ulong)seed).Lair.EmptyUntil!.Value - 1)];
        Assert.All(turns, wait => Assert.InRange(wait, 1, Rules.RefillTurns));
        Assert.InRange(turns.Average(), Rules.RefillTurns * 0.45, Rules.RefillTurns * 0.55);
        Assert.InRange(turns.Count(wait => wait > Rules.RefillTurns / 3 && wait <= Rules.RefillTurns * 2 / 3), turns.Length / 2, turns.Length * 4 / 5);
    }

    /// <summary>They guard more gold then, too.</summary>
    [Fact]
    public void New_creatures_are_stronger_the_later_they_come_and_the_farther_out()
    {
        double before = 0;
        foreach (int later in (int[])[0, 1, 7])
        {
            foreach (LevelRange range in Rules.Levels)
            {
                Inhabitants[] drawn = [.. Enumerable.Range(0, 200).Select(seed => Inhabitants.Draw(Content, Den, range.Distance, later * Rules.TurnsPerLevel, new Rng((ulong)seed)))];
                int[] levels = [.. drawn.SelectMany(creatures => creatures.Squads).Select(squad => squad.Level)];
                Assert.Equal((range.Lowest + later, range.Highest + later), (levels.Min(), levels.Max()));
            }

            double loot = Enumerable.Range(0, 200).Average(seed => Inhabitants.Draw(Content, Den, distance: 0, later * Rules.TurnsPerLevel, new Rng((ulong)seed)).Loot);
            Assert.True(loot > before * 1.05);
            before = loot;
        }
    }

    /// <summary>Nobody knows whom they will meet, but no choice may be a trap or a gift.</summary>
    [Fact]
    public void Chance_decides_who_holds_a_place_among_those_who_are_about_equally_strong()
    {
        foreach (PlaceDef place in Content.Places.Values.Where(place => place.OtherGuards is not null))
        {
            string[] choices = [.. place.OtherGuards!.Prepend(place.Guards).Select(NamesOf)];
            string[] drawn = [.. Enumerable.Range(0, 200).Select(seed => NamesOf(place.DrawGuards(new Rng((ulong)seed))))];
            Assert.Equal(choices.Order(), drawn.Distinct().Order());
            Assert.All(drawn.CountBy(names => names), names => Assert.InRange(names.Value * choices.Length, 100, 320));

            int usual = WorthOf(place.Guards);
            Assert.All(place.OtherGuards!, guards => Assert.True(WorthOf(guards) * 100 / usual is >= 70 and <= 130, $"{place.Id}: {NamesOf(guards)} are worth {WorthOf(guards)}, not about {usual}"));
        }

        static string NamesOf(IEnumerable<SquadSpec> squads) => string.Join(", ", squads.Select(squad => squad.Unit).Order(StringComparer.Ordinal));

        static int WorthOf(IEnumerable<SquadSpec> squads) => squads.Sum(squad => Combat.WorthOf(Content.Rules, Content.Units[squad.Unit], squad.Level));
    }

    [Fact]
    public void Creatures_know_how_far_out_their_lair_is()
    {
        (Campaign campaign, Site lair) = AtEmptyLair(seed: 1);
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(4, 4)));
        (campaign.State.Turn, lair.EmptyUntil) = (1, 1);
        campaign.State.Starts.ForEach(start => Assert.True(campaign.Map.Grid.Distance(start, lair.Position) is 200 or > 1000));
        CampaignTests.PlayRound(campaign);
        Assert.All(lair.Guards, squad => Assert.Equal(Rules.Levels[0].Highest, squad.Level));
    }

    [Fact]
    public void Bands_set_out_but_not_at_once_and_never_too_many()
    {
        MapFile map = MapGenerator.Generate(Content, new MapSettings(96, Content.ReadyMadeFactions()), seed: 1);
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
        bool wereThereAny = false;
        while (campaign.State.Turn <= 60)
        {
            int turn = campaign.State.Turn;
            List<CampaignEvent> events = CampaignTests.PlayRound(campaign);
            Assert.True(turn >= Rules.TurnsPerTier || !events.OfType<BandSetOut>().Any());
            Assert.InRange(Bands(campaign).Count(), 0, Rules.BandsPerStart * campaign.State.Starts.Count);
            foreach (BandSetOut band in events.OfType<BandSetOut>())
            {
                wereThereAny = true;
                Assert.InRange(Bands(campaign).Count(other => StartAround(campaign, other.Position) == StartAround(campaign, band.Position)), 1, Rules.BandsPerStart);
            }
        }

        Assert.True(wereThereAny);
    }

    /// <summary>Around the first start there is one lair, and around the second there are six.</summary>
    [Fact]
    public void Nobody_suffers_more_because_there_are_more_lairs_around_them()
    {
        MapSite[] dens = [.. new GridPoint[] { new(10, 10), new(22, 22), new(34, 22), new(22, 34), new(34, 34), new(28, 36), new(36, 28) }
            .Select((point, number) => new MapSite($"den-{number}", Den.Id, "Den", point.X, point.Y, 0, Den.Guards))];
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(dens));
        const int Turns = 600;
        int[] bands = new int[campaign.State.Starts.Count];
        for (int turn = 0; turn < Turns; turn++)
        {
            foreach (BandSetOut band in CampaignTests.PlayRound(campaign).OfType<BandSetOut>())
            {
                bands[StartAround(campaign, band.Position)]++;
            }

            campaign.State.Armies.RemoveAll(army => army.Owner == Player.Nobody);
        }

        int usual = FixedMath.ApplyBasisPoints(Turns, Rules.BandOdds);
        Assert.All(bands, count => Assert.InRange(count, usual * 6 / 10, usual * 14 / 10));
    }

    [Fact]
    public void A_lair_without_guards_is_empty_at_first_and_holds_no_artifact()
    {
        MapSite[] caves = [.. Enumerable.Range(0, 2).Select(number =>
            new MapSite($"cave-{number}", "base:troll-cave", "Cave", 12 + (8 * number), 4, 0, number == 0 ? [] : [new SquadSpec("base:cave-troll")]))];
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(caves));
        Assert.InRange(campaign.State.Sites[0].EmptyUntil!.Value, 2, 1 + Rules.RefillTurns);
        Assert.Null(campaign.State.Sites[1].EmptyUntil);
        Assert.Equal("cave-1", Assert.Single(campaign.State.Artifacts).Site);
    }

    [Fact]
    public void Creatures_that_take_a_village_stay_there_as_its_guards()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(new MapSite("village", "base:village", "Village", 20, 20, 0, [])));
        Site village = campaign.State.Sites[0];
        village.Owner = 0;
        Army band = AddBand(campaign, new GridPoint(24, 20), "base:wolf");
        IReadOnlyList<CampaignEvent> events = PlayTheWild(campaign);
        Assert.Contains(new SiteTaken(village.Id, 0, Player.Nobody), events);
        Assert.Equal(Player.Nobody, village.Owner);
        Assert.Equal(band.Squads, village.Guards);
        Assert.Empty(Bands(campaign));
    }

    [Fact]
    public void Creatures_that_win_at_an_empty_lair_take_it_back()
    {
        (Campaign campaign, Site lair) = AtEmptyLair(seed: 1);
        Army band = AddBand(campaign, new GridPoint(12, 4), [.. Enumerable.Repeat("base:cave-troll", 6)]);
        PlayTheWild(campaign);
        campaign.Execute(new FightAutomatically());
        Assert.Equal((lair.Position, Player.Nobody), (band.Position, lair.Owner));
    }

    [Fact]
    public void Creatures_leave_those_alone_who_are_too_strong_for_them()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        Army band = AddBand(campaign, new GridPoint(8, 4), "base:wolf");
        HashSet<GridPoint> visited = [band.Position];
        for (int turn = 0; turn < 10; turn++)
        {
            PlayTheWild(campaign);
            visited.Add(band.Position);
        }

        Assert.Equal((0, null), (campaign.State.BattleCount, campaign.State.Pending));
        Assert.True(visited.Count > 5, "a band without prey wanders");
    }

    [Fact]
    public void A_human_leads_the_defence_against_creatures_too()
    {
        MapFile map = CampaignTests.Map();
        Campaign campaign = CampaignTests.Start(map);
        Army ours = campaign.State.Armies[0];
        Army band = AddBand(campaign, new GridPoint(8, 4), [.. Enumerable.Repeat("base:cave-troll", 6)]);
        PlayTheWild(campaign);
        Assert.Equal(new PendingBattle(band.Id, ours.Position), campaign.State.Pending);

        // The game can be saved here, in the middle of a turn that belongs to nobody.
        string file = Path.GetTempFileName();
        SaveFile.Write(file, map, campaign.State);
        Assert.Equal(campaign.State.Hash(), SaveFile.Load(file, Content).Campaign.State.Hash());
        File.Delete(file);

        CampaignTests.FightWithRetreat(campaign, Battle.Defender);
        CampaignTests.PlayOthers(campaign);
        Assert.True(campaign.State.Pending is not null || campaign.IsHumanTurn);
    }

    /// <summary>Lairs fill again, so there is always something closer. Two strong armies used to avoid each other for ever.</summary>
    [Fact]
    public void A_full_computer_army_passes_a_lair_on_its_way_to_a_rival()
    {
        MapFile map = CampaignTests.Duel(
            [new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec("base:light-infantry"), 3)],
            [new SquadSpec("base:warlord"), .. Enumerable.Repeat(new SquadSpec("base:ogre"), Content.Rules.ArmyMaximumSquads - 1)],
            distance: 12) with
        {
            Sites = [new MapSite("den", Den.Id, "Den", 16, 10, 500, [new SquadSpec("base:wolf")])],
        };
        Campaign campaign = CampaignTests.Start(map);
        campaign.State.Players[1].Gold = 10_000;
        campaign.Execute(new EndTurn());
        CampaignAi.PlayTurn(campaign);
        Assert.Equal((0, 4), (campaign.State.BattleCount, campaign.State.Armies[1].Position.Y));
    }

    private static IEnumerable<Army> Bands(Campaign campaign) => campaign.State.Armies.Where(army => army.Owner == Player.Nobody);

    /// <summary>Number of the closest start.</summary>
    private static int StartAround(Campaign campaign, GridPoint point) =>
        campaign.State.Starts.Index().MinBy(start => campaign.Map.Grid.Distance(start.Item, point)).Index;

    private static Army AddBand(Campaign campaign, GridPoint position, params string[] units)
    {
        Army band = new()
        {
            Id = campaign.State.TakeId(),
            Owner = Player.Nobody,
            Position = position,
            Squads = [.. units.Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 1))],
        };
        campaign.State.Armies.Add(band);
        return band;
    }

    /// <summary>Both players do nothing, and then the creatures have their turn.</summary>
    private static IReadOnlyList<CampaignEvent> PlayTheWild(Campaign campaign)
    {
        while (campaign.State.ActivePlayer != Player.Nobody)
        {
            campaign.Execute(new EndTurn());
        }

        return CampaignAi.PlayTurn(campaign);
    }

    /// <summary>The army of the first player has just walked into a lair without guards.</summary>
    private static (Campaign Campaign, Site Lair) AtEmptyLair(ulong seed)
    {
        Campaign campaign = CampaignTests.Map(new MapSite("den", Den.Id, "Den", 8, 4, 100, [])).StartCampaign(Content, seed, humanStart: 0);
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(8, 4))).IsDone);
        return (campaign, campaign.State.Sites[0]);
    }
}
