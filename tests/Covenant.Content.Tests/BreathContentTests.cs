using System.Globalization;
using System.Text.Json.Nodes;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>
/// Creatures of packs who breathe on a crowd and strike in turn. The open set has none, so this is the example of
/// docs/procedures/make-a-pack.md, "A creature with a breath". It stands in tests/packs/marsh, so that reports can load it, too.
/// </summary>
public sealed class BreathContentTests : IDisposable
{
    private const string Creatures = "units/toads.json";

    private static readonly string Record = File.ReadAllText(Path.Combine(Folders.Throwers, Creatures));

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent, Folders.Throwers);

    private static readonly UnitDef Toad = Content.Units["marsh:steam-toad"];

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-breath-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_pack_can_give_a_creature_a_breath()
    {
        Assert.Equal(new BreathDef("Hot steam", "base:fire", 800, 4500, 1500, 600, 1200, 40_000, 3), Toad.Breath);
        Assert.Equal([new BlowDef("right-foot", 8500), new BlowDef("left-foot", 8500), new BlowDef("bite", 13_000, 500, Sweeps: false)], Toad.Melee.Blows);
        Assert.Equal((Stagger.Heavy, 1500), (Toad.WorstStagger, Toad.Mass));
        Assert.All(Content.Units.Values.Where(unit => unit.Id.StartsWith("base:", StringComparison.Ordinal)), unit => Assert.Equal((null, null), (unit.Breath, unit.Melee.Blows)));

        // What it does not say is that of the giant, and its name can have letters of any language like all others.
        UnitDef giant = Content.Units["base:giant"];
        Assert.Equal((giant.Health, giant.Melee.Attack, giant.Melee.Sweep! with { Arc = 100, Targets = 4 }), (Toad.Health, Toad.Melee.Attack, Toad.Melee.Sweep));
        Assert.Contains(("marsh:steam-toad", "Hot steam"), ContentNames.Of(Content));
    }

    /// <summary>Somebody can be like a creature with a breath and change one number of it, or leave it out.</summary>
    [Fact]
    public void Whoever_is_like_it_breathes_like_it()
    {
        GameContent content = Load($$"""
            [{{Record.Trim()[1..^1]}},
             { "id": "marsh:old-toad", "like": "marsh:steam-toad", "glyph": "Ot", "breath": { "width": 2500 } },
             { "id": "marsh:dry-toad", "like": "marsh:steam-toad", "glyph": "Dt", "breath": null, "melee": { "blows": null } }]
            """);
        Assert.Equal(Toad.Breath! with { Width = 2500 }, content.Units["marsh:old-toad"].Breath);
        Assert.Equal((null, null), (content.Units["marsh:dry-toad"].Breath, content.Units["marsh:dry-toad"].Melee.Blows));
    }

    [Theory]
    [InlineData("damage", 9, 10, 10_000)]
    [InlineData("damage", 10_001, 10, 10_000)]
    [InlineData("range", 999, 1000, 8000)]
    [InlineData("range", 8001, 1000, 8000)]
    [InlineData("width", 499, 500, 4000)]
    [InlineData("width", 4001, 500, 4000)]
    [InlineData("windUpMs", 299, 300, 3000)]
    [InlineData("windUpMs", 3001, 300, 3000)]
    [InlineData("lastsMs", 99, 100, 3000)]
    [InlineData("lastsMs", 3001, 100, 3000)]
    [InlineData("pauseMs", 4999, 5000, 60_000)]
    [InlineData("pauseMs", 60_001, 5000, 60_000)]
    [InlineData("enemies", 0, 1, 12)]
    [InlineData("enemies", 13, 1, 12)]
    public void A_breath_that_makes_no_sense_is_refused(string field, int value, int minimum, int maximum)
    {
        Assert.Contains($"marsh:steam-toad: breath.{field} is {value}, outside {minimum} to {maximum}.", Complaint(toad => toad["breath"]![field] = value), StringComparison.Ordinal);
        foreach (int limit in (int[])[minimum, maximum])
        {
            Assert.NotNull(Load(Change(toad => toad["breath"]![field] = limit)).Units["marsh:steam-toad"].Breath);
        }
    }

    [Fact]
    public void What_else_is_wrong_with_a_breath_is_told()
    {
        Assert.Contains("marsh:steam-toad: unknown element 'base:steam'.", Complaint(toad => toad["breath"]!["element"] = "base:steam"), StringComparison.Ordinal);
        Assert.Contains("marsh:steam-toad: breath.name has 0 letters. It needs at least one, and there is room for 24.", Complaint(toad => toad["breath"]!["name"] = " "), StringComparison.Ordinal);
        Assert.Contains("marsh:steam-toad: breath.name stands in the middle of a sentence", Complaint(toad => toad["breath"]!["name"] = "Hot\nsteam"), StringComparison.Ordinal);
        Assert.Contains("marsh:steam-toad: breath.name has 25 letters.", Complaint(toad => toad["breath"]!["name"] = new string('a', 25)), StringComparison.Ordinal);
        Assert.Contains("'marsh:steam-toad': ", Complaint(toad => toad["breath"]!["heat"] = 5), StringComparison.Ordinal);

        // There are no silent defaults. Whoever forgets one of the nine is told so.
        foreach (string field in JsonNode.Parse(Record)![0]!["breath"]!.AsObject().Select(entry => entry.Key))
        {
            string complaint = Complaint(toad => toad["breath"]!.AsObject().Remove(field));
            Assert.Contains("'marsh:steam-toad': ", complaint, StringComparison.Ordinal);
            Assert.Contains(field, complaint, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("base:heavy-infantry", "marsh:steam-toad: only a creature can have a breath.")]
    [InlineData("base:heavy-cavalry", "marsh:steam-toad: only a creature can have a breath.")]
    [InlineData("base:heavy-cavalry", "marsh:steam-toad: whoever charges like a rider cannot have a breath as well.")]
    [InlineData("base:boar", "marsh:steam-toad: whoever charges like a rider cannot have a breath as well.")]
    public void No_soldier_and_no_rider_has_a_breath(string like, string expected)
    {
        string breath = JsonNode.Parse(Record)![0]!["breath"]!.ToJsonString();
        ContentException error = Assert.Throws<ContentException>(() => Load($$"""[{ "id": "marsh:steam-toad", "like": "{{like}}", "glyph": "St", "breath": {{breath}} }]"""));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    /// <summary>So what a card says about a blow is right, and so are its price and what captains think of it.</summary>
    [Fact]
    public void Shares_of_blows_are_the_whole_on_average()
    {
        Assert.All(Content.Units.Values.Where(unit => unit.Melee.Blows is not null), unit => Assert.Equal(FixedMath.Whole, unit.Melee.Blows!.Average(blow => blow.Attack)));
        Assert.Contains(
            "marsh:steam-toad: the attack of all melee.blows together is 29999. It has to be 30000, so that melee.attack is what they do on average.",
            Complaint(toad => toad["melee"]!["blows"]![0]!["attack"] = 8499), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""[{ "name": "bite" }]""", "melee.blows needs 2 to 6 blows, and there is 1.")]
    [InlineData("""[{ "name": "a" }, { "name": "b" }, { "name": "c" }, { "name": "d" }, { "name": "e" }, { "name": "f" }, { "name": "g" }]""", "melee.blows needs 2 to 6 blows, and there are 7.")]
    [InlineData("""[{ "name": "bite" }, { "name": "bite" }]""", "melee.blows names 'bite' twice.")]
    [InlineData("""[{ "name": "bite" }, { "name": "Right foot" }]""", "the blow 'Right foot' needs a name of 1 to 24 small letters from a to z and hyphens.")]
    [InlineData("""[{ "name": "bite" }, { "name": "" }]""", "the blow '' needs a name of 1 to 24 small letters from a to z and hyphens.")]
    [InlineData("""[{ "name": "bite", "attack": 19001 }, { "name": "foot", "attack": 999 }]""", "melee.blows, attack of 'foot', is 999, outside 1000 to 30000.")]
    [InlineData("""[{ "name": "bite", "attack": 30001 }, { "name": "foot" }]""", "melee.blows, attack of 'bite', is 30001, outside 1000 to 30000.")]
    [InlineData("""[{ "name": "bite", "force": -1 }, { "name": "foot" }]""", "melee.blows, force of 'bite', is -1, outside 0 to 50000.")]
    [InlineData("""[{ "name": "bite", "force": 50001 }, { "name": "foot" }]""", "melee.blows, force of 'bite', is 50001, outside 0 to 50000.")]
    [InlineData("""[{ "name": "bite", "sweeps": false }, { "name": "foot", "sweeps": false }]""", "none of melee.blows sweeps, so there is no use for a melee.sweep.")]
    public void Blows_that_make_no_sense_are_refused(string blows, string expected) =>
        Assert.Contains($"marsh:steam-toad: {expected}", Complaint(toad => toad["melee"]!["blows"] = JsonNode.Parse(blows)), StringComparison.Ordinal);

    [Fact]
    public void Whoever_never_sweeps_does_not_have_to_say_it() =>
        Assert.Contains("marsh:steam-toad: no blow sweeps without a melee.sweep, so 'bite' does not have to say it.", Complaint(toad => toad["melee"]!["sweep"] = null), StringComparison.Ordinal);

    [Theory]
    [InlineData(-1)]
    [InlineData((2 * FixedMath.Whole) + 1)]
    public void The_rules_say_within_limits_how_many_a_breath_meets(int burnt)
    {
        JsonNode rules = JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")))!;
        rules["pricing"]!["burnt"] = burnt;
        Write("rules.json", rules.ToJsonString());
        ContentException error = Assert.Throws<ContentException>(() => Load("[]"));
        Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"rules: pricing.burnt is {burnt}, outside 0 to 20000."), error.Message, StringComparison.Ordinal);
    }

    /// <summary>What the formula says about a giant with a breath, and about blows of which only some sweep. Nothing changes for all others.</summary>
    [Fact]
    public void A_breath_makes_a_creature_worth_more()
    {
        GameRules rules = Content.Rules;
        UnitDef giant = Content.Units["base:giant"];
        int plain = PointValue.Of(rules, giant);
        Assert.InRange(PointValue.Of(rules, giant with { Breath = Toad.Breath }), plain * 104 / 100, plain * 112 / 100);
        Assert.True(PointValue.Of(rules, Toad) < PointValue.Of(rules, Toad with { Melee = Toad.Melee with { Blows = null } }));

        GameRules without = rules with { Pricing = rules.Pricing with { Burnt = 0 } };
        Assert.All(Content.Units.Values.Where(unit => unit.Breath is null), unit => Assert.Equal(PointValue.Of(rules, unit), PointValue.Of(without, unit)));
    }

    /// <summary>
    /// No unhurt soldier of the same level dies of one breath, not even with the highest roll. Only whoever is weak to its element
    /// does. That is what the damage of the example is for.
    /// </summary>
    [Fact]
    public void One_breath_kills_no_unhurt_soldier_of_the_same_level()
    {
        int most = FixedMath.ApplyBasisPoints(Toad.Breath!.Damage, Content.Rules.RollMaximum);
        Assert.All(Content.Units.Values.Where(unit => unit.Role != UnitRole.Creature), unit => Assert.True(unit.Health > most, $"{unit.Id} has {unit.Health} health, and it can do {most}."));
    }

    /// <summary>With captains on both sides and everything else that belongs to a battle. The limits are wide, because this is not about balance.</summary>
    [Fact]
    public void In_whole_battles_it_breathes_on_crowds_and_strikes_in_turn()
    {
        const int Battles = 20;
        UnitDef light = Content.Units["base:light-infantry"];
        (int breaths, int burnt, int bites) = (0, 0, 0);
        for (int number = 0; number < Battles; number++)
        {
            Battle battle = new(Content.Rules, new Arena(40, 26), Duels.Setups([Toad]), Duels.Setups([light, light, light]), new Rng((ulong)number));
            List<BattleEvent> events = [];
            BattleAi.PlayOut(battle, events.Add);
            breaths += events.Count(one => one is BreathBegun);
            burnt += events.Count(one => one is FigureHit { Kind: HitKind.Breath });
            bites += battle.Figures[0].BlowsStruck;
            Assert.All(events.OfType<FigureStaggered>().Where(one => one.Figure == 0), one => Assert.True(one.Stagger <= Stagger.Heavy));
        }

        Assert.True(breaths >= Battles, $"{breaths} breaths in {Battles} battles");
        Assert.True(burnt >= 3 * breaths, $"{burnt} burnt by {breaths} breaths");
        Assert.True(bites > 2 * Battles, $"{bites} blows");
    }

    /// <summary>Captains reckon with a breath: what they say before a battle is what comes, on other fields and with other dice.</summary>
    [Fact]
    public void A_forecast_knows_what_a_breath_does()
    {
        const int Forecasts = 10;
        const int Battles = Forecasts * Encounter.UsualForecast;
        UnitDef archer = Content.Units["base:archer"];
        int without = Foreseen(Toad with { Breath = null });
        int with = Foreseen(Toad);
        Assert.True(with > without + (Battles / 4), $"{with} with a breath and {without} without");

        int Foreseen(UnitDef toad)
        {
            Encounter encounter = new(Content.Rules, Duels.Setups([toad]), Duels.Setups([archer, archer, archer]));
            int foreseen = Enumerable.Range(0, Forecasts).Sum(number => encounter.Foresee(Battle.Attacker, lord: null, (ulong)number, Encounter.UsualForecast).Won);
            int won = encounter.Foresee(Battle.Attacker, lord: null, seed: 99, Battles).Won;
            Assert.True(Math.Abs(won - foreseen) * 100 <= 10 * Battles, $"{won} of {Battles}, and they foresaw {foreseen}.");
            return foreseen;
        }
    }

    private string Complaint(Action<JsonNode> change) => Assert.Throws<ContentException>(() => Load(Change(change))).Message;

    private static string Change(Action<JsonNode> change)
    {
        JsonNode record = JsonNode.Parse(Record)!;
        change(record[0]!);
        return record.ToJsonString();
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
