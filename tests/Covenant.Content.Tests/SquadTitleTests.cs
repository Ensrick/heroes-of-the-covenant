using System.Collections.Frozen;
using System.Text.Json.Nodes;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Which people gives a squad its title, wherever it has come from. See docs/design/titles-and-texts.md.</summary>
public sealed class SquadTitleTests : IDisposable
{
    private const string Celts = "base:celtic";
    private const string Archer = "base:archer";
    private const string Own = "Of the ruler";
    private const string Theirs = "Of the Celts";

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);
    private static readonly FactionDef Order = Base.Factions["base:order"];

    /// <summary>Everybody has a title from the culture of Order, and another one from that of the Celts.</summary>
    private static readonly GameContent Content = Base with
    {
        Lore = Base.Units.Values.Select(unit => unit.Type ?? unit.Id).Distinct()
            .SelectMany(unit => (LoreDef[])[new(Order.Culture, Unit: unit, Title: Own), new(Celts, Unit: unit, Title: Theirs)]).ToFrozenDictionary(LoreKey.Of),
    };

    private readonly string _file = Path.GetTempFileName();

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void Recruits_and_guards_keep_the_people_of_their_town()
    {
        (Campaign campaign, _) = Start();
        (Site town, Site home) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        UnitDef archer = Content.Units[Archer];
        Assert.Equal((Theirs, Own), (campaign.TitleOf(archer, town), campaign.TitleOf(archer, home)));

        Squad foreign = Recruit(campaign, town);
        Squad own = Recruit(campaign, home);
        Assert.Equal((Celts, null, Theirs, Own), (foreign.Culture, own.Culture, campaign.TitleOf(foreign, 0), campaign.TitleOf(own, 0)));

        // Followers from home whom the guilds of the town train are of the town.
        UnitDef guard = campaign.GuardsOffered(home, town)[0];
        Assert.Equal(Theirs, campaign.TitleOfGuard(home, town, guard));
        (home.Followers, town.Followers) = (5, 0);
        Assert.True(campaign.Execute(new SendFollowers(home.Id, town.Id, 1, guard.Id)).IsDone);
        Assert.Equal([Theirs], campaign.TitlesOfGuardsComingTo(town));
        Assert.Equal([Theirs], campaign.TitlesOf(Assert.Single(campaign.WaysOf(0))));
        for (int turn = 0; turn < 20 && town.Guards.Count == 0; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal((Celts, Theirs), (town.Guards[0].Culture, campaign.TitleOf(town.Guards[0], 0, town)));
    }

    /// <summary>Where nobody rules, whoever defends a town belongs to its people. Bands and the creatures of a lair belong to nobody.</summary>
    [Fact]
    public void Who_follows_nobody_has_a_title_only_from_their_own_town()
    {
        (Campaign campaign, _) = Start();
        (Site town, UnitDef archer) = (campaign.State.Sites[0], Content.Units[Archer]);
        Squad squad = Squad.Fresh(Content, campaign.State.TakeId(), Archer, level: 1);
        Assert.Equal((Theirs, archer.Name), (campaign.TitleOf(squad, Player.Nobody, town), campaign.TitleOf(squad, Player.Nobody)));
        Assert.Equal(Own, campaign.TitleOf(squad, 0, town));
    }

    /// <summary>They were nobody's people before, and so they stay, whoever pays for them.</summary>
    [Fact]
    public void Mercenaries_and_captives_belong_to_no_people()
    {
        (Campaign campaign, _) = Start();
        Squad stranger = Squad.Fresh(Content, campaign.State.TakeId(), Archer, level: 1, culture: Squad.OfNoPeople);
        Assert.Equal(Content.Units[Archer].Name, campaign.TitleOf(stranger, 0));
        for (int turn = 0; turn < 60 && !campaign.State.Travellers.Exists(traveller => traveller.Squads.Count > 0); turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Squad[] hired = [.. campaign.State.Travellers.SelectMany(traveller => traveller.Squads)];
        Assert.NotEmpty(hired);
        Assert.All(hired, squad => Assert.Equal((Squad.OfNoPeople, Content.Units[squad.Unit].Name), (squad.Culture, campaign.TitleOf(squad, 0))));
    }

    /// <summary>A record about everybody of a kind counts for them all the same.</summary>
    [Fact]
    public void A_record_that_names_no_people_is_for_strangers_too()
    {
        (Campaign campaign, _) = Start(Base with { Lore = new LoreDef[] { new(Unit: Archer, Title: "Anybody"), new(Order.Culture, Unit: Archer, Title: Own) }.ToFrozenDictionary(LoreKey.Of) });
        Squad stranger = Squad.Fresh(campaign.Content, campaign.State.TakeId(), Archer, level: 1, culture: Squad.OfNoPeople);
        Assert.Equal(("Anybody", Own), (campaign.TitleOf(stranger, 0), campaign.TitleOf(Squad.Fresh(campaign.Content, campaign.State.TakeId(), Archer, level: 1), 0)));
    }

    /// <summary>A saved game keeps it. In one from before, everybody counts as people of their ruler.</summary>
    [Fact]
    public void A_saved_game_knows_the_people_of_everybody()
    {
        (Campaign campaign, MapFile map) = Start(human: 0);
        int foreign = Recruit(campaign, campaign.State.Sites[0]).Id;
        Squad stranger = Squad.Fresh(Content, campaign.State.TakeId(), Archer, level: 1, culture: Squad.OfNoPeople);
        campaign.State.Armies[0].Squads.Add(stranger);
        SaveFile.Write(_file, map, campaign.State);
        Campaign loaded = SaveFile.Load(_file, Content).Campaign;
        Assert.Equal((Celts, Squad.OfNoPeople, campaign.State.Hash()), (loaded.FindSquad(foreign)!.Culture, loaded.FindSquad(stranger.Id)!.Culture, loaded.State.Hash()));

        JsonNode save = JsonNode.Parse(File.ReadAllText(_file))!;
        foreach (JsonNode? squad in save["state"]!["armies"]!.AsArray().SelectMany(army => army!["squads"]!.AsArray()))
        {
            squad!.AsObject().Remove("culture");
        }

        File.WriteAllText(_file, save.ToJsonString());
        Campaign old = SaveFile.Load(_file, Content).Campaign;
        Assert.Equal((Own, Own), (old.TitleOf(old.FindSquad(foreign)!, 0), old.TitleOf(old.FindSquad(stranger.Id)!, 0)));
    }

    /// <summary>No rule asks for it. So a world with titles and one without have the same state, and the computer decides the same.</summary>
    [Fact]
    public void Titles_change_nothing_but_names()
    {
        (Campaign with, _) = Start();
        (Campaign without, _) = Start(Base with { Lore = FrozenDictionary<LoreKey, LoreDef>.Empty });
        for (int turn = 0; turn < 12; turn++)
        {
            CampaignTests.PlayRound(with);
            CampaignTests.PlayRound(without);
        }

        Assert.Equal(without.State.Hash(), with.State.Hash());
    }

    /// <summary>The chronicle has the names of that time, and an event of somebody who is dead still knows who it was.</summary>
    [Fact]
    public void Events_and_the_chronicle_say_the_title()
    {
        (Campaign campaign, _) = Start(human: 0);
        Site town = campaign.State.Sites[0];
        UnitDef hero = campaign.RecruitsAt(town).First(unit => unit.Role == UnitRole.Champion);
        BuildingDef guild = Content.Buildings[hero.Building ?? Content.Districts[hero.District!].Main!];
        town.Buildings.AddRange(Content.NeededFor(guild, town.Buildings).Select(building => building.Id));
        SquadRecruited recruited = Assert.Single(campaign.Execute(new RecruitSquad(town.Id, hero.Id)).Events.OfType<SquadRecruited>());
        ChronicleEntry told = Assert.Single(campaign.State.Players[0].Chronicle.Entries, entry => entry.Kind == ChronicleKind.FirstHero);
        Assert.Equal(Theirs, Assert.Single(told.Units!));

        Squad dead = campaign.FindSquad(recruited.Squad)!;
        campaign.State.Armies.ForEach(army => army.Squads.Remove(dead));
        Assert.Equal(Own, campaign.TitleOf(0, dead.Id, dead.Unit));
        campaign.State.Players[0].Fallen.Add(new FallenHero(1, dead));
        Assert.Equal(Theirs, campaign.TitleOf(0, dead.Id, dead.Unit));
    }

    private static Squad Recruit(Campaign campaign, Site town)
    {
        SquadRecruited recruited = Assert.Single(campaign.Execute(new RecruitSquad(town.Id, Archer)).Events.OfType<SquadRecruited>());
        return campaign.FindSquad(recruited.Squad)!;
    }

    /// <summary>Order rules a town of Celts and one of its own. Archers can join in both.</summary>
    private static (Campaign Campaign, MapFile Map) Start(GameContent? content = null, int? human = null)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 24);
        map = map with
        {
            Starts = [map.Starts[0], map.Starts[1] with { Faction = Order with { Id = "test:celts", Name = "Celts", Culture = Celts } }],
            Sites = [new MapSite("town", "base:town", "Town", 28, 16, 0, []), new MapSite("home", "base:town", "Home", 4, 16, 0, [])],
        };
        Campaign campaign = map.StartCampaign(content ?? Content, seed: 1, humanStart: human);
        foreach (Site site in campaign.State.Sites)
        {
            site.Owner = 0;
            site.Buildings.AddRange(campaign.Content.NeededFor(campaign.Content.Buildings[campaign.Content.Units[Archer].Building!], site.Buildings).Select(building => building.Id));
        }

        campaign.State.Armies[0].Position = new GridPoint(28, 20);
        campaign.GiveGold(0, 10_000);
        return (campaign, map);
    }
}
