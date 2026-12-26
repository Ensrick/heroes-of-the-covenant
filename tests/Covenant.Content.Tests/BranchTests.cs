using System.Collections.Frozen;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Races that stand in for others under some faiths, types of a race with numbers of their own, and what its people are like. See docs/design/factions.md.</summary>
public sealed class BranchTests : IDisposable
{
    private const string Human = "base:human";
    private const string Elf = "base:elf";
    private const string Dwarf = "base:dwarf";
    private const string Reed = MarshPack.Reedfolk;
    private const string Mud = MarshPack.Mudfolk;
    private const string Heavy = "base:heavy-infantry";
    private const string Water = "base:water";
    private const string Life = "base:life";
    private const string Fire = "base:fire";

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>All 36 of them, in both orders of their elements, and every culture says the same.</summary>
    [Fact]
    public void Every_faith_offers_exactly_those_races_that_are_there()
    {
        GameContent content = Marsh();
        List<string> seen = [];
        foreach (FaithDef faith in content.Faiths.Values)
        {
            foreach (FaithDef either in (FaithDef[])[faith, faith with { Elements = [faith.Elements[1], faith.Elements[0]] }])
            {
                string[] expected = !faith.Elements.Contains(Water) ? [Human, Elf, Dwarf] : faith.Elements.Contains(Life) ? [Human, Elf, Dwarf, Reed] : [Human, Reed, Dwarf];
                Assert.All(content.Cultures.Values, culture => Assert.Equal(expected, content.RacesFor(either, culture)));
                Assert.Equal(expected.Contains(Elf) ? Elf : Reed, content.RaceIn(either.Elements, null, Elf));
                Assert.Equal(expected.Contains(Reed) ? Reed : Elf, content.RaceIn(either.Elements, null, Reed));
                Assert.All((string[])[Human, Dwarf, "marsh:nobody"], race => Assert.Equal(race, content.RaceIn(either.Elements, null, race)));
                seen.Add(string.Join(' ', expected));
            }
        }

        // Eight elements: water with itself and the seven others, of which life is the exception.
        Assert.Equal([56, 14, 2], seen.CountBy(races => races).Select(group => group.Value).OrderDescending());
        Assert.All(Base.Faiths.Values, faith => Assert.All(Base.Cultures.Values, culture => Assert.Equal(culture.Races, Base.RacesFor(faith, culture))));
    }

    /// <summary>The exception is asked first: both elements together never replace anybody.</summary>
    [Fact]
    public void Two_branches_can_stand_beside_their_families()
    {
        GameContent content = Marsh(MarshPack.Mudlings);
        CultureDef culture = content.Cultures["base:norse"];
        Assert.Equal([Human, Elf, Dwarf, Mud, Reed], content.RacesFor(content.FaithOf(Life, Water)!, culture));
        Assert.Equal([Human, Elf, Dwarf, Mud, Reed], content.RacesFor(content.FaithOf(Water, Life)!, culture));
        Assert.Equal([Mud, Reed, Dwarf], content.RacesFor(content.FaithOf(Fire, Water)!, culture));
        Assert.Equal([Human, Elf, Dwarf], content.RacesFor(content.FaithOf(Life, Life)!, culture));
        Assert.Equal([Human, Elf, Dwarf], content.RacesFor(content.FaithOf(Life, Fire)!, culture));
        Assert.Equal([Dwarf, Elf, Human], content.Families());
    }

    /// <summary>One, two or three different races, a family with its branch among them. The first pick leads, whoever it is, and each different race costs experience.</summary>
    [Theory]
    [InlineData(Elf, Elf, Elf, 1)]
    [InlineData(Reed, Reed, Reed, 1)]
    [InlineData(Elf, Reed, Elf, 2)]
    [InlineData(Reed, Elf, Elf, 2)]
    [InlineData(Mud, Human, Mud, 2)]
    [InlineData(Reed, Human, Dwarf, 3)]
    [InlineData(Dwarf, Elf, Reed, 3)]
    [InlineData(Mud, Elf, Human, 3)]
    public void Where_both_are_there_up_to_three_of_them_can_be_picked(string first, string second, string third, int races)
    {
        GameContent content = Marsh(MarshPack.Mudlings);
        foreach ((string one, string other) in ((string, string)[])[(Water, Life), (Life, Water)])
        {
            FactionWish wish = new(one, other, "base:celtic", [first, second, third], Grip.Shield);
            Assert.True(wish.IsPossible(content));
            IReadOnlyList<FactionDef> factions = Factions.ForGame(content, [wish, FactionWish.Any], [], seed: 3);
            FactionDef faction = factions[0];
            Assert.Equal((IEnumerable<string>)[first, second, third], faction.Races);
            Assert.Equal((first, races), (faction.LeadingRace, faction.RaceCount));

            MapFile map = CampaignTests.Map() with
            {
                Starts = [new MapStart(faction, 4, 4, content.StartingArmyOf(faction)), new MapStart(factions[1], 28, 28, content.StartingArmyOf(factions[1]))],
            };
            Campaign campaign = map.StartCampaign(content, 1, humanStart: 0);
            Assert.Equal((IEnumerable<string>)[first, second, third], campaign.State.Players[0].Faction.Races);
            Assert.All(campaign.State.Armies[0].Squads.Select(squad => content.Units[squad.Unit]).Where(unit => unit.Conventional), unit => Assert.Equal(first, unit.Race));
            Assert.Equal(content.Rules.ExperienceByRaces[races - 1], campaign.ExperienceShareOf(0));
            Assert.Equal(
                ((string[])[first, second, third]).Distinct().Order(StringComparer.Ordinal),
                content.RecruitsOf(faction).Select(unit => unit.Race).OfType<string>().Distinct().Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void A_fourth_pick_is_refused()
    {
        GameContent content = Marsh();
        ContentException error = Assert.Throws<ContentException>(() => Marsh(factions: Faction("base:life-water", Elf, Reed, Human, Dwarf)));
        Assert.Contains("4 races were picked instead of 3", error.Message, StringComparison.Ordinal);
        Assert.Equal(3, FactionWish.Any.Races.Count);
        Assert.Equal(4, content.RacesFor(content.FaithOf(Water, Life)!, content.Cultures["base:norse"]).Count);
    }

    /// <summary>Family, branch, both and family again, as somebody goes through the lists. An open faith counts with the elements that are chosen.</summary>
    [Fact]
    public void A_pick_follows_the_elements_and_comes_back()
    {
        GameContent content = Marsh();
        FactionWish wish = FactionWish.Any with { Races = [Elf, Human, null] };
        foreach ((string? one, string? other, string expected) in ((string?, string?, string)[])
            [(null, null, Elf), (Water, null, Reed), (Water, Fire, Reed), (Water, Life, Reed), (Fire, Life, Elf), (Water, Life, Elf), (null, Water, Reed), (null, Life, Elf)])
        {
            wish = (wish with { Element = one, OtherElement = other }).Fitted(content);
            Assert.Equal([expected, Human, null], wish.Races);
        }

        // Both are there, so nobody takes the place of anybody.
        FactionWish both = FactionWish.Any with { Element = Life, OtherElement = Water, Races = [Elf, Reed, Dwarf] };
        Assert.Equal(both.Races, both.Fitted(content).Races);
    }

    /// <summary>Whoever leaves the faith of a rival to luck gets those who live there, whatever the race is called under it.</summary>
    [Fact]
    public void A_wish_for_a_race_holds_for_whoever_has_its_place()
    {
        GameContent content = Marsh();
        FactionWish elves = FactionWish.Any with { Races = [Elf, null, null] };
        FactionWish reeds = FactionWish.Any with { Element = Water, Races = [Reed, null, null] };
        HashSet<string> led = [];
        for (ulong seed = 0; seed < 100; seed++)
        {
            IReadOnlyList<FactionDef> factions = Factions.ForGame(content, [elves, reeds], [], seed);
            FaithDef[] faiths = [.. factions.Select(faction => content.Faiths[faction.Faith])];
            Assert.Equal(faiths.Zip((string[])[Elf, Reed], (faith, race) => content.RaceIn(faith.Elements, null, race)), factions.Select(faction => faction.LeadingRace));
            Assert.Equal((true, Reed), (faiths[1].Elements.Contains(Water), factions[1].LeadingRace));
            led.Add(factions[0].LeadingRace);
        }

        Assert.Equal(2, led.Count);
        Assert.True((elves with { Element = Fire, OtherElement = Water }).IsPossible(content));
        Assert.True((elves with { Element = Fire, OtherElement = Life }).IsPossible(content));
    }

    /// <summary>The settings of a player keep the line of the last game. It can be from before the pack was there, or from another faith.</summary>
    [Fact]
    public void A_wish_from_before_is_read_as_those_who_are_there_now()
    {
        GameContent content = Marsh();
        string before = FactionWish.For(Base, Base.Factions["base:order"] with { Faith = "base:fire-water", Races = [Elf, Human, Elf] }).ToString();
        Assert.Equal([Reed, Human, Reed], FactionWish.Recall(content, before).Races);
        Assert.Equal([Elf, Human, Elf], FactionWish.Recall(Base, before).Races);
        Assert.Equal([Elf, Reed, Elf], FactionWish.Recall(content, before.Replace("base:fire", "base:life", StringComparison.Ordinal).Replace("base:human", Reed, StringComparison.Ordinal)).Races);
    }

    /// <summary>Two packs that do not know each other can both claim a place. Under a faith that calls both, nobody is lost.</summary>
    [Fact]
    public void Two_branches_of_one_race_for_different_elements_get_along()
    {
        string embers = MarshPack.Reedlings.Replace("marsh:reedfolk", "marsh:emberfolk", StringComparison.Ordinal)
            .Replace("\"base:water\"], \"beside\": [\"base:life\"]", "\"base:fire\"]", StringComparison.Ordinal);
        GameContent content = Marsh(embers);
        CultureDef culture = content.Cultures["base:norse"];
        Assert.Equal([Human, "marsh:emberfolk", Dwarf, Reed], content.RacesFor(content.FaithOf(Water, Fire)!, culture));
        Assert.Equal([Human, "marsh:emberfolk", Dwarf], content.RacesFor(content.FaithOf(Fire, Fire)!, culture));
        Assert.Equal(("marsh:emberfolk", Reed), (content.RaceIn(content.FaithOf(Water, Fire)!, culture, Elf), content.RaceIn(content.FaithOf(Water, Fire)!, culture, Reed)));
        Assert.Equal(("marsh:emberfolk", Reed), (content.RaceIn(content.FaithOf(Fire, Fire)!, culture, Reed), content.RaceIn(content.FaithOf(Water, Water)!, culture, "marsh:emberfolk")));
    }

    /// <summary>The place of the race stays the same, so the dice bring everybody whom they have always brought.</summary>
    [Fact]
    public void The_same_seed_brings_the_same_peoples_but_for_the_race()
    {
        GameContent content = Marsh(only: MarshPack.Reedlings.Replace(", \"beside\": [\"base:life\"]", string.Empty, StringComparison.Ordinal));
        int others = 0;
        for (ulong seed = 0; seed < 100; seed++)
        {
            IReadOnlyList<FactionDef> before = Factions.ForGame(Base, 6, seed);
            IReadOnlyList<FactionDef> now = Factions.ForGame(content, 6, seed);
            Assert.Equal(before.Select(faction => Told(content.AsPlayed(faction))), now.Select(Told));
            others += now.Count(faction => faction.Races.Contains(Reed));
        }

        Assert.True(others > 20, $"Only {others} peoples have Reedlings.");

        static string Told(FactionDef faction) => $"{faction.Faith} {faction.Culture} {string.Join(' ', faction.Races)} {faction.Color} {faction.Grip}";
    }

    /// <summary>The faith with the exception has more peoples to choose from. Everybody else in the same game stays who they were.</summary>
    [Fact]
    public void The_exception_changes_only_the_people_of_its_faith()
    {
        GameContent content = Marsh();
        string exception = content.FaithOf(Life, Water)!.Id;
        int theirs = 0;
        for (ulong seed = 0; seed < 100; seed++)
        {
            foreach ((FactionDef before, FactionDef now) in Factions.ForGame(Base, 6, seed).Zip(Factions.ForGame(content, 6, seed)))
            {
                Assert.Equal((before.Faith, before.Culture, before.Grip), (now.Faith, now.Culture, now.Grip));
                theirs += now.Faith == exception ? 1 : 0;
                Assert.True(now.Faith == exception || now.Races.SequenceEqual(content.AsPlayed(before).Races), $"Seed {seed} brings {string.Join(", ", now.Races)} of {now.Faith}.");
            }
        }

        Assert.InRange(theirs, 1, 40);
    }

    /// <summary>Captives and the wares of merchants throw the same dice as well, although there is one more race.</summary>
    [Fact]
    public void Nothing_changes_for_a_game_without_anybody_of_the_branch()
    {
        FactionDef[] factions = [Base.Factions["base:order"] with { Races = [Elf, Dwarf, Human] }, Base.Factions["base:chaos"]];
        Assert.Equal(Hash(Base), Hash(Marsh(MarshPack.Mudlings)));

        ulong Hash(GameContent content)
        {
            MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(2), factions), seed: 5);
            Campaign campaign = map.StartCampaign(content, 5, humanStart: null);
            while (campaign.State.Turn <= 20)
            {
                CampaignAi.PlayTurn(campaign);
            }

            return campaign.State.Hash();
        }
    }

    [Fact]
    public void Ready_made_factions_and_the_starts_of_a_map_play_with_those_who_are_there()
    {
        GameContent content = Marsh(factions: Faction("base:fire-water", Elf, Human, Elf));
        FactionDef court = content.ReadyMadeFactions().Single(faction => faction.Id == "marsh:court");
        Assert.Equal([Reed, Human, Reed], court.Races);
        FactionDef playing = Factions.ForGame(content, 3, seed: 1)[2];
        Assert.Equal((court.Id, court.Name, court.Faith), (playing.Id, playing.Name, playing.Faith));
        Assert.Equal(court.Races, playing.Races);

        // The map is from before the pack. Whoever stays keeps the army that it gives them.
        MapFile map = CampaignTests.Map(new MapSite("home", "base:town", "Home", 4, 4, 0, []));
        FactionDef tide = map.Starts[0].Faction with { Name = "Tide", Faith = "base:fire-water", Races = [Elf, Elf, Dwarf] };
        map = map with { Starts = [map.Starts[0] with { Faction = tide, Squads = [new SquadSpec(Heavy, 2), new SquadSpec("base:captain")] }, map.Starts[1]] };
        Assert.Empty(map.Check(content));
        Campaign campaign = map.StartCampaign(content, 1, humanStart: 0);
        Assert.Equal((IEnumerable<string>)[Reed, Reed, Dwarf], campaign.State.Players[0].Faction.Races);
        Assert.Equal(["marsh:reedfolk-heavy-infantry", "base:captain"], campaign.State.Armies[0].Squads.Select(squad => squad.Unit));
        Assert.Equal((IEnumerable<string>)[Reed, Reed, Dwarf], campaign.State.Sites[0].People!.Races);
        Assert.All(campaign.State.Sites[0].Guards.Select(guard => content.Units[guard.Unit]).Where(unit => unit.Conventional), unit => Assert.Equal(Reed, unit.Race));
        Assert.Equal((IEnumerable<string>)[Elf, Elf, Dwarf], map.Starts[0].Faction.Races);

        MapFile chosen = map.WithFactions(content, [.. map.Starts.Select(start => FactionWish.For(content, start.Faction) with { Grip = Grip.BothHands })], seed: 1);
        Assert.Equal(("Tide", 2, Grip.BothHands), (chosen.Starts[0].Faction.Name, chosen.Starts[0].Squads.Count, chosen.Starts[0].Faction.Grip));
        Assert.Same(map, map.AsPlayed(Base));

        // Two starts that become the same people would meet themselves.
        MapFile twice = map with { Starts = [map.Starts[0], map.Starts[1] with { Faction = tide with { Name = "Ebb", Races = [Reed, Elf, Dwarf] } }] };
        Assert.Contains(twice.Check(content), problem => problem.Contains("'Ebb' is the same people as an earlier one", StringComparison.Ordinal));
    }

    /// <summary>A game keeps its races, even if the pack that puts others in their place came later, or no longer says that they are there. Only a culture without them is refused.</summary>
    [Fact]
    public void A_running_game_keeps_its_people()
    {
        MapFile map = CampaignTests.Map(new MapSite("home", "base:town", "Home", 4, 4, 0, []));
        FactionDef tide = map.Starts[0].Faction with { Name = "Tide", Faith = "base:fire-water", Races = [Elf, Elf, Dwarf] };
        map = map with { Starts = [map.Starts[0] with { Faction = tide, Squads = [new SquadSpec(Heavy), new SquadSpec("base:captain")] }, map.Starts[1]] };
        Campaign before = map.StartCampaign(Base, 1, humanStart: 0);
        string file = Path.Combine(_folder, "old.save.json");
        SaveFile.Write(file, map, before.State);

        GameContent content = Marsh();
        Campaign loaded = SaveFile.Load(file, content).Campaign;
        Assert.Equal(before.State.Hash(), loaded.State.Hash());
        Assert.Equal((IEnumerable<string>)[Elf, Elf, Dwarf], loaded.State.Players[0].Faction.Races);
        Assert.All(loaded.RecruitsAt(loaded.State.Sites[0]).Where(unit => unit.Conventional), unit => Assert.Contains(unit.Race, (string[])[Elf, Dwarf]));
        CampaignTests.PlayRound(loaded);
        CampaignTests.PlayRound(before);
        Assert.Equal(before.State.Hash(), loaded.State.Hash());

        string save = File.ReadAllText(file);
        File.WriteAllText(file, save.Replace($"\"{Elf}\"", $"\"{Reed}\"", StringComparison.Ordinal));
        Assert.Contains(Reed, SaveFile.Load(file, content).Campaign.State.Players[0].Faction.Races);
        File.WriteAllText(file, save.Replace($"\"{Elf}\"", $"\"{Reed}\"", StringComparison.Ordinal).Replace("base:fire-water", "base:fire", StringComparison.Ordinal));
        FactionDef embers = SaveFile.Load(file, content).Campaign.State.Players[0].Faction;
        Assert.Equal((Fire, Reed), (embers.Faith, embers.LeadingRace));
        GameContent without = content with { Cultures = content.Cultures.Values.Select(culture => culture with { Races = [Human, Dwarf] }).ToFrozenDictionary(culture => culture.Id) };
        Assert.Contains($"cannot have the race '{Reed}'", Assert.Throws<ContentException>(() => SaveFile.Load(file, without)).Message, StringComparison.Ordinal);
    }

    /// <summary>A pack can change the size of its squads. In a game from before the healthiest stay, and what the others had heals them. All others are as they were.</summary>
    [Fact]
    public void A_running_game_goes_on_with_squads_of_another_size()
    {
        GameContent before = Marsh(only: MarshPack.Reedlings.Replace("\"figures\": 3,", "\"figures\": 6,", StringComparison.Ordinal));
        MapFile map = CampaignTests.Map(new MapSite("home", "base:capital", "Home", 4, 4, 0, []), new MapSite("camp", "base:bandit-camp", "Camp", 8, 4, 150, [new SquadSpec("base:bandit")]));
        FactionDef tide = map.Starts[0].Faction with { Name = "Tide", Faith = "base:fire-water", Races = [Reed, Reed, Dwarf] };
        map = map with { Starts = [map.Starts[0] with { Faction = tide, Squads = [new SquadSpec(Heavy, 2), new SquadSpec("base:captain")] }, map.Starts[1]] };
        string file = Path.Combine(_folder, "old.save.json");
        Campaign begun = map.StartCampaign(before, 1, humanStart: 0);
        List<int> hurt = begun.State.Armies[0].Squads[0].FigureHealth;
        int full = hurt[0];
        Assert.Equal(6, hurt.Count);
        Assert.Contains(begun.State.Sites[0].Home, squad => squad.Unit == begun.State.Armies[0].Squads[0].Unit && squad.FigureHealth.Count == 6);
        hurt.Clear();
        hurt.AddRange([100, full, full / 2, 200]);
        SaveFile.Write(file, map, begun.State);
        Assert.Equal(begun.State.Hash(), SaveFile.Load(file, before).Campaign.State.Hash());

        GameContent content = Marsh();
        Campaign campaign = SaveFile.Load(file, content).Campaign;
        Army army = campaign.State.Armies[0];
        Assert.Equal(3, content.Units[army.Squads[0].Unit].Figures);
        Assert.Equal([full, (full / 2) + 100, 200], army.Squads[0].FigureHealth);
        Assert.All(campaign.State.Sites[0].Defenders(), squad => Assert.Equal(content.Units[squad.Unit].Figures, squad.FigureHealth.Count));
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(8, 4))).IsDone);
        Battle battle = campaign.CreatePendingBattle();
        BattleAi.PlayOut(battle);
        campaign.FinishPendingBattle(battle);
        CampaignTests.PlayRound(campaign);
        Assert.All(army.Squads, squad => Assert.InRange(squad.FigureHealth.Count, 1, content.Units[squad.Unit].Figures));
    }

    [Fact]
    public void Traits_and_types_change_what_they_name_and_nothing_else()
    {
        GameContent content = Marsh();
        UnitDef type = content.Units[Heavy];
        UnitDef great = content.Units["marsh:reedfolk-heavy-infantry"];
        Assert.Equal(("Great Reed Heavy Infantry", "Great Reedling", 3), (great.Name, great.People, great.Figures));

        // What the type has of its own counts from the type, and the rest is that of every Reedling.
        Assert.Equal(
            (Of(type.Health, 13000), Of(type.Melee.Attack, 13500), Of(type.Melee.IntervalMs, 8500), Of(type.Mass, 13000), Of(type.Speed, 10500), Of(type.Look!.Size, 11500), Of(type.Look.Girth, 9000)),
            (great.Health, great.Melee.Attack, great.Melee.IntervalMs, great.Mass, great.Speed, great.Look!.Size, great.Look.Girth));
        Assert.Equal((type.Melee.Reach, type.Radius), (great.Melee.Reach, great.Radius));
        Assert.Equal((type.Armour, type.Defence, type.Melee.Offence, type.Price, type.Needs, type.March, type.Building), (great.Armour, great.Defence, great.Melee.Offence, great.Price, great.Needs, great.March, great.Building));

        foreach (UnitDef other in content.Units.Values.Where(unit => unit is { Conventional: true, Race: Human } && unit.Id != Heavy))
        {
            UnitDef reed = content.Units[content.Races[Reed].VersionOf(other.Id)];
            Assert.Equal((other.Figures, null, Of(other.Health, 9000), Of(other.Speed, 10400), other.Mass, other.Radius, "8aa37a"), (reed.Figures, reed.People, reed.Health, reed.Speed, reed.Mass, reed.Radius, reed.Look!.Skin));
        }

        UnitDef mud = Marsh(MarshPack.Mudlings).Units["marsh:mudfolk-light-infantry"];
        UnitDef light = content.Units["base:light-infantry"];
        Assert.Equal((2, Of(light.Radius, 14000), Of(light.Melee.Reach, 12000), Of(light.Mass, 30000)), (mud.Figures, mud.Radius, mud.Melee.Reach, mud.Mass));
        Assert.Equal((light.Armour + 12, 12, light.March), (mud.Armour, mud.NaturalArmour, mud.March));

        // Nobody else in the content is any different.
        Assert.All(Base.Units.Values, unit => Assert.Equal((unit.Figures, unit.Health, unit.Melee, unit.Ranged, unit.Speed, unit.Radius, unit.Mass, unit.Look, unit.People), Numbers(content.Units[unit.Id])));

        static int Of(int value, int basisPoints) => FixedMath.ApplyBasisPoints(value, basisPoints);

        static (int, int, MeleeDef, RangedDef?, int, int, int, LookDef?, string?) Numbers(UnitDef unit) =>
            (unit.Figures, unit.Health, unit.Melee, unit.Ranged, unit.Speed, unit.Radius, unit.Mass, unit.Look, unit.People);
    }

    [Fact]
    public void People_of_a_faith_have_their_own_word_and_colours_but_no_other_numbers()
    {
        GameContent content = Marsh();
        UnitDef light = content.Units["marsh:reedfolk-light-infantry"];
        UnitDef great = content.Units["marsh:reedfolk-heavy-infantry"];
        FactionDef steam = content.Factions["base:order"] with { Faith = "base:fire-water", Races = [Reed, Reed, Reed] };
        Assert.Equal(new PeopleWords("Steam Reedling", "They live where the water boils."), content.PeopleOf(light, steam.Faith));
        Assert.Equal(new PeopleWords("Steam Great Reedling", "They live where the water boils."), content.PeopleOf(great, steam.Faith));
        Assert.Equal(new PeopleWords("Reedling", "The oldest of them."), content.PeopleOf(light, Water));
        Assert.Equal(new PeopleWords("Great Reedling", string.Empty), content.PeopleOf(great, "base:death-water"));
        Assert.Equal(new PeopleWords("Reedling", string.Empty), content.PeopleOf(light, faith: null));
        Assert.All((string[])["base:light-infantry", "base:elf-light-infantry", "base:captain", "base:wolf"], unit => Assert.Null(content.PeopleOf(content.Units[unit], steam.Faith)));

        // The colours of the kind, of the race and of the hair that everybody has.
        Assert.Equal(("c9b08a", "3a5a3a"), Colours(content.LookOf(light, steam)));
        Assert.Equal(("8aa37a", LookDef.UsualHair), Colours(content.LookOf(light, steam with { Faith = "base:death-water" })));
        Assert.Equal(("8aa37a", LookDef.UsualHair), Colours(content.LookOf(light, owner: null)));

        // The faith of a squad counts before that of its ruler, also for the captains of a faction.
        Assert.Equal(("c9b08a", "3a5a3a"), Colours(content.LookOf(light, steam with { Faith = "base:fire" }, faith: "base:fire-water")));
        Assert.Equal(("8aa37a", LookDef.UsualHair), Colours(content.LookOf(light, steam, faith: Water)));
        Assert.Equal(("c9b08a", "3a5a3a"), Colours(content.LookOf(content.Units["base:captain"], steam)));
        Assert.Equal(content.LookOf(light, steam) with { Skin = "8aa37a", Hair = LookDef.UsualHair }, content.LookOf(light, steam with { Faith = Water }));

        static (string, string) Colours(LookDef look) => (look.Skin, look.Hair);
    }

    /// <summary>Squads of two large and of five small figures fight like all others: everybody stands on the field, and nobody is left over.</summary>
    [Fact]
    public void Squads_of_two_and_of_five_fight_whole_battles()
    {
        GameContent content = Marsh(MarshPack.Mudlings);
        UnitDef[] mud = [.. ((string[])["light-infantry", "heavy-infantry", "archer", "light-infantry"]).Select(type => content.Units[$"{Mud}-{type}"])];
        UnitDef[] others = [.. ((string[])["light-infantry", "heavy-infantry", "archer", "light-infantry"]).Select(type => content.Units[$"base:{type}"])];
        Assert.Equal([2, 5, 5, 2], mud.Select(unit => unit.Figures));
        Battle battle = new(content.Rules, ArenaFactory.Create(new Rng(3), squads: 4), Duels.Setups(mud), Duels.Setups(others), new Rng(3));
        Assert.Equal([2, 5, 5, 2], battle.Squads.Where(squad => squad.Side == Battle.Attacker).Select(squad => squad.Figures.Count));
        BattleAi.PlayOut(battle);
        Assert.True(battle.IsOver);

        // Two of them are worth about as much as six, or the numbers of this pack would prove nothing.
        DuelResult result = Duels.Play(content.Rules, mud, others, battles: 40, seed: 1);
        Assert.InRange(result.Wins, 4, 36);
    }

    /// <summary>The computer leads branches like everybody: it recruits them, heals them and fights with them.</summary>
    [Fact]
    public void Whole_campaigns_can_be_played_with_them()
    {
        GameContent content = Marsh(MarshPack.Mudlings);
        FactionWish[] wishes = [FactionWish.Any with { Element = Water, OtherElement = Life, Races = [Mud, Reed, Elf] }, FactionWish.Any with { Element = Water, OtherElement = Fire, Races = [Reed, Mud, Dwarf] }];
        IReadOnlyList<FactionDef> factions = Factions.ForGame(content, wishes, [], seed: 2);
        Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(2), factions), seed: 2).StartCampaign(content, 2, humanStart: null);

        // The computer does not pay for heavy infantry so early.
        string[] given = [$"{Mud}-heavy-infantry", $"{Reed}-heavy-infantry"];
        foreach (int player in Enumerable.Range(0, campaign.State.Players.Count))
        {
            campaign.State.Armies.First(army => army.Owner == player).Squads.AddRange(given.Select(unit => Squad.Fresh(content, campaign.State.TakeId(), unit, 1)));
        }

        HashSet<string> seen = [];
        while (campaign.State.Turn <= 20 && campaign.State.Winner is null)
        {
            CampaignAi.PlayTurn(campaign);
            IEnumerable<Squad> squads = campaign.State.Armies.SelectMany(army => army.Squads).Concat(campaign.State.Sites.SelectMany(site => site.Guards));
            seen.UnionWith(squads.Where(squad => squad.Experience > 0).Select(squad => squad.Unit));
            Assert.All(squads, squad => Assert.InRange(squad.FigureHealth.Count, 1, content.Units[squad.Unit].Figures));
        }

        // All of them have fought: squads of two, five and three.
        Assert.All([.. given, $"{Mud}-light-infantry"], unit => Assert.Contains(unit, seen));
    }

    /// <summary>What nobody has drawn for a branch is borrowed from the race whose place it takes, and then from the type.</summary>
    [Fact]
    public void A_branch_borrows_the_pictures_of_its_family_first()
    {
        GameContent content = Marsh();
        UnitDef reed = content.Units["marsh:reedfolk-light-infantry"];
        UnitDef elf = content.Units["base:elf-light-infantry"];
        SpriteDef ofType = new("base:light-infantry", 24, 2, []);
        SpriteDef ofFamily = ofType with { Unit = elf.Id };
        SpriteDef ofIts = ofType with { Unit = reed.Id };
        Assert.Null(content.PicturesOf(reed, owner: null));
        Assert.Equal(new UnitPictures(ofType, FixedMath.ApplyBasisPoints(9400, 9000), 9400), With(ofType).PicturesOf(reed, owner: null));
        Assert.Equal(
            new UnitPictures(ofFamily, (int)((long)reed.Look!.Size * reed.Look.Girth * FixedMath.Whole / ((long)elf.Look!.Size * elf.Look.Girth)), reed.Look.Size * FixedMath.Whole / elf.Look.Size),
            With(ofType, ofFamily).PicturesOf(reed, owner: null));
        Assert.Equal(new UnitPictures(ofIts), With(ofType, ofFamily, ofIts).PicturesOf(reed, owner: null));

        GameContent With(params SpriteDef[] sprites) => content with { Sprites = sprites.ToFrozenDictionary(sprite => new SpriteKey(sprite.Unit)) };
    }

    [Theory]
    [InlineData("\"of\": \"base:elf\"", "\"of\": \"marsh:nobody\"", "branch.of names an unknown race, 'marsh:nobody'")]
    [InlineData("\"of\": \"base:elf\"", "\"of\": \"marsh:mudfolk\"", "branch.of has to name a race that stands in for no other")]
    [InlineData("\"elements\": [\"base:water\"], \"beside\"", "\"elements\": [], \"beside\"", "branch needs an element or a culture")]
    [InlineData("\"elements\": [\"base:water\"], \"beside\"", "\"elements\": [\"marsh:mud\"], \"beside\"", "branch.elements names an unknown element, 'marsh:mud'")]
    [InlineData("\"beside\": [\"base:life\"]", "\"beside\": [\"marsh:mud\"]", "branch.beside names an unknown element, 'marsh:mud'")]
    [InlineData("\"beside\": [\"base:life\"]", "\"beside\": [\"base:water\"]", "branch names the element 'base:water' twice")]
    [InlineData("\"of\": \"base:elf\"", "\"of\": \"base:human\"", "marsh:mudfolk and marsh:reedfolk both stand in for 'base:human' under 'base:water'")]
    [InlineData("\"type\": \"base:heavy-infantry\"", "\"type\": \"base:wolf\"", "types names 'base:wolf', which is not a conventional type")]
    [InlineData("\"type\": \"base:heavy-infantry\"", "\"type\": \"base:elf-heavy-infantry\"", "types names 'base:elf-heavy-infantry', which is not a conventional type")]
    [InlineData("\"figures\": 3", "\"figures\": 9", "figures is 9, outside 1 to 8")]
    [InlineData("\"health\": 13000", "\"health\": 80001", "health is 80001, outside 1250 to 80000")]
    [InlineData("\"speed\": 10500, \"size\"", "\"speed\": 20001, \"size\"", "speed is 20001, outside 5000 to 20000")]
    [InlineData("\"speed\": 10400", "\"speed\": 4999", "speed is 4999, outside 5000 to 20000")]
    [InlineData("\"skin\": \"8aa37a\"", "\"skin\": \"green\"", "color 'green' must be six hex digits")]
    [InlineData("\"skin\": \"c9b08a\"", "\"skin\": \"sandy\"", "color 'sandy' must be six hex digits")]
    [InlineData("[\"base:water\", \"base:fire\"]", "[\"base:water\"]", "every entry of kinds needs two elements")]
    [InlineData("[\"base:water\", \"base:fire\"]", "[\"base:water\", \"marsh:mud\"]", "kinds names an unknown element, 'marsh:mud'")]
    [InlineData("[\"base:water\", \"base:fire\"]", "[\"base:water\", \"base:water\"]", "kinds has base:water and base:water twice")]
    [InlineData("\"word\": \"Steam\"", "\"word\": \" \"", "kinds: word is empty")]
    [InlineData("\"people\": \"Great Reedling\"", "\"people\": \"\"", "people is empty")]
    public void Mistakes_are_named(string right, string wrong, string expected)
    {
        Assert.Contains(right, MarshPack.Reedlings, StringComparison.Ordinal);
        ContentException error = Assert.Throws<ContentException>(() => Marsh(MarshPack.Mudlings, only: MarshPack.Reedlings.Replace(right, wrong, StringComparison.Ordinal)));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Factions_and_cultures_cannot_have_a_branch_that_is_not_there()
    {
        ContentException error = Assert.Throws<ContentException>(() => Marsh(factions: Faction(Fire, Elf, Reed, Human)));
        Assert.Equal([$"marsh:court: a faction of the faith 'base:fire' and the culture 'base:celtic' cannot have the race '{Reed}'."], error.Problems);
        Assert.NotNull(Marsh(factions: Faction("base:fire-water", Elf, Reed, Human)));

        string tide = Faction("base:fire-water", Reed, Human, Elf).Replace("marsh:court", "marsh:tide", StringComparison.Ordinal);
        error = Assert.Throws<ContentException>(() => Marsh(factions: $"{Faction("base:fire-water", Elf, Human, Elf)}, {tide}"));
        Assert.Equal(["marsh:tide: in a new game this is the same people as marsh:court."], error.Problems);
        Assert.NotNull(Marsh(factions: $"{Faction("base:life-water", Elf, Human, Elf)}, {tide.Replace("fire-water", "life-water", StringComparison.Ordinal)}"));

        File.WriteAllText(Path.Combine(_folder, "cultures.json"), """[{ "id": "marsh:reed-folk", "name": "Reed Folk", "races": ["base:elf", "marsh:reedfolk"] }]""");
        error = Assert.Throws<ContentException>(() => Marsh());
        Assert.Equal([$"marsh:reed-folk: '{Reed}' stands in for another race, so no culture lists it."], error.Problems);

        File.WriteAllText(Path.Combine(_folder, "cultures.json"), """[{ "id": "marsh:nobody", "name": "Nobody", "races": [] }]""");
        error = Assert.Throws<ContentException>(() => Marsh());
        Assert.Equal(["marsh:nobody: 'races' needs a race, or nobody can be of this culture."], error.Problems);
    }

    /// <param name="faith">Of a ready-made faction that a pack could bring.</param>
    private static string Faction(string faith, params string[] races) =>
        $$"""{ "id": "marsh:court", "name": "Court", "color": "406080", "faith": "{{faith}}", "culture": "base:celtic", "races": [{{string.Join(", ", races.Select(race => $"\"{race}\""))}}] }""";

    /// <param name="more">Another race of the pack, or nothing.</param>
    /// <param name="only">What stands in it instead of the usual Reedlings.</param>
    private GameContent Marsh(string more = "", string only = MarshPack.Reedlings, string factions = "") => MarshPack.Load(_folder, more.Length > 0 ? $"{only}, {more}" : only, factions);
}
