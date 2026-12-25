using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using static Covenant.Content.Tests.GuildContent;

namespace Covenant.Content.Tests;

/// <summary>What games get that began before the content changed. The rules are in docs/design/settlements.md, "Guilds".</summary>
public sealed class EditionTests : IDisposable
{
    private const string House = "base:counting-house";
    private const string Stables = "base:stables";
    private const string Coursers = "base:coursers";
    private const string Range = "base:range";
    private const string Library = "base:library";
    private const string Smithy = "base:smithy";
    private const string Forges = "base:weaponsmiths";
    private const string GreatForge = "base:armourers";

    private static readonly GameContent Content = OpenSet;

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-edition-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// The guilds of a capital, of a town that has grown out of a village, and of a town of a rival that the player remembers. Nobody
    /// pays for the halls, and the game goes on with them as if they had always stood.
    /// </summary>
    [Fact]
    public void A_game_from_before_the_halls_gets_them_for_nothing()
    {
        Campaign campaign = Before();
        (Site capital, Site town, Site away) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        town.UnderWay.AddRange([new Construction(Coursers, 1, 5, 100), new Construction(Range, 1, 4, 50)]);
        string[] recruits = [.. campaign.RecruitableTroops(capital).Select(unit => unit.Id)];
        (int gold, int income) = (campaign.State.Players[0].Gold, campaign.NetIncomeOf(0));

        Campaign loaded = Open(OldFileOf(campaign));
        CampaignState state = loaded.State;
        Assert.Equal((CampaignState.NewestEdition, gold, income), (state.Edition, state.Players[0].Gold, loaded.NetIncomeOf(0)));
        Assert.Equal([Hall, "base:barracks", Lodge, Range], state.Sites[0].Buildings);
        Assert.Equal([House, Hall, Stables, Lodge], state.Sites[1].Buildings);
        Assert.Equal([Coursers, Range], state.Sites[1].UnderWay.Select(work => work.Building));
        Assert.Equal(recruits, loaded.RecruitableTroops(state.Sites[0]).Select(unit => unit.Id));
        Assert.Equal([Hall, Lodge], state.Sites[2].Buildings.Intersect([Hall, Lodge]));
        SeenSite seen = Assert.Single(state.Players[0].Knowledge.Sites, seen => seen.Site.Id == away.Id);
        Assert.Equal([Hall, Lodge], seen.Site.Buildings.Intersect([Hall, Lodge]));

        // From now on it is like any other game.
        string file = Save(loaded);
        Campaign again = Open(file);
        for (int turn = 0; turn < 6; turn++)
        {
            Assert.Equal(loaded.State.Hash(), again.State.Hash());
            CampaignTests.PlayRound(loaded);
            CampaignTests.PlayRound(again);
        }

        Assert.Empty(state.Sites[1].UnderWay);
        Assert.Equal(6, state.Sites[1].Buildings.Count);
    }

    /// <summary>
    /// Smiths work for the guilds since the second edition. Whatever stands and whatever is under way stays that, with everything that
    /// it needs first, and nobody pays anything. What they make for the realm stays with the forges, so the only new thing is what
    /// workshops cost every turn.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_game_from_before_the_workshops_gets_them_where_its_smiths_are(bool isOlderThanHalls)
    {
        Campaign campaign = Before();
        (Site capital, Site town, Site away) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        capital.Buildings.AddRange([Smithy, Forges]);
        away.Buildings.Add(Smithy);
        campaign.State.Players[0].Knowledge.Sites.Single(seen => seen.Site.Id == away.Id).Site.Buildings.Add(Smithy);

        // With more people at the forges there would be so many armaments that a few less of them cost nothing.
        capital.Followers = 6;
        capital.UnderWay.Add(new Construction(GreatForge, 1, 9, 150));
        town.UnderWay.Add(new Construction(Smithy, 1, 4, 75));
        campaign.State.Players[0].Goal = new BuildingGoal(town.Id, Forges);
        (int gold, int income) = (campaign.State.Players[0].Gold, campaign.NetIncomeOf(0));

        Campaign loaded = Open(OldFileOf(campaign, isOlderThanHalls ? null : 1));
        CampaignState state = loaded.State;
        Assert.Equal((CampaignState.NewestEdition, gold), (state.Edition, state.Players[0].Gold));
        string[] stands = [Hall, "base:warriors-hall-2", "base:warriors-hall-3", Smithy, "base:weaponsmith", "base:armourer", Forges, "base:weaponsmith-2", "base:armourer-2"];
        Assert.Equal(stands.Order(StringComparer.Ordinal), state.Sites[0].Buildings.Except(["base:barracks", Lodge, Range]).Order(StringComparer.Ordinal));
        Assert.Equal([(GreatForge, 1, 9, 150), ("base:weaponsmith-3", 1, 9, 0), ("base:armourer-3", 1, 9, 0)], state.Sites[0].UnderWay.Select(work => (work.Building, work.Begun, work.Stands, work.Paid)));
        Assert.Equal([(Smithy, 75), ("base:weaponsmith", 0), ("base:armourer", 0)], state.Sites[1].UnderWay.Select(work => (work.Building, work.Paid)));
        Assert.Contains("base:warriors-hall-2", state.Sites[1].Buildings);
        Assert.Equal((2, 2, 0, 0), (loaded.CraftAt(state.Sites[0], GearKind.Weapon), loaded.CraftAt(state.Sites[0], GearKind.Armour), loaded.CraftAt(state.Sites[0], GearKind.Bow), loaded.CraftAt(state.Sites[0], GearKind.Arrows)));
        Assert.Equal(new BuildingGoal("riverside", Forges), state.Players[0].Goal);

        // Rivals get the same, and whoever has seen their town remembers it with everything.
        string[] theirs = ["base:weaponsmith", "base:armourer", "base:warriors-hall-2"];
        Assert.Empty(theirs.Except(state.Sites[2].Buildings));
        Assert.Empty(theirs.Except(state.Players[0].Knowledge.Sites.Single(seen => seen.Site.Id == "away").Site.Buildings));

        // Everything on the way to a building stands before it, as in every town.
        Assert.All(state.Sites, site => Assert.All(site.Buildings.Index(), building => Assert.Empty(Content.LacksOf(Content.Buildings[building.Item], site.Buildings[..building.Index]))));

        // Only the four workshops that stand cost anything, two armaments each.
        string[] all = [.. state.Sites[0].Buildings];
        Assert.Equal(new Goods(Armaments: 4 * 2), Goods.Sum(all.Select(building => Content.Buildings[building].Needs)));
        Assert.True(loaded.NetIncomeOf(0) < income);
        state.Sites[0].Buildings.RemoveAll(building => Content.Buildings[building].Crafts is not null);
        Assert.Equal(income, loaded.NetIncomeOf(0));
        state.Sites[0].Buildings.Clear();
        state.Sites[0].Buildings.AddRange(all);

        // Somebody can tell the player, and no file keeps it.
        Assert.Equal(
            ["capital base:weaponsmith False", "capital base:armourer False", "capital base:weaponsmith-2 False", "capital base:armourer-2 False", "capital base:weaponsmith-3 True", "capital base:armourer-3 True",
                "riverside base:weaponsmith True", "riverside base:armourer True"],
            loaded.CaughtUp.Where(moved => moved.Owner == 0).Select(moved => $"{moved.Site} {moved.Building} {moved.IsUnderWay}"));
        Campaign again = Open(Save(loaded));
        Assert.Empty(again.CaughtUp);
        for (int turn = 0; turn < 6; turn++)
        {
            Assert.Equal(loaded.State.Hash(), again.State.Hash());
            CampaignTests.PlayRound(loaded);
            CampaignTests.PlayRound(again);
        }
    }

    /// <summary>
    /// A village has no guilds. What its smiths could do is not lost: the largest town of its owner has it, if that has no smiths of its
    /// own, and only once for all villages together. Whoever has no town loses it.
    /// </summary>
    [Theory]
    [InlineData(true, false, "base:weaponsmith base:armourer")]
    [InlineData(true, true, "")]
    [InlineData(false, false, "")]
    public void Smiths_of_a_village_move_to_the_largest_town(bool hasTown, bool hasSmiths, string expected)
    {
        Campaign campaign = Before();
        (Site capital, Site town, Site away) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        away.Owner = 0;
        foreach (Site village in new[] { town, away })
        {
            village.Place = "base:village";
            village.Guards.Clear();
            village.Buildings.Clear();
            village.Buildings.Add(Smithy);
        }

        capital.Owner = hasTown ? 0 : 1;
        capital.Buildings.AddRange(hasSmiths ? [Hall, "base:warriors-hall-2", "base:warriors-hall-3", Smithy, "base:weaponsmith", "base:armourer", Forges] : [Hall]);
        campaign.State.Players[0].Knowledge.Sites.Clear();
        Campaign loaded = Open(OldFileOf(campaign, edition: 1));
        Assert.Equal([Smithy], loaded.State.Sites[1].Buildings);
        Assert.Equal([Smithy], loaded.State.Sites[2].Buildings);
        Assert.Equal(expected, string.Join(' ', loaded.CaughtUp.Where(moved => !moved.Building.EndsWith("-2", StringComparison.Ordinal)).Select(moved => moved.Building)));
        Assert.All(loaded.CaughtUp, moved => Assert.Equal("capital", moved.Site));
        Assert.Equal(expected.Length > 0, loaded.State.Sites[0].Buildings.Contains("base:warriors-hall-2") && !hasSmiths);
    }

    /// <summary>
    /// A game that the last version without guildhalls has written on turn 17, after orders of its own: a capital where the circles and
    /// a drill ground go on, a town that was a village and has only stables and a practice yard, and the capital of a rival that the
    /// player has seen.
    /// </summary>
    [Fact]
    public void A_file_of_the_last_version_without_halls_can_still_be_played()
    {
        string old = Path.Combine(Folders.OldSaves, "before-guildhalls.json");
        Assert.DoesNotContain("edition", File.ReadAllText(old), StringComparison.Ordinal);
        (MapFile map, Campaign campaign) = SaveFile.Load(old, Content);
        CampaignState state = campaign.State;
        Assert.Equal((17, 200, CampaignState.NewestEdition), (state.Turn, state.Players[0].Gold, state.Edition));
        Assert.Equal([Hall, "base:barracks", Lodge, Range, Tower, Library, "base:summoning-circle", "base:tamers"], state.Sites[0].Buildings);
        Assert.Equal(["base:larger-circle", "base:drill-ground"], state.Sites[0].UnderWay.Select(work => work.Building));
        Assert.Equal([Lodge, "base:practice-yard", Hall, Stables], state.Sites[1].Buildings);
        Assert.Equal([Coursers, Range], state.Sites[1].UnderWay.Select(work => work.Building));
        Assert.Equal([Hall, Lodge], state.Sites[2].Buildings.Intersect([Hall, Lodge]));
        Assert.Equal([Hall, Lodge], state.Players[0].Knowledge.Sites.Single(seen => seen.Site.Id == "away").Site.Buildings.Intersect([Hall, Lodge]));

        // It goes on for some turns, is written and opened again, and goes on in the same way.
        CampaignTests.PlayRound(campaign);
        string file = Path.Combine(_folder, "again.json");
        SaveFile.Write(file, map, state);
        Campaign again = Open(file);
        for (int turn = 0; turn < 6; turn++)
        {
            Assert.Equal(state.Hash(), again.State.Hash());
            CampaignTests.PlayRound(campaign);
            CampaignTests.PlayRound(again);
        }

        Assert.All(state.Sites, site => Assert.Empty(site.UnderWay));
        Assert.Contains("base:larger-circle", state.Sites[0].Buildings);
        Assert.Contains(campaign.RecruitableTroops(state.Sites[1]), unit => unit.Building == Range);
    }

    /// <summary>
    /// A game that the last version without workshops has written on turn 12, after orders of its own: a capital with two smiths where
    /// the third is under way, a town where the first one is, a village with one, and the capital of a rival with two, which riders
    /// have just seen. Some of the army are better armed, some have consecrated weapons, and one set out of a camp is not worn yet.
    /// </summary>
    [Fact]
    public void A_file_of_the_last_version_without_workshops_can_still_be_played()
    {
        string old = Path.Combine(Folders.OldSaves, "before-workshops.json");
        Assert.Contains("\"edition\": 1", File.ReadAllText(old), StringComparison.Ordinal);
        (MapFile map, Campaign campaign) = SaveFile.Load(old, Content);
        CampaignState state = campaign.State;
        (Site home, Site riverside, Site brook, Site away) = (SiteOf("home"), SiteOf("riverside"), SiteOf("brook"), SiteOf("away"));
        Assert.Equal((12, 2081, CampaignState.NewestEdition), (state.Turn, state.Players[0].Gold, state.Edition));
        Assert.Equal("warriors-hall thieves-hall barracks range smithy warriors-hall-2 weaponsmith armourer town-temple weaponsmiths weaponsmith-2 armourer-2 warriors-hall-3", Standing(home));
        Assert.Equal([(GreatForge, 18, 150), ("base:weaponsmith-3", 18, 0), ("base:armourer-3", 18, 0)], home.UnderWay.Select(work => (work.Building, work.Stands, work.Paid)));
        Assert.Equal("warriors-hall thieves-hall barracks range warriors-hall-2", Standing(riverside));
        Assert.Equal([(Smithy, 14, 75), ("base:weaponsmith", 14, 0), ("base:armourer", 14, 0)], riverside.UnderWay.Select(work => (work.Building, work.Stands, work.Paid)));
        Assert.Equal("smithy", Standing(brook));
        Assert.Equal("warriors-hall thieves-hall barracks range smithy warriors-hall-2 weaponsmith armourer weaponsmiths weaponsmith-2 armourer-2", Standing(away));
        Assert.Equal(away.Buildings, state.Players[0].Knowledge.Sites.Single(seen => seen.Site.Id == away.Id).Site.Buildings);
        Assert.Equal(new BuildingGoal(riverside.Id, Forges), state.Players[0].Goal);
        Assert.Equal(["home True", "riverside True"], campaign.CaughtUp.Where(moved => moved is { Owner: 0, IsUnderWay: true }).Select(moved => $"{moved.Site} {moved.IsUnderWay}").Distinct());

        // One number has become one for each kind, and says the same.
        Assert.Equal([new Kit(1, WeaponShape.Axe, Grip.Shield, 1), new Kit(2), new Kit(2, WeaponShape.Sword, Grip.BothHands), new Kit(0, Blessing: 1)], ((int[])[3, 4, 5, 6]).Select(id => campaign.FindSquad(id)!.Kit));
        Assert.Equal(new NewSet(6, new Kit(1, WeaponShape.Axe, Grip.BothHands)), Assert.Single(state.Players[0].NewSets));

        // It goes on for some turns, is written and opened again, and goes on in the same way.
        CampaignTests.PlayRound(campaign);
        Kit riders = campaign.FindSquad(6)!.Kit!;
        Assert.Equal((1, 1, 1), (riders.StepsOf(GearKind.Weapon), riders.StepsOf(GearKind.Armour), riders.Blessing));
        string file = Path.Combine(_folder, "again.json");
        SaveFile.Write(file, map, state);
        Campaign again = Open(file);
        for (int turn = 0; turn < 6; turn++)
        {
            Assert.Equal(state.Hash(), again.State.Hash());
            CampaignTests.PlayRound(campaign);
            CampaignTests.PlayRound(again);
        }

        Assert.Equal((3, 3, 1, 1), (campaign.CraftAt(home, GearKind.Weapon), campaign.CraftAt(home, GearKind.Armour), campaign.CraftAt(riverside, GearKind.Weapon), campaign.CraftAt(riverside, GearKind.Armour)));

        Site SiteOf(string id) => state.Sites.Single(site => site.Id == id);

        static string Standing(Site site) => string.Join(' ', site.Buildings.Select(building => building["base:".Length..]));
    }

    /// <summary>What is under way and has to stand for something else is there at once, and nobody aims at it any more.</summary>
    [Fact]
    public void What_has_to_stand_first_is_no_longer_under_way()
    {
        Campaign campaign = Before();
        Site capital = campaign.State.Sites[0];
        capital.UnderWay.AddRange([new Construction(Tower, 1, 5, 75), new Construction(Library, 1, 4, 75)]);
        campaign.State.Players[0].Goal = new BuildingGoal(capital.Id, Tower);
        Campaign loaded = Open(OldFileOf(campaign));
        Assert.Contains(Tower, loaded.State.Sites[0].Buildings);
        Assert.Equal([Library], loaded.State.Sites[0].UnderWay.Select(work => work.Building));
        Assert.Null(loaded.State.Players[0].Goal);
    }

    /// <summary>Whatever is missing later is a mistake, or the wish of whoever has made the map, and nobody gets it for nothing.</summary>
    [Fact]
    public void It_happens_only_once()
    {
        Campaign campaign = Before();
        Assert.Equal(CampaignState.NewestEdition, campaign.State.Edition);
        Campaign loaded = Open(Save(campaign));
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.DoesNotContain(Hall, loaded.State.Sites[0].Buildings);
    }

    [Fact]
    public void Old_and_new_games_that_make_no_sense_are_still_refused()
    {
        Campaign campaign = Before();
        campaign.State.Sites[0].Buildings.Add("test:nothing");
        Refuse("the same building twice, or one that", OldFileOf(campaign));
        campaign.State.Sites[0].Buildings.Remove("test:nothing");
        campaign.State.Edition = CampaignState.NewestEdition + 1;
        Refuse("it comes from a newer version of the game", Save(campaign));

        void Refuse(string reason, string file) => Assert.Contains(reason, Assert.Throws<ContentException>(() => Open(file)).Message, StringComparison.Ordinal);
    }

    private static Campaign Open(string file) => SaveFile.Load(file, Content).Campaign;

    /// <summary>A capital, a town with a counting house and stables, and the capital of a rival, as they were before there were halls. The player remembers that one.</summary>
    private static Campaign Before()
    {
        Campaign campaign = Map().StartCampaign(Content, seed: 1, humanStart: 0);
        (Site capital, Site town, Site away) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        (capital.Owner, town.Owner, away.Owner, campaign.State.Players[0].Gold) = (0, 0, 1, 1000);
        campaign.State.Sites.ForEach(site => site.Buildings.RemoveAll(building => building is Hall or Lodge));
        town.Buildings.Clear();
        town.Buildings.AddRange([House, Stables]);

        // Somebody looks at the other capital, and goes home.
        Army army = campaign.State.Armies.Single(army => army.Owner == 0);
        GridPoint home = army.Position;
        army.Position = campaign.Map.Grid.Offset(away.Position, new GridPoint(2, 0));
        Assert.True(campaign.Execute(new SetGoal(null)).IsDone);
        army.Position = home;
        Assert.True(campaign.Execute(new SetGoal(null)).IsDone);
        Assert.Contains(campaign.State.Players[0].Knowledge.Sites, seen => seen.Site.Id == away.Id);
        return campaign;
    }

    /// <summary>What a game of today looks like in a file of an older build.</summary>
    /// <param name="edition">The edition of its content, or null for one that knew nothing of editions.</param>
    private string OldFileOf(Campaign campaign, int? edition = null)
    {
        string file = Save(campaign);
        JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
        Assert.True(save["state"]!.AsObject().Remove("edition"));
        if (edition is { } number)
        {
            save["state"]!["edition"] = number;
        }

        File.WriteAllText(file, save.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return file;
    }

    private string Save(Campaign campaign)
    {
        string file = Path.Combine(_folder, $"{Guid.NewGuid():N}.json");
        SaveFile.Write(file, Map(), campaign.State);
        return file;
    }

    private static MapFile Map() => CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28) with
    {
        Sites =
        [
            new MapSite("capital", "base:capital", "Capital", 8, 16, 0, []),
            new MapSite("riverside", "base:town", "Riverside", 14, 16, 0, []),
            new MapSite("away", "base:capital", "Away", 32, 16, 0, []),
        ],
    };
}
