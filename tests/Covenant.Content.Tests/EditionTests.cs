using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using static Covenant.Content.Tests.GuildContent;

namespace Covenant.Content.Tests;

/// <summary>What games get that began before the content changed. The rules are in docs/design/settlements.md, "What a building needs".</summary>
public sealed class EditionTests : IDisposable
{
    private const string House = "base:counting-house";
    private const string Stables = "base:stables";
    private const string Coursers = "base:coursers";
    private const string Range = "base:range";
    private const string Library = "base:library";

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

    /// <summary>What a game of today looks like in a file of a build that knew nothing of editions.</summary>
    private string OldFileOf(Campaign campaign)
    {
        string file = Save(campaign);
        JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
        Assert.True(save["state"]!.AsObject().Remove("edition"));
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
