using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Which town teaches those who cast, and when. The rules are in docs/design/settlements.md, "Who learns in a library".</summary>
public sealed class TownLibraryTests : IDisposable
{
    private const string Mage = "base:mage";
    private const string Tower = "base:mages-tower";
    private const string Library = "base:library";
    private const string Larger = "base:larger-library";

    private static readonly GameContent Content = TestContent.WithoutSkills;
    private static readonly SquadSpec Soldiers = new("base:heavy-infantry");

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-library-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Two mages of one army who come from two towns fight side by side, and each of them has spells and mana of their own.</summary>
    [Fact]
    public void Everybody_who_casts_knows_what_the_town_that_they_come_from_teaches()
    {
        Campaign campaign = Start([Soldiers]);
        (Site first, Site second) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        first.Buildings.AddRange([Tower, Library]);
        second.Buildings.Add(Tower);
        (Squad scholar, Squad novice) = (Recruit(campaign, first), Recruit(campaign, second));
        Assert.Equal((first.Id, second.Id), (scholar.HomeTown, novice.HomeTown));
        Assert.Equal((first, second), (campaign.HomeOf(scholar), campaign.HomeOf(novice)));
        Assert.Equal([null, Library, Library], SpellsOf(campaign, scholar).Select(spell => spell.Building).Order(StringComparer.Ordinal));
        Assert.Equal([null], SpellsOf(campaign, novice).Select(spell => spell.Building));
        Assert.All(SpellsOf(campaign, scholar), spell => Assert.Contains("base:order", spell.Faiths));

        // They meet somewhere else, and stay who they are. Whoever casts nothing knows nothing.
        Army army = campaign.State.Armies.Single(army => army.Squads.Contains(scholar));
        campaign.State.Armies.RemoveAll(other => other.Owner == 0 && other != army);
        army.Squads.Clear();
        army.Squads.AddRange([scholar, novice, Squad.Fresh(Content, campaign.State.TakeId(), Soldiers.Unit, level: 1)]);
        army.Position = new GridPoint(24, 4);
        Encounter forecast = campaign.ViewOf(0).EncounterAt(new GridPoint(28, 4), army.Squads, attacker: 0);
        foreach (IReadOnlyList<SquadSetup> side in (IReadOnlyList<SquadSetup>[])[forecast.Attackers, campaign.EncounterAt(new GridPoint(28, 4), army.Squads, attacker: 0).Attackers])
        {
            Assert.Equal([SpellsOf(campaign, scholar), SpellsOf(campaign, novice), []], side.Select(squad => squad.Spells));
        }

        Assert.Empty(campaign.SpellsOf(0, army.Squads[2]));
        Assert.Null(campaign.HomeOf(army.Squads[2]));
    }

    /// <summary>Word of a new book reaches them on the march, on the day on which the library is ready, and so does the mana that it lends.</summary>
    [Fact]
    public void A_library_that_is_built_later_teaches_them_wherever_they_are()
    {
        Campaign campaign = Start([Soldiers]);
        (Site first, Site second) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        first.Buildings.AddRange([Tower, Library]);
        second.Buildings.Add(Tower);
        (Squad away, Squad other) = (Recruit(campaign, first), Recruit(campaign, second));
        campaign.State.Armies.Single(army => army.Squads.Contains(away)).Position = new GridPoint(20, 30);
        int mana = Content.Units[Mage].Mana + Content.Buildings[Tower].Mana;
        Assert.Equal((mana, mana), (campaign.FullMana(0, away), campaign.FullMana(0, other)));
        Assert.True(campaign.Execute(new ConstructBuilding(first.Id, Larger)).IsDone);
        for (int turn = 1; turn < Content.Buildings[Larger].Turns; turn++)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Equal((mana, 3), (away.Mana, SpellsOf(campaign, away).Count));
        }

        CampaignTests.PlayRound(campaign);
        Assert.Equal((mana + Content.Buildings[Larger].Mana, 5), (away.Mana, SpellsOf(campaign, away).Count));
        Assert.Equal((mana, 1), (other.Mana, SpellsOf(campaign, other).Count));
        Assert.Equal([Tower, Library, Larger], away.Taught);
    }

    /// <summary>While somebody else has their town they learn nothing new there. Once it is back, they do.</summary>
    [Fact]
    public void Nobody_forgets_what_they_know_when_the_town_is_damaged_or_lost()
    {
        Campaign campaign = Start([Soldiers]);
        Site first = campaign.State.Sites[0];
        first.Buildings.AddRange([Tower, Library]);
        Squad mage = Recruit(campaign, first);
        Army army = campaign.State.Armies.Single(army => army.Squads.Contains(mage));
        army.Position = new GridPoint(20, 30);
        (int mana, SpellDef[] spells) = (campaign.FullMana(0, mage), [.. SpellsOf(campaign, mage)]);

        (first.Rests, first.IsResting) = (3, true);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((mana, first.Id), (mage.Mana, mage.HomeTown));
        Assert.Equal(spells, SpellsOf(campaign, mage));

        first.Owner = 1;
        first.Buildings.Clear();
        first.Buildings.AddRange([Tower, Larger]);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((mana, first.Id), (mage.Mana, mage.HomeTown));
        Assert.Equal(spells, SpellsOf(campaign, mage));

        // Another town is no home for somebody who has one.
        army.Position = campaign.State.Sites[1].Position;
        CampaignTests.PlayRound(campaign);
        Assert.Equal(first.Id, mage.HomeTown);

        first.Owner = 0;
        CampaignTests.PlayRound(campaign);
        Assert.Equal((mana + Content.Buildings[Larger].Mana, spells.Length + 2), (mage.Mana, SpellsOf(campaign, mage).Count));
    }

    /// <summary>A town that a rival takes stays the home of its mages, also in what their player can see. So a card never says that they have none.</summary>
    [Fact]
    public void A_player_knows_which_town_their_mages_have_lost()
    {
        Campaign campaign = Start([Soldiers]);
        Site first = campaign.State.Sites[0];
        first.Buildings.AddRange([Tower, Library]);
        Squad mage = Recruit(campaign, first);
        campaign.State.Armies.Single(army => army.Squads.Contains(mage)).Position = new GridPoint(20, 30);
        campaign.Execute(new EndTurn());
        Army rival = campaign.State.Armies.Single(army => army.Owner == 1);
        rival.Position = new GridPoint(first.Position.X + 1, first.Position.Y);
        first.Guards.Clear();
        first.Home.Clear();
        Assert.Contains(campaign.Execute(new MoveArmy(rival.Id, first.Position)).Events, happened => happened is SiteTaken);
        Site? home = campaign.ViewOf(0).HomeOf(mage);
        Assert.Equal((first.Id, 1), (home?.Id, home?.Owner));
    }

    /// <summary>
    /// Whoever joins in a village, is freed or was hired on the road comes from nowhere. The first town of their side in which they are at the
    /// end of a turn is theirs, and no other one after that. A village teaches nobody, and neither does the town of a rival.
    /// </summary>
    [Fact]
    public void Whoever_has_no_town_takes_the_first_one_in_which_they_end_a_turn()
    {
        Campaign campaign = Start([Soldiers]);
        (Site first, Site second, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        first.Buildings.AddRange([Tower, Library]);
        second.Buildings.Add(Tower);
        Squad mage = Recruit(campaign, village);
        Assert.Equal((default(string), 0), (mage.HomeTown, mage.Taught.Count));
        Assert.Single(SpellsOf(campaign, mage));
        CampaignTests.PlayRound(campaign);
        Assert.Equal((default(string), Content.Units[Mage].Mana), (mage.HomeTown, mage.Mana));

        Army army = campaign.State.Armies.Single(army => army.Squads.Contains(mage));
        army.Position = second.Position;
        Assert.True(campaign.Execute(new SetGoal(null)).IsDone);
        Assert.Null(mage.HomeTown);
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Assert.Equal(second.Id, mage.HomeTown);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(Content.Units[Mage].Mana + Content.Buildings[Tower].Mana, mage.Mana);

        army.Position = first.Position;
        CampaignTests.PlayRound(campaign);
        Assert.Equal(second.Id, mage.HomeTown);
        Assert.Single(SpellsOf(campaign, mage));
    }

    /// <summary>They set out from there, so they belong there, also when the player marches off at once.</summary>
    [Fact]
    public void The_first_army_comes_from_the_capital()
    {
        MapFile map = MapGenerator.Generate(Content, new MapSettings(MapSettings.SizeFor(players: 2), Content.ReadyMadeFactions()), seed: 1);
        map = map with { Starts = [.. map.Starts.Select(start => start with { Squads = [new SquadSpec(Mage), .. start.Squads] })] };
        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: 0);
        for (int player = 0; player < 2; player++)
        {
            Site capital = campaign.State.Sites.Single(site => site.Owner == player);
            Squad mage = campaign.State.Armies.Single(army => army.Owner == player).Squads[0];
            Assert.Equal((capital.Position, capital.Id), (campaign.State.Starts[player], mage.HomeTown));
            capital.Buildings.Add(Tower);
            CampaignTests.PlayRound(campaign);
            Assert.Contains(Tower, mage.Taught);
        }
    }

    /// <summary>In the temple they hear what has been built at home since they fell.</summary>
    [Fact]
    public void Whoever_comes_back_from_the_dead_knows_what_they_knew()
    {
        Campaign campaign = Start([Soldiers]);
        (Site first, Site second) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        first.Buildings.AddRange([Tower, Library]);
        second.Buildings.Add("base:town-temple");
        Squad mage = Recruit(campaign, first);
        campaign.State.Armies.ForEach(army => army.Squads.Remove(mage));
        campaign.State.Armies.RemoveAll(army => army.Squads.Count == 0);
        mage.FigureHealth.Clear();
        campaign.State.Players[0].Fallen.Add(new FallenHero(1, mage));
        CampaignTests.PlayRound(campaign);
        first.Buildings.Add(Larger);
        Assert.True(campaign.Execute(new BringBackHero(second.Id, mage.Id)).IsDone);
        Assert.Equal((first.Id, 5), (mage.HomeTown, SpellsOf(campaign, mage).Count));
        CampaignTests.PlayRound(campaign);
        Assert.Equal((first.Id, campaign.FullMana(0, mage)), (mage.HomeTown, mage.Mana));
        Assert.Equal([Tower, Library, Larger], mage.Taught);
    }

    /// <summary>No squad of the open set stands guard and casts, but one of a pack can. The town whose guilds train them is theirs.</summary>
    [Fact]
    public void Guards_who_cast_come_from_the_town_that_trains_them()
    {
        FrozenDictionary<string, UnitDef> units = Content.Units.Values
            .Select(unit => unit.TakesFollower && unit.Role != UnitRole.Champion ? unit with { Mana = 50 } : unit).ToFrozenDictionary(unit => unit.Id);
        Campaign campaign = Start([Soldiers], Content with { Units = units });
        (Site first, Site village) = (campaign.State.Sites[0], campaign.State.Sites[2]);
        first.Buildings.AddRange([Tower, Library]);
        campaign.State.Sites[1].Followers = 0;
        village.Guards.Clear();
        UnitDef guard = campaign.GuardsOffered(first, village)[0];
        Assert.True(campaign.Execute(new SendFollowers(first.Id, village.Id, 1, guard.Id)).IsDone);
        for (int turn = 0; turn < 20 && village.Guards.Count == 0; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.All(village.Guards, squad => Assert.Equal((first.Id, 3), (squad.HomeTown, campaign.SpellsOf(0, squad).Count)));
        Assert.NotEmpty(village.Guards);
    }

    /// <summary>A view only has what its player can know. As before, somebody else's mage could know all that the player has seen in the places of their side.</summary>
    [Fact]
    public void Nobody_can_tell_from_which_town_the_mage_of_a_rival_comes()
    {
        Campaign campaign = Start([Soldiers]);
        Site away = campaign.State.Sites[3];
        away.Buildings.AddRange([Tower, Library]);
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Squad mage = Recruit(campaign, away);
        Army army = campaign.State.Armies.Single(army => army.Squads.Contains(mage));
        army.Position = new GridPoint(6, 5);
        CampaignTests.PlayRound(campaign);

        PlayerView view = campaign.ViewOf(0);
        Squad seen = view.FindArmy(army.Id)!.Squads.Single(squad => squad.Id == mage.Id);
        Assert.Equal((default(string), 0, mage.Mana), (seen.HomeTown, seen.Taught.Count, seen.Mana));
        Assert.Equal((1, Content.Units[Mage].Mana), (view.SpellsOf(1, seen).Count, view.FullMana(1, seen)));
        Assert.Equal(away.Id, mage.HomeTown);
        Assert.All(campaign.State.RememberedArmies().SelectMany(remembered => remembered.Squads), squad => Assert.Null(squad.HomeTown));

        // Once somebody has looked at their town, the player knows what stands there.
        campaign.State.Armies.First(own => own.Owner == 0).Position = campaign.Map.Grid.Offset(away.Position, new GridPoint(2, 0));
        Assert.True(campaign.Execute(new SetGoal(null)).IsDone);
        view = campaign.ViewOf(0);
        Assert.Equal((3, campaign.FullMana(1, mage)), (view.SpellsOf(1, seen).Count, view.FullMana(1, seen)));

        // Their owner knows it, of course.
        Assert.Equal(mage.Taught, campaign.ViewOf(1).FindArmy(army.Id)!.Squads.Single(squad => squad.Id == mage.Id).Taught);
    }

    [Fact]
    public void A_saved_game_has_all_of_it_and_a_broken_one_is_refused()
    {
        Campaign campaign = Start([Soldiers]);
        Site first = campaign.State.Sites[0];
        first.Buildings.AddRange([Tower, Library]);
        Squad mage = Recruit(campaign, first);
        Campaign loaded = Open(Save(campaign));
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Squad same = loaded.FindSquad(mage.Id)!;
        Assert.Equal((first.Id, 3), (same.HomeTown, SpellsOf(loaded, same).Count));

        // What they know is a part of the game, so two games that differ in it are not the same.
        ulong hash = campaign.State.Hash();
        mage.Taught.Remove(Library);
        Assert.NotEqual(hash, campaign.State.Hash());

        foreach ((string? town, string[] taught) in ((string?, string[])[])[("nowhere", [Tower]), (first.Id, ["test:nothing"]), (first.Id, [Tower, Tower])])
        {
            mage.HomeTown = town;
            mage.Taught.Clear();
            mage.Taught.AddRange(taught);
            Assert.Contains("has learned in a town that does not exist", Assert.Throws<ContentException>(() => Open(Save(campaign))).Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Until edition 4 every library was there for the whole realm. Nobody loses a spell or any mana by that, and all of them come from the
    /// capital, or from the first town that is left.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void In_a_game_from_before_everybody_keeps_what_they_know(bool hasCapital)
    {
        Campaign campaign = Start([new SquadSpec(Mage), Soldiers]);
        (Site first, Site capital) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        campaign.State.Starts[0] = capital.Position;
        capital.Owner = hasCapital ? 0 : 1;
        first.Buildings.AddRange([Tower, Library, Larger]);
        Squad mage = campaign.State.Armies[0].Squads[0];
        campaign.State.Players[0].Fallen.Add(new FallenHero(1, new Squad { Id = campaign.State.TakeId(), Unit = Mage, FigureHealth = [] }));

        // Such a file says nothing of any town.
        JsonNode save = JsonNode.Parse(File.ReadAllText(Save(campaign)))!;
        save["state"]!["edition"] = 3;
        Forget(save);
        string file = Path.Combine(_folder, "old.json");
        File.WriteAllText(file, save.ToJsonString());

        Campaign loaded = Open(file);
        Assert.Equal(CampaignState.NewestEdition, loaded.State.Edition);
        foreach (Squad squad in (Squad[])[loaded.FindSquad(mage.Id)!, loaded.State.Players[0].Fallen[0].Hero])
        {
            Assert.Equal((hasCapital ? capital.Id : first.Id, 5), (squad.HomeTown, SpellsOf(loaded, squad).Count));
            Assert.Equal(Content.Units[Mage].Mana + Content.Buildings[Tower].Mana + Content.Buildings[Larger].Mana, loaded.FullMana(0, squad));
        }

        Assert.Equal((default(string), 0), (loaded.State.Armies[0].Squads[1].HomeTown, loaded.State.Armies[0].Squads[1].Taught.Count));
        Assert.Equal(loaded.State.Hash(), Open(Save(loaded)).State.Hash());

        // From then on it is like any other game: what is built in the town that they come from teaches them, and nothing else.
        Site home = hasCapital ? loaded.State.Sites[1] : loaded.State.Sites[0];
        Site other = hasCapital ? loaded.State.Sites[0] : loaded.State.Sites[1];
        other.Buildings.Add("base:great-library");
        CampaignTests.PlayRound(loaded);
        Assert.Equal(5, SpellsOf(loaded, loaded.FindSquad(mage.Id)!).Count);
        home.Buildings.Add("base:great-library");
        CampaignTests.PlayRound(loaded);
        Assert.Equal(6, SpellsOf(loaded, loaded.FindSquad(mage.Id)!).Count);

        static void Forget(JsonNode? node)
        {
            if (node is JsonObject record)
            {
                record.Remove("homeTown");
                record.Remove("taught");
                record.ToList().ForEach(entry => Forget(entry.Value));
            }
            else if (node is JsonArray list)
            {
                list.ToList().ForEach(Forget);
            }
        }
    }

    /// <summary>The computer does not care where its army stands: whoever casts comes from the town that teaches the most.</summary>
    [Fact]
    public void The_computer_hires_those_who_cast_where_they_learn()
    {
        foreach (int teaching in (int[])[0, 1])
        {
            Campaign campaign = Start([new SquadSpec("base:captain"), Soldiers]);
            campaign.GiveGold(0, 5000);
            campaign.State.Sites[0].Buildings.Add(Tower);
            campaign.State.Sites[1].Buildings.Add(Tower);
            campaign.State.Sites[teaching].Buildings.Add(Library);
            SquadRecruited[] casters = [.. CampaignAi.PlayTurn(campaign).OfType<SquadRecruited>().Where(recruited => Content.Units[recruited.Unit].Mana > 0)];
            Assert.NotEmpty(casters);
            Assert.All(casters, recruited => Assert.Equal(campaign.State.Sites[teaching].Id, recruited.Site));
        }
    }

    /// <summary>All libraries of the computer stand in the town from which its mages come, however rich it is, and none of them stands twice.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_computer_builds_one_set_of_libraries_where_its_mages_come_from(int teaching)
    {
        OpponentRules opponent = Content.Rules.Opponent with { BuildingOdds = FixedMath.Whole };
        Campaign campaign = Start([new SquadSpec("base:captain"), .. Enumerable.Repeat(Soldiers, 9)], Content with { Rules = Content.Rules with { Opponent = opponent } });
        campaign.State.Sites[teaching].Buildings.AddRange([Tower, Library]);

        // Nobody whom it could beat keeps it from building.
        campaign.State.Armies.Where(army => army.Owner == 1).SelectMany(army => army.Squads).ToList().ForEach(squad => squad.Level = 60);
        List<(string Site, string Building)> built = [];
        for (int step = 0; step < 150 && campaign.State.Turn <= 40 && campaign.State.Winner is null; step++)
        {
            if (campaign.State.ActivePlayer != 0)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            campaign.GiveGold(0, 10_000);
            built.AddRange(CampaignAi.PlayTurn(campaign).OfType<BuildingBegan>().Where(began => began.Building is not null).Select(began => (began.Site, began.Building!)));
        }

        (string Site, string Building)[] libraries = [.. built.Where(began => Content.Spells.Values.Any(spell => spell.Building == began.Building))];
        Assert.NotEmpty(libraries);
        Assert.All(libraries, began => Assert.Equal(campaign.State.Sites[teaching].Id, began.Site));
        Assert.Equal(libraries.Length, libraries.Select(began => began.Building).Distinct().Count());
    }

    private static IReadOnlyList<SpellDef> SpellsOf(Campaign campaign, Squad squad) => campaign.SpellsOf(0, squad);

    /// <summary>The player to move hires a mage at a place, with the gold for it.</summary>
    private static Squad Recruit(Campaign campaign, Site site)
    {
        campaign.GiveGold(campaign.State.ActivePlayer, 10_000);
        SquadRecruited recruited = Assert.Single(campaign.Execute(new RecruitSquad(site.Id, Mage)).Events.OfType<SquadRecruited>());
        return campaign.FindSquad(recruited.Squad)!;
    }

    private string Save(Campaign campaign)
    {
        string file = Path.Combine(_folder, "game.save.json");
        SaveFile.Write(file, Map([Soldiers]), campaign.State);
        return file;
    }

    private static Campaign Open(string file) => SaveFile.Load(file, Content).Campaign;

    private static MapFile Map(SquadSpec[] squads) => CampaignTests.Duel(squads, [new SquadSpec("base:warlord")], distance: 24) with
    {
        Sites =
        [
            new MapSite("first", "base:capital", "First town", 4, 12, 0, []),
            new MapSite("second", "base:capital", "Second town", 16, 12, 0, []),
            new MapSite("village", "base:village", "Village", 6, 20, 0, []),
            new MapSite("away", "base:capital", "Away", 30, 36, 0, []),
        ],
    };

    /// <summary>The first player owns two towns and a village, and the second one a town far away.</summary>
    private static Campaign Start(SquadSpec[] squads, GameContent? content = null)
    {
        Campaign campaign = Map(squads).StartCampaign(content ?? Content, seed: 1, humanStart: 0);
        foreach (Site site in campaign.State.Sites)
        {
            site.Owner = site.Id == "away" ? 1 : 0;
            site.People = campaign.State.Players[site.Owner].Faction;
            site.Followers = 5;
        }

        return campaign;
    }
}
