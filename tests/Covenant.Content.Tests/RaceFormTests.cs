using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>A race whose troops are other people, or other squads, for some faiths and cultures. See docs/design/factions.md.</summary>
public sealed class RaceFormTests : IDisposable
{
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Archer = "base:archer";
    private const string Riders = "base:heavy-cavalry";
    private const string Captain = "base:captain";
    private const string Elf = "base:elf";
    private const string Human = "base:human";
    private const string Stilt = MarshPack.Stiltfolk;
    private const string Delta = MarshPack.Delta;
    private const string Air = "base:air";
    private const string Earth = "base:earth";
    private const string Tall = "\"form\": \"tall\", \"follows\": [{ \"culture\": \"marsh:delta\", \"faith\": \"base:air\" }]";
    private const string Low = "\"form\": \"low\", \"follows\": [{ \"culture\": \"marsh:delta\" }]";

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A name of its own changes nothing in battle, on the map or about the price.</summary>
    [Fact]
    public void A_form_without_numbers_is_the_usual_version_to_the_letter()
    {
        GameContent content = Marsh();
        foreach (string type in (string[])[Light, Heavy, Archer])
        {
            UnitDef usual = content.Units[$"{Stilt}-{Short(type)}"];
            UnitDef low = content.Units[$"{Stilt}-{Short(type)}-low"];
            Assert.Equal((Stilt, type, "low", "Low Stilter", $"Low Stilter {content.Units[type].Name}"), (low.Race, low.Type, low.Form, low.People, low.Name));
            Assert.Equal((Stilt, type, null, null, $"Stilter {content.Units[type].Name}"), (usual.Race, usual.Type, usual.Form, usual.People, usual.Name));
            Assert.True(low.FightsLike(usual));
            Assert.Equal((usual.Look, usual.Price, usual.Needs, usual.Building), (low.Look, low.Price, low.Needs, low.Building));
        }

        Assert.False(content.Units[$"{Stilt}-heavy-infantry-tall"].FightsLike(content.Units[$"{Stilt}-heavy-infantry"]));
        Assert.False(content.Units[$"{Stilt}-light-infantry-low"].FightsLike(content.Units[$"{Stilt}-archer-low"]));
    }

    /// <summary>Every number that a form names is a share of the type, and all others are those of the usual version, which can have its own.</summary>
    [Fact]
    public void What_a_form_leaves_out_is_that_of_the_usual_version()
    {
        GameContent content = Marsh();
        (UnitDef type, UnitDef usual, UnitDef tall) = (content.Units[Heavy], content.Units[$"{Stilt}-heavy-infantry"], content.Units[$"{Stilt}-heavy-infantry-tall"]);
        Assert.Equal((2, Share(type.Health, 19000), Share(type.Melee.Attack, 19000), Share(type.Mass, 15000)), (tall.Figures, tall.Health, tall.Melee.Attack, tall.Mass));
        Assert.True(tall.FightsLike(usual with { Figures = 2, Health = tall.Health, Melee = tall.Melee, Mass = tall.Mass }));
        Assert.Equal((usual.Look, usual.Melee.IntervalMs, usual.Melee.Offence), (tall.Look, tall.Melee.IntervalMs, tall.Melee.Offence));
        Assert.Equal((type.Price, type.Needs, type.TakesFollower, Share(type.March, 12000)), (tall.Price, tall.Needs, tall.TakesFollower, tall.March));

        // The riders of the race have numbers of their own, and those hold for a form of them too. The general traits come last.
        content = Marsh(MarshPack.Stilters.Replace("\"types\": [\n", """
            "types": [
              { "type": "base:heavy-cavalry", "form": "high", "follows": [{}], "health": 20000, "armour": 5000, "size": 12000 },
            """, StringComparison.Ordinal));
        (type, usual, UnitDef high) = (content.Units[Riders], content.Units[$"{Stilt}-heavy-cavalry"], content.Units[$"{Stilt}-heavy-cavalry-high"]);
        Assert.Equal((2, Share(type.Health, 20000), Share(type.Armour, 5000), usual.Melee, usual.Charge, usual.March), (high.Figures, high.Health, high.Armour, high.Melee, high.Charge, high.March));
        Assert.Equal(("Stilter Heavy Cavalry", (string?)null), (high.Name, high.People));
        Assert.Equal(Share(usual.Look!.Size, 12000), high.Look!.Size);
    }

    /// <summary>The mount of such a form never goes on alone, and its brothers still leave one. A form can also take back what its race says.</summary>
    [Fact]
    public void A_form_can_be_one_with_its_mount()
    {
        GameContent content = Marsh(WithForms("", """
            { "types": ["base:light-cavalry", "base:heavy-cavalry"], "form": "grown", "follows": [{ "culture": "marsh:delta" }], "mountFalls": true }
            """));
        FactionDef heron = Heron(content, Earth);
        foreach (string type in (string[])["base:light-cavalry", Riders])
        {
            UnitDef grown = content.Units[$"{Stilt}-{Short(type)}-grown"];
            Assert.Equal(grown, content.VersionOf(Stilt, type, heron));
            Assert.Equal((false, true, true), (LeavesMount(grown), LeavesMount(content.Units[$"{Stilt}-{Short(type)}"]), LeavesMount(content.Units[type])));
            Assert.Equal(content.Units[$"{Stilt}-{Short(type)}"].Look, grown.Look! with { MountFalls = false });
        }

        content = Marsh(WithForms(", \"mountFalls\": true", """
            { "type": "base:heavy-cavalry", "form": "same", "follows": [{ "culture": "marsh:delta" }] },
            { "type": "base:heavy-cavalry", "form": "loose", "follows": [], "mountFalls": false }
            """));
        Assert.Equal(
            [false, false, true, true],
            ((string[])[$"{Stilt}-heavy-cavalry", $"{Stilt}-heavy-cavalry-same", $"{Stilt}-heavy-cavalry-loose", $"{Stilt}-light-cavalry"]).Select(id => LeavesMount(content.Units[id])));

        bool LeavesMount(UnitDef unit) => content.LookOf(unit, Heron(content, Earth)).LeavesMount;
    }

    /// <summary>The first form that fits wins, so nobody ever has two of them, and nobody goes without a type.</summary>
    [Fact]
    public void Every_faction_has_one_version_of_each_of_the_nine_types()
    {
        GameContent content = Marsh($"{MarshPack.Stilters}, {MarshPack.Mudlings}");
        UnitDef[] types = [.. content.Units.Values.Where(unit => unit.Conventional && unit.Id == unit.Type)];
        Assert.Equal(Base.Units.Values.Count(unit => unit.Race == Human), types.Length);
        foreach ((FaithDef faith, CultureDef culture) in content.Faiths.Values.SelectMany(_ => content.Cultures.Values, (faith, culture) => (faith, culture)))
        {
            foreach (string race in content.RacesFor(faith, culture))
            {
                FactionDef faction = Factions.Create(content, "test:people", faith, culture, [race, race, race]);
                UnitDef[] troops = [.. content.RecruitsOf(faction).Where(unit => unit.Conventional)];
                Assert.Equal(types.Select(type => type.Id).Order(StringComparer.Ordinal), troops.Select(unit => unit.Type!).Order(StringComparer.Ordinal));
                Assert.All(troops, unit => Assert.Equal((race, unit), (unit.Race, content.VersionOf(race, unit.Type!, faction))));
                Assert.All(types, type => Assert.Contains(content.Units[content.VersionFor(faction, type.Id)], troops));

                string[] forms = [.. troops.Where(unit => unit.Form is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(unit => unit.Id)];
                Assert.Equal(
                    race != Stilt ? [] : [$"{Stilt}-archer-low", $"{Stilt}-heavy-infantry-{(faith.Id == Air ? "tall" : "low")}", $"{Stilt}-light-infantry-low"],
                    forms);
            }
        }

        // Without a faction there is nobody whom a form could follow. Whoever is a version already stays that one, and so does everybody else.
        FactionDef windy = Heron(content, Air);
        Assert.Equal($"{Stilt}-heavy-infantry", content.VersionOf(Stilt, Heavy, faction: null).Id);
        Assert.Equal($"{Stilt}-heavy-infantry-tall", content.VersionOf(Stilt, Heavy, windy).Id);
        Assert.All(
            (string[])[$"{Stilt}-heavy-infantry", $"{Stilt}-heavy-infantry-low", "base:elf-archer", Captain, "base:wolf"],
            unit => Assert.Equal((unit, unit), (content.VersionFor(windy, unit), content.VersionOf(Stilt, unit, windy).Id)));
    }

    /// <summary>The first army, the garrison, the recruits, a new guard and the squads of an event: they are all the same people, and all of them outlive a save.</summary>
    [Theory]
    [InlineData(Air, "tall")]
    [InlineData(Earth, "low")]
    public void Everybody_whom_a_faction_gets_has_the_same_form(string faith, string heavy)
    {
        GameContent content = Marsh();
        string[] forms = [$"{Stilt}-light-infantry-low", $"{Stilt}-heavy-infantry-{heavy}"];
        MapFile map = Homes(Heron(content, faith), content.Factions["base:chaos"]);
        Assert.Empty(map.Check(content));
        Campaign campaign = map.StartCampaign(content, 1, humanStart: 0);
        Site town = campaign.State.Sites[0];
        Assert.Equal([Captain, .. forms, $"{Stilt}-skirmisher"], campaign.State.Armies[0].Squads.Select(squad => squad.Unit));
        Assert.Equal(content.Places["base:capital"].Garrison.Select(squad => content.VersionFor(Heron(content, faith), squad.Unit)), town.Guards.Select(guard => guard.Unit));
        Assert.Contains(town.Guards, guard => content.Units[guard.Unit].Form is not null);

        // So are those who defend their homes there, each squad as large as it should be.
        Assert.Equal(content.Places["base:capital"].Home!.Select(unit => content.VersionFor(Heron(content, faith), unit)), town.Home.Select(squad => squad.Unit));
        Assert.Contains(town.Home, squad => squad.Unit == forms[1]);
        Assert.All(town.Home, squad => Assert.Equal((Stilt, content.Units[squad.Unit].Figures), (content.Units[squad.Unit].Race, squad.FigureHealth.Count)));

        // Whoever is recruited or trained in the town.
        UnitDef[] recruits = [.. campaign.RecruitsAt(town).Where(unit => unit.Race == Stilt)];
        Assert.Equal(["low", "low", heavy], recruits.Where(unit => unit.Form is not null).OrderBy(unit => unit.Price).Select(unit => unit.Form));
        campaign.State.Players[0].Gold = 5000;
        town.Followers = 20;
        Assert.Equal("refusal.not-for-hire", campaign.Execute(new RecruitSquad(town.Id, $"{Stilt}-light-infantry")).Refusal);
        Assert.True(campaign.Execute(new RecruitSquad(town.Id, forms[0])).IsDone);
        Assert.Contains(campaign.State.Armies.Where(army => army.Owner == 0).SelectMany(army => army.Squads).Skip(4), squad => squad.Unit == forms[0]);
        town.Guards.RemoveAt(0);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(forms[0], town.Guards[^1].Unit);

        string file = Path.Combine(_folder, "heron.save.json");
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        CampaignTests.PlayRound(campaign);
        CampaignTests.PlayRound(loaded);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
    }

    /// <summary>A town keeps its people, whoever rules it, and the form comes from their faith and their culture, not from those of the ruler.</summary>
    [Fact]
    public void A_captured_town_has_the_forms_of_its_own_people()
    {
        GameContent content = Marsh();
        Campaign campaign = Homes(Heron(content, "base:air-earth") with { Races = [Human, Human, Human] }, Heron(content, Air) with { Id = "test:others", Name = "Others" })
            .StartCampaign(content, 1, humanStart: 0);
        Site town = campaign.State.Sites[1];
        town.Owner = 0;
        Assert.Contains(campaign.RecruitsAt(town), unit => unit.Id == $"{Stilt}-heavy-infantry-tall");
        Assert.DoesNotContain(campaign.RecruitsAt(town), unit => unit.Id is $"{Stilt}-heavy-infantry-low" or $"{Stilt}-heavy-infantry");
        Assert.DoesNotContain(campaign.RecruitsAt(campaign.State.Sites[0]), unit => unit.Form is not null);
    }

    /// <summary>Captives serve nobody, so there is nobody whom a form of theirs could follow, not even one that follows everybody.</summary>
    [Fact]
    public void Captives_are_as_usual()
    {
        const string Lamplighters = """
            {
              "id": "marsh:lampfolk", "name": "Lamplighter",
              "traits": { "adjective": "Lamplighter", "health": 10000, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000 },
              "types": [{ "types": ["base:light-infantry", "base:heavy-infantry", "base:archer", "base:heavy-cavalry"], "form": "old", "follows": [{}], "adjective": "Old Lamplighter" }]
            }
            """;
        GameContent content = Marsh(Lamplighters);
        content = content with { Rules = content.Rules with { Captives = [.. content.Rules.Captives.Select(captives => captives with { Odds = FixedMath.Whole, Units = [Heavy, Light] })] } };
        MapFile map = CampaignTests.Map(new MapSite("lair", "base:troll-cave", "Lair", 8, 4, 100, [new SquadSpec("base:wolf")]));
        string[] captives = [.. Enumerable.Range(1, 60).Select(seed => map.StartCampaign(content, (ulong)seed, humanStart: 0)).Select(campaign =>
        {
            campaign.State.Artifacts.Clear();
            return campaign.CaptiveOf(campaign.State.Sites[0])!.Unit;
        }).Distinct().Order(StringComparer.Ordinal)];
        Assert.Equal(content.Families().SelectMany(race => (string[])[content.Races[race].VersionOf(Heavy), content.Races[race].VersionOf(Light)]).Order(StringComparer.Ordinal), captives);
        Assert.Contains("marsh:lampfolk-heavy-infantry", captives);
        Assert.Equal("marsh:lampfolk-heavy-infantry-old", content.VersionOf("marsh:lampfolk", Heavy, Heron(content, Earth)).Id);
    }

    /// <summary>A pack can let conventional troops travel for hire. They serve nobody either, so nobody meets a form on the road, and none that is for nobody.</summary>
    [Fact]
    public void Mercenaries_are_as_usual()
    {
        GameContent content = Marsh(MarshPack.Stilters.Replace(Tall, "\"form\": \"tall\", \"follows\": []", StringComparison.Ordinal));
        content = content with { Units = content.Units.Values.Select(unit => unit with { Mercenary = unit.Type == Heavy }).ToFrozenDictionary(unit => unit.Id) };
        string[] mercenaries =
        [
            .. Enumerable.Range(1, 60).SelectMany(seed => CampaignTests.Map().StartCampaign(content, (ulong)seed, humanStart: 0).State.Travellers)
                .SelectMany(band => band.Squads).Select(squad => squad.Unit).Distinct().Order(StringComparer.Ordinal),
        ];
        Assert.Equal(content.Races.Values.Select(race => race.VersionOf(Heavy)).Order(StringComparer.Ordinal), mercenaries);
    }

    /// <summary>A map that names somebody by their race keeps them, whoever leads. Everybody else gets the form of the faction.</summary>
    [Fact]
    public void A_map_can_name_a_form()
    {
        GameContent content = Marsh();
        string[] named = [Captain, Heavy, $"{Stilt}-heavy-infantry", $"{Stilt}-heavy-infantry-low", $"{Stilt}-heavy-infantry-tall"];
        MapFile map = Homes(Heron(content, Air), content.Factions["base:chaos"]);
        map = map with { Starts = [map.Starts[0] with { Squads = [.. named.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] };
        Assert.Empty(map.Check(content));
        Assert.Equal([Captain, named[4], .. named[2..]], map.StartCampaign(content, 1, humanStart: 0).State.Armies[0].Squads.Select(squad => squad.Unit));
    }

    /// <summary>Forms can come while somebody plays, and go again. Whoever is there stays, and only new ones are others.</summary>
    [Fact]
    public void A_running_game_goes_on_when_forms_come_and_go()
    {
        GameContent plain = Marsh(WithoutForms());
        GameContent formed = Marsh();
        GameContent closed = Marsh(MarshPack.Stilters.Replace(Tall, "\"form\": \"tall\", \"follows\": []", StringComparison.Ordinal).Replace(Low, "\"form\": \"low\", \"follows\": []", StringComparison.Ordinal));
        MapFile map = Homes(Heron(plain, Air), plain.Factions["base:chaos"]);
        Campaign first = map.StartCampaign(plain, 1, humanStart: 0);
        string file = Path.Combine(_folder, "forms.save.json");
        SaveFile.Write(file, map, first.State);

        Campaign then = SaveFile.Load(file, formed).Campaign;
        string[] before = [.. first.State.Armies[0].Squads.Select(squad => squad.Unit)];
        Assert.Equal([Captain, $"{Stilt}-light-infantry", $"{Stilt}-heavy-infantry", $"{Stilt}-skirmisher"], before);
        Assert.Equal(before, then.State.Armies[0].Squads.Select(squad => squad.Unit));
        Recruit(then, $"{Stilt}-light-infantry-low");
        SaveFile.Write(file, map, then.State);

        // An entry for nobody keeps the id, and with it every game that knows it. Without the entry the save cannot be opened.
        Campaign last = SaveFile.Load(file, closed).Campaign;
        Assert.Contains(last.State.Armies.SelectMany(army => army.Squads), squad => squad.Unit == $"{Stilt}-light-infantry-low");
        Assert.DoesNotContain(last.RecruitsAt(last.State.Sites[0]), unit => unit.Form is not null);
        CampaignTests.PlayRound(last);
        Recruit(last, $"{Stilt}-light-infantry");
        CampaignTests.PlayRound(last);
        Assert.Contains($"{Stilt}-light-infantry-low", Assert.Throws<ContentException>(() => SaveFile.Load(file, plain)).Message, StringComparison.Ordinal);

        static void Recruit(Campaign campaign, string unit)
        {
            campaign.State.Players[0].Gold = 5000;
            campaign.State.Sites[0].Followers = 20;
            Assert.Null(campaign.Execute(new RecruitSquad(campaign.State.Sites[0].Id, unit)).Refusal);
        }
    }

    /// <summary>The forms of a race are there for its own factions alone. Nobody else throws other dice because of them.</summary>
    [Fact]
    public void Forms_change_nothing_for_everybody_else()
    {
        (GameContent plain, GameContent formed) = (Marsh(WithoutForms()), Marsh());
        Assert.Equal(plain.Units.Count + 4, formed.Units.Count);
        Assert.All(plain.Units.Keys, id => Assert.Equal(plain.Units[id].ToString(), formed.Units[id].ToString()));
        FactionDef[] factions =
        [
            Heron(plain, Earth) with { Races = [Elf, Human, Elf] },
            Heron(plain, Air) with { Id = "test:north", Name = "North", Culture = "base:norse", Races = ["base:dwarf", Human, Human], Color = "18b8a6" },
        ];
        Assert.Equal(Hash(plain), Hash(formed));

        ulong Hash(GameContent content)
        {
            Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(2), factions), seed: 7).StartCampaign(content, 7, humanStart: null);
            while (campaign.State.Turn <= 12)
            {
                CampaignAi.PlayTurn(campaign);
            }

            return campaign.State.Hash();
        }
    }

    /// <summary>Computers lead them like everybody else, from the first army to what they recruit.</summary>
    [Fact]
    public void Computers_play_with_forms()
    {
        GameContent content = Marsh();
        FactionDef[] factions = [Heron(content, Air), Heron(content, Earth) with { Id = "test:others", Name = "Others", Color = "18b8a6" }];
        Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(2), factions), seed: 3).StartCampaign(content, 3, humanStart: null);
        HashSet<(int, string)> recruited = [];
        while (campaign.State.Turn <= 20 && campaign.State.Winner is null)
        {
            recruited.UnionWith(CampaignAi.PlayTurn(campaign).OfType<SquadRecruited>().Select(squad => (squad.Player, squad.Unit)));
        }

        (int Player, UnitDef Unit)[] stilters = [.. recruited.Select(squad => (squad.Item1, content.Units[squad.Item2])).Where(squad => squad.Item2.Race == Stilt)];
        Assert.Contains(stilters, squad => squad.Unit.Form is not null);
        Assert.All(stilters, squad => Assert.Equal(content.VersionOf(Stilt, squad.Unit.Type!, factions[squad.Player]), squad.Unit));
    }

    /// <summary>Not only a race that stands in for another. In the north each of these Dwarves is as strong as a squad, and all others are as they were.</summary>
    [Fact]
    public void A_race_that_every_culture_has_can_have_forms_too()
    {
        const string Dwarf = "base:dwarf";
        string types = string.Join(", ", Base.Units.Values.Where(unit => unit.Race == Human).Select(unit => $"\"{unit.Id}\"").Order(StringComparer.Ordinal));
        GameContent content = Marsh($$"""
            {
              "id": "base:dwarf", "like": "base:dwarf",
              "types": [{
                "types": [{{types}}], "form": "lone", "follows": [{ "culture": "base:norse" }], "adjective": "Lone Dwarven",
                "figures": 1, "health": 60000, "blow": 60000, "shot": 60000, "mass": 80000
              }]
            }
            """);
        Assert.All(Base.Units.Keys, id => Assert.Equal(Base.Units[id].ToString(), content.Units[id].ToString()));
        FactionDef[] factions =
        [
            Heron(content, Earth) with { Culture = "base:norse", Races = [Dwarf, Human, Dwarf] },
            Heron(content, Earth) with { Id = "test:others", Name = "Others", Culture = "base:celtic", Races = [Dwarf, Elf, Dwarf], Color = "18b8a6" },
        ];
        MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(2), factions), seed: 5);
        Campaign campaign = map.StartCampaign(content, 5, humanStart: 0);
        Assert.All(factions.Index(), faction =>
        {
            Squad[] troops =
            [
                .. campaign.State.Armies.Where(army => army.Owner == faction.Index).SelectMany(army => army.Squads)
                    .Concat(campaign.State.Sites.Where(site => site.Owner == faction.Index).SelectMany(site => site.Guards)).Where(squad => content.Units[squad.Unit].Conventional),
            ];
            Assert.NotEmpty(troops);
            Assert.All(troops, squad => Assert.Equal((Dwarf, faction.Index == 0 ? "lone" : null), (content.Units[squad.Unit].Race, content.Units[squad.Unit].Form)));
            Assert.All(troops, squad => Assert.Equal(faction.Index == 0, squad.FigureHealth.Count == 1));
        });

        // They fight, fall, heal and are recruited like everybody else.
        PlayUntil(campaign, turn: 10);
        string file = Path.Combine(_folder, "lone.save.json");
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, content).Campaign;
        PlayUntil(campaign, turn: 14);
        PlayUntil(loaded, turn: 14);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());

        static void PlayUntil(Campaign campaign, int turn)
        {
            while (campaign.State.Turn < turn && campaign.State.Winner is null)
            {
                _ = campaign.IsHumanAttacked ? campaign.Execute(new FightAutomatically()).Events : CampaignAi.Step(campaign);
            }
        }
    }

    /// <summary>Those made for the form come first, then those of the usual version, of its family and of the type. All others are drawn as large as they are.</summary>
    [Fact]
    public void A_form_borrows_pictures_step_by_step()
    {
        GameContent content = Marsh(MarshPack.Stilters.Replace("\"mass\": 15000", "\"mass\": 15000, \"size\": 14000, \"girth\": 12000", StringComparison.Ordinal));
        FactionDef heron = Heron(content, Air);
        string tall = $"{Stilt}-heavy-infantry-tall";
        string[] lenders = [tall, $"{Stilt}-heavy-infantry", "base:dwarf-heavy-infantry", Heavy];
        for (int missing = 0; missing <= lenders.Length; missing++)
        {
            GameContent some = content with
            {
                Sprites = lenders.Skip(missing).ToFrozenDictionary(id => new SpriteKey(id), id => new SpriteDef(id, FramesPerSecond: 10, Scale: 1, [])),
            };
            Assert.Equal(missing < lenders.Length ? lenders[missing] : null, some.PicturesOf(content.Units[tall], heron)?.Sprites.Unit);
            LookDef size = content.Units[tall].Look!;
            LookDef lent = content.Units[lenders[Math.Min(missing, lenders.Length - 1)]].Look!;
            Assert.Equal(
                missing == lenders.Length ? null : missing == 0 ? FixedMath.Whole : (int)(size.Size * (long)FixedMath.Whole / lent.Size),
                some.PicturesOf(content.Units[tall], heron)?.Height);
        }
    }

    /// <summary>Whoever lends the pictures lends those for better armour as well, and in the same size.</summary>
    [Fact]
    public void A_form_in_better_armour_borrows_the_pictures_for_it()
    {
        GameContent content = Marsh();
        FactionDef heron = Heron(content, Air) with { Grip = Grip.Shield };
        UnitDef tall = content.Units[$"{Stilt}-heavy-infantry-tall"];
        foreach (string lender in (string[])[tall.Id, $"{Stilt}-heavy-infantry", "base:dwarf-heavy-infantry", Heavy])
        {
            GameContent some = content with
            {
                Sprites = ((int?[])[null, 2]).ToFrozenDictionary(armour => new SpriteKey(lender, Armour: armour), armour => new SpriteDef(lender, FramesPerSecond: 10, Scale: 1, [], Armour: armour)),
            };
            UnitPictures[] shown = [.. ((Kit?[])[null, new Kit(3, Armour: 1), new Kit(0, Armour: 2)]).Select(kit => some.PicturesOf(tall, heron, kit)!.Value)];
            Assert.Equal(((string, int?)[])[(lender, null), (lender, null), (lender, 2)], shown.Select(pictures => (pictures.Sprites.Unit, pictures.Sprites.Armour)));
            Assert.Single(shown.Select(pictures => (pictures.Width, pictures.Height)).Distinct());
        }
    }

    [Theory]
    [InlineData(Tall, "\"form\": \"tall\"", "marsh:stiltfolk: types, base:heavy-infantry as 'tall': a form needs 'follows', or nobody knows who has it. An empty list is for nobody.")]
    [InlineData(Tall, "\"follows\": []", "marsh:stiltfolk: types, base:heavy-infantry: 'follows' says who has a form, and this has none. Without a 'form' it is for everybody.")]
    [InlineData("\"form\": \"tall\"", "\"form\": \"Very tall\"", "marsh:stiltfolk: types, base:heavy-infantry as 'Very tall': a form is the end of an id, so it is made of small letters, digits and hyphens.")]
    [InlineData("\"form\": \"tall\"", "\"form\": \"\"", "marsh:stiltfolk: types, base:heavy-infantry as '': a form is the end of an id, so it is made of small letters, digits and hyphens.")]
    [InlineData("\"form\": \"tall\"", "\"form\": \"tall\\n\"", "marsh:stiltfolk: types, base:heavy-infantry as 'tall\n': a form is the end of an id, so it is made of small letters, digits and hyphens.")]
    [InlineData("\"form\": \"tall\"", "\"form\": \"low\"", "marsh:stiltfolk: types names 'base:heavy-infantry' as 'low' twice.")]
    [InlineData("\"faith\": \"base:air\"", "\"faith\": \"marsh:mist\"", "marsh:stiltfolk: types, base:heavy-infantry as 'tall': follows unknown faith 'marsh:mist'.")]
    [InlineData("{ \"culture\": \"marsh:delta\" }", "{ \"culture\": \"marsh:lost\" }", "marsh:stiltfolk: types, base:light-infantry and base:heavy-infantry and base:archer as 'low': follows unknown culture 'marsh:lost'.")]
    [InlineData("\"types\": [\"base:light-infantry\", ", "\"type\": \"base:ranger\", \"types\": [\"base:light-infantry\", ", "marsh:stiltfolk: every entry of types needs either one 'type' or several 'types'.")]
    [InlineData("\"types\": [\"base:light-infantry\", \"base:heavy-infantry\", \"base:archer\"], ", "\"types\": [], ", "marsh:stiltfolk: every entry of types needs either one 'type' or several 'types'.")]
    [InlineData("\"type\": \"base:heavy-cavalry\", ", "", "marsh:stiltfolk: every entry of types needs either one 'type' or several 'types'.")]
    [InlineData("\"types\": [\"base:light-infantry\", ", "\"types\": [\"base:archer\", ", "marsh:stiltfolk: types names 'base:archer' as 'low' twice.")]
    [InlineData("\"types\": [\"base:light-infantry\", ", "\"types\": [\"base:wolf\", ", "marsh:stiltfolk: types names 'base:wolf', which is not a conventional type.")]
    [InlineData("\"figures\": 2, \"health\": 19000", "\"figures\": 9, \"health\": 19000", "marsh:stiltfolk: types, base:heavy-infantry as 'tall': figures is 9, outside 1 to 8.")]
    [InlineData("\"blow\": 19000", "\"blow\": 80001", "marsh:stiltfolk: types, base:heavy-infantry as 'tall': blow is 80001, outside 1250 to 80000.")]
    [InlineData("\"blow\": 19000", "\"blow\": 80000, \"naturalArmour\": 41", "marsh:stiltfolk-heavy-infantry-tall: armour is 101, outside 0 to 100.")]
    [InlineData(", \"faith\": \"base:air\"", "", "marsh:stiltfolk: types, base:heavy-infantry as 'low': nobody ever has it, because forms before it follow the same factions. If nobody shall, its 'follows' is an empty list.")]
    [InlineData("\"blow\": 19000", "\"blow\": 1250", null)]
    [InlineData(Tall, "\"form\": \"tall\", \"follows\": [{}, {}]", "marsh:stiltfolk: types, base:heavy-infantry as 'low': nobody ever has it, because forms before it follow the same factions. If nobody shall, its 'follows' is an empty list.")]
    [InlineData(Tall, "\"form\": \"tall\", \"follows\": []", null)]
    [InlineData("\"blow\": 19000", "\"blow\": 19000, \"mountFalls\": true", "marsh:stiltfolk: types, base:heavy-infantry as 'tall': mountFalls is about a mount, and 'base:heavy-infantry' has none.")]
    [InlineData("\"impact\": 15000", "\"impact\": 15000, \"features\": { \"joined\": true }, \"mountFalls\": true", null)]
    [InlineData("\"impact\": 15000", "\"impact\": 15000, \"features\": { \"joined\": true }, \"mountFalls\": false", "marsh:stiltfolk: types, base:heavy-cavalry: mountFalls is false, but the riders of 'base:heavy-cavalry' are joined to their mount, so it cannot live without them.")]
    public void Mistakes_are_named(string right, string wrong, string? expected)
    {
        Assert.Contains(right, MarshPack.Stilters, StringComparison.Ordinal);
        string stilters = MarshPack.Stilters.Replace(right, wrong, StringComparison.Ordinal);
        if (expected is null)
        {
            Assert.NotNull(Marsh(stilters));
            return;
        }

        Assert.Contains(expected, Assert.Throws<ContentException>(() => Marsh(stilters)).Problems);
    }

    /// <summary>Nobody else can have the id of a form, and no single unit can say that it is one.</summary>
    [Fact]
    public void A_form_is_made_by_its_race_alone()
    {
        Marsh();
        string units = Path.Combine(_folder, "units");
        Directory.CreateDirectory(units);
        string file = Path.Combine(units, "herons.json");
        File.WriteAllText(file, """[{ "id": "marsh:stiltfolk-archer-low", "like": "base:wolf", "name": "Heron", "glyph": "He" }]""");
        Assert.Equal(
            ["marsh:stiltfolk-archer-low: no unit can have this id, because it is the form 'low' of base:archer that marsh:stiltfolk has."],
            Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Problems);
        Assert.All((string[])["type", "form"], field =>
        {
            File.WriteAllText(file, $$"""[{ "id": "marsh:heron", "like": "base:wolf", "name": "Heron", "glyph": "He", "{{field}}": "base:archer" }]""");
            Assert.Contains(field, Assert.Single(Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Problems), StringComparison.Ordinal);
        });
    }

    private static string Short(string type) => type[(type.IndexOf(':') + 1)..];

    private static int Share(int value, int share) => FixedMath.ApplyBasisPoints(value, share);

    /// <param name="usual">What the heavy cavalry has in its usual version too.</param>
    /// <param name="forms">All forms that the race has, in place of its own.</param>
    private static string WithForms(string usual, string forms) => WithoutForms().Replace("\"impact\": 15000 }]", $"\"impact\": 15000{usual} }}, {forms}]", StringComparison.Ordinal);

    /// <summary>The same people as they were before anybody thought of forms.</summary>
    private static string WithoutForms()
    {
        const string Usual = "\"impact\": 15000 }";
        string text = MarshPack.Stilters;
        return $"{text[..(text.IndexOf(Usual, StringComparison.Ordinal) + Usual.Length)]}] }}";
    }

    private static FactionDef Heron(GameContent content, string faith) =>
        Base.Factions["base:order"] with { Id = "test:heron", Name = "Heron", Faith = content.Faiths[faith].Id, Culture = Delta, Races = [Stilt, Elf, Stilt] };

    /// <summary>Two capitals far from each other, each with somebody who starts there.</summary>
    private static MapFile Homes(FactionDef one, FactionDef other)
    {
        MapFile map = CampaignTests.Duel([.. ((string[])[Captain, Light, Heavy, "base:skirmisher"]).Select(unit => new SquadSpec(unit))], [new SquadSpec("base:warlord")], distance: 28);
        return map with
        {
            Starts = [map.Starts[0] with { Faction = one }, map.Starts[1] with { Faction = other }],
            Sites = [.. map.Starts.Select((start, number) => new MapSite($"home-{number}", "base:capital", $"Home {number}", start.X, start.Y, 0, []))],
        };
    }

    private GameContent Marsh(string? races = null) => MarshPack.Load(_folder, $"{races ?? MarshPack.Stilters}, {MarshPack.Reedlings}", cultures: MarshPack.Cultures);
}
