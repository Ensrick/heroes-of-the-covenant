using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// A pack can give some factions a squad of their own in the place of another one, see <see cref="UnitDef.Replaces"/>. What that means is in
/// docs/procedures/make-a-pack.md. All ids that only these tests have begin with "test:".
/// </summary>
public sealed class ReplacementTests : IDisposable
{
    private const string Breaker = "base:elite-breaker";
    private const string BigOne = "test:big-one";
    private const string Norse = "base:norse";
    private const string Celtic = "base:celtic";

    /// <summary>One large figure in the place of two, and a creature instead of infantry.</summary>
    private const string One = """
        { "id": "test:big-one", "like": "base:elite-breaker", "name": "Big One", "role": "creature", "figures": 1, "health": 60000, "price": 600, "glyph": "Bi",
          "replaces": "base:elite-breaker", "follows": [{ "culture": "base:norse" }] }
        """;

    private static readonly GameContent Base = GuildContent.OpenSet;

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-replacements-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>For everybody else nothing changes, and without a pack nobody has lost anybody.</summary>
    [Fact]
    public void It_takes_the_place_of_the_other_one_for_those_who_follow_and_for_nobody_else()
    {
        GameContent content = Pack(One);
        Assert.All(Base.Units.Values, unit => Assert.Null(unit.Replaces));
        foreach (string culture in Base.Cultures.Keys)
        {
            FactionDef people = Of(culture);
            string[] before = [.. Base.RecruitsOf(people).Select(unit => unit.Id)];
            string[] now = [.. content.RecruitsOf(people).Select(unit => unit.Id)];
            if (culture != Norse)
            {
                Assert.Equal(before, now);
                continue;
            }

            // Nobody has it in the version of any of their races any more, and there is one of the others and not one for every race.
            Assert.Equal(3, before.Count(id => Base.Units[id].Type == Breaker));
            Assert.Equal([.. before.Where(id => Base.Units[id].Type != Breaker).Append(BigOne).Order(StringComparer.Ordinal)], now.Order(StringComparer.Ordinal));
        }
    }

    /// <summary>It comes from the same building and is as much of an elite squad, without a word about either.</summary>
    [Fact]
    public void It_keeps_the_place_in_the_town()
    {
        UnitDef big = Pack(One).Units[BigOne];
        UnitDef breaker = Base.Units[Breaker];
        Assert.Equal((breaker.Building, true, false, 1, UnitRole.Creature), (big.Building, big.Elite, big.Conventional, big.Figures, big.Role));
        Assert.True(Pack(One).IsOfThePeople(big));
        Assert.DoesNotContain(big, Pack(One).CreaturesOf(Of(Norse)));
    }

    /// <summary>What a card says about its building, what can be recruited there and what stands in the save all come from the same list.</summary>
    [Fact]
    public void A_town_offers_it_and_a_save_keeps_it()
    {
        GameContent content = Pack(One);
        MapFile map = CampaignTests.Map(new MapSite("home", "base:capital", "Home", 4, 4, 0, []));
        map = map with { Starts = [map.Starts[0] with { Faction = Of(Norse) }, map.Starts[1]] };
        Campaign campaign = map.StartCampaign(content, 1, humanStart: 0);
        Site home = campaign.State.Sites[0];
        BuildingDef last = content.Buildings[content.Units[BigOne].Building!];
        Assert.Equal([BigOne], campaign.UnlockedBy(home, last).Select(unit => unit.Id));
        home.Buildings.AddRange(content.NeededFor(last, home.Buildings).Select(step => step.Id));
        campaign.GiveGold(0, 5000);
        home.Followers = 5;
        Assert.DoesNotContain(campaign.RecruitsAt(home), unit => (unit.Type ?? unit.Id) == Breaker);
        Assert.False(campaign.Execute(new RecruitSquad(home.Id, Breaker)).IsDone);
        Assert.True(campaign.Execute(new RecruitSquad(home.Id, BigOne)).IsDone);
        Assert.Contains(campaign.State.Armies.SelectMany(army => army.Squads), squad => squad.Unit == BigOne);

        string file = Path.Combine(_folder, "norse.save.json");
        SaveFile.Write(file, map, campaign.State);
        Assert.Equal(campaign.State.Hash(), SaveFile.Load(file, content).Campaign.State.Hash());

        // Without the pack it is missing like every other unit of a pack.
        Assert.Contains(Assert.Throws<ContentException>(() => SaveFile.Load(file, Base)).Problems, problem => problem.Contains($"no loaded pack provides the unit '{BigOne}'", StringComparison.Ordinal));
    }

    /// <summary>Those who are there from the beginning can go as well, and somebody has to fight for the first army.</summary>
    [Fact]
    public void A_computer_recruits_it_like_everybody_else()
    {
        GameContent content = Pack(One.Replace(Breaker, "base:light-infantry", StringComparison.Ordinal).Replace("\"price\": 600", "\"price\": 100", StringComparison.Ordinal));
        MapFile map = CampaignTests.Map(new MapSite("home", "base:capital", "Home", 4, 4, 0, []));
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Faction = Of(Norse) }, map.Starts[1]] }).StartCampaign(content, 1, humanStart: null);
        Dictionary<string, int> joined = [];

        // The rival is far too strong to attack and stays where it is, so that nothing ends the game early.
        campaign.State.Armies.Where(army => army.Owner == 1).SelectMany(army => army.Squads).ToList().ForEach(squad => squad.Level = 60);
        while (campaign.State is { Winner: null, Turn: <= 15 })
        {
            if (campaign.State.ActivePlayer != 0)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            campaign.State.Sites[0].Followers = Math.Max(5, campaign.State.Sites[0].Followers);
            campaign.GiveGold(0, 500);
            foreach (SquadRecruited recruited in CampaignAi.PlayTurn(campaign).OfType<SquadRecruited>().Where(recruited => recruited.Player == 0))
            {
                string type = content.Units[recruited.Unit].Type ?? recruited.Unit;
                joined[type] = joined.GetValueOrDefault(type) + 1;
            }
        }

        Assert.True(joined.ContainsKey(BigOne) && !joined.ContainsKey("base:light-infantry"), string.Join(", ", joined));
    }

    /// <summary>For every faction it has to be clear who is there.</summary>
    [Theory]
    [InlineData("\"replaces\": \"base:elite-breaker\"", "\"replaces\": \"base:nobody\"", "test:big-one: 'replaces' names another unit, and 'base:nobody' is none.")]
    [InlineData("\"replaces\": \"base:elite-breaker\"", "\"replaces\": \"test:big-one\"", "test:big-one: 'replaces' names another unit, and 'test:big-one' is none.")]
    [InlineData("\"replaces\": \"base:elite-breaker\"", "\"replaces\": \"base:elf-elite-breaker\"", "test:big-one: 'base:elf-elite-breaker' is the version that one race has of 'base:elite-breaker'.")]
    [InlineData("\"replaces\": \"base:elite-breaker\"", "\"replaces\": \"base:captain\"", "test:big-one: only a squad can take the place of another one")]
    [InlineData(", \"follows\": [{ \"culture\": \"base:norse\" }]", ", \"conventional\": true", "test:big-one: 'replaces' needs 'follows'")]
    [InlineData("\"figures\": 1", "\"figures\": 1, \"building\": \"base:barracks\"", "test:big-one: comes from 'base:elite-barracks-3' like 'base:elite-breaker', whose place it takes, and not from 'base:barracks'.")]
    public void What_cannot_take_a_place_is_told(string part, string instead, string expected)
    {
        Assert.Contains(part, One, StringComparison.Ordinal);
        ContentException error = Assert.Throws<ContentException>(() => Pack(One.Replace(part, instead, StringComparison.Ordinal)));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void There_are_no_chains_and_never_two_for_the_same_faction()
    {
        const string Second = """
            { "id": "test:second", "like": "base:elite-guard", "name": "Second", "glyph": "Se", "replaces": "base:elite-breaker", "follows": [{ "culture": "base:norse", "faith": "base:earth-fire" }] }
            """;
        string both = Assert.Throws<ContentException>(() => Pack($"{One}, {Second}")).Message;
        Assert.Contains("'base:elite-breaker' can have one unit in its place and not several, but for 'base:earth-fire' and 'base:norse' there are 'test:big-one', 'test:second'.", both, StringComparison.Ordinal);
        Assert.Equal(1, both.Split("can have one unit in its place").Length - 1);

        string chain = Assert.Throws<ContentException>(() => Pack($"{One}, {Second.Replace(Breaker, BigOne, StringComparison.Ordinal)}")).Message;
        Assert.Contains($"test:second: replaces '{BigOne}', which takes the place of '{Breaker}' itself.", chain, StringComparison.Ordinal);

        // Each for its own factions is fine.
        GameContent content = Pack($"{One}, {Second.Replace(Norse, Celtic, StringComparison.Ordinal)}");
        Assert.Contains(content.RecruitsOf(Of(Celtic, "base:earth-fire")), unit => unit.Id == "test:second");
        Assert.DoesNotContain(content.RecruitsOf(Of(Celtic, "base:life-water")), unit => unit.Id == "test:second");
    }

    /// <summary>A creature only joins some, so whoever stands in for it has to be for some of the same.</summary>
    [Fact]
    public void Nobody_takes_a_place_that_is_not_there()
    {
        const string Hound = """
            { "id": "test:hound", "like": "base:wolf", "name": "Hound", "glyph": "Ho", "replaces": "base:unicorn", "follows": [{ "culture": "base:norse" }] }
            """;
        string message = Assert.Throws<ContentException>(() => Pack(Hound)).Message;
        Assert.Contains("test:hound: replaces 'base:unicorn', whom nobody of", message, StringComparison.Ordinal);
    }

    private static FactionDef Of(string culture, string faith = "base:earth-fire") =>
        Factions.Create(Base, "test:people", Base.Faiths[faith], Base.Cultures[culture], ["base:human", "base:elf", "base:dwarf"]);

    private GameContent Pack(string units)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "test", "name": "Test", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "units")).FullName, "test.json"), $"[{units}]");
        return ContentLoader.Load(Folders.BaseContent, _folder);
    }
}
