using System.Collections.Frozen;
using System.Text.Json;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>Races that stand in for others only in some cultures, with exceptions. See docs/design/factions.md.</summary>
public sealed class RacesByCultureTests : IDisposable
{
    private const string Human = "base:human";
    private const string Elf = "base:elf";
    private const string Dwarf = "base:dwarf";
    private const string Reed = MarshPack.Reedfolk;
    private const string Mud = MarshPack.Mudfolk;
    private const string Stilt = MarshPack.Stiltfolk;
    private const string Bell = MarshPack.Bellfolk;
    private const string Delta = MarshPack.Delta;
    private const string Belltowers = MarshPack.Belltowers;
    private const string Celtic = "base:celtic";
    private const string Norse = "base:norse";
    private const string Water = "base:water";
    private const string Life = "base:life";
    private const string Fire = "base:fire";
    private const string Earth = "base:earth";
    private const string AllButWater = "\"base:life\", \"base:death\", \"base:order\", \"base:chaos\", \"base:earth\", \"base:air\", \"base:fire\"";

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>All faiths in both orders of their elements, in all cultures.</summary>
    [Fact]
    public void Every_faith_in_every_culture_offers_exactly_those_races_that_are_there()
    {
        GameContent content = Marsh();
        foreach ((FaithDef faith, CultureDef culture) in content.Faiths.Values.SelectMany(_ => content.Cultures.Values, (faith, culture) => (faith, culture)))
        {
            (bool isWet, bool isAlive, bool isHot) = (faith.Elements.Contains(Water), faith.Elements.Contains(Life), faith.Elements.Contains(Fire));
            string second = isWet && !isAlive ? Reed : culture.Id is Belltowers or Norse && !isWet ? Bell : Elf;
            string third = culture.Id == Delta && !isHot ? Stilt : Dwarf;
            string[] expected = [Human, second, third, .. isWet && isAlive ? (string[])[Reed] : []];
            foreach (FaithDef either in (FaithDef[])[faith, faith with { Elements = [faith.Elements[1], faith.Elements[0]] }])
            {
                Assert.Equal(expected, content.RacesFor(either, culture));
                Assert.Equal(expected.Order(StringComparer.Ordinal), content.RacesFor(either.Elements, culture.Id).Order(StringComparer.Ordinal));

                // Whoever asks for somebody gets them, or whoever has their place.
                Assert.All(expected, race => Assert.Equal(race, content.RaceIn(either, culture, race)));
                Assert.Equal((Human, second, third), (content.RaceIn(either, culture, Human), content.RaceIn(either, culture, Elf), content.RaceIn(either, culture, Dwarf)));
                Assert.Equal((second, third), (content.RaceIn(either, culture, Bell), content.RaceIn(either, culture, Stilt)));
            }
        }
    }

    [Theory]
    [InlineData(Delta, Earth, Earth, Human, Elf, Stilt)]
    [InlineData(Celtic, Earth, Earth, Human, Elf, Dwarf)]
    [InlineData(Delta, Fire, Fire, Human, Elf, Dwarf)]
    [InlineData(Delta, Water, Water, Human, Reed, Stilt)]
    [InlineData(Delta, Water, Fire, Human, Reed, Dwarf)]
    [InlineData(Delta, Water, Life, Human, Elf, Stilt, Reed)]
    [InlineData(Belltowers, Earth, Earth, Human, Bell, Dwarf)]
    [InlineData(Norse, Earth, Earth, Human, Bell, Dwarf)]
    [InlineData(Belltowers, Water, Water, Human, Reed, Dwarf)]
    [InlineData(Norse, Water, Life, Human, Elf, Dwarf, Reed)]
    public void The_example_of_the_page_offers_these(string culture, string one, string other, params string[] races)
    {
        GameContent content = Marsh();
        Assert.Equal(races, content.RacesFor(content.FaithOf(one, other)!, content.Cultures[culture]));
        Assert.Equal(races, content.RacesFor(content.FaithOf(other, one)!, content.Cultures[culture]));
    }

    /// <summary>The Mudlings do for Humans what the Reedlings do for Elves. Whoever stands beside the others comes last.</summary>
    [Theory]
    [InlineData(Delta, Earth, Earth, Human, Elf, Stilt)]
    [InlineData(Delta, Water, Fire, Mud, Reed, Dwarf)]
    [InlineData(Delta, Water, Life, Human, Elf, Stilt, Mud, Reed)]
    [InlineData(Belltowers, Water, Water, Mud, Reed, Dwarf)]
    [InlineData(Norse, Life, Water, Human, Elf, Dwarf, Mud, Reed)]
    public void Another_race_by_faith_changes_nothing_about_those_of_cultures(string culture, string one, string other, params string[] races)
    {
        GameContent content = Marsh($"{MarshPack.Stilters}, {MarshPack.Mudlings}");
        Assert.Equal(races, content.RacesFor(content.FaithOf(one, other)!, content.Cultures[culture]));
    }

    /// <summary>Whoever copies the files from the page gets what these tests play with.</summary>
    [Fact]
    public void The_files_on_the_page_about_packs_are_this_example()
    {
        string page = File.ReadAllText(Path.Combine(Folders.Pages, "procedures", "make-a-pack.md")).ReplaceLineEndings("\n");
        string part = page.Split("### A race that stands in for another")[1].Split("\n### ")[0];
        JsonElement[] records =
        [
            .. part.Split("```json\n").Skip(1).Select(block => block.Split("```")[0].Trim()).Select(block => block.StartsWith('[') ? block : $"[{block}]")
                .SelectMany(block => JsonSerializer.Deserialize<JsonElement[]>(block)!),
        ];
        GameContent copied = MarshPack.Load(_folder, With("branch"), cultures: With("races"));
        GameContent content = Marsh();
        Assert.Equal(content.Cultures.Keys.Order(StringComparer.Ordinal), copied.Cultures.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(content.Races.Keys.Order(StringComparer.Ordinal), copied.Races.Keys.Order(StringComparer.Ordinal));
        Assert.All(content.Faiths.Values, faith => Assert.All(content.Cultures.Values, culture => Assert.Equal(content.RacesFor(faith, culture), copied.RacesFor(faith, culture))));
        Assert.Equal(Offers.Lines(content), Offers.Lines(copied));

        string With(string field) => string.Join(", ", records.Where(record => record.TryGetProperty(field, out _)).Select(record => record.GetRawText()));
    }

    /// <summary>Until somebody has chosen a culture, nobody is there who needs a certain one. A culture that no pack has any more counts as not chosen.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("marsh:gone")]
    public void An_open_culture_shows_the_families(string? culture)
    {
        GameContent content = Marsh();
        Assert.Equal([Dwarf, Elf, Human], content.RacesFor([], culture));
        Assert.Equal([Dwarf, Reed, Human], content.RacesFor([Water], culture));
        Assert.Equal((Dwarf, Elf), (content.RaceIn([Earth, Earth], culture, Stilt), content.RaceIn([], culture, Bell)));
        FactionWish wish = FactionWish.Recall(content, $"{Earth} {Earth} {culture ?? "-"} {Stilt} {Bell} {Human} Shield");
        Assert.Equal([Dwarf, Elf, Human], wish.Races);
        Assert.Equal(culture is null, wish.IsPossible(content));

        // Somebody can also have taken the whole pack away since.
        Assert.False(FactionWish.Recall(Base, $"{Earth} {Earth} {Delta} {Stilt} {Elf} {Human} Shield").IsPossible(Base));

        // With a culture, but still without elements, only those are missing who need one.
        Assert.Equal([Stilt, Elf, Human], content.RacesFor([], Delta));
        Assert.Equal([Dwarf, Bell, Human], content.RacesFor([], Belltowers));
    }

    /// <summary>As somebody goes through the lists: other cultures and other elements, and in the end the first ones again.</summary>
    [Fact]
    public void A_pick_follows_the_culture_and_the_elements_and_comes_back()
    {
        GameContent content = Marsh();
        foreach (string[] picks in (string[][])[[Elf, Dwarf, Human], [Dwarf, Dwarf, Elf]])
        {
            FactionWish wish = new(Earth, Earth, Celtic, picks);
            foreach ((string? one, string? other, string? culture, string elves, string dwarves) in ((string?, string?, string?, string, string)[])
                [
                    (Earth, Earth, Delta, Elf, Stilt), (Earth, Fire, Delta, Elf, Dwarf), (Earth, Water, Delta, Reed, Stilt), (Earth, Water, Norse, Reed, Dwarf), (Earth, null, Norse, Bell, Dwarf),
                    (null, null, null, Elf, Dwarf), (null, null, Belltowers, Bell, Dwarf), (Fire, Fire, Belltowers, Bell, Dwarf), (Water, Fire, Belltowers, Reed, Dwarf), (Earth, Earth, Celtic, Elf, Dwarf),
                ])
            {
                wish = (wish with { Element = one, OtherElement = other, Culture = culture }).Fitted(content);
                Assert.Equal(picks.Select(race => race == Elf ? elves : race == Dwarf ? dwarves : race), wish.Races);
                Assert.True(wish.IsPossible(content));
            }

            Assert.Equal(picks, wish.Races);
        }
    }

    /// <summary>Whoever leaves the culture of a rival to luck gets those who live there, whatever the race is called in it.</summary>
    [Fact]
    public void A_wish_for_a_race_holds_for_whoever_has_its_place_in_a_culture()
    {
        GameContent content = Marsh();
        FactionWish dwarves = FactionWish.Any with { Races = [Dwarf, null, null] };
        FactionWish north = FactionWish.Any with { Culture = Norse, Races = [Elf, null, null] };
        HashSet<string>[] led = [[], []];
        for (ulong seed = 0; seed < 100; seed++)
        {
            foreach ((int number, FactionDef faction) in Factions.ForGame(content, [dwarves, north], [], seed).Index())
            {
                Assert.Equal(content.RaceIn(content.Faiths[faction.Faith], content.Cultures[faction.Culture], number == 0 ? Dwarf : Elf), faction.LeadingRace);
                led[number].Add(faction.LeadingRace);
            }
        }

        Assert.Equal([Dwarf, Stilt], led[0].Order(StringComparer.Ordinal));
        Assert.Equal([Elf, Bell, Reed], led[1].Order(StringComparer.Ordinal));
        Assert.True((dwarves with { Element = Fire, Culture = Delta }).IsPossible(content));
    }

    [Fact]
    public void Every_rival_has_races_that_are_there()
    {
        GameContent content = Marsh();
        Dictionary<string, int> seen = [];
        for (ulong seed = 0; seed < 200; seed++)
        {
            foreach (FactionDef faction in Factions.ForGame(content, 6, seed))
            {
                IReadOnlyList<string> there = content.RacesFor(content.Faiths[faction.Faith], content.Cultures[faction.Culture]);
                Assert.All(faction.Races, race => Assert.Contains(race, there));
                Assert.Same(faction, content.AsPlayed(faction));
                seen[faction.LeadingRace] = seen.GetValueOrDefault(faction.LeadingRace) + 1;
            }
        }

        Assert.Equal(content.Races.Keys.Order(StringComparer.Ordinal), seen.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Ready_made_factions_and_the_starts_of_a_map_play_with_those_of_their_culture()
    {
        GameContent content = Marsh(factions: Faction(Earth, Delta, Dwarf, Elf, Stilt));
        Assert.Equal([Stilt, Elf, Stilt], content.ReadyMadeFactions().Single(faction => faction.Id == "marsh:court").Races);

        MapFile map = CampaignTests.Map(new MapSite("home", "base:town", "Home", 4, 4, 0, []));
        FactionDef north = map.Starts[0].Faction with { Faith = Earth, Culture = Norse, Races = [Elf, Dwarf, Elf] };
        map = map with { Starts = [map.Starts[0] with { Faction = north, Squads = [new SquadSpec("base:heavy-infantry")] }, map.Starts[1]] };
        Campaign campaign = map.StartCampaign(content, 1, humanStart: 0);
        Assert.Equal((IEnumerable<string>)[Bell, Dwarf, Bell], campaign.State.Players[0].Faction.Races);
        Assert.Equal($"{Bell}-heavy-infantry", campaign.State.Armies[0].Squads.Single().Unit);

        // The file stays as it is, also for whoever goes on with it in the editor.
        Assert.Equal((IEnumerable<string>)[Elf, Dwarf, Elf], MapFile.LoadDraft(map.Write(Path.Combine(_folder, "north.map.json")), content).Starts[0].Faction.Races);

        // Nobody has them elsewhere, and a new game is asked as strictly as ever.
        ContentException error = Assert.Throws<ContentException>(() => Marsh(factions: Faction(Earth, Celtic, Stilt, Elf, Human)));
        Assert.Equal([$"marsh:court: a faction of the faith '{Earth}' and the culture '{Celtic}' cannot have the race '{Stilt}'."], error.Problems);
        Assert.Contains($"cannot have the race '{Stilt}'", Assert.Single((map with { Starts = [map.Starts[0] with { Faction = north with { Races = [Stilt, Elf, Elf] } }, map.Starts[1]] }).Check(content)), StringComparison.Ordinal);
    }

    /// <summary>Peoples without anybody of the pack play the very same game as without it, dice and all.</summary>
    [Fact]
    public void Nothing_changes_for_a_game_without_anybody_of_the_pack()
    {
        FactionDef[] factions = [Base.Factions["base:order"] with { Races = [Elf, Dwarf, Human] }, Base.Factions["base:chaos"]];
        Assert.Equal(Hash(Base), Hash(Marsh()));

        ulong Hash(GameContent content)
        {
            Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(2), factions), seed: 5).StartCampaign(content, 5, humanStart: null);
            while (campaign.State.Turn <= 12)
            {
                CampaignAi.PlayTurn(campaign);
            }

            return campaign.State.Hash();
        }
    }

    /// <summary>Norse Elves whose place somebody else has taken since: they stay, and so do those who join them.</summary>
    [Fact]
    public void A_game_from_before_the_pack_goes_on_with_its_people()
    {
        MapFile map = CampaignTests.Map(new MapSite("home", "base:town", "Home", 4, 4, 0, []));
        FactionDef north = map.Starts[0].Faction with { Name = "North", Faith = Earth, Culture = Norse, Races = [Elf, Elf, Dwarf] };
        map = map with { Starts = [map.Starts[0] with { Faction = north, Squads = [new SquadSpec("base:heavy-infantry"), new SquadSpec("base:captain")] }, map.Starts[1]] };
        Campaign before = map.StartCampaign(Base, 1, humanStart: 0);
        before.State.Sites[0].Followers = 10;
        before.State.Players[0].Gold = 1000;
        string file = Path.Combine(_folder, "old.save.json");
        SaveFile.Write(file, map, before.State);

        GameContent content = Marsh();
        Assert.Equal(Bell, content.RaceIn(content.Faiths[Earth], content.Cultures[Norse], Elf));
        Campaign loaded = SaveFile.Load(file, content).Campaign;
        Assert.Equal((IEnumerable<string>)[Elf, Elf, Dwarf], loaded.State.Players[0].Faction.Races);
        UnitDef[] troops = [.. loaded.RecruitsAt(loaded.State.Sites[0]).Where(unit => unit.Conventional)];
        Assert.Equal([Dwarf, Elf], troops.Select(unit => unit.Race).Distinct().Order(StringComparer.Ordinal));
        foreach (Campaign campaign in (Campaign[])[before, loaded])
        {
            Assert.True(campaign.Execute(new RecruitSquad(campaign.State.Sites[0].Id, "base:elf-light-infantry")).IsDone);
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal(before.State.Hash(), loaded.State.Hash());
    }

    /// <summary>A pack can change its mind about who lives where. That ends no game, but a culture that is gone does, and says so.</summary>
    [Fact]
    public void A_running_game_outlives_a_change_of_the_rule_but_not_the_loss_of_its_culture()
    {
        GameContent content = Marsh();
        MapFile map = CampaignTests.Map(new MapSite("home", "base:town", "Home", 4, 4, 0, []));
        FactionDef heron = map.Starts[0].Faction with { Name = "Heron", Faith = Earth, Culture = Delta, Races = [Stilt, Elf, Stilt] };
        map = map with { Starts = [map.Starts[0] with { Faction = heron, Squads = [new SquadSpec("base:heavy-infantry")] }, map.Starts[1]] };
        string file = Path.Combine(_folder, "heron.save.json");
        SaveFile.Write(file, map, map.StartCampaign(content, 1, humanStart: 0).State);

        GameContent later = Marsh(MarshPack.Stilters.Replace("[\"base:fire\"]", "[\"base:earth\"]", StringComparison.Ordinal));
        Assert.Equal(Dwarf, later.RaceIn(later.Faiths[Earth], later.Cultures[Delta], Stilt));
        Campaign loaded = SaveFile.Load(file, later).Campaign;
        Assert.Equal((IEnumerable<string>)[Stilt, Elf, Stilt], loaded.State.Players[0].Faction.Races);
        Assert.Contains(loaded.RecruitsAt(loaded.State.Sites[0]), unit => unit.Race == Stilt);
        CampaignTests.PlayRound(loaded);

        // Towns and what players remember of them have a people as well, but one sentence about it is enough.
        GameContent gone = later with { Cultures = Base.Cultures };
        Assert.Single(Assert.Throws<ContentException>(() => SaveFile.Load(file, gone)).Problems, problem => problem == $"This save cannot be played: no loaded pack provides the culture '{Delta}'.");
    }

    /// <summary>No creature follows the Delta, so there is no great circle in it. The larger one calls somebody for the faith alone, so that one is built.</summary>
    [Theory]
    [InlineData(Delta, false)]
    [InlineData(Celtic, true)]
    public void The_computer_never_pays_for_a_circle_that_calls_nobody(string culture, bool callsSomebody)
    {
        GameContent content = Marsh();
        content = content with { Rules = content.Rules with { Opponent = content.Rules.Opponent with { FocusOdds = 0, CreatureOdds = FixedMath.Whole, CreaturesAfter = 0 } } };
        FactionDef leader = Factions.Create(content, "test:leader", content.Faiths[Life], content.Cultures[culture], [Human, Human, Human]);
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord", 60)], distance: 28) with
        {
            Sites = [new MapSite("capital", "base:capital", "Capital", 4, 4, 0, []), new MapSite("temple", "base:temple", "Temple", 8, 4, 0, [])],
        };
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Faction = leader }, map.Starts[1]] }).StartCampaign(content, 1, humanStart: null);
        campaign.State.Sites.ForEach(site => site.Owner = 0);
        Assert.Equal(callsSomebody, campaign.BuildingsFor(campaign.State.Sites[0]).Any(building => building.Id == "base:great-circle"));
        Assert.Contains(campaign.BuildingsFor(campaign.State.Sites[0]), building => building.Id == "base:larger-circle");

        HashSet<string> built = [];
        while (campaign.State.Turn < 60)
        {
            if (campaign.State.ActivePlayer == 1)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            // Gold for everything, and room for new squads all the time.
            campaign.State.Players[0].Gold = 5000;
            int left = 1 + (campaign.State.Turn % 9);
            campaign.State.Armies.Where(army => army.Owner == 0 && army.Squads.Count > left).ToList().ForEach(army => army.Squads.RemoveRange(left, army.Squads.Count - left));
            built.UnionWith(CampaignAi.PlayTurn(campaign).OfType<BuildingBegan>().Select(began => began.Building).OfType<string>());
        }

        Assert.Contains("base:larger-circle", built);
        Assert.Equal(callsSomebody, built.Contains("base:great-circle"));
    }

    /// <summary>An exception can name cultures as well. Where both stand side by side it changes nothing, because that is asked first.</summary>
    [Fact]
    public void An_exception_only_keeps_somebody_from_taking_the_place()
    {
        const string Calls = "\"elements\": [\"base:water\"], \"beside\": [\"base:life\"]";
        GameContent content = MarshPack.Load(_folder, MarshPack.Reedlings.Replace(Calls, $"{Calls}, \"except\": {{ \"elements\": [\"base:death\"], \"cultures\": [\"{Celtic}\"] }}", StringComparison.Ordinal));
        Assert.Equal([Human, Reed, Dwarf], Of(Water, Water, Norse));
        Assert.Equal([Human, Elf, Dwarf], Of(Water, Water, Celtic));
        Assert.Equal([Human, Elf, Dwarf], Of(Water, "base:death", Norse));
        Assert.Equal([Human, Elf, Dwarf, Reed], Of(Water, Life, Norse));
        Assert.Equal([Human, Elf, Dwarf, Reed], Of(Water, Life, Celtic));
        Assert.Equal([Dwarf, Reed, Human], content.RacesFor([Water], culture: null));

        // Both an element and a culture have to fit if a race names both.
        content = MarshPack.Load(_folder, MarshPack.Reedlings.Replace(Calls, $"{Calls}, \"cultures\": [\"{Celtic}\"]", StringComparison.Ordinal));
        Assert.Equal([Human, Reed, Dwarf], Of(Water, Water, Celtic));
        Assert.Equal([Human, Elf, Dwarf], Of(Water, Water, Norse));
        Assert.Equal([Human, Elf, Dwarf], Of(Water, Life, Norse));
        Assert.Equal([Human, Elf, Dwarf], Of(Fire, Fire, Celtic));

        IReadOnlyList<string> Of(string one, string other, string culture) => content.RacesFor(content.FaithOf(one, other)!, content.Cultures[culture]);
    }

    /// <summary>A pack that comes later can let somebody live elsewhere, too, and take an exception away. Whatever it leaves out stays.</summary>
    [Fact]
    public void Another_pack_can_change_where_somebody_stands_in()
    {
        Marsh();
        string later = Path.Combine(_folder, "later");
        Directory.CreateDirectory(later);
        File.WriteAllText(Path.Combine(later, "pack.json"), """{ "id": "later", "name": "Later", "version": "0.1.0" }""");
        File.WriteAllText(Path.Combine(later, "races.json"), $$"""
            [
              { "id": "{{Stilt}}", "like": "{{Stilt}}", "branch": { "cultures": ["...", "{{Celtic}}"], "except": null } },
              { "id": "later:heron", "like": "{{Stilt}}", "name": "Heron" }
            ]
            """);
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder, later);
        FaithDef fire = content.FaithOf(Fire, Fire)!;
        Assert.Equal(("Stilter", Dwarf), (content.Races[Stilt].Name, content.Races[Stilt].Branch!.Of));
        Assert.Equal([Human, Elf, Stilt], content.RacesFor(fire, content.Cultures[Delta]));
        Assert.Equal([Human, Elf, Stilt], content.RacesFor(fire, content.Cultures[Celtic]));
        Assert.Equal([Human, Bell, Dwarf], content.RacesFor(fire, content.Cultures[Norse]));

        // A new race that is like them does not take their place. It has to say itself where it lives.
        Assert.Null(content.Races["later:heron"].Branch);
    }

    [Theory]
    [InlineData("\"cultures\": [\"marsh:belltowers\", \"base:norse\"], ", "", "marsh:bellfolk: branch needs an element or a culture")]
    [InlineData("\"cultures\": [\"marsh:belltowers\", \"base:norse\"]", "\"cultures\": []", "marsh:bellfolk: branch needs an element or a culture")]
    [InlineData("\"marsh:belltowers\", ", "\"marsh:tower\", ", "branch.cultures names an unknown culture, 'marsh:tower'")]
    [InlineData("\"marsh:belltowers\", ", "\"marsh:belltowers\", \"marsh:belltowers\", ", "branch names the culture 'marsh:belltowers' twice")]
    [InlineData("\"elements\": [\"base:water\"]", "\"cultures\": [\"base:norse\"]", "branch names the culture 'base:norse' twice")]
    [InlineData("\"elements\": [\"base:water\"]", "\"cultures\": [\"marsh:tower\"]", "branch.except.cultures names an unknown culture, 'marsh:tower'")]
    [InlineData("\"elements\": [\"base:water\"]", "\"elements\": [\"marsh:mud\"]", "branch.except.elements names an unknown element, 'marsh:mud'")]
    [InlineData("\"elements\": [\"base:water\"]", "\"elements\": [\"base:water\", \"base:water\"]", "branch names the element 'base:water' twice")]
    [InlineData("\"elements\": [\"base:water\"]", "", "branch.except needs an element or a culture")]
    [InlineData("\"of\": \"base:elf\"", "\"of\": \"marsh:lost\"", "branch.cultures names 'marsh:belltowers', which does not have the race 'marsh:lost'")]
    [InlineData(", \"except\": { \"elements\": [\"base:water\"] }", "", "races: marsh:bellfolk and marsh:reedfolk both stand in for 'base:elf' under 'base:water' in 'base:norse' and 'marsh:belltowers'.")]
    [InlineData(", \"except\": { \"elements\": [\"base:water\"] }", ", \"beside\": [\"base:water\"]", null)]
    [InlineData("\"elements\": [\"base:water\"]", $"\"elements\": [\"base:water\", {AllButWater}]", "marsh:bellfolk: branch.except leaves no faith in any culture, so nobody ever meets this race.")]
    [InlineData("\"except\": { \"elements\": [\"base:water\"] }", $"\"beside\": [\"base:water\"], \"except\": {{ \"elements\": [{AllButWater}] }}", null)]
    public void Mistakes_are_named(string right, string wrong, string? expected)
    {
        Assert.Contains(right, MarshPack.Bellfounders, StringComparison.Ordinal);
        string changed = MarshPack.Bellfounders.Replace(right, wrong, StringComparison.Ordinal);
        if (expected is null)
        {
            Assert.NotNull(Marsh(MarshPack.Stilters, changed));
            return;
        }

        Assert.Contains(expected, Assert.Throws<ContentException>(() => Marsh(MarshPack.Stilters, changed)).Message, StringComparison.Ordinal);
    }

    /// <summary>A culture of a pack need not have everybody. Then nobody can stand in for them there either.</summary>
    [Fact]
    public void Only_a_culture_with_the_family_can_name_a_branch()
    {
        string cultures = MarshPack.Cultures.Replace("\"Belltowers\", \"races\": [\"base:human\", \"base:elf\", ", "\"Belltowers\", \"races\": [\"base:human\", ", StringComparison.Ordinal);
        Assert.Contains(
            $"{Bell}: branch.cultures names '{Belltowers}', which does not have the race '{Elf}'.",
            Assert.Throws<ContentException>(() => Marsh(cultures: cultures)).Problems);
    }

    /// <summary>What a pack can check by, line by line.</summary>
    [Fact]
    public void The_list_of_offers_names_every_unit_of_every_race_that_is_there()
    {
        GameContent content = Marsh();
        string[][] lines = [.. Offers.Lines(content).Select(line => line.Split('\t'))];
        Assert.Equal(["culture", "faith", "race", "unit", "role", "figures", "health", "armour", "shoots", "speed", "speedWithCustoms", "march", "naturalArmour", "resistance", "gift", "learning"], lines[0]);
        Assert.All(lines, line => Assert.Equal(lines[0].Length, line.Length));
        int types = content.Units.Values.Count(unit => unit is { Conventional: true, Race: Human });
        Assert.Equal(
            content.Cultures.Values.Sum(culture => content.Faiths.Values.Sum(faith => content.RacesFor(faith, culture).Count)) * types,
            lines.Skip(1).DistinctBy(line => string.Join(' ', line[..4])).Count());

        UnitDef rider = content.Units[$"{Stilt}-heavy-cavalry"];
        Assert.Equal(
            [Delta, Earth, Stilt, rider.Id, "Cavalry", "2", $"{rider.Health}", $"{rider.Armour}", "no", $"{rider.Speed}", $"{rider.Speed}", "1020", "0", "", "0", "8000"],
            lines.Single(line => line[0] == Delta && line[1] == Earth && line[3] == rider.Id));
        Assert.All(lines.Skip(1), line => Assert.Equal((line[2] == Reed ? "base:water=1500" : string.Empty, line[2] == Bell ? "400" : "0", line[2] == Stilt ? "8000" : "10000"), (line[^3], line[^2], line[^1])));
        Assert.DoesNotContain(lines, line => line[2] == Stilt && (line[0] != Delta || content.Faiths[line[1]].Elements.Contains(Fire)));

        // Celts are faster by their customs, and archers shoot.
        UnitDef archer = content.Units["base:archer"];
        string[] celt = lines.Single(line => line[0] == Celtic && line[1] == Earth && line[3] == archer.Id);
        Assert.Equal(("yes", $"{archer.Speed}", $"{FixedMath.ApplyBasisPoints(archer.Speed, 10800)}"), (celt[8], celt[9], celt[10]));
        Assert.All(Offers.Lines(Base).Skip(1), line => Assert.Contains(line.Split('\t')[2], (string[])[Human, Elf, Dwarf]));
    }

    /// <summary>A report that compares somebody with all families must not play with whoever has their place at home.</summary>
    [Theory]
    [InlineData(Stilt)]
    [InlineData(Bell)]
    [InlineData(Reed)]
    [InlineData(Dwarf)]
    [InlineData(Elf)]
    public void Whoever_is_compared_gets_a_home_where_they_are(string race)
    {
        GameContent content = Marsh();
        string[] thrice = [race, race, race];
        foreach (FactionDef people in Base.Factions.Values.SelectMany(_ => content.Cultures.Keys, (people, culture) => people with { Culture = culture }))
        {
            FactionDef home = Offers.Under(content, people, [.. thrice.Concat([Human, Elf, Dwarf]).Distinct()]);
            Assert.Equal(thrice, content.AsPlayed(home with { Races = thrice }).Races);
        }

        FactionDef celts = Base.Factions["base:order"] with { Faith = Earth, Culture = Celtic };
        Assert.Equal(celts, Offers.Under(content, celts, [Human, Elf, Dwarf]));
    }

    private static string Faction(string faith, string culture, params string[] races) =>
        $$"""{ "id": "marsh:court", "name": "Court", "color": "406080", "faith": "{{faith}}", "culture": "{{culture}}", "races": [{{string.Join(", ", races.Select(race => $"\"{race}\""))}}] }""";

    /// <summary>The pack of the page with its Reedlings, both cultures and their peoples.</summary>
    private GameContent Marsh(string stilters = MarshPack.Stilters, string bellfounders = MarshPack.Bellfounders, string factions = "", string cultures = MarshPack.Cultures) =>
        MarshPack.Load(_folder, $"{MarshPack.Reedlings}, {stilters}, {bellfounders}", factions, cultures);
}
