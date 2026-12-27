using System.Text.Json;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What squads carry, and what it means for them. The rules are in docs/design/equipment.md.</summary>
public sealed class KitTests : IDisposable
{
    private const string Light = "base:light-infantry";
    private const string Skirmisher = "base:skirmisher";
    private const string Heavy = "base:heavy-infantry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly IReadOnlyList<FactionDef> ReadyMade = Content.ReadyMadeFactions();
    private static readonly FactionDef Shields = Content.Factions["base:order"];
    private static readonly FactionDef BothHands = Shields with { Grip = Grip.BothHands };

    /// <summary>With these, nobody gets anything for a second pick of a race.</summary>
    private static readonly string[] Mixed = ["base:human", "base:elf", "base:dwarf"];

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>One faction with each, so that whoever meets the other one sees the difference in the first battle.</summary>
    [Fact]
    public void Order_carries_shields_and_Chaos_fights_with_both_hands() =>
        Assert.Equal((Grip.Shield, Grip.BothHands), (Shields.Grip, Content.Factions["base:chaos"].Grip));

    /// <summary>A map has whole factions of its own, so what changes about the ready-made ones has to change there too.</summary>
    [Fact]
    public void The_maps_of_the_game_have_the_ready_made_factions_as_they_are() =>
        Assert.All(MapFile.LoadAll(Content, [Folders.BaseContent]).SelectMany(map => map.Starts).Select(start => start.Faction), faction =>
        {
            FactionDef ready = Content.Factions[faction.Id];
            Assert.True(ready.IsSamePeopleAs(faction));
            Assert.Equal((ready.Name, ready.Color, ready.Grip), (faction.Name, faction.Color, faction.Grip));
        });

    [Theory]
    [InlineData(Light, 66, 5, 56, 25)]
    [InlineData(Skirmisher, 111, 15, 94, 35)]
    [InlineData(Heavy, 273, 60, 232, 80)]
    public void A_shield_gives_armour_and_makes_blows_weaker(string unit, int blow, int armour, int blowWithShield, int armourWithShield)
    {
        UnitDef type = Content.Units[unit];
        BattleSquad free = InBattle(BothHands, type);
        BattleSquad behind = InBattle(Shields, type);
        Assert.Equal((blow, armour), (free.MeleeAttack, free.Armour));
        Assert.Equal((blowWithShield, armourWithShield), (behind.MeleeAttack, behind.Armour));
        Assert.Equal(
            (free.RangedAttack, free.Speed, free.MeleeInterval, free.MaximumHealth, free.Poise),
            (behind.RangedAttack, behind.Speed, behind.MeleeInterval, behind.MaximumHealth, behind.Poise));
    }

    [Fact]
    public void Riders_archers_and_everybody_else_keep_what_they_have()
    {
        string[] choosing = [.. Content.Units.Values.Where(unit => unit.GripFor(Shields) is not null).Select(unit => unit.Id)];
        Assert.Equal(3 * Content.Races.Count, choosing.Length);
        Assert.All(choosing, id => Assert.True(Content.Units[id] is { Conventional: true, Role: UnitRole.Infantry }));
        foreach (UnitDef unit in Content.Units.Values.Where(unit => !choosing.Contains(unit.Id)))
        {
            Assert.Empty(Content.KitChangesOf(unit, Shields));
            Assert.True(unit.Role == UnitRole.Champion || Content.LookOf(unit, Shields) == Content.LookOf(unit, BothHands));
        }
    }

    /// <summary>It has been decided that nobody has more armour than heavy infantry.</summary>
    [Fact]
    public void Heavy_infantry_has_the_most_armour_of_its_faction()
    {
        foreach (string culture in Content.Cultures.Keys)
        {
            foreach (FactionDef faction in (FactionDef[])[Shields with { Culture = culture }, BothHands with { Culture = culture }])
            {
                Dictionary<string, int> armour = Content.Units.Values.Where(unit => unit.Conventional && unit.Race == faction.LeadingRace)
                    .ToDictionary(unit => unit.Id, unit => InBattle(faction, unit).Armour);
                Assert.Equal(18, armour.Count);
                Assert.All(armour.Where(other => other.Key != Heavy), other => Assert.True(other.Value < armour[Heavy], $"{other.Key} of {culture} has {other.Value} armour, and {Heavy} {armour[Heavy]}"));
            }
        }
    }

    /// <summary>The other side of each battle is nobody's, and always has shields.</summary>
    [Fact]
    public void In_a_campaign_squads_fight_as_their_faction_has_chosen_and_those_of_nobody_behind_shields()
    {
        Encounter shields = Attack(Shields);
        Encounter hands = Attack(BothHands);
        Assert.Equal((80, 60), (ArmourOf(shields, Battle.Attacker), ArmourOf(hands, Battle.Attacker)));
        Assert.Equal((25, 25), (ArmourOf(shields, Battle.Defender), ArmourOf(hands, Battle.Defender)));
        Assert.NotEqual(shields.Hash(), hands.Hash());

        static int ArmourOf(Encounter encounter, int side) => encounter.Begin(seed: 1, number: 0).Squads.Single(squad => squad.Side == side).Armour;
    }

    [Fact]
    public void A_pack_whose_rules_say_nothing_about_shields_plays_as_its_unit_files_say()
    {
        GameContent old = Content with { Rules = Content.Rules with { Equipment = new EquipmentRules() } };
        Assert.All(old.Units.Values, unit => Assert.Empty(old.KitChangesOf(unit, Shields)));
    }

    [Fact]
    public void Whoever_wishes_for_shields_or_for_both_hands_gets_them()
    {
        FactionWish wish = FactionWish.For(Content, ReadyMade[0]);
        Assert.Equal(ReadyMade[0].Grip, wish.Grip);
        foreach (Grip grip in Enum.GetValues<Grip>())
        {
            FactionWish other = wish with { Grip = grip };
            Assert.Equal(grip, FactionWish.Parse(other.ToString()).Grip);
            Assert.Equal(ReadyMade[0] with { Grip = grip }, Factions.ForGame(Content, [other, FactionWish.Any], ReadyMade, seed: 1)[0]);
            Assert.True(other.IsFulfilledBy(Content, ReadyMade[0]), "they are the same people with other weapons");
        }

        Assert.Throws<ContentException>(() => Factions.ForGame(Content, [wish with { Grip = Grip.Shield }, wish with { Grip = Grip.BothHands }], ReadyMade, seed: 1));
    }

    [Theory]
    [InlineData("base:fire base:life base:norse base:elf - -")]
    [InlineData("base:fire base:life base:norse base:elf - - -")]
    [InlineData("base:fire base:life base:norse base:elf - - 7")]
    [InlineData("base:fire base:life base:norse base:elf - - Teeth")]
    public void A_line_from_before_there_was_a_choice_leaves_it_open(string line)
    {
        FactionWish wish = FactionWish.Parse(line);
        Assert.Null(wish.Grip);
        Assert.Equal(("base:norse", "base:elf"), (wish.Culture, wish.Races[0]));
    }

    /// <summary>The window before a game remembers the last one, also from before there was a choice. Ready-made people stay as they are.</summary>
    [Fact]
    public void Whoever_was_chosen_before_there_was_a_choice_fights_as_ready_made_people_do()
    {
        Assert.Contains(ReadyMade, faction => faction.Grip == Grip.BothHands);
        foreach (FactionDef faction in ReadyMade)
        {
            FactionWish now = FactionWish.For(Content, faction);
            string line = string.Join(' ', now.ToString().Split(' ')[..^1]);
            Assert.Equal(now.ToString(), FactionWish.Recall(Content, line).ToString());
            Assert.Null(FactionWish.Recall(Content, $"{line} -").Grip);
            Assert.All(Enum.GetValues<Grip>(), grip => Assert.Equal(grip, FactionWish.Recall(Content, $"{line} {grip}").Grip));
        }

        // Nobody knows how other people would fight, or those who were only described in part.
        Assert.Null(FactionWish.Recall(Content, "base:fire base:life base:norse base:elf base:elf base:elf").Grip);
        Assert.Null(FactionWish.Recall(Content, "- - - - - -").Grip);
    }

    [Fact]
    public void Luck_gives_rivals_either_with_the_same_chance_and_changes_nothing_else_about_them()
    {
        FactionWish[] wishes = [.. Enumerable.Repeat(FactionWish.Any, 4)];
        FactionDef[] rivals = [.. Enumerable.Range(0, 100).SelectMany(seed => Factions.ForGame(Content, wishes, ReadyMade, (ulong)seed))];
        Assert.InRange(rivals.Count(rival => rival.Grip == Grip.Shield), 160, 240);
        FactionDef[] shields = [.. Enumerable.Range(0, 100).SelectMany(seed => Factions.ForGame(Content, [.. wishes.Select(wish => wish with { Grip = Grip.Shield })], ReadyMade, (ulong)seed))];
        Assert.Equal(rivals.Select(Named), shields.Select(Named));
        Assert.Equal(rivals.Select(rival => rival.Grip), Enumerable.Range(0, 100).SelectMany(seed => Factions.ForGame(Content, wishes, ReadyMade, (ulong)seed)).Select(rival => rival.Grip));

        static string Named(FactionDef faction) => $"{faction.Name} {faction.Color} {faction.Faith} {faction.Culture} {string.Join(' ', faction.Races)}";
    }

    [Fact]
    public void A_map_keeps_the_army_of_those_who_only_carry_other_things()
    {
        MapFile map = CampaignTests.Map();
        FactionWish[] wishes = [.. map.Starts.Select(start => FactionWish.For(Content, start.Faction))];
        FactionWish[] others = [wishes[0] with { Grip = Grip.BothHands }, wishes[1]];
        MapFile changed = map.WithFactions(Content, others, seed: 1);
        Assert.Equal((Grip.BothHands, map.Starts[0].Squads), (changed.Starts[0].Faction.Grip, changed.Starts[0].Squads));
        Assert.Equal(map.Starts[1], changed.Starts[1]);
        Assert.Equal(map.Starts, map.WithFactions(Content, wishes, seed: 1).Starts);
    }

    [Fact]
    public void Another_click_of_the_editor_gives_a_start_other_weapons_and_leaves_the_rest()
    {
        MapEditor editor = new(Content, CampaignTests.Map());
        MapStart before = editor.Map.Starts[0];
        editor.PutStart(new GridPoint(before.X, before.Y), before.Faction with { Grip = Grip.BothHands });
        Assert.Equal(before with { Faction = before.Faction with { Grip = Grip.BothHands } }, editor.Map.Starts[0]);
        editor.Undo();
        Assert.Equal(before, editor.Map.Starts[0]);
    }

    /// <summary>Old files say nothing about it, and are still read.</summary>
    [Fact]
    public void Maps_and_saves_keep_the_choice()
    {
        MapFile map = CampaignTests.Map();
        map = map with { Starts = [map.Starts[0] with { Faction = BothHands }, map.Starts[1]] };
        Assert.Contains("\"grip\": \"bothHands\"", map.ToJson(), StringComparison.Ordinal);
        Assert.DoesNotContain("\"grip\": \"shield\"", CampaignTests.Map().ToJson(), StringComparison.Ordinal);

        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: 0);
        string file = Path.Combine(_folder, "kits.save.json");
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(Grip.BothHands, loaded.State.Players[0].Faction.Grip);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        File.WriteAllText(file, File.ReadAllText(file).Replace("\"grip\": \"bothHands\"", "\"grip\": \"shield\"", StringComparison.Ordinal));
        Campaign other = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(Grip.Shield, other.State.Players[0].Faction.Grip);
        Assert.NotEqual(campaign.State.Hash(), other.State.Hash());
    }

    [Fact]
    public void A_shield_that_makes_no_sense_says_what_is_wrong()
    {
        string rules = File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json"));
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(_folder, "rules.json"), rules.Replace("\"blows\": -1500", "\"blows\": -15000", StringComparison.Ordinal));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains("rules: equipment.shield.blows is -15000, outside", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Most kits need only one number. Whatever is better or worse than the weapons says so itself, and plain things are not the same as silence.</summary>
    [Fact]
    public void Each_kind_of_things_can_be_made_as_well_as_it_likes()
    {
        Kit even = new(2, WeaponShape.Axe, Grip.Shield, Blessing: 1);
        Assert.Equal([2, 2, 2, 2], Of(even));
        Assert.Equal([2, 0, 2, 2], Of(even with { Armour = 0 }));
        foreach (GearKind kind in Kit.Kinds)
        {
            foreach (int steps in Enumerable.Range(0, 4))
            {
                Kit changed = even.With(kind, steps);
                Assert.Equal(Kit.Kinds.Select(other => other == kind ? steps : 2), Of(changed));
                Assert.Equal((even.Weapon, even.Grip, even.Blessing), (changed.Weapon, changed.Grip, changed.Blessing));
                Assert.Equal(even, changed.With(kind, 2));
            }
        }

        Assert.Equal(new Kit(3), Kit.Kinds.Aggregate(new Kit(0), (kit, kind) => kit.With(kind, 3)));
        Assert.Equal([3, 2, 2, 1], Of(new Kit(3, Armour: 1, Bow: 0, Arrows: 1).AtLeast(new Kit(1, Armour: 2, Bow: 2, Arrows: 0))));

        static IEnumerable<int> Of(Kit kit) => Kit.Kinds.Select(kit.StepsOf);
    }

    /// <summary>The same goes for the magic in them. How well things are made and how often they are enchanted have nothing to do with each other.</summary>
    [Fact]
    public void Each_kind_of_things_can_be_enchanted_as_often_as_it_likes()
    {
        Kit even = new(1, WeaponShape.Axe, Grip.Shield, Blessing: 2, Armour: 3);
        Assert.Equal([2, 2, 2, 2], Of(even));
        Assert.Equal([2, 0, 2, 2], Of(even with { EnchantedArmour = 0 }));
        foreach (GearKind kind in Kit.Kinds)
        {
            foreach (int steps in Enumerable.Range(0, 4))
            {
                Kit changed = even.WithEnchanted(kind, steps);
                Assert.Equal(Kit.Kinds.Select(other => other == kind ? steps : 2), Of(changed));
                Assert.Equal(Kit.Kinds.Select(even.StepsOf), Kit.Kinds.Select(changed.StepsOf));
                Assert.Equal((even.Weapon, even.Grip), (changed.Weapon, changed.Grip));
                Assert.Equal(even, changed.WithEnchanted(kind, 2));
                Assert.Equal(Of(even), Of(even.With(kind, steps)));
            }
        }

        Assert.Equal(new Kit(0, Blessing: 3), Kit.Kinds.Aggregate(new Kit(0), (kit, kind) => kit.WithEnchanted(kind, 3)));
        Assert.Equal([3, 2, 2, 1], Of(new Kit(0, Blessing: 3, EnchantedArmour: 1, EnchantedBow: 0, EnchantedArrows: 1).AtLeast(new Kit(0, Blessing: 1, EnchantedArmour: 2, EnchantedBow: 2, EnchantedArrows: 0))));

        static IEnumerable<int> Of(Kit kit) => Kit.Kinds.Select(kit.EnchantmentOf);
    }

    /// <summary>Whoever shoots uses all of it, and everybody else only what they fight with hand to hand and what protects them.</summary>
    [Theory]
    [InlineData(Light, 3, 3, 1)]
    [InlineData(Skirmisher, 3, 3, 1, 2, 0)]
    [InlineData("base:archer", 3, 3, 1, 2, 0)]
    [InlineData("base:captain", 0)]
    [InlineData("base:wolf", 0)]
    public void A_squad_only_uses_what_it_needs(string unit, int best, params int[] numbers)
    {
        Kit kit = new(3, Armour: 1, Bow: 2, Arrows: 0);
        Assert.Equal(numbers, GameContent.NumbersOf(Content.Units[unit], kit).Select(number => number.Steps));
        Assert.All(GameContent.NumbersOf(Content.Units[unit], null), number => Assert.Equal(0, number.Steps));
        Assert.Equal((best, 0), (GameContent.BestOf(Content.Units[unit], kit), GameContent.BestOf(Content.Units[unit], null)));
        Assert.Equal(best, Content.LookOf(Content.Units[unit], Shields, kit).Craft);
    }

    [Fact]
    public void Whoever_puts_on_a_set_keeps_whatever_of_theirs_is_better()
    {
        UnitDef archers = Content.Units["base:archer"];
        UnitDef heavy = Content.Units[Heavy];
        Kit found = new(2, WeaponShape.Sword, Grip.BothHands, Blessing: 1);
        Assert.Equal(new Kit(3, WeaponShape.Axe, Grip.Shield, Blessing: 1, Armour: 2), Content.PutOn(new Kit(3, WeaponShape.Axe, Grip.Shield, Armour: 0), found, heavy));
        Assert.Equal(new Kit(2, WeaponShape.Sword, Grip.BothHands, Blessing: 2, Armour: 3), Content.PutOn(new Kit(1, WeaponShape.Axe, Grip.Shield, Blessing: 2, Armour: 3), found, heavy));
        Assert.Equal(new Kit(2, Blessing: 1, Bow: 3), Content.PutOn(new Kit(0, Bow: 3), found, archers));
        Assert.Equal(new Kit(2, Blessing: 1, EnchantedArmour: 2, EnchantedArrows: 3), Content.PutOn(new Kit(0, EnchantedArmour: 2, EnchantedArrows: 3), found, archers));
        Assert.Equal(new Kit(1, Armour: 0), Content.Fit(new Kit(1, WeaponShape.Sword, Grip.Shield, Armour: 0), archers));
    }

    /// <summary>What is only said of some kinds is kept, and whoever has nothing to say about them writes the same file as ever.</summary>
    [Fact]
    public void A_file_only_says_what_is_not_made_like_the_weapons()
    {
        foreach ((Kit kit, string text) in ((Kit, string)[])
        [
            (new Kit(2, WeaponShape.Axe, Grip.Shield, Blessing: 1), """{"craft":2,"weapon":"axe","grip":"shield","blessing":1}"""),
            (new Kit(3), """{"craft":3}"""),
            (new Kit(3, Armour: 0, Arrows: 1), """{"craft":3,"armour":0,"arrows":1}"""),
            (new Kit(1, Blessing: 2, EnchantedArmour: 0, EnchantedBow: 1, EnchantedArrows: 3), """{"craft":1,"blessing":2,"enchantedArmour":0,"enchantedBow":1,"enchantedArrows":3}"""),
        ])
        {
            JsonSerializerOptions options = new(ContentJson.Options) { WriteIndented = false };
            Assert.Equal(text, JsonSerializer.Serialize(kit, options));
            Assert.Equal(kit, JsonSerializer.Deserialize<Kit>(text, options));
        }

        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        Squad heavy = campaign.State.Armies[0].Squads[0];
        ulong[] hashes = [.. ((Kit[])[new Kit(2), new Kit(2, Armour: 0), new Kit(2, Bow: 0), new Kit(2, Arrows: 0), new Kit(2, Armour: 1),
            new Kit(2, Blessing: 1), new Kit(2, EnchantedArmour: 1), new Kit(2, EnchantedBow: 1), new Kit(2, EnchantedArrows: 1), new Kit(2, Blessing: 1, EnchantedArmour: 0)]).Select(HashWith)];
        Assert.Equal(hashes.Length, hashes.Distinct().Count());

        ulong HashWith(Kit kit)
        {
            heavy.Kit = kit;
            return campaign.State.Hash();
        }
    }

    /// <summary>A squad with nothing but what it carries and what its culture changes.</summary>
    private static BattleSquad InBattle(FactionDef faction, UnitDef unit)
    {
        List<SquadSetup> squad = Duels.Setups([unit], changesOf: some => [.. Content.ChangesOf(faction with { Races = Mixed }, some), .. Content.KitChangesOf(some, faction)]);
        return new Battle(Content.Rules, ArenaFactory.Create(new Rng(1), 1), squad, Duels.Setups([Content.Units[Light]]), new Rng(1)).Squads[0];
    }

    /// <summary>Heavy infantry of a faction attacks a camp where light infantry stands guard.</summary>
    private static Encounter Attack(FactionDef faction)
    {
        MapFile map = CampaignTests.Map(new MapSite("camp", "base:bandit-camp", "Camp", 8, 4, 0, [new SquadSpec(Light)]));
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Faction = faction }, map.Starts[1]] }).StartCampaign(Content, seed: 1, humanStart: null);
        campaign.State.Artifacts.Clear();
        return campaign.EncounterAt(new GridPoint(8, 4), campaign.State.Armies[0].Squads, attacker: 0);
    }
}
