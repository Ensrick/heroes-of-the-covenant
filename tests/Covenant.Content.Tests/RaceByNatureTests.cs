using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What the troops of a race have by nature: how far they march, how hard they charge, what their skin is good for, and which spells hurt them less. See docs/design/factions.md.</summary>
public sealed class RaceByNatureTests : IDisposable
{
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Archer = "base:archer";
    private const string Riders = "base:heavy-cavalry";
    private const string Captain = "base:captain";
    private const string Water = "base:water";
    private const string Fire = "base:fire";
    private const string Reed = MarshPack.Reedfolk;
    private const string Mud = MarshPack.Mudfolk;
    private const string Stilt = MarshPack.Stiltfolk;
    private const string Bell = MarshPack.Bellfolk;

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);
    private static readonly GridPoint Camp = new(8, 4);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>For a whole race and for a single type alike, and for every one of the nine types.</summary>
    [Fact]
    public void Each_number_changes_what_it_names_and_nothing_else()
    {
        RaceDef bell = Marsh().Races[Bell];
        RaceTraits traits = bell.Traits! with { Armour = FixedMath.Whole };
        RaceDef plain = bell with { Traits = traits };
        Assert.Equal((FixedMath.Whole, FixedMath.Whole, 0), (traits.March, traits.Impact, traits.NaturalArmour));
        foreach (UnitDef type in Types)
        {
            UnitDef usual = plain.VersionOf(type);
            Assert.Equal((type.March, type.Armour, type.Charge, 0), (usual.March, usual.Armour, usual.Charge, usual.NaturalArmour));
            Assert.All(Versions(march: 12000), version => Assert.Equal(usual with { March = Share(type.March, 12000) }, version));
            Assert.All(Versions(armour: 5000), version => Assert.Equal(usual with { Armour = Share(type.Armour, 5000) }, version));
            Assert.All(Versions(armour: 0), version => Assert.Equal(usual with { Armour = 0 }, version));
            Assert.All(Versions(impact: 15000), version => Assert.Equal(usual with { Charge = type.Charge is { } charge ? charge with { Impact = Share(charge.Impact, 15000) } : null }, version));

            // Points help whoever wears nothing, too, and a share never touches them.
            Assert.All(Versions(points: 12), version => Assert.Equal((type.Armour + 12, 12), (version.Armour, version.NaturalArmour)));
            Assert.All(Versions(armour: 5000, points: 12), version => Assert.Equal((usual with { Armour = Share(type.Armour, 5000) + 12 }).ToString(), version.ToString().Replace("NaturalArmour = 12", "NaturalArmour = 0", StringComparison.Ordinal)));

            UnitDef[] Versions(int? march = null, int? armour = null, int? impact = null, int? points = null) =>
            [
                (plain with
                {
                    Traits = traits with
                    {
                        March = march ?? FixedMath.Whole, Armour = armour ?? FixedMath.Whole, Impact = impact ?? FixedMath.Whole, NaturalArmour = points ?? 0,
                    },
                }).VersionOf(type),
                (plain with { Types = [new RaceTypeDef(type.Id, March: march, Armour: armour, Impact: impact, NaturalArmour: points)] }).VersionOf(type),
            ];
        }
    }

    /// <summary>What a type says takes the place of what the race says, and is no share of that.</summary>
    [Fact]
    public void The_people_of_the_example_have_what_the_page_says()
    {
        GameContent content = Marsh();
        UnitDef mud = content.Units[$"{Mud}-light-infantry"];
        Assert.Equal((17, 12), (mud.Armour, mud.NaturalArmour));
        Assert.All(Types.Where(type => type.Id != Light), type => Assert.Equal((type.Armour, 0), (Version(Mud, type).Armour, Version(Mud, type).NaturalArmour)));
        Assert.All(Types, type => Assert.Equal((Share(type.March, 12000), type.Armour), (Version(Stilt, type).March, Version(Stilt, type).Armour)));
        Assert.All(Types, type => Assert.Equal((type.March, Share(type.Armour, 12000)), (Version(Bell, type).March, Version(Bell, type).Armour)));
        Assert.All(
            Types.Where(type => type.Charge is not null),
            type => Assert.Equal(Share(type.Charge!.Impact, type.Id == Riders ? 15000 : FixedMath.Whole), Version(Stilt, type).Charge!.Impact));

        // Two of the riders of the Stilters hit with their charge like three usual ones. Each of them is rounded up by half a point.
        UnitDef rider = Version(Stilt, content.Units[Riders]);
        Assert.InRange((rider.Charge!.Impact * rider.Figures) - (content.Units[Riders].Charge!.Impact * content.Units[Riders].Figures), 0, 1);

        // The open set has nothing of all this but riders of the elves, who charge harder. It is the same with the pack or without it.
        Assert.All(Base.Units.Values, unit => Assert.Equal((unit.Armour, unit.March, unit.Charge, 0), Numbers(content.Units[unit.Id])));
        Assert.All(Base.Races.Values.Where(race => race.Traits is not null), race =>
            Assert.Equal(
                (FixedMath.Whole, FixedMath.Whole, race.Id == "base:elf" ? 11500 : FixedMath.Whole, 0),
                (race.Traits!.March, race.Traits.Armour, race.Traits.Impact, race.Traits.NaturalArmour)));

        UnitDef Version(string race, UnitDef type) => content.Units[content.Races[race].VersionOf(type.Id)];

        static (int, int, ChargeDef?, int) Numbers(UnitDef unit) => (unit.Armour, unit.March, unit.Charge, unit.NaturalArmour);
    }

    /// <summary>An army goes only as far as its slowest squad, whoever they are, and Logistics adds its points and no share.</summary>
    [Fact]
    public void A_race_marches_farther_on_the_map_as_long_as_nobody_else_is_with_it()
    {
        GameContent content = Marsh();
        int usual = content.Units[Heavy].March;
        int farther = Share(usual, 12000);
        Assert.Equal(farther, Rested([$"{Stilt}-heavy-infantry", $"{Stilt}-light-infantry"]));
        Assert.Equal(farther, Rested([Light, $"{Stilt}-heavy-infantry"]));
        Assert.Equal(usual, Rested([$"{Stilt}-heavy-infantry", $"{Stilt}-light-infantry", Heavy]));
        Assert.Equal(farther, Rested([Captain, $"{Stilt}-heavy-infantry"]));
        Assert.Equal(farther + 50, Rested([Captain, $"{Stilt}-heavy-infantry"], "base:logistics"));
        Assert.Equal(usual + 50, Rested([Captain, $"{Stilt}-heavy-infantry", Heavy], "base:logistics"));

        // How far they get after a night, as the rules count it and as every squad has it.
        int Rested(string[] army, string skill = "base:protection")
        {
            Campaign campaign = CampaignTests.Duel([.. army.Select(unit => new SquadSpec(unit))], [new SquadSpec("base:goblin")], distance: 20).StartCampaign(content, 1, humanStart: 0);
            List<Squad> squads = campaign.State.Armies[0].Squads;
            if (army[0] == Captain)
            {
                squads[0].Specialization = skill;
            }

            CampaignTests.PlayRound(campaign);
            Assert.Equal(campaign.FullMovement(squads), CampaignView.MovementLeft(squads));
            return campaign.FullMovement(squads);
        }
    }

    /// <summary>A pack can get these numbers, change them or lose them while somebody plays. The save opens, and from the next turn on everybody has the new ones.</summary>
    [Theory]
    [InlineData("\"march\": 10000", "\"march\": 12000, \"naturalArmour\": 7")]
    [InlineData("\"march\": 20000, \"naturalArmour\": 7", "\"march\": 5000")]
    public void A_running_game_goes_on_with_other_numbers(string first, string then)
    {
        (GameContent before, GameContent after) = (With(first), With(then));
        string[] stilters = [$"{Stilt}-heavy-infantry", $"{Stilt}-light-infantry"];
        MapFile map = CampaignTests.Duel([.. stilters.Select(unit => new SquadSpec(unit))], [new SquadSpec("base:goblin")], distance: 20);
        string file = Path.Combine(_folder, "stilters.save.json");
        SaveFile.Write(file, map, map.StartCampaign(before, 1, humanStart: 0).State);

        // They still go as far today as they could when it began.
        Campaign loaded = SaveFile.Load(file, after).Campaign;
        Army army = loaded.State.Armies[0];
        Assert.Equal(before.Units[stilters[0]].March, CampaignView.MovementLeft(army.Squads));
        Assert.NotEqual(CampaignView.MovementLeft(army.Squads), loaded.FullMovement(army.Squads));
        Assert.True(loaded.Execute(new MoveArmy(army.Id, new GridPoint(4, 6))).IsDone);
        CampaignTests.PlayRound(loaded);
        Assert.Equal(after.Units[stilters[0]].March, CampaignView.MovementLeft(army.Squads));
        Assert.Equal(after.Units[stilters[0]].Armour, loaded.EncounterAt(loaded.State.Armies[1].Position, army.Squads, army.Owner).Begin(seed: 1, number: 0).Squads.First(squad => squad.SquadId == army.Squads[0].Id).Unit.Armour);

        GameContent With(string numbers) => Marsh(MarshPack.Stilters.Replace("\"march\": 12000", numbers, StringComparison.Ordinal));
    }

    /// <summary>It is one armour: a shield, better work and spells change it like that of everybody, and it ends where all armour ends.</summary>
    [Fact]
    public void Natural_armour_adds_to_everything_else()
    {
        GameContent content = Marsh(MarshPack.Mudlings.Replace("\"mass\": 7000", "\"mass\": 7000, \"naturalArmour\": 12", StringComparison.Ordinal));
        UnitDef heavy = content.Units[$"{Mud}-heavy-infantry"];
        SquadChange shield = content.Rules.Equipment.Shield!;
        SquadChange step = content.Rules.Equipment.EveryStep!;
        Assert.Equal(72, ArmourOf(heavy));
        Assert.Equal(92, ArmourOf(heavy, shield));
        Assert.Equal(100, ArmourOf(heavy, shield, step, step, step));
        Assert.Equal(22, ArmourOf(heavy, new SquadChange(Armour: -50)));
        UnitDef bare = (content.Races[Mud] with { Types = [new RaceTypeDef(Archer, NaturalArmour: 12)] }).VersionOf(content.Units[Archer]);
        Assert.Equal((12, 12), (bare.Armour, bare.NaturalArmour));
        Assert.Equal(-38, ArmourOf(bare, new SquadChange(Armour: -50)));

        // The same on the way from the map into a battle. Whoever plays the battle ahead sees it. The strength on the map goes by the
        // price, which is that of the type, as with everything else that a race does better or worse.
        (int armour, int strength, int won) = OnTheMap(Marsh(MarshPack.Mudlings.Replace("\"naturalArmour\": 12", "\"naturalArmour\": 50", StringComparison.Ordinal)));
        (int usual, int same, int less) = OnTheMap(Marsh());
        Assert.Equal((usual + 38, same), (armour, strength));
        Assert.True(won > less, $"with 38 points more they win {won} of 40 battles, and without them {less}");

        int ArmourOf(UnitDef unit, params SquadChange[] changes) =>
            new Battle(content.Rules, ArenaFactory.Create(new Rng(1), squads: 1), Duels.Setups([unit], changesOf: _ => changes), Duels.Setups([content.Units[Light]]), new Rng(1)).Squads[0].Armour;

        static (int Armour, int Strength, int Won) OnTheMap(GameContent content)
        {
            Campaign campaign = CampaignTests.Duel([new SquadSpec($"{Mud}-light-infantry")], [new SquadSpec(Light)], distance: 4).StartCampaign(content, 1, humanStart: 0);
            Army army = campaign.State.Armies[0];
            Encounter encounter = campaign.EncounterAt(Camp, army.Squads, army.Owner);
            int armour = encounter.Begin(seed: 1, number: 0).Squads.Single(squad => squad.SquadId == army.Squads[0].Id).Armour;
            return (armour, campaign.StrengthOf(army.Squads), encounter.Foresee(Battle.Attacker, lord: null, seed: 1, battles: 40).Won);
        }
    }

    /// <summary>The words on a card are about what somebody wears, not about their skin.</summary>
    [Fact]
    public void Hard_skin_is_no_heavy_armour()
    {
        RaceDef bell = Marsh().Races[Bell];
        UnitDef riders = Base.Units[Riders];
        Assert.Contains(UnitTrait.HeavyArmour, Base.TraitsOf(Of(share: FixedMath.Whole, points: 0)));
        Assert.Contains(UnitTrait.HeavyArmour, Base.TraitsOf(Of(share: FixedMath.Whole, points: 30)));
        Assert.DoesNotContain(UnitTrait.HeavyArmour, Base.TraitsOf(Of(share: 5000, points: 28)));

        UnitDef Of(int share, int points) => (bell with { Types = [new RaceTypeDef(Riders, Armour: share, NaturalArmour: points)] }).VersionOf(riders);
    }

    [Theory]
    [InlineData("\"march\": 12000", "\"march\": 4999", "marsh:stiltfolk: march is 4999, outside 5000 to 20000.")]
    [InlineData("\"march\": 12000", "\"march\": 20001", "marsh:stiltfolk: march is 20001, outside 5000 to 20000.")]
    [InlineData("\"march\": 12000", "\"impact\": 20001", "marsh:stiltfolk: impact is 20001, outside 5000 to 20000.")]
    [InlineData("\"march\": 12000", "\"armour\": -1", "marsh:stiltfolk: armour is -1, outside 0 to 20000.")]
    [InlineData("\"march\": 12000", "\"armour\": 20001", "marsh:stiltfolk: armour is 20001, outside 0 to 20000.")]
    [InlineData("\"march\": 12000", "\"naturalArmour\": 51", "marsh:stiltfolk: naturalArmour is 51, outside 0 to 50.")]
    [InlineData("\"march\": 12000", "\"naturalArmour\": -1", "marsh:stiltfolk: naturalArmour is -1, outside 0 to 50.")]
    [InlineData("\"impact\": 15000", "\"impact\": 4999", "impact is 4999, outside 5000 to 20000.")]
    [InlineData("\"impact\": 15000", "\"march\": 20001", "march is 20001, outside 5000 to 20000.")]
    [InlineData("\"impact\": 15000", "\"armour\": 20001", "armour is 20001, outside 0 to 20000.")]
    [InlineData("\"impact\": 15000", "\"naturalArmour\": 51", "naturalArmour is 51, outside 0 to 50.")]

    // Whatever comes to more than all of it would help nobody.
    [InlineData("\"impact\": 15000", "\"armour\": 20000", "marsh:stiltfolk-heavy-cavalry: armour is 110, outside 0 to 100.")]
    [InlineData("\"impact\": 15000", "\"naturalArmour\": 46", "marsh:stiltfolk-heavy-cavalry: armour is 101, outside 0 to 100.")]
    [InlineData("\"march\": 12000", "\"naturalArmour\": 41", "marsh:stiltfolk-heavy-infantry: armour is 101, outside 0 to 100.")]
    [InlineData("\"march\": 12000", "\"armour\": 0, \"naturalArmour\": 50", null)]
    [InlineData("\"impact\": 15000", "\"naturalArmour\": 45", null)]
    public void Mistakes_are_named(string right, string wrong, string? expected)
    {
        Assert.Contains(right, MarshPack.Stilters, StringComparison.Ordinal);
        string stilters = MarshPack.Stilters.Replace(right, wrong, StringComparison.Ordinal);
        if (expected is null)
        {
            Assert.NotNull(Marsh(stilters));
            return;
        }

        Assert.Contains(expected, Assert.Throws<ContentException>(() => Marsh(stilters)).Message, StringComparison.Ordinal);
    }

    /// <summary>What the faith gives, what the race has by nature and what enchanted armour adds are one number for each element.</summary>
    [Fact]
    public void What_a_race_resists_adds_to_everything_else()
    {
        GameContent content = Marsh();
        FactionDef water = Base.Factions["base:order"] with { Faith = Water };
        UnitDef reed = content.Units[$"{Reed}-light-infantry"];
        UnitDef human = content.Units[Light];
        Assert.Equal([(Fire, -2000), (Water, 3500)], Told(content.ResistanceOf(water, reed, null)));
        Assert.Equal([(Fire, -2000), (Water, 2000)], Told(content.ResistanceOf(water, human, null)));
        Assert.Equal(content.ResistanceOf(water), content.ResistanceOf(water, human, null));

        // Another faith takes nothing of it away, but its opposite does.
        Assert.Equal([("base:chaos", -2000), ("base:order", 2000), (Water, 1500)], Told(content.ResistanceOf(Base.Factions["base:order"], reed, null)));
        Assert.Equal([(Fire, 2000), (Water, -500)], Told(content.ResistanceOf(water with { Faith = Fire }, reed, null)));

        // Every + of an enchanted armour is 5% of each element.
        Kit enchanted = new(0, Blessing: 3);
        IReadOnlyDictionary<string, int> better = content.ResistanceOf(water, reed, enchanted)!;
        Assert.Equal((content.Elements.Count, 8000, 2500, 4500), (better.Count, better[Water], better[Fire], better["base:life"]));

        // Whoever serves nobody has no faith, and nothing enchanted helps them, but their body is the same.
        Assert.Equal([(Water, 1500)], Told(content.ResistanceOf(null, reed, enchanted)));
        Assert.Null(content.ResistanceOf(null, human, enchanted));
        Assert.All(Base.Units.Values, unit => Assert.Null(unit.Resistance));
        Assert.Equal([(Water, 1500)], Told(Duels.Setups([reed])[0].Resistance));
        Assert.Null(Duels.Setups([human])[0].Resistance);

        static (string, int)[] Told(IReadOnlyDictionary<string, int>? resistance) => [.. resistance!.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => (entry.Key, entry.Value))];
    }

    /// <summary>Nobody gets above the most that there is, and what is lost to an opposite is counted before that.</summary>
    [Fact]
    public void Only_the_sum_ends_at_the_most()
    {
        GameContent content = Marsh();
        FactionDef water = Base.Factions["base:order"] with { Faith = Water };
        RaceDef race = content.Races[Reed] with { Resistance = new Dictionary<string, int> { [Water] = 5000, [Fire] = 5000 } };
        UnitDef unit = race.VersionOf(content.Units[Light]);
        Kit enchanted = new(0, Blessing: 3);
        Assert.Equal((7000, 3000), Of(content, null));
        Assert.Equal((8000, 7500), Of(content, enchanted));
        GameContent strict = content with { Rules = content.Rules with { Resistance = content.Rules.Resistance with { Most = 4000 } } };
        Assert.Equal((4000, 3000), Of(strict, null));
        Assert.Equal((4000, 4000), Of(strict, enchanted));

        (int, int) Of(GameContent rules, Kit? kit) => rules.ResistanceOf(water, unit, kit) is { } all ? (all[Water], all[Fire]) : default;
    }

    /// <summary>On the way from the map into a battle nothing of it gets lost, neither for the squads of a player nor for the guards of nobody.</summary>
    [Fact]
    public void Spells_and_enchanted_weapons_of_an_element_hurt_them_less()
    {
        GameContent content = Marsh();
        FactionDef water = Base.Factions["base:order"] with { Faith = Water, Races = [Reed, Reed, Reed] };
        MapFile map = CampaignTests.Map(new MapSite("lair", "base:cursed-keep", "Lair", 8, 4, 100, [new SquadSpec($"{Reed}-heavy-infantry"), new SquadSpec("base:wolf")]));
        Campaign campaign = (map with { Starts = [new MapStart(water, 4, 4, [new SquadSpec($"{Reed}-light-infantry"), new SquadSpec(Captain)]), map.Starts[1]] }).StartCampaign(content, 1, humanStart: 0);
        Army army = campaign.State.Armies[0];
        SpellDef weakens = content.Spells.Values.Where(spell => spell is { Element: Water, Target: SpellTarget.Foe, Change: not null }).MinBy(spell => spell.Id, StringComparer.Ordinal)!;
        BattleSquad usual = campaign.EncounterAt(Camp, army.Squads, army.Owner).Begin(seed: 1, number: 0).Squads.Single(squad => squad.SquadId == army.Squads[0].Id);
        Assert.Equal((3500, FixedMath.ApplyBasisPoints(weakens.DurationMs, 6500)), (usual.ResistanceTo(Water), Battle.DurationOf(weakens, usual)));
        army.Squads[0].Kit = new Kit(0, Blessing: 2);
        Battle battle = campaign.EncounterAt(Camp, army.Squads, army.Owner).Begin(seed: 1, number: 0);
        BattleSquad own = Find($"{Reed}-light-infantry");
        BattleSquad guard = Find($"{Reed}-heavy-infantry");
        BattleSquad wolf = Find("base:wolf");
        Assert.Equal([6500, 2000, 1500, 0], ((BattleSquad[])[own, Find(Captain), guard, wolf]).Select(squad => squad.ResistanceTo(Water)));
        Assert.Equal([1000, -2000, 0, 0], ((BattleSquad[])[own, Find(Captain), guard, wolf]).Select(squad => squad.ResistanceTo(Fire)));

        // Two steps of a pure faith add 24% of Water to every blow.
        Assert.Equal((2400, 2040), (own.MagicAgainst(wolf, shoots: false), own.MagicAgainst(guard, shoots: false)));

        Assert.Equal(FixedMath.ApplyBasisPoints(weakens.DurationMs, 8500), Battle.DurationOf(weakens, guard));
        Assert.Equal(1000 * 85 / 100, Battle.Resisted(1000, weakens, guard));
        Assert.Equal(weakens.DurationMs, Battle.DurationOf(weakens, wolf));
        Assert.Equal(weakens.DurationMs, Battle.DurationOf(weakens with { Target = SpellTarget.Friend }, guard));

        BattleSquad Find(string unit) => battle.Squads.Single(squad => squad.Unit.Id == unit);
    }

    [Theory]
    [InlineData("\"base:water\": 5001", "marsh:reedfolk: resistance.base:water is 5001, outside 0 to 5000.")]
    [InlineData("\"base:water\": -1", "marsh:reedfolk: resistance.base:water is -1, outside 0 to 5000.")]
    [InlineData("\"base:water\": 1500, \"marsh:mud\": 100", "marsh:reedfolk: resistance names an unknown element, 'marsh:mud'.")]
    [InlineData("\"base:water\": 5000, \"base:fire\": 5000, \"base:earth\": 0", null)]
    public void A_race_resists_elements_that_exist_and_no_more_than_half(string resistance, string? expected)
    {
        const string right = "\"base:water\": 1500";
        Assert.Contains(right, MarshPack.Reedlings, StringComparison.Ordinal);
        string reedlings = MarshPack.Reedlings.Replace(right, resistance, StringComparison.Ordinal);
        if (expected is null)
        {
            Assert.NotNull(Marsh(reedlings));
            return;
        }

        Assert.Contains(expected, Assert.Throws<ContentException>(() => Marsh(reedlings)).Message, StringComparison.Ordinal);
    }

    /// <summary>A race that is like another one keeps all of it, adds to it, changes it or does without.</summary>
    [Theory]
    [InlineData("", 12000, 0, "base:water=1500")]
    [InlineData(""", "resistance": { "base:fire": 500 }, "traits": { "naturalArmour": 5 }""", 12000, 5, "base:fire=500 base:water=1500")]
    [InlineData(""", "resistance": { "base:water": 0 }, "traits": { "march": null }""", 10000, 0, "")]
    [InlineData(""", "resistance": null, "traits": { "march": 8000 }""", 8000, 0, "")]
    public void A_race_like_another_one_has_it_too(string own, int march, int points, string resistance)
    {
        string model = MarshPack.Reedlings.Replace("\"skin\": \"8aa37a\"", "\"skin\": \"8aa37a\", \"march\": 12000", StringComparison.Ordinal);
        GameContent content = MarshPack.Load(_folder, $$"""{{model}}, { "id": "marsh:lampfolk", "like": "marsh:reedfolk", "name": "Lamplighter"{{own}} }""");
        UnitDef light = content.Units["marsh:lampfolk-light-infantry"];
        UnitDef type = content.Units[Light];
        Assert.Equal((Share(type.March, march), type.Armour + points, points), (light.March, light.Armour, light.NaturalArmour));
        Assert.Equal(resistance, string.Join(' ', (light.Resistance ?? new Dictionary<string, int>()).Where(entry => entry.Value > 0).OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => $"{entry.Key}={entry.Value}")));
        Assert.Equal((Share(type.March, 12000), 1500), (content.Units[$"{Reed}-light-infantry"].March, content.Units[$"{Reed}-light-infantry"].Resistance![Water]));
    }

    /// <summary>It belongs to races. Whoever writes it in the record of a unit reads that it is no field there, instead of wondering why nothing happens.</summary>
    [Fact]
    public void No_unit_has_it_in_its_own_record()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "units"));
        File.WriteAllText(Path.Combine(_folder, "units", "marsh.json"), """[{ "id": "marsh:heron", "like": "base:wolf", "naturalArmour": 12 }]""");
        Assert.Contains("'naturalArmour'", Assert.Throws<ContentException>(() => Marsh()).Message, StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(_folder, "units", "marsh.json"), """[{ "id": "marsh:heron", "like": "base:wolf", "resistance": { "base:water": 1500 } }]""");
        Assert.Contains("'resistance'", Assert.Throws<ContentException>(() => Marsh()).Message, StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(_folder, "units", "marsh.json"), """[{ "id": "marsh:heron", "like": "base:wolf", "glyph": "Hn", "armour": 12 }]""");
        Assert.Equal((12, 0), (Marsh().Units["marsh:heron"].Armour, Marsh().Units["marsh:heron"].NaturalArmour));
    }

    /// <summary>As the rules count shares, which round to the nearest number.</summary>
    private static int Share(int number, int share) => FixedMath.ApplyBasisPoints(number, share);

    private static IEnumerable<UnitDef> Types => Base.Units.Values.Where(unit => unit is { Conventional: true, Race: "base:human" });

    /// <summary>The pack with all four peoples, or with another version of one of them.</summary>
    private GameContent Marsh(string? changed = null)
    {
        string[] races = [MarshPack.Reedlings, MarshPack.Mudlings, MarshPack.Stilters, MarshPack.Bellfounders];
        return MarshPack.Load(_folder, string.Join(", ", races.Select(race => changed is not null && Id(race) == Id(changed) ? changed : race)), cultures: MarshPack.Cultures);

        static string Id(string race) => race.Split('"')[3];
    }
}
