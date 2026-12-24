using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// Lairs that say how many squads of creatures they have room for. The open set has none, so these are the files of
/// docs/procedures/make-a-pack.md, "A lair with little room": a wallow in the marsh where one squad of old boars lives.
/// </summary>
public sealed class LittleRoomTests : IDisposable
{
    private const string Wallow = "marsh:wallow";
    private const string Cave = "base:troll-cave";
    private const int LastTurn = 40;

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-room-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The boars of one wallow stay alone for ever. In the other one, which has the usual room, others join them and bands set out.</summary>
    [Fact]
    public void With_room_for_one_nobody_joins_and_nobody_sets_out()
    {
        GameContent content = WithEagerBands(Marsh());
        PlaceDef wallow = content.Places[Wallow];
        Assert.Equal((2, 1, false), (wallow.Tier, wallow.Most, wallow.SendsBands));
        (Campaign alone, Site small) = Around(content, wallow);
        (Campaign usual, Site large) = Around(content, wallow with { Most = null });
        int loot = small.Loot;
        for (int turn = 1; turn <= LastTurn; turn++)
        {
            Assert.DoesNotContain(CampaignTests.PlayRound(alone), news => news is BandSetOut);
            Assert.False(alone.AreJoinedByOthers(small) || alone.ViewOf(0).AreJoinedByOthers(small));
            CampaignTests.PlayRound(usual);
        }

        // They gain levels like everybody else, and guard more gold.
        int level = wallow.Guards[0].Level + (LastTurn / content.Rules.Wild.TurnsPerLevel);
        Assert.Equal((wallow.Guards[0].Unit, level), Assert.Single(small.Guards.Select(squad => (squad.Unit, squad.Level))));
        Assert.True(small.Loot > loot);
        Assert.Equal((content.Rules.Wild.SquadsPerTier, level), (large.Guards.Count, large.Guards[0].Level));
        Assert.DoesNotContain(alone.State.Armies, army => army.Owner == Player.Nobody);
        Assert.Contains(usual.State.Armies, army => army.Owner == Player.Nobody);
    }

    /// <summary>With room for more than one, others join until it is full, and bands set out as from everywhere else.</summary>
    [Fact]
    public void With_little_room_others_join_until_it_is_full()
    {
        PlaceDef cave = Base.Places[Cave];
        int most = LairChecks.GroupsOf(cave).Max(group => group.Count) + 1;
        Assert.InRange(most, 2, Base.Rules.Wild.RoomIn(cave) - 1);
        (Campaign campaign, Site lair) = Around(WithEagerBands(Base), cave with { Most = most });
        (Campaign usual, Site large) = Around(WithEagerBands(Base), cave);
        List<CampaignEvent> events = [];
        while (campaign.State.Turn <= LastTurn)
        {
            events.AddRange(CampaignTests.PlayRound(campaign));
            CampaignTests.PlayRound(usual);
            Assert.InRange(lair.Guards.Count, 1, most);

            // Those who have room are the first of those who would come without a limit.
            Assert.Equal(large.Guards.Take(most).Select(squad => (squad.Unit, squad.Level)), lair.Guards.Select(squad => (squad.Unit, squad.Level)));
        }

        Assert.Equal((most, false), (lair.Guards.Count, campaign.AreJoinedByOthers(lair)));
        Assert.Contains(events, news => news is BandSetOut);
        Assert.True(large.Guards.Count > most);
    }

    /// <summary>Whoever moves in late is alone, too, and as experienced as if nobody had ever beaten them.</summary>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(MapFile.MostGuards, 4)]
    public void Whoever_moves_in_later_has_no_more_room(int most, int squads)
    {
        GameContent content = Marsh();
        PlaceDef wallow = content.Places[Wallow];
        (Campaign campaign, Site lair) = Around(content, wallow with { Most = most });
        lair.Guards.Clear();
        (lair.Loot, lair.EmptyUntil) = (0, LastTurn);
        while (campaign.State.Turn <= LastTurn)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal(squads, lair.Guards.Count);
        Assert.All(lair.Guards, squad => Assert.Equal(wallow.Guards[0].Level + (LastTurn / content.Rules.Wild.TurnsPerLevel), squad.Level));
        Assert.True(lair.Loot >= wallow.LootMinimum);
    }

    /// <summary>In a lair of the first tier nobody ever joins, so room does not bring anybody. Only a single squad without room for others stays at home.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    [InlineData(null, true)]
    public void Room_brings_nobody_to_a_lair_of_the_first_tier(int? most, bool sendsBands)
    {
        PlaceDef wood = Base.Places["base:boar-wood"];
        (Campaign campaign, Site lair) = Around(WithEagerBands(Base), wood with { Most = most });
        bool wereThereAny = false;
        while (campaign.State.Turn <= LastTurn)
        {
            wereThereAny |= CampaignTests.PlayRound(campaign).Exists(news => news is BandSetOut);
        }

        Assert.Equal((wood.Guards.Count, sendsBands), (lair.Guards.Count, wereThereAny));
    }

    /// <summary>As with every other lair, whoever makes a map can put more creatures there than would ever come together. All of them stay.</summary>
    [Fact]
    public void A_map_can_put_more_creatures_there()
    {
        GameContent content = WithEagerBands(Marsh());
        PlaceDef wallow = content.Places[Wallow];
        MapFile map = CampaignTests.Map(SiteOf(wallow) with { Guards = [.. Enumerable.Repeat(new SquadSpec("base:boar"), 3)] });
        Assert.Empty(map.Check(content));
        Campaign campaign = map.StartCampaign(content, seed: 1, humanStart: 0);
        while (campaign.State.Turn <= LastTurn)
        {
            Assert.DoesNotContain(CampaignTests.PlayRound(campaign), news => news is BandSetOut);
        }

        Assert.Equal(3, campaign.State.Sites[0].Guards.Count);

        // The editor puts the usual ones there.
        MapEditor editor = new(content, MapEditor.Blank("Marsh", 32));
        editor.PutPlace(new GridPoint(5, 5), wallow);
        Assert.Equal(wallow.Guards, Assert.Single(editor.Map.Sites).Guards);
    }

    /// <summary>A pack can take room away from a lair while somebody plays. Nobody has to leave, and from then on nobody joins.</summary>
    [Fact]
    public void A_saved_game_keeps_whoever_lives_there()
    {
        GameContent content = WithEagerBands(Marsh());
        PlaceDef wallow = content.Places[Wallow];
        MapFile map = CampaignTests.Map(SiteOf(wallow));
        Campaign campaign = map.StartCampaign(Changed(content, wallow with { Most = null }), seed: 1, humanStart: 0);
        while (campaign.State.Sites[0].Guards.Count < 2 || !campaign.State.Armies.Exists(army => army.Owner == Player.Nobody))
        {
            CampaignTests.PlayRound(campaign);
        }

        string file = Path.Combine(_folder, "game.save");
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Site lair = loaded.State.Sites[0];
        (int squads, int level) = (lair.Guards.Count, lair.Guards[0].Level);
        for (int turn = 0; turn < content.Rules.Wild.TurnsPerLevel; turn++)
        {
            Assert.DoesNotContain(CampaignTests.PlayRound(loaded), news => news is BandSetOut);
        }

        Assert.Equal((squads, level + 1), (lair.Guards.Count, lair.Guards[0].Level));
    }

    /// <summary>
    /// The example of the page is as strong as other lairs, every start of a random world stays as it should be, and while computer
    /// players march about there and creatures move into empty lairs, there is never more than one of them.
    /// </summary>
    [Fact]
    public void Random_worlds_have_it_and_nobody_joins_it_there()
    {
        GameContent content = Marsh();
        IReadOnlyList<MapFile> worlds = LairChecks.Worlds(content, 6);
        Assert.Empty((string[])[.. LairChecks.OfGroups(content), .. LairChecks.OfGrowth(content), .. LairChecks.OfStarts(LairChecks.StartsOf(content, worlds))]);
        Assert.DoesNotContain(LairChecks.OfWorlds(content, worlds), problem => problem.StartsWith(Wallow, StringComparison.Ordinal));
        Campaign campaign = worlds.First(world => world.Starts.Count == 2 && world.Sites.Any(site => site.Place == Wallow && site.Guards.Count > 0)).StartCampaign(content, seed: 1, humanStart: null);
        Site[] wallows = [.. campaign.State.Sites.Where(site => site.Place == Wallow)];
        while (campaign.State.Turn <= LastTurn && campaign.State.Winner is null)
        {
            CampaignAi.PlayTurn(campaign);
            Assert.All(wallows, site => Assert.InRange(site.Guards.Count, 0, 1));
        }

        Assert.True(campaign.State.Turn > content.Rules.Wild.TurnsPerLevel, $"the game was over on turn {campaign.State.Turn}");
    }

    /// <summary>What the command <c>lairs</c> prints. Levels alone bring much less than others who join, so such a lair falls behind.</summary>
    [Fact]
    public void How_much_they_are_worth_in_the_end()
    {
        GameContent content = Marsh();
        PlaceDef wallow = content.Places[Wallow];
        foreach (PlaceDef kind in (PlaceDef[])[wallow, wallow with { Most = 3 }, wallow with { Most = null }, content.Places["base:wolf-den"] with { OtherGuards = null }])
        {
            (Campaign campaign, Site lair) = Around(content, kind);
            Assert.Equal(LairChecks.WorthOf(content, kind.Guards), campaign.StrengthOf(lair.Guards));
            while (campaign.State.Turn <= LairChecks.LastTurn)
            {
                CampaignTests.PlayRound(campaign);
            }

            // Whoever joins a lair of one kind of creature is known. Rounding for each squad may take a gold piece.
            Assert.InRange(campaign.StrengthOf(lair.Guards) - LairChecks.WorthInTheEnd(content, kind), -1, 1);
        }

        Assert.True(LairChecks.WorthInTheEnd(content, wallow with { Most = null }) > 3 * LairChecks.WorthInTheEnd(content, wallow));

        // Where chance decides who joins, it lies between the weakest and the strongest who can come. Nobody joins the guards of a village.
        PlaceDef cave = content.Places[Cave];
        int[] each = [.. LairChecks.GroupsOf(cave).SelectMany(group => group).Select(squad => LairChecks.WorthOf(content, [squad], LairChecks.LastTurn / content.Rules.Wild.TurnsPerLevel))];
        int others = LairChecks.WorthInTheEnd(content, cave) - LairChecks.WorthInTheEnd(content, cave with { Most = cave.Guards.Count });
        Assert.InRange(others / (LairChecks.MostIn(content, cave) - cave.Guards.Count), each.Min() + 1, each.Max() - 1);
        Assert.All(content.Places.Values.Where(place => place.Guards.Count > 0 && (place.Tier == 1 || place.Kind != PlaceKind.Lair)),
            place => Assert.Equal(LairChecks.WorthOf(content, place.Guards, LairChecks.LastTurn / content.Rules.Wild.TurnsPerLevel), LairChecks.WorthInTheEnd(content, place)));
    }

    /// <summary>Whoever holds a place on the first day, and all who can join them. <c>lairs</c> prints that, too.</summary>
    [Fact]
    public void How_many_can_live_at_a_place_in_the_end()
    {
        GameContent content = Marsh();
        PlaceDef cave = content.Places[Cave];
        Assert.Equal(1, LairChecks.MostIn(content, content.Places[Wallow]));
        Assert.Equal(content.Rules.Wild.SquadsPerTier * (cave.Tier - 1), LairChecks.MostIn(content, cave));
        Assert.Equal(5, LairChecks.MostIn(content, cave with { Most = 5 }));

        // More room than its tier fills changes nothing.
        Assert.Equal(LairChecks.MostIn(content, cave), LairChecks.MostIn(content, cave with { Most = MapFile.MostGuards }));

        // Nobody joins those near a start, nor the guards of other places.
        Assert.All(content.Places.Values.Where(place => place.Tier == 1 || place.Kind != PlaceKind.Lair), place => Assert.Equal(LairChecks.GroupsOf(place).Max(group => group.Count), LairChecks.MostIn(content, place)));
        Assert.All(Base.Places.Values, place => Assert.Equal((null, true), (place.Most, place.SendsBands)));
    }

    /// <summary>The boar of the page and the wallow of the page, so whoever copies them gets what these tests play with.</summary>
    private GameContent Marsh()
    {
        string page = File.ReadAllText(Path.Combine(Folders.Pages, "procedures", "make-a-pack.md")).ReplaceLineEndings("\n");
        Directory.CreateDirectory(Path.Combine(_folder, "units"));
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "marsh", "name": "Folk of the Marsh", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(_folder, "units", "creatures.json"), FirstFileOf("### Like another one"));
        File.WriteAllText(Path.Combine(_folder, "places.json"), FirstFileOf("### A lair with little room"));
        return ContentLoader.Load(Folders.BaseContent, _folder);

        string FirstFileOf(string heading) => page.Split(heading + "\n")[1].Split("```json\n")[1].Split("```")[0];
    }

    private static GameContent Changed(GameContent content, PlaceDef place) =>
        content with { Places = content.Places.Values.Where(old => old.Id != place.Id).Append(place).ToFrozenDictionary(other => other.Id) };

    /// <summary>Bands set out as soon as they can, so that no luck decides whether there is one.</summary>
    private static GameContent WithEagerBands(GameContent content) =>
        content with { Rules = content.Rules with { Wild = content.Rules.Wild with { BandOdds = 10_000 } } };

    private static MapSite SiteOf(PlaceDef place) => new("lair", place.Id, place.Name, 12, 12, place.UsualLoot, place.Guards);

    /// <summary>A lair of this kind and nothing else, on a field where nobody comes by.</summary>
    private static (Campaign Campaign, Site Lair) Around(GameContent content, PlaceDef place)
    {
        Campaign campaign = CampaignTests.Map(SiteOf(place)).StartCampaign(Changed(content, place), seed: 1, humanStart: 0);
        return (campaign, campaign.State.Sites[0]);
    }
}
