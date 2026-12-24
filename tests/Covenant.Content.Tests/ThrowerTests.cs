using System.Text.Json.Nodes;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>
/// Units of packs whose shots do damage of an element or burst over an area. The open set has none, so both of these are the examples
/// of docs/procedures/make-a-pack.md, "Somebody who throws at crowds". They stand in tests/packs/marsh, so that reports can load them, too.
/// </summary>
public sealed class ThrowerTests : IDisposable
{
    private const string Creatures = "units/creatures.json";

    /// <summary>The Kettle Ogre and the Pot Thrower.</summary>
    private static readonly string Both = File.ReadAllText(Path.Combine(Folders.Throwers, Creatures));

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent, Folders.Throwers);

    private static readonly UnitDef KettleOgre = Content.Units["marsh:kettle-ogre"];
    private static readonly UnitDef PotThrower = Content.Units["marsh:pot-thrower"];

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-thrower-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_pack_can_have_somebody_who_throws_at_crowds()
    {
        Assert.Equal(new RangedDef(400, 3000, 6000, 3, 10000, 8000, 2000, Element: "base:water", Burst: new(1000, 5000)), KettleOgre.Ranged);

        // The second one takes the rest from its model.
        RangedDef javelins = Content.Units["base:skirmisher"].Ranged!;
        Assert.Equal(javelins with { Attack = 120, Element = "base:water", Burst = new(800, 5000) }, PotThrower.Ranged);
        Assert.All(Content.Units.Values.Where(unit => unit.Id.StartsWith("base:", StringComparison.Ordinal)), unit => Assert.Equal((null, null), (unit.Ranged?.Element, unit.Ranged?.Burst)));
    }

    /// <summary>Every race has a version of its own of a type of troops, and it throws the same.</summary>
    [Fact]
    public void The_version_of_a_race_throws_the_same()
    {
        GameContent content = Load("""[{ "id": "base:skirmisher", "like": "base:skirmisher", "ranged": { "element": "base:water", "burst": { "radius": 800, "share": 5000 } } }]""");
        UnitDef[] versions = [.. content.Units.Values.Where(unit => unit.Type == "base:skirmisher")];
        Assert.True(versions.Length > 1);
        Assert.All(versions, unit => Assert.Equal(("base:water", new BurstDef(800, 5000)), (unit.Ranged!.Element, unit.Ranged.Burst)));
    }

    /// <summary>No bowyer makes anything out of an element, but a hand weapon and armour are of use to everybody with arms.</summary>
    [Fact]
    public void Better_bows_and_arrows_are_only_for_shots_of_steel()
    {
        UnitDef skirmisher = Content.Units["base:skirmisher"];
        Assert.Equal(Kit.Kinds.Order(), KindsOf(skirmisher));
        Assert.Equal(Kit.Kinds.Order(), KindsOf(skirmisher with { Ranged = skirmisher.Ranged! with { Burst = new(800, 5000) } }));
        Assert.Equal([GearKind.Weapon, GearKind.Armour], KindsOf(PotThrower));
        Assert.Empty(KindsOf(KettleOgre));
        Assert.Empty(Content.CraftOf(PotThrower, new Kit(0, Bow: 3, Arrows: 3)));
        Assert.NotEmpty(Content.CraftOf(PotThrower, new Kit(3)));

        static GearKind[] KindsOf(UnitDef unit) => [.. Kit.Kinds.Where(kind => GameContent.Uses(unit, kind)).Order()];
    }

    [Theory]
    [InlineData("\"radius\": 1000", "\"radius\": 499", "marsh:kettle-ogre: ranged.burst.radius is 499, outside 500 to 4000.")]
    [InlineData("\"radius\": 1000", "\"radius\": 4001", "marsh:kettle-ogre: ranged.burst.radius is 4001, outside 500 to 4000.")]
    [InlineData("\"share\": 5000", "\"share\": 900", "marsh:kettle-ogre: ranged.burst.share is 900, outside 1000 to 10000.")]
    [InlineData("\"share\": 5000", "\"share\": 10001", "marsh:kettle-ogre: ranged.burst.share is 10001, outside 1000 to 10000.")]
    [InlineData("\"radius\": 1000, \"share\": 5000", "\"radius\": 1000", "'marsh:kettle-ogre': ")]
    [InlineData("\"radius\": 1000", "\"radios\": 1000", "'marsh:kettle-ogre': ")]
    [InlineData("base:water", "base:watr", "marsh:kettle-ogre: unknown element 'base:watr'.")]
    [InlineData("\"force\": 2000", "\"offence\": 20", "marsh:kettle-ogre: ranged.offence goes through defence, and ranged.element ignores defence anyway. Leave one out.")]
    public void What_is_wrong_is_told(string text, string instead, string expected)
    {
        Assert.Contains(text, Both, StringComparison.Ordinal);
        ContentException error = Assert.Throws<ContentException>(() => Load(Both.Replace(text, instead, StringComparison.Ordinal)));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    /// <summary>The limits themselves, and either of the two without the other.</summary>
    [Theory]
    [InlineData("""{ "element": "base:water" }""")]
    [InlineData("""{ "burst": { "radius": 500, "share": 1000 } }""")]
    [InlineData("""{ "offence": 20, "burst": { "radius": 4000, "share": 10000 } }""")]
    public void Either_goes_without_the_other(string ranged) =>
        Assert.NotNull(Load($$"""[{ "id": "marsh:pot-thrower", "like": "base:skirmisher", "glyph": "Pt", "ranged": {{ranged}} }]""").Units["marsh:pot-thrower"].Ranged);

    [Theory]
    [InlineData(-1)]
    [InlineData((10 * FixedMath.Whole) + 1)]
    public void The_rules_say_within_limits_how_many_stand_close(int burst)
    {
        JsonNode rules = JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")))!;
        rules["pricing"]!["burst"] = burst;
        Write("rules.json", rules.ToJsonString());
        ContentException error = Assert.Throws<ContentException>(() => Load("[]"));
        Assert.Contains($"rules: pricing.burst is {burst}, outside 0 to 100000.", error.Message, StringComparison.Ordinal);
    }

    /// <summary>What the formula says about them. A pack finds the price itself with the report "prices".</summary>
    [Fact]
    public void A_burst_makes_a_shot_worth_more()
    {
        GameRules rules = Content.Rules;
        Assert.Equal(20_000, PointValue.WhomABurstHits(rules, KettleOgre));
        Assert.Equal(18_000, PointValue.WhomABurstHits(rules, PotThrower));
        Assert.Equal(FixedMath.Whole, PointValue.WhomABurstHits(rules, Content.Units["base:skirmisher"]));
        Assert.Equal(3305, PointValue.Of(rules, Content.Units["base:ogre"]));
        Assert.Equal(3343, PointValue.Of(rules, KettleOgre with { Ranged = KettleOgre.Ranged! with { Burst = null } }));
        Assert.Equal(3380, PointValue.Of(rules, KettleOgre));
        Assert.Equal(2032, PointValue.Of(rules, Content.Units["base:skirmisher"]));
        Assert.Equal(2032, PointValue.Of(rules, PotThrower));

        // How many stand close changes nothing for all others.
        GameRules without = rules with { Pricing = rules.Pricing with { Burst = 0 } };
        Assert.All(Content.Units.Values.Where(unit => unit.Ranged?.Burst is null), unit => Assert.Equal(PointValue.Of(rules, unit), PointValue.Of(without, unit)));
    }

    /// <summary>First what somebody large is there for, and then that it throws something before.</summary>
    [Fact]
    public void Their_cards_say_what_they_do()
    {
        Assert.Equal([UnitTrait.HitsSeveral, UnitTrait.FewShots], Content.TraitsOf(KettleOgre));
        Assert.Equal([UnitTrait.FewShots], Content.TraitsOf(PotThrower));
        Assert.Equal([UnitTrait.HitsSeveral, UnitTrait.FewShots, UnitTrait.Slow], Content.TraitsOf(KettleOgre with { Speed = 800 }));
    }

    /// <summary>With captains on both sides and everything else that belongs to a battle. The limits are wide, because this is not about balance.</summary>
    [Fact]
    public void In_whole_battles_it_throws_first_and_a_burst_hits_several()
    {
        const int Battles = 20;
        UnitDef light = Content.Units["base:light-infantry"];
        (int throwing, int bursting, int striking) = (0, 0, 0);
        for (int number = 0; number < Battles; number++)
        {
            Battle battle = new(Content.Rules, new Arena(40, 26), Duels.Setups([KettleOgre]), Duels.Setups([light, light, light]), new Rng((ulong)number));
            List<BattleEvent> events = [];
            BattleAi.PlayOut(battle, events.Add);
            int first = events.FindIndex(one => one is ShotFired { ByFigure: 0 });
            int blow = events.FindIndex(one => one is FigureHit { ByFigure: 0, Kind: HitKind.Blow });
            throwing += first >= 0 && (blow < 0 || first < blow) ? 1 : 0;
            striking += blow >= 0 ? 1 : 0;
            bursting += events.Exists(one => one is FigureHit { ByFigure: 0, Kind: HitKind.Burst }) ? 1 : 0;
            Assert.InRange(events.Count(one => one is ShotFired { ByFigure: 0 }), 0, 3);
            Assert.All(events.OfType<FigureHit>().Where(hit => hit.ByFigure == 0), hit => Assert.Equal(Battle.Defender, battle.SquadOf(hit.Figure).Side));
        }

        Assert.Equal(Battles, throwing);
        Assert.Equal(Battles, striking);
        Assert.True(bursting >= Battles * 3 / 4, $"A burst hit somebody in {bursting} of {Battles} battles.");
    }

    private GameContent Load(string creatures)
    {
        Write(Creatures, creatures);
        Write("pack.json", """{ "id": "marsh", "name": "Marsh", "version": "1.0.0" }""");
        return ContentLoader.Load(Folders.BaseContent, _folder);
    }

    private void Write(string file, string json)
    {
        string path = Path.Combine(_folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }
}
