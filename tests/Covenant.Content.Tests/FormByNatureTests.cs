using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>What some troops of a race resist, carry in them and learn in another way than the rest of it. See docs/design/factions.md.</summary>
public sealed class FormByNatureTests : IDisposable
{
    private const string Shore = MarshPack.Shorefolk;
    private const string Light = "base:light-infantry";
    private const string Captain = "base:captain";
    private const string Water = "base:water";
    private const string Fire = "base:fire";
    private const string BellNature = "\"gift\": { \"attack\": 400, \"worth\": 300 }, \"learning\": 9000";
    private const string ReedNature = "\"resistance\": { \"base:water\": 1500 }";
    private const string AllTypes = "base:light-infantry and base:skirmisher and base:heavy-infantry and base:light-cavalry and base:mounted-archer and base:heavy-cavalry and base:archer and base:armoured-archer and base:ranger";

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// A form comes before the usual version of its type, and that comes before the race. Each of the three stands for itself, nothing is
    /// ever added up, and nothing is an answer too. It is the same for a race that does not know what else sets it apart.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void What_an_entry_says_takes_the_place_of_what_the_race_says(bool hasTraits)
    {
        Dictionary<string, int> water = new() { [Water] = 1500 };
        Dictionary<string, int> fire = new() { [Fire] = 700 };
        RaceDef race = Marsh().Races[Shore];
        race = race with { Traits = hasTraits ? race.Traits : null, Resistance = water, Gift = new GiftDef(400, 300), Learning = 8000 };
        RaceTypeDef usual = new(Light);
        RaceTypeDef form = new(Light, Form: "old", Follows: []);

        AssertNature("base:water=1500", 400, 8000, own: null, form: null);
        AssertNature("base:water=1500", 400, 8000, usual, form: null);
        AssertNature("base:water=1500", 400, 9000, usual with { Learning = 9000 }, form: null);
        AssertNature("base:fire=700", 400, 9000, usual with { Learning = 9000 }, form with { Resistance = fire });
        AssertNature("base:fire=700", 200, 8000, usual with { Resistance = fire }, form with { Gift = new GiftDef(200, 100) });
        AssertNature("base:water=1500", 0, 10000, usual with { Gift = new GiftDef(100, 100), Learning = 7000 }, form with { Gift = new GiftDef(0, 0), Learning = FixedMath.Whole });
        AssertNature(string.Empty, 100, 8000, usual with { Gift = new GiftDef(100, 100) }, form with { Resistance = new Dictionary<string, int>() });
        AssertNature("base:fire=700", 200, 6000, own: null, form with { Resistance = fire, Gift = new GiftDef(200, 100), Learning = 6000 });

        // Only the type that an entry names has it.
        UnitDef archer = (race with { Types = [form with { Learning = 6000 }, usual with { Learning = 7000 }] }).VersionOf(Base.Units["base:archer"]);
        Assert.Equal((8000, 400), (archer.Learning, archer.Gift!.Attack));

        void AssertNature(string resistance, int attack, int learning, RaceTypeDef? own, RaceTypeDef? form)
        {
            UnitDef unit = (race with { Types = [.. ((RaceTypeDef?[])[form, own]).OfType<RaceTypeDef>()] }).VersionOf(Base.Units[Light], form);
            Assert.Equal((resistance, attack, learning), (Told(unit.Resistance), unit.Gift?.Attack ?? 0, unit.Learning));
        }
    }

    /// <summary>The faith of the faction adds to it, as to what a whole race has. Whoever has no such form has nothing of it.</summary>
    [Fact]
    public void The_forms_of_the_example_have_what_the_page_says()
    {
        GameContent content = Marsh();
        FactionDef bells = People(MarshPack.Belltowers, "base:air-earth");
        FactionDef reeds = People(MarshPack.Delta, "base:life-water");
        foreach (UnitDef type in Base.Units.Values.Where(unit => unit is { Conventional: true, Elite: false, Race: "base:human" }))
        {
            UnitDef bell = content.VersionOf(Shore, type.Id, bells);
            Assert.Equal(("bell", "base:air=400 base:earth=400", 9000, null), (bell.Form, Told(content.MagicOf(bells, bell, null)?.Blows), bell.Learning, bell.Resistance));
            Assert.Equal(("Bellfounder, one of the Shorelings", $"Bellfounder {type.Name}"), (bell.People, bell.Name));

            UnitDef reed = content.VersionOf(Shore, type.Id, reeds);
            bool isReed = type.Id is Light or "base:skirmisher" or "base:archer" or "base:ranger";
            Assert.Equal((isReed ? "reed" : null, isReed ? "base:water=1500" : string.Empty, FixedMath.Whole, null), (reed.Form, Told(reed.Resistance), reed.Learning, reed.Gift));
            Assert.Equal((isReed ? 1500 : 0) + content.ResistanceOf(reeds)[Water], content.ResistanceOf(reeds, reed, null)![Water]);

            UnitDef usual = content.VersionOf(Shore, type.Id, People("base:norse", "base:air-earth"));
            Assert.Equal((null, null, null, FixedMath.Whole), (usual.Form, usual.Resistance, usual.Gift, usual.Learning));
        }

        // Whoever compares two packs sees it in the last three columns.
        string[] lines = [.. Offers.Lines(content)];
        Assert.EndsWith("\tresistance\tgift\tlearning", lines[0], StringComparison.Ordinal);
        Assert.EndsWith("\tbase:water=1500\t0\t10000", LineOf(MarshPack.Delta, $"{Shore}-archer-reed"), StringComparison.Ordinal);
        Assert.EndsWith("\t\t0\t10000", LineOf(MarshPack.Delta, $"{Shore}-heavy-infantry"), StringComparison.Ordinal);
        Assert.EndsWith("\t\t400\t9000", LineOf(MarshPack.Belltowers, $"{Shore}-heavy-infantry-bell"), StringComparison.Ordinal);

        string LineOf(string culture, string unit) => lines.Single(line => line.StartsWith($"{culture}\tbase:life-water\t{Shore}\t{unit}\t", StringComparison.Ordinal));
    }

    /// <summary>Two forms of one race stand side by side in a battle, and each of them learns at its own pace: 80 of 100 as usual, and 56.</summary>
    [Fact]
    public void Two_forms_of_a_race_learn_at_their_own_pace()
    {
        GameContent content = Marsh(ReedNature, $"{ReedNature}, \"learning\": 7000");
        string[] units = [Captain, $"{Shore}-archer-reed", $"{Shore}-heavy-infantry", "base:dwarf-light-infantry"];
        MapFile map = CampaignTests.Duel([.. units.Select(unit => new SquadSpec(unit, Level: 10))], [new SquadSpec("base:ogre"), new SquadSpec("base:ogre")], distance: 6);
        FactionDef people = People(MarshPack.Delta, "base:life-water") with { Races = [Shore, "base:human", "base:dwarf"] };
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Faction = people }, map.Starts[1]] }).StartCampaign(content, 1, humanStart: 0);
        campaign.State.Armies[1].HasFled = true;
        Army army = campaign.State.Armies[0];
        int[] squads = [.. army.Squads.Select(squad => squad.Id)];
        Assert.Equal([12500, 5600, 8000, 8000], army.Squads.Select(squad => campaign.ExperienceShareOf(0, squad)));
        Assert.True(campaign.Execute(new MoveArmy(army.Id, campaign.State.Armies[1].Position)).IsDone);
        BattleResolved resolved = campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>().Single();
        Assert.Equal(BattleOutcome.AttackerWins, resolved.Outcome);
        Assert.True(resolved.AttackerExperience >= 50, $"with {resolved.AttackerExperience} experience each nobody sees a difference");
        Assert.Equal(((int[])[12500, 5600, 8000, 8000]).Select(share => FixedMath.ApplyBasisPoints(resolved.AttackerExperience, share)), squads.Select(squad => resolved.Learned[squad]));
    }

    /// <summary>
    /// Reports let squads fight each other that are different, and none twice. How fast somebody learns is no difference in a fight, and two
    /// entries of a pack can write the same thing twice.
    /// </summary>
    [Fact]
    public void Those_who_fight_alike_are_told_by_what_they_have_and_not_by_who_wrote_it()
    {
        UnitDef light = Base.Units[Light];
        RaceDef race = Marsh().Races[Shore];
        UnitDef plain = Of(new RaceTypeDef());
        UnitDef water = Of(new RaceTypeDef(Resistance: new Dictionary<string, int> { [Water] = 1500 }));
        UnitDef gift = Of(new RaceTypeDef(Gift: new GiftDef(400, 300)));
        AssertAlike(true, plain, Of(new RaceTypeDef(Learning: 6000)));
        AssertAlike(true, plain, Of(new RaceTypeDef(Resistance: new Dictionary<string, int>())));
        AssertAlike(true, plain, Of(new RaceTypeDef(Resistance: new Dictionary<string, int> { [Fire] = 0 })));
        AssertAlike(true, plain, Of(new RaceTypeDef(Gift: new GiftDef(0, 0))));
        AssertAlike(true, water, Of(new RaceTypeDef(Resistance: new Dictionary<string, int> { [Water] = 1500 })));
        AssertAlike(true, gift, Of(new RaceTypeDef(Gift: new GiftDef(400, 300))));
        AssertAlike(false, plain, water);
        AssertAlike(false, plain, gift);
        AssertAlike(false, water, Of(new RaceTypeDef(Resistance: new Dictionary<string, int> { [Water] = 1400 })));
        AssertAlike(false, water, Of(new RaceTypeDef(Resistance: new Dictionary<string, int> { [Water] = 1500, [Fire] = 100 })));
        AssertAlike(false, gift, Of(new RaceTypeDef(Gift: new GiftDef(400, 200))));
        AssertAlike(false, plain, Of(new RaceTypeDef(Health: 11000)));

        UnitDef Of(RaceTypeDef own)
        {
            RaceTypeDef form = own with { Type = Light, Form = "old", Follows = [], Adjective = "Old Shore" };
            return (race with { Types = [form] }).VersionOf(light, form);
        }

        static void AssertAlike(bool expected, UnitDef one, UnitDef other) => Assert.Equal((expected, expected), (one.FightsLike(other), other.FightsLike(one)));
    }

    [Theory]
    [InlineData(BellNature, "\"learning\": 4999", $"marsh:shorefolk: types, {AllTypes} as 'bell': learning is 4999, outside 5000 to 10000.")]
    [InlineData(BellNature, "\"learning\": 10001", $"marsh:shorefolk: types, {AllTypes} as 'bell': learning is 10001, outside 5000 to 10000.")]
    [InlineData(BellNature, "\"gift\": { \"attack\": 2001, \"worth\": 300 }", $"marsh:shorefolk: types, {AllTypes} as 'bell': gift.attack is 2001, outside 0 to 2000.")]
    [InlineData(BellNature, "\"gift\": { \"attack\": 400, \"worth\": 5001 }", $"marsh:shorefolk: types, {AllTypes} as 'bell': gift.worth is 5001, outside 0 to 5000.")]
    [InlineData(
        ReedNature, "\"resistance\": { \"base:water\": 5001 }",
        "marsh:shorefolk: types, base:light-infantry and base:skirmisher and base:archer and base:ranger as 'reed': resistance.base:water is 5001, outside 0 to 5000.")]
    [InlineData(
        ReedNature, "\"resistance\": { \"marsh:mist\": 100 }",
        "marsh:shorefolk: types, base:light-infantry and base:skirmisher and base:archer and base:ranger as 'reed': resistance names an unknown element, 'marsh:mist'.")]
    [InlineData(BellNature, "\"gift\": { \"attack\": 0, \"worth\": 0 }, \"learning\": 10000, \"resistance\": {}", null)]
    [InlineData(BellNature, "\"gift\": { \"attack\": 2000, \"worth\": 5000 }, \"learning\": 5000, \"resistance\": { \"base:air\": 5000 }", null)]
    public void Mistakes_are_named(string right, string wrong, string? expected)
    {
        if (expected is null)
        {
            Assert.NotNull(Marsh(right, wrong));
            return;
        }

        Assert.Equal([expected], Assert.Throws<ContentException>(() => Marsh(right, wrong)).Problems);
    }

    private static string Told(IReadOnlyDictionary<string, int>? shares) =>
        string.Join(' ', (shares ?? new Dictionary<string, int>()).OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => $"{entry.Key}={entry.Value}"));

    private static FactionDef People(string culture, string faith) => Base.Factions["base:order"] with { Id = "test:people", Faith = faith, Culture = culture, Races = [Shore, Shore, Shore] };

    /// <summary>The pack with the Shorelings, or with others of whom something is written in another way.</summary>
    private GameContent Marsh(string right = "", string wrong = "")
    {
        Assert.Contains(right, MarshPack.Shorelings, StringComparison.Ordinal);
        string shorelings = right.Length == 0 ? MarshPack.Shorelings : MarshPack.Shorelings.Replace(right, wrong, StringComparison.Ordinal);
        return MarshPack.Load(_folder, $"{shorelings}, {MarshPack.Stilters}", cultures: MarshPack.Cultures);
    }
}
